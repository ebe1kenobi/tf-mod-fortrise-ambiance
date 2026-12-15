using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Les trous du plafond : les ouvertures etroites dans la rangee du haut du niveau,
  /// bordees de plein des deux cotes. C'est par la que tombent les cascades - d'eau
  /// quand il pleut, de brume sinon.
  /// </summary>
  internal static class Holes
  {
    public struct Hole
    {
      public float X;       // milieu de l'ouverture
      public float Width;   // largeur de l'ouverture, en pixels
      public float Bottom;  // premier sol sous l'ouverture
    }

    public static List<Hole> Find(Level level)
    {
      var holes = new List<Hole>();
      Grid grid = level.Tiles?.Grid;
      if (grid == null)
      {
        return holes;
      }

      int cx = 0;
      while (cx < grid.CellsX)
      {
        if (grid[cx, 0] || grid[cx, 1])
        {
          cx++;
          continue;
        }

        int start = cx;
        while (cx < grid.CellsX && !grid[cx, 0] && !grid[cx, 1])
        {
          cx++;
        }

        int len = cx - start;
        bool closedLeft = start > 0 && grid[start - 1, 0];
        bool closedRight = cx < grid.CellsX && grid[cx, 0];
        // Un trou, pas un ciel ouvert : quatre cases au plus, du plein de chaque cote.
        if (len > 6 || !(closedLeft && closedRight))
        {
          continue;
        }

        float x = (start + len / 2f) * grid.CellWidth;
        holes.Add(new Hole { X = x, Width = len * grid.CellWidth, Bottom = FloorBelow(level, x) });
      }

      Logger.Info($"[Ambiance] trous du plafond : {holes.Count}");
      return holes;
    }

    private static float FloorBelow(Level level, float x)
    {
      Grid grid = level.Tiles.Grid;
      float height = grid.CellsY * grid.CellHeight;
      for (float y = 2f; y < height; y += 1f)
      {
        if (level.CollideCheck(new Vector2(x, y), GameTags.Solid) || level.CollideCheck(new Vector2(x, y), GameTags.JumpThru))
        {
          return y;
        }
      }

      return height;
    }
  }

  /// <summary>
  /// Une cascade d'eau qui tombe d'un trou du plafond pendant la pluie, et qui ne
  /// s'arrete pas au premier sol : elle s'y etale en nappe, file vers le bord le plus
  /// proche, retombe en cascade, et ainsi de suite jusqu'en bas du niveau - ou jusqu'a une
  /// cuvette fermee, ou elle fait une flaque. Le trajet est calcule une fois, au debut de
  /// la manche. Du decor : elle ne pousse personne.
  /// </summary>
  internal class Waterfall : Entity
  {
    private static readonly Color Deep = new Color(70, 130, 210);
    private static readonly Color Light = new Color(170, 215, 255);
    private static readonly Color Foam = new Color(235, 245, 255);

    private struct Segment
    {
      public bool Falls;    // chute verticale, sinon nappe sur un sol
      public float X0, Y0;  // debut
      public float X1, Y1;  // fin
      public float Width;   // largeur d'une chute
      public int Dir;       // sens d'une nappe
    }

    private readonly List<Segment> path = new List<Segment>();
    private readonly List<Vector2> impacts = new List<Vector2>();
    private readonly float width;
    private readonly float sheet;
    private readonly float flow;
    private readonly float startX;
    private float time;
    private readonly List<(Vector2 At, Vector2 Speed, float Life)> drops = new List<(Vector2, Vector2, float)>();

    public Waterfall(Holes.Hole hole) : base(new Vector2(hole.X, 0f), 0)
    {
      // Le reglage "Weather amount" : un filet, ou une chute qui remplit presque le trou,
      // avec une nappe plus epaisse sur les sols et plus d'embruns a l'impact.
      flow = (float)Math.Sqrt(Weather.Amount());
      width = MathHelper.Clamp(hole.Width * 0.4f * flow, 2f, Math.Max(3f, Math.Min(hole.Width - 2f, 8f * flow)));
      sheet = MathHelper.Clamp((float)Math.Round(2f * flow - 0.3f), 1f, 5f);
      startX = hole.X;
      // Dessinee par une Overlay : l'eclairage des tours sombres l'eteignait.
      Visible = false;
    }

    public override void Added()
    {
      base.Added();
      if (Scene is Level level && level.Tiles?.Grid != null)
      {
        Trace(level);
      }

      Scene.Add(new Overlay(this, RenderOnScreen, 160));
    }

    private static bool Ground(Level level, Vector2 at)
    {
      return level.CollideCheck(at, GameTags.Solid) || level.CollideCheck(at, GameTags.JumpThru);
    }

    /// <summary>Chute, nappe, chute... huit troncons au plus.</summary>
    private void Trace(Level level)
    {
      Grid grid = level.Tiles.Grid;
      float height = grid.CellsY * grid.CellHeight;
      float levelWidth = grid.CellsX * grid.CellWidth;
      float x = startX, y = 0f, w = width;

      for (int step = 0; step < 8; step++)
      {
        // La chute : jusqu'au premier sol sous x.
        float floor = height;
        for (float yy = y + 1f; yy < height; yy += 1f)
        {
          if (Ground(level, new Vector2(x, yy)))
          {
            floor = yy;
            break;
          }
        }

        path.Add(new Segment { Falls = true, X0 = x, Y0 = y, X1 = x, Y1 = floor, Width = w });
        if (floor >= height)
        {
          break;
        }

        impacts.Add(new Vector2(x, floor));

        // La nappe : vers le bord le plus proche. Un mur d'un cote l'envoie de l'autre ;
        // des murs des deux cotes, c'est une cuvette : l'eau s'y arrete.
        float left = Edge(level, x, floor, -1, levelWidth), right = Edge(level, x, floor, 1, levelWidth);
        int dir;
        if (left < 0f && right < 0f)
        {
          break;
        }
        else if (left < 0f)
        {
          dir = 1;
        }
        else if (right < 0f)
        {
          dir = -1;
        }
        else
        {
          dir = Math.Abs(left - x) <= Math.Abs(right - x) ? -1 : 1;
        }

        float edge = dir < 0 ? left : right;
        path.Add(new Segment { Falls = false, X0 = x, Y0 = floor, X1 = edge, Y1 = floor, Dir = dir });

        // Elle retombe juste apres le bord, un filet plus fin.
        x = edge + dir * 2f;
        y = floor - 1f;
        w = Math.Max(2f, w * 0.75f);
        if (x < 0f || x > levelWidth)
        {
          break;
        }
      }
    }

    /// <summary>
    /// Le bord d'un sol dans une direction : le premier x sans sol dessous. -1 si un mur
    /// arrete l'eau avant.
    /// </summary>
    private static float Edge(Level level, float x, float floor, int dir, float levelWidth)
    {
      for (float xx = x; xx >= 0f && xx <= levelWidth; xx += dir)
      {
        if (level.CollideCheck(new Vector2(xx, floor - 2f), GameTags.Solid))
        {
          return -1f;
        }

        if (!Ground(level, new Vector2(xx, floor)))
        {
          return xx;
        }
      }

      return -1f;
    }

    public override void Update()
    {
      base.Update();
      float dt = Engine.TimeMult;
      time += dt;

      if (drops.Count < 40f * flow * Math.Max(1, impacts.Count) && impacts.Count > 0)
      {
        foreach (Vector2 at in impacts)
        {
          drops.Add((at + new Vector2(Rnd.Between(-width / 2f, width / 2f), -1f),
              new Vector2(Rnd.Between(-1.2f, 1.2f), Rnd.Between(-2f, -0.6f)), Rnd.Between(10f, 22f)));
        }
      }

      for (int i = drops.Count - 1; i >= 0; i--)
      {
        var (at, speed, life) = drops[i];
        life -= dt;
        speed.Y += 0.2f * dt;
        at += speed * dt;
        if (life <= 0f)
        {
          drops.RemoveAt(i);
          continue;
        }

        drops[i] = (at, speed, life);
      }
    }

    private void RenderOnScreen()
    {
      foreach (Segment s in path)
      {
        if (s.Falls)
        {
          Fall(s);
        }
        else
        {
          Sheet(s);
        }
      }

      // L'ecume au pied de chaque chute.
      foreach (Vector2 at in impacts)
      {
        for (int i = 0; i < 4; i++)
        {
          float wob = (float)Math.Sin(time * 0.3f + i + at.X) * 1.5f;
          World.Rect((float)Math.Floor(at.X - width / 2f - 2f + i * (width + 4f) / 4f + wob), at.Y - 2f, 2f, 2f, Foam * 0.8f);
        }
      }

      foreach (var (at, _, life) in drops)
      {
        World.Rect((float)Math.Floor(at.X), (float)Math.Floor(at.Y), 1f, 1f, Light * MathHelper.Clamp(life / 8f, 0f, 1f));
      }
    }

    /// <summary>Une chute : des colonnes d'un pixel dont les reflets descendent.</summary>
    private void Fall(Segment s)
    {
      float half = s.Width / 2f;
      float length = s.Y1 - s.Y0;
      for (float x = -half; x < half; x += 1f)
      {
        float edge = half > 0f ? Math.Abs(x) / half : 0f;
        float speed = 4.5f - edge * 1.5f;
        Color col = Color.Lerp(Light, Deep, edge) * (0.85f - edge * 0.3f);
        float px = (float)Math.Floor(s.X0 + x);
        World.Rect(px, s.Y0, 1f, length, col);
        for (float y = (time * speed + x * 7f) % 12f; y < length; y += 12f)
        {
          World.Rect(px, (float)Math.Floor(s.Y0 + y), 1f, Math.Min(3f, length - y), Foam * (0.6f - edge * 0.4f));
        }
      }
    }

    /// <summary>Une nappe : deux pixels d'eau sur le sol, les reflets filent vers le bord.</summary>
    private void Sheet(Segment s)
    {
      float x0 = Math.Min(s.X0, s.X1), x1 = Math.Max(s.X0, s.X1);
      World.Rect((float)Math.Floor(x0), s.Y0 - sheet, (float)Math.Ceiling(x1 - x0), sheet, Deep * 0.8f);
      World.Rect((float)Math.Floor(x0), s.Y0 - sheet, (float)Math.Ceiling(x1 - x0), 1f, Light * 0.7f);
      float len = x1 - x0;
      for (float d = (time * 2.5f) % 9f; d < len; d += 9f)
      {
        float px = s.Dir > 0 ? x0 + d : x1 - d;
        World.Rect((float)Math.Floor(px), s.Y0 - sheet, 2f, 1f, Foam * 0.8f);
      }
    }
  }
}
