using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Ce qui se voit du passage des archers et des fleches :
  ///
  /// - des empreintes de couleur apres avoir marche dans une tache, qui s'effacent
  ///   lentement (dans la neige, c'est la meteo qui garde la trace : la neige tassee) ;
  /// - de la poussiere a un atterrissage lourd, projetee des deux cotes ;
  /// - des eclats de pierre et un nuage quand une fleche se plante dans un mur, un peu de
  ///   poussiere quand elle tombe au sol.
  ///
  /// Un seul observateur par niveau compare l'etat d'une image a la precedente : aucun
  /// accrochage dans le jeu.
  /// </summary>
  internal class Footprints : Entity
  {
    private const float PrintLife = 1200f;
    private const float Stride = 5f;

    private struct Print
    {
      public Vector2 At;
      public Color Color;
      public float Age;
    }

    private struct Bit
    {
      public Vector2 At;
      public Vector2 Speed;
      public Color Color;
      public float Size;
      public float Life;
      public float MaxLife;
      public bool Puff;       // nuage : grossit, sans gravite
    }

    private sealed class Walker
    {
      public float LastX;
      public float FallSpeed;
      public bool WasGround;
      public int Dirty;
      public Color DirtColor;
      public bool Landed;
    }

    private static readonly Color[] Stone = { new Color(168, 156, 136), new Color(124, 112, 94), new Color(90, 80, 68) };
    private static readonly Color Dust = new Color(196, 184, 160);

    private static Footprints current;

    private readonly List<Print> prints = new List<Print>();
    private readonly List<Bit> bits = new List<Bit>();
    private readonly Dictionary<Player, Walker> walkers = new Dictionary<Player, Walker>();
    private readonly Dictionary<Arrow, (Arrow.ArrowStates State, Vector2 Speed)> arrows = new Dictionary<Arrow, (Arrow.ArrowStates, Vector2)>();

    public Footprints() : base(Vector2.Zero, 0)
    {
      // Au ras du decor, devant les tuiles, derriere les archers.
      Depth = -153;
    }

    public override void Added()
    {
      base.Added();
      current = this;
    }

    /// <summary>L'archer vient de toucher le sol cette image-ci.</summary>
    public static bool JustLanded(Player p)
    {
      return current != null && current.walkers.TryGetValue(p, out Walker w) && w.Landed;
    }

    public override void Update()
    {
      base.Update();
      if (!(Scene is Level level))
      {
        return;
      }

      float dt = Engine.TimeMult;

      foreach (Entity e in level[GameTags.Player])
      {
        Watch(level, (Player)e);
      }

      if (AmbianceSettings.Debris)
      {
        Arrows(level);
      }

      for (int i = prints.Count - 1; i >= 0; i--)
      {
        Print p = prints[i];
        p.Age += dt;
        if (p.Age >= PrintLife)
        {
          prints.RemoveAt(i);
          continue;
        }

        prints[i] = p;
      }

      for (int i = bits.Count - 1; i >= 0; i--)
      {
        Bit b = bits[i];
        b.Life -= dt;
        if (b.Life <= 0f)
        {
          bits.RemoveAt(i);
          continue;
        }

        if (b.Puff)
        {
          b.Speed *= 1f - 0.08f * dt;
          b.Size += 0.06f * dt;
          b.At += b.Speed * dt;
        }
        else
        {
          b.Speed.Y += 0.2f * dt;
          Vector2 next = b.At + b.Speed * dt;
          if (level.CollideCheck(next, GameTags.Solid))
          {
            // Un eclat qui retombe reste un instant au sol.
            b.Speed = Vector2.Zero;
          }
          else
          {
            b.At = next;
          }
        }

        bits[i] = b;
      }
    }

    private void Watch(Level level, Player p)
    {
      if (!walkers.TryGetValue(p, out Walker w))
      {
        walkers[p] = w = new Walker { LastX = p.X, WasGround = p.OnGround };
      }

      w.Landed = false;
      if (p.Dead)
      {
        return;
      }

      if (!p.OnGround)
      {
        w.FallSpeed = Math.Max(w.FallSpeed, p.Speed.Y);
        w.WasGround = false;
        return;
      }

      if (!w.WasGround)
      {
        w.Landed = true;
        if (AmbianceSettings.Debris && w.FallSpeed > 3f)
        {
          // Atterrissage lourd : la poussiere part des deux cotes des pieds.
          for (int i = 0; i < 8; i++)
          {
            int side = i % 2 == 0 ? -1 : 1;
            bits.Add(new Bit
            {
              At = new Vector2(p.X + side * 3f, p.Bottom - 1f),
              Speed = new Vector2(side * Rnd.Between(0.6f, 1.8f), -Rnd.Between(0f, 0.4f)),
              Color = Dust,
              Size = Rnd.Between(1.5f, 3f),
              Life = 26f, MaxLife = 26f,
              Puff = true,
            });
          }
        }

        w.FallSpeed = 0f;
      }

      w.WasGround = true;

      // Un pied qui se pose sur une tache emporte sa couleur pour quelques pas.
      if (AmbianceSettings.Footprints && Stains.ColorAt(level, new Vector2(p.X, p.Bottom), 3f, out Color c))
      {
        w.Dirty = 8;
        w.DirtColor = c;
      }

      if (Math.Abs(p.X - w.LastX) >= Stride)
      {
        w.LastX = p.X;
        if (w.Dirty > 0 && AmbianceSettings.Footprints && prints.Count < 600)
        {
          w.Dirty--;
          prints.Add(new Print
          {
            At = new Vector2((float)Math.Floor(p.X) - 1f, (float)Math.Floor(p.Bottom) - 1f),
            Color = w.DirtColor * (0.4f + 0.06f * w.Dirty),
          });
        }
      }
    }

    private void Arrows(Level level)
    {
      foreach (Entity e in level[GameTags.Arrow])
      {
        if (!(e is Arrow a))
        {
          continue;
        }

        arrows.TryGetValue(a, out var before);
        if (before.State != a.State && arrows.ContainsKey(a))
        {
          if (a.State == Arrow.ArrowStates.Stuck)
          {
            Chips(a.Position, before.Speed);
          }
          else if (a.State == Arrow.ArrowStates.LayingOnGround && before.Speed.LengthSquared() > 4f)
          {
            Puffs(a.Position, 3);
          }
        }

        arrows[a] = (a.State, a.Speed);
      }

      if (arrows.Count > 200)
      {
        // Les fleches ramassees ou detruites ne repassent plus : on oublie celles-la.
        var gone = new List<Arrow>();
        foreach (var a in arrows.Keys)
        {
          if (a.Scene != level)
          {
            gone.Add(a);
          }
        }

        foreach (var a in gone)
        {
          arrows.Remove(a);
        }
      }
    }

    /// <summary>Des eclats repartent a l'oppose de la fleche, avec un petit nuage.</summary>
    private void Chips(Vector2 at, Vector2 speed)
    {
      Vector2 back = speed == Vector2.Zero ? -Vector2.UnitY : -Vector2.Normalize(speed);
      for (int i = 0; i < 6; i++)
      {
        Vector2 dir = Calc.AngleToVector(Calc.Angle(back) + Rnd.Between(-0.9f, 0.9f), Rnd.Between(0.8f, 2.2f));
        bits.Add(new Bit
        {
          At = at, Speed = dir, Color = Stone[Calc.Random.Next(Stone.Length)],
          Size = Calc.Random.Chance(0.3f) ? 2f : 1f, Life = 40f, MaxLife = 40f,
        });
      }

      Puffs(at, 3);
    }

    private void Puffs(Vector2 at, int count)
    {
      for (int i = 0; i < count; i++)
      {
        bits.Add(new Bit
        {
          At = at + new Vector2(Rnd.Between(-2f, 2f), Rnd.Between(-2f, 2f)),
          Speed = new Vector2(Rnd.Between(-0.5f, 0.5f), Rnd.Between(-0.5f, 0.1f)),
          Color = Dust, Size = Rnd.Between(1.5f, 2.5f), Life = 20f, MaxLife = 20f, Puff = true,
        });
      }
    }

    public override void Render()
    {
      foreach (Print p in prints)
      {
        float fade = 1f - p.Age / PrintLife;
        Draw.Rect(p.At.X, p.At.Y, 2f, 1f, p.Color * fade);
      }

      foreach (Bit b in bits)
      {
        float fade = MathHelper.Clamp(b.Life / (b.MaxLife * 0.5f), 0f, 1f);
        float s = (float)Math.Round(b.Size);
        Draw.Rect((float)Math.Floor(b.At.X - s / 2f), (float)Math.Floor(b.At.Y - s / 2f), s, s, b.Color * (b.Puff ? 0.55f * fade : fade));
      }
    }
  }
}
