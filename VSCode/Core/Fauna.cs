using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Les betes qui reagissent au combat, en plus des oiseaux et des papillons :
  ///
  /// - des chauves-souris pendues sous les plafonds, qui s'envolent en nuee au premier
  ///   tir qui passe pres d'elles, ou quand un archer approche ;
  /// - des rats qui traversent une plateforme de temps en temps, et detalent quand un
  ///   archer arrive ;
  /// - parfois un chat endormi sur une plateforme : un archer qui s'approche ou une
  ///   fleche qui se plante a cote le reveille - il fait le dos rond, feule, et s'enfuit.
  ///
  /// Du decor, comme le reste : aucune collision, aucun degat.
  /// </summary>
  internal static class Fauna
  {
    public static void Populate(Level level)
    {
      if (!AmbianceSettings.Fauna || level?.Tiles?.Grid == null)
      {
        return;
      }

      Grid grid = level.Tiles.Grid;
      float area = grid.CellsX * grid.CellWidth * grid.CellsY * grid.CellHeight / (320f * 240f);

      // Deux ou trois colonies de chauves-souris, sous des plafonds.
      int colonies = Roll(0.5f) ? (int)Math.Round(Rnd.Between(1.5f, 3.4f) * area) : 0;
      int bats = 0;
      for (int i = 0; i < colonies; i++)
      {
        if (Ceiling(level, out Vector2 at))
        {
          int n = Calc.Random.Next(2, 5);
          for (int k = 0; k < n; k++)
          {
            Vector2 spot = at + new Vector2(k * 4f - n * 2f, 0f);
            if (level.CollideCheck(spot - Vector2.UnitY, GameTags.Solid) && !level.CollideCheck(spot + Vector2.UnitY, GameTags.Solid))
            {
              level.Add(new Bat(spot));
              bats++;
            }
          }
        }
      }

      bool rats = Roll(0.5f);
      if (rats)
      {
        level.Add(new RatHole());
      }

      bool cat = false;
      if (Roll(0.4f) && Critters.Perch(level, out Vector2 bed))
      {
        level.Add(new Cat(bed));
        cat = true;
      }

      Logger.Info($"[Ambiance] faune : {bats} chauves-souris, chat {(cat ? "oui" : "non")}, rats {(rats ? "oui" : "non")}{(quiet ? " (manche sans animaux)" : "")}");
    }

    private static bool quiet;

    /// <summary>
    /// Au debut de chaque manche : une manche sur quatre n'a aucun animal. Les autres
    /// tirent chaque espece a part (Roll) - parfois une seule, parfois toutes.
    /// </summary>
    public static void NewRound()
    {
      quiet = Calc.Random.Chance(0.25f);
    }

    public static bool Roll(float chance) => !quiet && Calc.Random.Chance(chance);

    /// <summary>Le dessous d'une case pleine, avec du vide dessous.</summary>
    private static bool Ceiling(Level level, out Vector2 at)
    {
      Grid grid = level.Tiles.Grid;
      for (int tries = 0; tries < 200; tries++)
      {
        int cx = Calc.Random.Next(1, grid.CellsX - 1);
        int cy = Calc.Random.Next(0, grid.CellsY - 3);
        if (grid[cx, cy] && !grid[cx, cy + 1] && !grid[cx, cy + 2])
        {
          at = new Vector2(cx * grid.CellWidth + grid.CellWidth / 2f, (cy + 1) * grid.CellHeight);
          return true;
        }
      }

      at = Vector2.Zero;
      return false;
    }

    /// <summary>Une fleche en vol a moins de range pixels ?</summary>
    public static bool ArrowNear(Level level, Vector2 at, float range)
    {
      foreach (Entity e in level[GameTags.Arrow])
      {
        if (e is Arrow a && (a.State == Arrow.ArrowStates.Shooting || a.State == Arrow.ArrowStates.Gravity)
            && Vector2.DistanceSquared(a.Position, at) < range * range)
        {
          return true;
        }
      }

      return false;
    }

    /// <summary>
    /// Une image de la planche, aux coordonnees du monde mais sur l'interface (voir
    /// World) : dans les tours sombres, l'eclairage rendait ces petites betes invisibles.
    /// </summary>
    public static void DrawFrame(Subtexture sheet, int w, int h, int frame, Vector2 at, Color color, bool flip, Vector2 origin, float scale = 1f)
    {
      if (sheet == null)
      {
        return;
      }

      var src = new Rectangle(sheet.Rect.X + frame * w, sheet.Rect.Y, w, h);
      Draw.SpriteBatch.Draw(sheet.Texture2D, World.ToScreen(at.Floor()), src, color, 0f, origin, World.Zoom * scale,
          flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    /// <summary>Chaque bete se dessine par une Overlay, a la place de son Render.</summary>
    public static void Attach(Entity e, Action draw)
    {
      e.Visible = false;
      e.Scene.Add(new Overlay(e, draw, 140));
    }
  }

  internal class Bat : Entity
  {
    private bool flying;
    private Vector2 speed;
    private float t;

    public Bat(Vector2 at) : base(at, 0)
    {
      t = Rnd.Between(0f, 60f);
    }

    public override void Added()
    {
      base.Added();
      Fauna.Attach(this, Paint);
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
      if (!flying)
      {
        if (Critters.Threat(level, Position, 30f, out _) || Fauna.ArrowNear(level, Position, 70f))
        {
          // Toute la colonie part : une chauve-souris qui s'envole reveille ses voisines.
          foreach (Entity e in level.Layers[0].Entities)
          {
            if (e is Bat b && !b.flying && Vector2.DistanceSquared(b.Position, Position) < 40f * 40f)
            {
              b.TakeOff();
            }
          }
        }
        return;
      }

      // Vol en zigzag, vers le haut et vers un cote.
      speed.X += (float)Math.Sin(t * 0.3f) * 0.12f * dt;
      speed.Y = Math.Max(speed.Y - 0.04f * dt, -2.2f) + (float)Math.Sin(t * 0.5f) * 0.1f * dt;
      Position += speed * dt;
      if (Critters.Outside(level, Position))
      {
        RemoveSelf();
      }
    }

    private void TakeOff()
    {
      flying = true;
      speed = new Vector2(Calc.Random.Choose(-1, 1) * Rnd.Between(0.8f, 1.8f), Rnd.Between(0.3f, 1f));
      t = Rnd.Between(0f, 10f);
    }

    private void Paint()
    {
      if (Scene == null)
      {
        return;
      }

      int frame = flying ? ((int)(t / 3f) % 2 == 0 ? 1 : 2) : 0;
      Fauna.DrawFrame(TextureRegistry.Bat, 7, 5, frame, Position, Color.White, speed.X < 0f, new Vector2(3.5f, 0f));
    }
  }

  /// <summary>Le terrier : de temps en temps, un rat traverse une plateforme.</summary>
  internal class RatHole : Entity
  {
    private float wait = Rnd.Between(180f, 420f);

    public RatHole()
    {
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

      wait = Rnd.Between(300f, 720f);
      if (Run(level, out Vector2 from, out int dir) && !Critters.Threat(level, from, 40f, out _))
      {
        level.Add(new Rat(from, dir));
      }
    }

    /// <summary>
    /// Une plateforme d'au moins quatre cases : le rat part d'un bout, en direction de
    /// l'autre. Pose au hasard, il naissait souvent au bord et disparaissait aussitot.
    /// </summary>
    private static bool Run(Level level, out Vector2 from, out int dir)
    {
      Grid grid = level.Tiles.Grid;
      for (int tries = 0; tries < 100; tries++)
      {
        int cx = Calc.Random.Next(1, grid.CellsX - 1);
        int cy = Calc.Random.Next(2, grid.CellsY - 1);
        if (!grid[cx, cy] || grid[cx, cy - 1] || grid[cx, cy - 2])
        {
          continue;
        }

        int a = cx, b = cx;
        while (a > 0 && grid[a - 1, cy] && !grid[a - 1, cy - 1])
        {
          a--;
        }

        while (b < grid.CellsX - 1 && grid[b + 1, cy] && !grid[b + 1, cy - 1])
        {
          b++;
        }

        if (b - a + 1 < 4)
        {
          continue;
        }

        dir = Calc.Random.Choose(-1, 1);
        float x = dir > 0 ? a * grid.CellWidth + 3f : (b + 1) * grid.CellWidth - 3f;
        from = new Vector2(x, cy * grid.CellHeight);
        return true;
      }

      from = Vector2.Zero;
      dir = 1;
      return false;
    }
  }

  internal class Rat : Entity
  {
    private int dir;
    private float speed = 1.1f;
    private float t;
    private float life = 360f;

    public Rat(Vector2 at, int dir) : base(at, 0)
    {
      this.dir = dir;
    }

    public override void Added()
    {
      base.Added();
      Fauna.Attach(this, Paint);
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
      life -= dt;

      if (Critters.Threat(level, Position, 30f, out Vector2 from))
      {
        // Il detale a l'oppose, deux fois plus vite.
        dir = Position.X >= from.X ? 1 : -1;
        speed = 2.2f;
      }

      Vector2 next = Position + new Vector2(dir * speed * dt, 0f);
      bool floor = level.CollideCheck(next + Vector2.UnitY, GameTags.Solid) || level.CollideCheck(next + Vector2.UnitY, GameTags.JumpThru);
      bool wall = level.CollideCheck(next + new Vector2(dir * 2f, -2f), GameTags.Solid);
      if (!floor || wall)
      {
        // Au bord ou contre un mur : il disparait dans une fente.
        life = Math.Min(life, 12f);
      }
      else
      {
        Position = next;
      }

      if (life <= 0f)
      {
        RemoveSelf();
      }
    }

    private void Paint()
    {
      if (Scene == null)
      {
        return;
      }

      float fade = MathHelper.Clamp(life / 12f, 0f, 1f);
      int frame = (int)(t / 4f) % 2;
      // A l'echelle 1, un rat de 7 pixels passait inapercu.
      Fauna.DrawFrame(TextureRegistry.Rat, 7, 4, frame, Position, Color.White * fade, dir < 0, new Vector2(3.5f, 4f), 2f);
    }
  }

  internal class Cat : Entity
  {
    private enum Mood { Asleep, Hiss, Flee }

    private Mood mood = Mood.Asleep;
    private float t;
    private int dir = 1;
    private Vector2 speed;
    private float life = 150f;

    public Cat(Vector2 bed) : base(bed, 0)
    {
    }

    public override void Added()
    {
      base.Added();
      Fauna.Attach(this, Paint);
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

      switch (mood)
      {
        case Mood.Asleep:
          bool startled = Critters.Threat(level, Position + new Vector2(0f, -3f), 24f, out Vector2 from)
              || Fauna.ArrowNear(level, Position, 30f);
          if (startled)
          {
            mood = Mood.Hiss;
            t = 0f;
            dir = Position.X >= from.X ? 1 : -1;
            AmbientSound.PlayOnce("hiss", 0.7f);
          }
          break;

        case Mood.Hiss:
          if (t > 35f)
          {
            mood = Mood.Flee;
            t = 0f;
            speed = new Vector2(dir * 2.4f, -2f);
          }
          break;

        case Mood.Flee:
          life -= dt;
          speed.Y = Math.Min(speed.Y + 0.25f * dt, 4f);
          Vector2 next = Position + speed * dt;
          if (speed.Y > 0f && (level.CollideCheck(next, GameTags.Solid) || level.CollideCheck(next, GameTags.JumpThru)))
          {
            speed.Y = 0f;
            next.Y = Position.Y;
          }

          if (level.CollideCheck(next + new Vector2(dir * 3f, -3f), GameTags.Solid))
          {
            dir = -dir;
            speed.X = -speed.X;
          }

          Position = next;
          if (life <= 0f || Critters.Outside(level, Position))
          {
            RemoveSelf();
          }
          break;
      }
    }

    private void Paint()
    {
      if (Scene == null)
      {
        return;
      }

      int frame;
      switch (mood)
      {
        case Mood.Asleep: frame = 0; break;
        case Mood.Hiss: frame = 2; break;
        default: frame = 3 + (int)(t / 4f) % 2; break;
      }

      float fade = MathHelper.Clamp(life / 20f, 0f, 1f);
      Fauna.DrawFrame(TextureRegistry.Cat, 11, 7, frame, Position, Color.White * fade, dir < 0, new Vector2(5.5f, 7f), 2f);

      // Endormi : de petits "z" qui montent.
      if (mood == Mood.Asleep)
      {
        float k = (t % 90f) / 90f;
        World.Rect((float)Math.Floor(X + 8f + k * 4f), (float)Math.Floor(Y - 15f - k * 10f), 1f, 1f, Color.White * (1f - k) * 0.8f);
      }
    }
  }
}
