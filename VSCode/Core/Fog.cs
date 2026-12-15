using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Une nappe de brume au ras des sols. Des bancs de brouillard flottent sur les
  /// plateformes ; un archer qui passe les dechire - ils s'ecartent et palissent - puis
  /// ils reviennent doucement a leur place et se referment.
  ///
  /// Les bancs sont des taches rondes et floues, peintes avec une texture de degrade
  /// fabriquee au premier dessin (pas de fichier : un disque qui s'efface vers le bord).
  /// </summary>
  internal class Fog : Entity
  {
    private sealed class Bank
    {
      public Vector2 Home;
      public Vector2 At;
      public Vector2 Push;
      public float Radius;
      public float Alpha;
      public float Torn;      // 0 intact, 1 dechire
      public float Phase;
    }

    private static Texture2D blob;

    private sealed class Wisp
    {
      public Vector2 At;
      public Vector2 Speed;
      public float Radius;
      public float Life;
    }

    private readonly List<Bank> banks = new List<Bank>();
    private readonly List<Wisp> wisps = new List<Wisp>();
    private readonly Color tint;
    private readonly bool raining;
    private List<Holes.Hole> holes = new List<Holes.Hole>();
    private float bottom;
    private float spawn;

    public Fog(Color tint, bool raining) : base(Vector2.Zero, 0)
    {
      this.tint = tint;
      this.raining = raining;
      // Le dessin passe par FogOverlay, sur l'interface : dans le niveau, l'eclairage des
      // tours sombres la teintait et l'eteignait - on ne la voyait plus.
      Visible = false;
    }

    /// <summary>Une brume pour cette manche ? Plus souvent dans les forets et les marais.</summary>
    public static bool Wanted(Level level)
    {
      if (AmbianceSettings.Fog == "Off")
      {
        return false;
      }

      if (AmbianceSettings.Fog == "Always")
      {
        return true;
      }

      string theme = level.Session.MatchSettings.LevelSystem.Theme?.ID ?? "";
      switch (theme)
      {
        case "Thornwood":
        case "Dreadwood":
        case "TheAmaranth":
        case "SacredGround":
        case "Darkfang":
        case "SunkenCity":
          return Calc.Random.Chance(0.6f);
        case "TowerForge":
        case "Backfire":
          return false;
        default:
          return Calc.Random.Chance(0.15f);
      }
    }

    public static Color TintFor(Level level)
    {
      string theme = level.Session.MatchSettings.LevelSystem.Theme?.ID ?? "";
      switch (theme)
      {
        case "Dreadwood":
        case "Darkfang": return new Color(170, 150, 200);
        case "Thornwood":
        case "TheAmaranth": return new Color(180, 205, 180);
        default: return new Color(205, 212, 228);
      }
    }

    public override void Added()
    {
      base.Added();
      if (!(Scene is Level level) || level.Tiles?.Grid == null)
      {
        return;
      }

      Grid grid = level.Tiles.Grid;
      float height = grid.CellsY * grid.CellHeight;
      bottom = height;
      // Une nappe epaisse, EN BAS seulement : sur les sols du bas de la tour (le tiers
      // inferieur) et au-dessus des fosses. Les plateformes du haut restent degagees.
      for (int cx = 0; cx < grid.CellsX; cx++)
      {
        float floor = -1f;
        for (int cy = grid.CellsY - 1; cy >= 1; cy--)
        {
          if (grid[cx, cy] && !grid[cx, cy - 1] && cy * grid.CellHeight >= height * 0.62f)
          {
            floor = cy * grid.CellHeight;
            break;
          }
        }

        // Une fosse : la colonne est vide jusqu'en bas, la brume flotte au bord de l'ecran.
        if (floor < 0f && !grid[cx, grid.CellsY - 1])
        {
          floor = height;
        }

        if (floor < 0f)
        {
          continue;
        }

        for (int layer = 0; layer < 3; layer++)
        {
          for (int k = 0; k < 2; k++)
          {
            var home = new Vector2(cx * grid.CellWidth + grid.CellWidth * (0.25f + 0.5f * k) + Rnd.Between(-2f, 2f),
                floor - 3f - layer * 7f - Rnd.Between(0f, 3f));
            banks.Add(new Bank
            {
              Home = home, At = home,
              Radius = Rnd.Between(11f, 18f) - layer * 2f,
              Alpha = Rnd.Between(0.3f, 0.42f) * (1f - layer * 0.25f),
              Phase = Rnd.Between(0f, 100f),
            });
          }
        }
      }

      // Par temps sec, la brume se deverse des trous du plafond (sous la pluie, ce sont
      // des cascades d'eau, posees au debut de la manche).
      if (!raining)
      {
        holes = Holes.Find(level);
      }

      level.Add(new FogOverlay(this));
    }

    public override void Update()
    {
      base.Update();
      if (!(Scene is Level level))
      {
        return;
      }

      float dt = Engine.TimeMult;
      foreach (Bank b in banks)
      {
        b.Phase += dt;

        foreach (Entity e in level[GameTags.Player])
        {
          Player p = (Player)e;
          if (p.Dead)
          {
            continue;
          }

          Vector2 d = b.At - p.Position;
          float reach = b.Radius + 4f;
          if (d.LengthSquared() < reach * reach)
          {
            // Il traverse : le banc s'ecarte dans le sens de sa course et se dechire.
            float speed = p.Speed.Length();
            Vector2 away = d == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(d);
            b.Push += (away * 0.25f + p.Speed * 0.08f) * Math.Min(1.5f, 0.3f + speed) * dt;
            b.Torn = Math.Min(1f, b.Torn + 0.08f * (0.5f + speed) * dt);
          }
        }

        b.Push *= 1f - 0.06f * dt;
        b.At += b.Push * dt;
        // Et il revient a sa place, lentement, en se refermant.
        b.At += (b.Home - b.At) * Math.Min(1f, 0.01f * dt);
        b.Torn = Math.Max(0f, b.Torn - 0.004f * dt);
      }

      Cascades(level, dt);
    }

    /// <summary>
    /// Les cascades de brume : des volutes qui tombent lentement des trous du plafond,
    /// s'elargissent, glissent sur ce qu'elles touchent, et s'eteignent en rejoignant la
    /// nappe du bas.
    /// </summary>
    private void Cascades(Level level, float dt)
    {
      if (holes.Count == 0)
      {
        return;
      }

      spawn -= dt;
      if (spawn <= 0f)
      {
        spawn = 10f;
        foreach (var h in holes)
        {
          wisps.Add(new Wisp
          {
            At = new Vector2(h.X + Rnd.Between(-h.Width * 0.3f, h.Width * 0.3f), -4f),
            Speed = new Vector2(Rnd.Between(-0.08f, 0.08f), Rnd.Between(0.35f, 0.6f)),
            Radius = Rnd.Between(5f, 8f),
            Life = 360f,
          });
        }
      }

      for (int i = wisps.Count - 1; i >= 0; i--)
      {
        Wisp w = wisps[i];
        w.Life -= dt;
        w.Radius = Math.Min(14f, w.Radius + 0.03f * dt);
        Vector2 next = w.At + w.Speed * dt;
        if (level.CollideCheck(next + new Vector2(0f, w.Radius * 0.3f), GameTags.Solid))
        {
          // Elle s'etale sur l'obstacle, glisse vers le bord et se dissipe vite : sinon
          // les volutes s'entassaient sur les plateformes du milieu.
          w.Speed.Y = 0f;
          w.Life -= 3f * dt;
          if (Math.Abs(w.Speed.X) < 0.1f)
          {
            w.Speed.X = Calc.Random.Choose(-0.25f, 0.25f);
          }

          next = w.At + w.Speed * dt;
        }
        else
        {
          w.Speed.Y = Math.Min(0.6f, w.Speed.Y + 0.01f * dt);
        }

        w.At = next;
        if (w.Life <= 0f || w.At.Y > bottom + 10f)
        {
          wisps.RemoveAt(i);
        }
      }
    }

    /// <summary>
    /// Dessine les bancs sur la couche d'interface : la position du monde passe par la
    /// matrice de la camera (Zoom compris), la taille suit son zoom.
    /// </summary>
    internal void RenderOnScreen(Level level)
    {
      Texture2D tex = Blob();
      if (tex == null)
      {
        return;
      }

      World.Begin(level);
      var origin = new Vector2(tex.Width / 2f, tex.Height / 2f);
      foreach (Bank b in banks)
      {
        Vector2 drift = new Vector2((float)Math.Sin(b.Phase * 0.011f) * 3f, (float)Math.Sin(b.Phase * 0.017f) * 0.8f);
        float alpha = b.Alpha * (1f - 0.75f * b.Torn);
        // Un banc dechire s'etire : plus large, plus plat.
        var scale = new Vector2(b.Radius * (1.5f + b.Torn) / origin.X, b.Radius * (0.7f - 0.25f * b.Torn) / origin.Y);
        Vector2 at = World.ToScreen(b.At + drift);
        Draw.SpriteBatch.Draw(tex, at, null, tint * alpha, 0f, origin, scale * level.Camera.Zoom, SpriteEffects.None, 0f);
      }

      foreach (Wisp w in wisps)
      {
        float alpha = 0.3f * MathHelper.Clamp(w.Life / 120f, 0f, 1f) * MathHelper.Clamp((w.At.Y + 10f) / 20f, 0f, 1f);
        var scale = new Vector2(w.Radius * 1.1f / origin.X, w.Radius / origin.Y);
        Vector2 at = World.ToScreen(w.At);
        Draw.SpriteBatch.Draw(tex, at, null, tint * alpha, 0f, origin, scale * level.Camera.Zoom, SpriteEffects.None, 0f);
      }
    }

    private static Texture2D Blob()
    {
      if (blob != null && !blob.IsDisposed)
      {
        return blob;
      }

      try
      {
        const int n = 32;
        var data = new Color[n * n];
        for (int y = 0; y < n; y++)
        {
          for (int x = 0; x < n; x++)
          {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            float k = MathHelper.Clamp(1f - (float)Math.Sqrt(dx * dx + dy * dy), 0f, 1f);
            k = k * k * (3f - 2f * k);
            data[y * n + x] = Color.White * k;
          }
        }

        blob = new Texture2D(Engine.Instance.GraphicsDevice, n, n);
        blob.SetData(data);
      }
      catch (Exception e)
      {
        Logger.Info("[Ambiance] brume : " + e.Message);
        blob = null;
      }

      return blob;
    }
  }

  /// <summary>La brume, dessinee hors de l'eclairage du niveau, sous le reste de l'interface.</summary>
  internal class FogOverlay : HUD
  {
    private readonly Fog fog;

    public FogOverlay(Fog fog)
    {
      this.fog = fog;
      Depth = 200;
    }

    public override void Render()
    {
      if (fog.Scene is Level level && level.Camera != null)
      {
        fog.RenderOnScreen(level);
      }
    }
  }
}
