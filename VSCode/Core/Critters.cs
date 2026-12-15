using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Les petites betes du decor : des oiseaux poses au sol qui picorent et s'envolent
  /// quand un archer ou une fleche approche, et des papillons qui voltigent et fuient
  /// vers le haut. Ils ne touchent a rien : pas de collision, pas de degat, rien que du
  /// decor qui reagit.
  ///
  /// Un oiseau parti est remplace quelques secondes plus tard par un autre qui se pose
  /// ailleurs : l'arene ne se vide pas au fil de la manche.
  /// </summary>
  internal static class Critters
  {
    public static void Populate(Level level)
    {
      if (!AmbianceSettings.Critters || level?.Tiles?.Grid == null)
      {
        return;
      }

      Grid grid = level.Tiles.Grid;
      float area = grid.CellsX * grid.CellWidth * grid.CellsY * grid.CellHeight / (320f * 240f);
      // Chaque espece est tiree a part, a chaque manche : parfois des oiseaux, parfois
      // des papillons, parfois les deux, parfois rien.
      int birds = Fauna.Roll(0.5f) ? (int)Math.Round(3 * area) + Calc.Random.Next(2) : 0;
      int flies = Fauna.Roll(0.5f) ? (int)Math.Round(2 * area) + Calc.Random.Next(2) : 0;

      for (int i = 0; i < birds; i++)
      {
        if (Perch(level, out Vector2 at))
        {
          level.Add(new Bird(at, false));
        }
      }

      for (int i = 0; i < flies; i++)
      {
        if (Air(level, out Vector2 at))
        {
          level.Add(new Butterfly(at));
        }
      }
    }

    /// <summary>Un endroit ou se poser : le dessus d'une case solide, avec de l'air au-dessus.</summary>
    public static bool Perch(Level level, out Vector2 at)
    {
      Grid grid = level.Tiles.Grid;
      for (int tries = 0; tries < 200; tries++)
      {
        int cx = Calc.Random.Next(1, grid.CellsX - 1);
        int cy = Calc.Random.Next(2, grid.CellsY - 1);
        if (grid[cx, cy] && !grid[cx, cy - 1] && !grid[cx, cy - 2])
        {
          at = new Vector2(cx * grid.CellWidth + Calc.Random.Range(2f, 6f), cy * grid.CellHeight);
          return true;
        }
      }

      at = Vector2.Zero;
      return false;
    }

    /// <summary>Un endroit en l'air, pas trop loin d'un sol.</summary>
    public static bool Air(Level level, out Vector2 at)
    {
      if (Perch(level, out Vector2 ground))
      {
        at = ground + new Vector2(0f, -Calc.Random.Range(8f, 16f));
        return true;
      }

      at = Vector2.Zero;
      return false;
    }

    /// <summary>La menace la plus proche (archer vivant ou fleche en vol) a moins de range pixels.</summary>
    public static bool Threat(Level level, Vector2 at, float range, out Vector2 from)
    {
      float best = range * range;
      from = Vector2.Zero;
      bool found = false;

      foreach (Entity e in level[GameTags.Player])
      {
        if (e is Player p && !p.Dead)
        {
          float d = Vector2.DistanceSquared(p.Position, at);
          if (d < best)
          {
            best = d;
            from = p.Position;
            found = true;
          }
        }
      }

      foreach (Entity e in level[GameTags.Arrow])
      {
        if (e is Arrow a && (a.State == Arrow.ArrowStates.Shooting || a.State == Arrow.ArrowStates.Gravity
            || a.State == Arrow.ArrowStates.Drilling))
        {
          float d = Vector2.DistanceSquared(a.Position, at);
          if (d < best)
          {
            best = d;
            from = a.Position;
            found = true;
          }
        }
      }

      return found;
    }

    public static bool Outside(Level level, Vector2 at)
    {
      Grid grid = level.Tiles.Grid;
      return at.X < -20f || at.Y < -20f || at.X > grid.CellsX * grid.CellWidth + 20f
          || at.Y > grid.CellsY * grid.CellHeight + 20f;
    }
  }

  internal class Bird : Entity
  {
    private const int Size = 7;

    private Vector2 speed;
    private bool flying;
    private bool landing;
    private Vector2 perch;
    private int facing = 1;
    private float timer;
    private float anim;
    private int frame;

    public Bird(Vector2 perch, bool arrive) : base(perch, 0)
    {
      this.perch = perch;
      Depth = 20;
      facing = Calc.Random.Chance(0.5f) ? 1 : -1;
      timer = Calc.Random.Range(30f, 120f);
      if (arrive)
      {
        // Arrive d'en haut en planant jusqu'a son perchoir.
        landing = true;
        Position = perch + new Vector2(-facing * 60f, -70f);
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
      anim += dt;

      if (landing)
      {
        Vector2 to = perch - Position;
        if (to.Length() < 1.5f)
        {
          Position = perch;
          landing = false;
        }
        else
        {
          Position += Vector2.Normalize(to) * Math.Min(1.4f * dt, to.Length());
          facing = to.X >= 0 ? 1 : -1;
          frame = ((int)(anim / 4f) % 2 == 0) ? 2 : 3;
        }
        return;
      }

      if (flying)
      {
        speed.Y = Math.Max(speed.Y - 0.06f * dt, -2.6f);
        speed.X = MathHelper.Clamp(speed.X * (1f + 0.02f * dt), -3f, 3f);
        Position += speed * dt;
        frame = ((int)(anim / 3f) % 2 == 0) ? 2 : 3;
        if (Critters.Outside(level, Position))
        {
          // Un autre viendra se poser ailleurs, plus tard.
          level.Add(new BirdComing(Calc.Random.Range(240f, 480f)));
          RemoveSelf();
        }
        return;
      }

      if (Critters.Threat(level, Position + new Vector2(0f, -3f), 34f, out Vector2 from))
      {
        flying = true;
        facing = Position.X >= from.X ? 1 : -1;
        speed = new Vector2(facing * Calc.Random.Range(1.2f, 1.2f), -1.8f);
        return;
      }

      // Au sol : picore, et sautille de temps en temps.
      timer -= dt;
      frame = timer < 10f ? 1 : 0;
      if (timer <= 0f)
      {
        timer = Calc.Random.Range(40f, 140f);
        if (Calc.Random.Chance(0.4f))
        {
          facing = -facing;
        }

        Vector2 hop = Position + new Vector2(facing * 2f, 0f);
        if (level.CollideCheck(hop + Vector2.UnitY, GameTags.Solid) && !level.CollideCheck(hop + new Vector2(0f, -2f), GameTags.Solid))
        {
          Position = hop;
        }
      }
    }

    public override void Render()
    {
      Subtexture sheet = TextureRegistry.Bird;
      if (sheet == null)
      {
        return;
      }

      var src = new Rectangle(sheet.Rect.X + frame * Size, sheet.Rect.Y, Size, Size);
      Vector2 at = new Vector2((float)Math.Floor(X), (float)Math.Floor(Y));
      Draw.SpriteBatch.Draw(sheet.Texture2D, at, src, Color.White, 0f, new Vector2(Size / 2f, Size),
          1f, facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }
  }

  /// <summary>Le delai avant qu'un nouvel oiseau ne vienne se poser.</summary>
  internal class BirdComing : Entity
  {
    private float wait;

    public BirdComing(float wait)
    {
      this.wait = wait;
      Visible = false;
    }

    public override void Update()
    {
      base.Update();
      wait -= Engine.TimeMult;
      if (wait > 0f || !(Scene is Level level))
      {
        return;
      }

      if (Critters.Perch(level, out Vector2 at) && !Critters.Threat(level, at, 60f, out _))
      {
        level.Add(new Bird(at, true));
      }

      RemoveSelf();
    }
  }

  internal class Butterfly : Entity
  {
    private static readonly Color[] Colors =
    {
      Calc.HexToColor("FFD35C"), Calc.HexToColor("8FD3FF"), Calc.HexToColor("FF9ACB"),
      Calc.HexToColor("B7F07A"), Calc.HexToColor("FFFFFF"),
    };

    private Vector2 home;
    private readonly Color color;
    private float t;
    private float fleeing;
    private Vector2 flee;

    public Butterfly(Vector2 home) : base(home, 0)
    {
      this.home = home;
      Depth = 15;
      color = Colors[Calc.Random.Next(Colors.Length)];
      t = Calc.Random.Range(0f, 100f);
    }

    public override void Update()
    {
      base.Update();
      if (!(Scene is Level level))
      {
        return;
      }

      float dt = Engine.TimeMult;
      t += dt;

      if (fleeing > 0f)
      {
        fleeing -= dt;
        Position += flee * dt;
        if (fleeing <= 0f || Critters.Outside(level, Position))
        {
          // Il se trouve un autre coin, et y derive tranquillement.
          if (Critters.Air(level, out Vector2 next))
          {
            home = next;
          }
        }
        return;
      }

      if (Critters.Threat(level, Position, 26f, out Vector2 from))
      {
        fleeing = 70f;
        Vector2 away = Position - from;
        flee = (away == Vector2.Zero ? -Vector2.UnitY : Vector2.Normalize(away)) * 1.2f + new Vector2(0f, -0.8f);
        return;
      }

      // Voltige autour de son point, et y revient s'il s'en est eloigne.
      Vector2 wander = new Vector2((float)Math.Sin(t * 0.031f) * 10f, (float)Math.Sin(t * 0.047f + 1f) * 5f);
      Vector2 target = home + wander;
      Position += (target - Position) * Math.Min(1f, 0.04f * dt) + new Vector2(0f, (float)Math.Sin(t * 0.4f) * 0.3f);
    }

    public override void Render()
    {
      Subtexture sheet = TextureRegistry.Butterfly;
      if (sheet == null)
      {
        return;
      }

      int frame = (int)(t / (fleeing > 0f ? 3f : 7f)) % 2;
      var src = new Rectangle(sheet.Rect.X + frame * 5, sheet.Rect.Y, 5, 4);
      Draw.SpriteBatch.Draw(sheet.Texture2D, new Vector2((float)Math.Floor(X) - 2f, (float)Math.Floor(Y) - 2f), src, color);
    }
  }
}
