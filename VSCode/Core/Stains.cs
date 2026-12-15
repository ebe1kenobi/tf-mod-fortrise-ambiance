using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Le sang : a chaque mort, des gouttes jaillissent, retombent, et laissent une marque
  /// la ou elles touchent le decor. Les marques restent jusqu'a la fin de la manche : on
  /// lit apres coup ou la bataille a eu lieu.
  ///
  /// Deux reglages : la quantite (de "peu" a "dement") et la couleur (rouge sang, ou la
  /// couleur de l'archer). Un archer tue par une explosion part en morceaux : chair et os
  /// qui volent partout, rebondissent, saignent en l'air et restent colles au decor.
  ///
  /// Une seule entite par niveau garde toutes les gouttes et toutes les marques : des
  /// centaines d'entites de deux pixels couteraient plus que ce qu'elles dessinent.
  ///
  /// Les marques ne se posent que sur le SOLIDE, et un archer n'est jamais dans le
  /// solide : dessinees devant les tuiles, elles ne recouvrent donc jamais personne.
  /// </summary>
  internal class Stains : Entity
  {
    private const int MaxStains = 16000;

    private static readonly Color[] Blood = { Calc.HexToColor("B01818"), Calc.HexToColor("8A1010"), Calc.HexToColor("D02020"), Calc.HexToColor("6A0C0C") };
    private static readonly Color[] Meat = { Calc.HexToColor("C8202A"), Calc.HexToColor("E0405A"), Calc.HexToColor("9A1418") };
    private static readonly Color Bone = Calc.HexToColor("E8E0C8");

    private struct Drop
    {
      public Vector2 At;
      public Vector2 Speed;
      public Color Color;
      public float Life;
      public float Size;
      public bool Chunk;
      public int Bounces;
    }

    private struct Mark
    {
      public Vector2 At;
      public Color Color;
      public float Size;
      public bool Chunk;
    }

    private readonly List<Drop> drops = new List<Drop>();
    private readonly List<Mark> marks = new List<Mark>();

    private Stains() : base(Vector2.Zero, 0)
    {
      // Devant les tuiles (-150), comme les murs que pose le jeu (-151).
      Depth = -152;
    }

    /// <summary>
    /// La couleur d'une marque a moins de radius pixels, s'il y en a une : un archer qui
    /// marche dedans emporte la couleur sous ses semelles.
    /// </summary>
    public static bool ColorAt(Level level, Vector2 at, float radius, out Color color)
    {
      color = Color.Transparent;
      Stains stains = Find(level);
      if (stains == null)
      {
        return false;
      }

      float r2 = radius * radius;
      foreach (Mark m in stains.marks)
      {
        if (!m.Chunk && Vector2.DistanceSquared(m.At, at) <= r2)
        {
          color = new Color(m.Color.R, m.Color.G, m.Color.B);
          return true;
        }
      }

      return false;
    }

    private static Stains Find(Level level)
    {
      foreach (Entity e in level.Layers[0].Entities)
      {
        if (e is Stains s)
        {
          return s;
        }
      }

      return null;
    }

    /// <summary>Le reglage "Blood amount" en multiplicateur.</summary>
    private static float Amount()
    {
      // Eric trouvait "Normal" bien trop maigre : chaque cran a ete multiplie.
      switch (AmbianceSettings.BloodAmount)
      {
        case "Little": return 1f;
        case "Lots": return 6f;
        case "Huge": return 12f;
        case "Insane": return 25f;
        default: return 3f;
      }
    }

    /// <summary>Une mort : les gouttes, et les morceaux si c'est une explosion.</summary>
    public static void Burst(Level level, Vector2 at, Color archer, bool exploded)
    {
      if (level == null || !AmbianceSettings.Stains)
      {
        return;
      }

      Stains stains = Find(level);
      if (stains == null)
      {
        stains = new Stains();
        level.Add(stains);
      }

      bool red = AmbianceSettings.BloodColor != "Archer";
      float amount = Amount();
      int count = (int)(Rnd.Between(40f, 60f) * amount * (exploded ? 2f : 1f));
      // Plus il y en a, plus ca gicle loin, et plus les gouttes sont grosses.
      float reach = 1f + Math.Min(1.5f, (amount - 1f) * 0.06f) + (exploded ? 0.8f : 0f);
      float big = Math.Min(0.6f, 0.15f + amount * 0.02f);
      Pool(level, stains, at, red ? Blood[1] : Color.Lerp(archer, Color.Black, 0.3f), amount);
      for (int i = 0; i < count; i++)
      {
        float angle = Rnd.Between(-MathHelper.Pi, MathHelper.Pi);
        float speed = Rnd.Between(0.8f, 2.6f) * reach;
        Color c = red ? Blood[Calc.Random.Next(Blood.Length)] : Color.Lerp(archer, Color.Black, Rnd.Between(0f, 0.35f));
        stains.drops.Add(new Drop
        {
          At = at + new Vector2(Rnd.Between(-3f, 3f), Rnd.Between(-3f, 3f)),
          Speed = Calc.AngleToVector(angle, speed) + new Vector2(0f, -1.2f),
          Color = c,
          Life = Rnd.Between(90f, 140f),
          Size = Calc.Random.Chance(big) ? (Calc.Random.Chance(0.3f) ? 3f : 2f) : 1f,
        });
      }

      if (exploded && AmbianceSettings.Gore)
      {
        // Les morceaux : chair et os, gros, cernes de noir, qui rebondissent et saignent.
        int chunks = (int)(10 + 4 * Math.Min(amount, 5f));
        for (int i = 0; i < chunks; i++)
        {
          bool bone = Calc.Random.Chance(0.3f);
          float angle = Rnd.Between(-MathHelper.Pi, 0f);
          stains.drops.Add(new Drop
          {
            At = at + new Vector2(Rnd.Between(-2f, 2f), Rnd.Between(-2f, 2f)),
            Speed = Calc.AngleToVector(angle, Rnd.Between(1.5f, 4.2f)),
            Color = bone ? Bone : (red ? Meat[Calc.Random.Next(Meat.Length)] : Color.Lerp(archer, Meat[0], 0.5f)),
            Life = 400f,
            Size = bone ? 3f : Calc.Random.Choose(3f, 4f, 5f),
            Chunk = true,
            Bounces = bone ? 2 : 1,
          });
        }
      }
    }

    /// <summary>
    /// Une flaque sous l'endroit de la mort : sur le premier sol en dessous, plus large
    /// quand le reglage monte, plus epaisse au milieu.
    /// </summary>
    private static void Pool(Level level, Stains stains, Vector2 at, Color color, float amount)
    {
      Vector2 p = at.Floor();
      int dy = 0;
      while (dy < 30 && !level.CollideCheck(p + new Vector2(0f, dy + 1f), GameTags.Solid))
      {
        dy++;
      }

      if (dy >= 30)
      {
        return;  // mort en l'air, au-dessus d'un gouffre : pas de flaque
      }

      float floor = p.Y + dy + 1f;
      int half = (int)Math.Min(22f, 3f + 2.5f * (float)Math.Sqrt(amount));
      for (int x = -half; x <= half; x++)
      {
        Vector2 spot = new Vector2(p.X + x, floor);
        if (!level.CollideCheck(spot, GameTags.Solid) || level.CollideCheck(spot - Vector2.UnitY, GameTags.Solid))
        {
          continue;  // plus de sol, ou un mur : la flaque s'arrete la
        }

        float k = 1f - Math.Abs(x) / (float)(half + 1);
        stains.marks.Add(new Mark { At = spot, Color = color * (0.6f + 0.35f * k), Size = 1f });
        if (k > 0.5f)
        {
          stains.marks.Add(new Mark { At = spot - Vector2.UnitY, Color = color * 0.55f, Size = 1f });
        }
      }
    }

    public override void Update()
    {
      base.Update();
      if (!(Scene is Level level))
      {
        return;
      }

      float dt = Engine.TimeMult;
      var trail = new List<Drop>();
      for (int i = drops.Count - 1; i >= 0; i--)
      {
        Drop d = drops[i];
        d.Life -= dt;
        d.Speed.Y = Math.Min(d.Speed.Y + 0.18f * dt, 4.5f);
        d.Speed.X *= 1f - 0.01f * dt;
        Vector2 next = d.At + d.Speed * dt;

        if (level.CollideCheck(next, GameTags.Solid))
        {
          // Un mur de cote : la goutte y laisse sa trace et repart dans l'autre sens.
          bool wall = !level.CollideCheck(new Vector2(d.At.X, next.Y), GameTags.Solid) && !level.CollideCheck(d.At, GameTags.Solid);
          if (d.Chunk && d.Bounces > 0 && (wall || d.Speed.Y > 0.6f))
          {
            d.Bounces--;
            if (wall)
            {
              d.Speed.X *= -0.5f;
            }
            else
            {
              d.Speed = new Vector2(d.Speed.X * 0.5f, -d.Speed.Y * 0.4f);
            }

            drops[i] = d;
            continue;
          }

          if (marks.Count < MaxStains)
          {
            Vector2 spot = (wall ? d.At : next).Floor();
            if (d.Chunk)
            {
              marks.Add(new Mark { At = spot - new Vector2((float)Math.Floor(d.Size / 2f), d.Size - 1f), Color = d.Color, Size = d.Size, Chunk = true });
            }
            else
            {
              marks.Add(new Mark { At = spot, Color = d.Color * 0.9f, Size = d.Size });
              // Une eclaboussure, pas un point : deux voisins au hasard.
              for (int k = 0; k < 2; k++)
              {
                Vector2 near = spot + new Vector2(Calc.Random.Next(-2, 3), Calc.Random.Next(-2, 3));
                if (level.CollideCheck(near, GameTags.Solid))
                {
                  marks.Add(new Mark { At = near, Color = d.Color * 0.7f, Size = 1f });
                }
              }
            }
          }

          drops.RemoveAt(i);
          continue;
        }

        // Un morceau saigne en volant.
        if (d.Chunk && Calc.Random.Chance(0.4f * dt) && d.Color != Bone)
        {
          trail.Add(new Drop { At = d.At, Speed = d.Speed * 0.2f, Color = Blood[Calc.Random.Next(Blood.Length)], Life = 90f, Size = 1f });
        }

        d.At = next;
        if (d.Life <= 0f)
        {
          drops.RemoveAt(i);
          continue;
        }

        drops[i] = d;
      }

      drops.AddRange(trail);
    }

    public override void Render()
    {
      foreach (Mark m in marks)
      {
        if (m.Chunk)
        {
          Draw.Rect(m.At.X - 1f, m.At.Y - 1f, m.Size + 2f, m.Size + 2f, Color.Black * 0.8f);
        }

        Draw.Rect(m.At.X, m.At.Y, m.Size, m.Size, m.Color);
      }

      foreach (Drop d in drops)
      {
        float fade = d.Chunk ? 1f : MathHelper.Clamp(d.Life / 10f, 0f, 1f);
        float x = (float)Math.Floor(d.At.X - d.Size / 2f), y = (float)Math.Floor(d.At.Y - d.Size / 2f);
        if (d.Chunk)
        {
          Draw.Rect(x - 1f, y - 1f, d.Size + 2f, d.Size + 2f, Color.Black * 0.8f);
        }

        Draw.Rect(x, y, d.Size, d.Size, d.Color * fade);
      }
    }
  }
}
