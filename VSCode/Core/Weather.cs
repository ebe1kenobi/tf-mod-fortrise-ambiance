using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  internal enum Sky { Clear, Rain, Snow, Storm }

  /// <summary>
  /// La meteo d'une manche : pluie qui eclabousse et laisse des flaques, neige qui tient
  /// sur les plateformes et garde les traces de pas, orage avec des eclairs qui blanchissent
  /// la tour et un tonnerre qui suit.
  ///
  /// Une seule entite par niveau garde toutes les gouttes et tous les flocons, comme les
  /// taches : quelques centaines de points ne meritent pas une entite chacun.
  ///
  /// Rien ne touche au jeu : les gouttes ne poussent personne, la neige ne ralentit pas.
  /// </summary>
  internal class Weather : Entity
  {
    private struct Drop
    {
      public Vector2 At;
      public Vector2 Speed;
      public float Phase;
      public bool Big;
    }

    private struct Splash
    {
      public Vector2 At;
      public Vector2 Speed;
      public float Life;
    }

    private static readonly Color RainColor = new Color(170, 195, 235);
    private static readonly Color SnowColor = new Color(240, 244, 255);
    private static readonly Color PuddleColor = new Color(120, 160, 220);

    public readonly Sky Sky;
    private readonly List<Drop> drops = new List<Drop>();
    private readonly List<Splash> splashes = new List<Splash>();

    // Neige et flaques, par colonne de 2 pixels posee sur une surface : (x/2, y) -> epaisseur.
    private readonly Dictionary<(int, int), float> snow = new Dictionary<(int, int), float>();
    private readonly Dictionary<(int, int), float> puddles = new Dictionary<(int, int), float>();

    // Le reglage "Weather amount", lu une fois par manche, et ce qu'il commande : le
    // nombre de gouttes et de flocons, l'epaisseur de neige qui tient, les gros flocons,
    // la longueur des traits de pluie, le rythme des eclairs.
    private readonly float amount = Amount();
    private float snowMax;

    private Vector2 size;
    private float wind;
    private float nextFlash;
    private float thunderIn = -1f;
    private SoundEffectInstance rainLoop;
    private WeatherFlash flash;

    public Weather(Sky sky) : base(Vector2.Zero, 0)
    {
      Sky = sky;
      // Le dessin passe par une Overlay sur l'interface : dans une tour sombre,
      // l'eclairage du niveau eteignait la pluie.
      Visible = false;
    }

    /// <summary>Le reglage "Weather amount" en multiplicateur : de presque rien au deluge.</summary>
    public static float Amount()
    {
      switch (AmbianceSettings.WeatherAmount)
      {
        case "Little": return 0.4f;
        case "Lots": return 2.5f;
        case "Huge": return 6f;
        case "Insane": return 15f;
        default: return 1f;
      }
    }

    /// <summary>Le ciel de cette manche, selon le reglage et la tour.</summary>
    public static Sky Choose(Level level)
    {
      switch (AmbianceSettings.Weather)
      {
        case "Off": return Sky.Clear;
        case "Rain": return Sky.Rain;
        case "Snow": return Sky.Snow;
        case "Storm": return Sky.Storm;
        case "Random": return Calc.Random.Choose(Sky.Clear, Sky.Rain, Sky.Snow, Sky.Storm);
      }

      // Auto : une manche sur deux sans meteo, partout ; l'autre, ce que la tour appelle.
      // Les tours de feu et de grotte restent seches.
      if (Calc.Random.Chance(0.5f))
      {
        return Sky.Clear;
      }

      string theme = level.Session.MatchSettings.LevelSystem.Theme?.ID ?? "";
      float r = Calc.Random.NextFloat();
      switch (theme)
      {
        case "FrostfangKeep": return Sky.Snow;
        case "SunkenCity": return r < 0.7f ? Sky.Rain : Sky.Storm;
        case "TwilightSpire":
        case "Flight": return r < 0.4f ? Sky.Storm : r < 0.6f ? Sky.Rain : Sky.Clear;
        case "Thornwood":
        case "Dreadwood":
        case "TheAmaranth": return r < 0.5f ? Sky.Rain : Sky.Clear;
        case "Ascension": return r < 0.5f ? Sky.Snow : Sky.Clear;
        case "TowerForge":
        case "Backfire":
        case "KingsCourt":
        case "Moonstone":
        case "Mirage":
        case "Cataclysm": return Sky.Clear;
        default: return r < 0.25f ? Sky.Rain : Sky.Clear;
      }
    }

    public override void Added()
    {
      base.Added();
      alive.Add(this);
      if (!(Scene is Level level) || level.Tiles?.Grid == null)
      {
        return;
      }

      level.Add(new Overlay(this, RenderOnScreen, 150));

      Grid grid = level.Tiles.Grid;
      size = new Vector2(grid.CellsX * grid.CellWidth, grid.CellsY * grid.CellHeight);
      float area = size.X * size.Y / (320f * 240f);
      wind = Sky == Sky.Storm ? Rnd.Between(-1.6f, -0.9f) : Rnd.Between(-0.8f, 0.3f);
      // Plus il en tombe, plus le vent pousse.
      wind *= 0.8f + 0.2f * (float)Math.Sqrt(amount);
      // De 1,7 pixel de neige (Little) a 6 (Insane) ; 3 au reglage normal.
      snowMax = Math.Min(6f, 3f + (float)Math.Log(amount, 2.0));

      int count = (int)((Sky == Sky.Storm ? 220 : Sky == Sky.Rain ? 140 : Sky == Sky.Snow ? 110 : 0) * area * amount);
      for (int i = 0; i < count; i++)
      {
        drops.Add(NewDrop(Rnd.Between(0f, size.Y)));
      }

      if (Sky == Sky.Snow)
      {
        SeedSnow(level, grid);
      }

      if (Sky == Sky.Storm)
      {
        nextFlash = Rnd.Between(120f, 360f) / Math.Min(3f, (float)Math.Sqrt(amount));
        level.Add(flash = new WeatherFlash());
      }

      if (Sky == Sky.Rain || Sky == Sky.Storm)
      {
        rainLoop = AmbientSound.Instance("rain");
        if (rainLoop != null)
        {
          rainLoop.IsLooped = true;
          Volume();
          rainLoop.Play();
        }
      }
    }

    /// <summary>De la neige deja tombee au debut : une tour enneigee l'est des la premiere image.</summary>
    private void SeedSnow(Level level, Grid grid)
    {
      for (int cx = 0; cx < grid.CellsX; cx++)
      {
        for (int cy = 1; cy < grid.CellsY; cy++)
        {
          if (!grid[cx, cy] || grid[cx, cy - 1])
          {
            continue;
          }

          int y = (int)(cy * grid.CellHeight);
          for (int x = (int)(cx * grid.CellWidth); x < (int)((cx + 1) * grid.CellWidth); x += 2)
          {
            if (Calc.Random.Chance(Math.Min(1f, 0.6f + 0.2f * amount)))
            {
              snow[(x / 2, y)] = Rnd.Between(0.8f, 2f) * snowMax / 3f;
            }
          }
        }
      }
    }

    private Drop NewDrop(float y)
    {
      bool flake = Sky == Sky.Snow;
      return new Drop
      {
        At = new Vector2(Rnd.Between(-20f, size.X + 40f), y),
        Speed = flake ? new Vector2(wind * 0.3f, Rnd.Between(0.35f, 0.8f))
                      : new Vector2(wind, Rnd.Between(4.5f, 6.5f) * (Sky == Sky.Storm ? 1.2f : 1f)),
        Phase = Rnd.Between(0f, 100f),
        // De gros flocons se melent aux petits quand il neige fort.
        Big = flake && Calc.Random.Chance(MathHelper.Clamp((amount - 1f) * 0.08f, 0f, 0.4f)),
      };
    }

    public override void Update()
    {
      base.Update();
      if (!(Scene is Level level))
      {
        return;
      }

      float dt = Engine.TimeMult;
      bool flake = Sky == Sky.Snow;

      for (int i = 0; i < drops.Count; i++)
      {
        Drop d = drops[i];
        d.Phase += dt;
        Vector2 move = d.Speed * dt;
        if (flake)
        {
          move.X += (float)Math.Sin(d.Phase * 0.05f) * 0.3f * dt;
        }

        Vector2 next = d.At + move;
        if (next.Y > size.Y + 4f || next.X < -40f)
        {
          drops[i] = NewDrop(-Rnd.Between(2f, 20f));
          continue;
        }

        if (next.Y >= 0f && level.CollideCheck(next, GameTags.Solid))
        {
          // La neige comme la pluie tombent partout, devant le decor : elles traversent
          // les plafonds et ne touchent, de temps en temps, que le DESSUS d'une plateforme
          // - venues de l'air, et pas du dehors : le toit du niveau ne compte pas. Arretee
          // au premier plein, la pluie ne se voyait que par les trous du plafond.
          bool top = d.At.Y >= 0f && !level.CollideCheck(d.At, GameTags.Solid);
          if (top && Calc.Random.Chance(flake ? 0.3f : 0.4f))
          {
            Land(level, d.At, next, flake);
            drops[i] = NewDrop(-Rnd.Between(2f, 20f));
            continue;
          }
        }

        d.At = next;
        drops[i] = d;
      }

      for (int i = splashes.Count - 1; i >= 0; i--)
      {
        Splash s = splashes[i];
        s.Life -= dt;
        s.Speed.Y += 0.2f * dt;
        s.At += s.Speed * dt;
        if (s.Life <= 0f)
        {
          splashes.RemoveAt(i);
          continue;
        }

        splashes[i] = s;
      }

      Walkers(level);
      Lightning(level, dt);
      Volume();
    }

    /// <summary>Une goutte touche le decor : eclaboussure, et une flaque si c'est un sol.</summary>
    private void Land(Level level, Vector2 before, Vector2 at, bool flake)
    {
      // Le dessus d'une surface : de l'air juste au-dessus du point touche.
      Vector2 top = at;
      for (int k = 0; k < 6 && level.CollideCheck(top - Vector2.UnitY, GameTags.Solid); k++)
      {
        top.Y -= 1f;
      }

      bool floor = !level.CollideCheck(top - Vector2.UnitY, GameTags.Solid);
      var key = ((int)top.X / 2, (int)Math.Floor(top.Y));

      if (flake)
      {
        if (floor)
        {
          snow.TryGetValue(key, out float h);
          snow[key] = Math.Min(snowMax, h + 0.25f);
        }
        return;
      }

      if (splashes.Count < 300 * Math.Max(1f, amount))
      {
        for (int k = 0; k < 2; k++)
        {
          splashes.Add(new Splash
          {
            At = before,
            Speed = new Vector2(Rnd.Between(-0.8f, 0.8f), Rnd.Between(-1.4f, -0.5f)),
            Life = 10f,
          });
        }
      }

      if (floor && puddles.Count < 2000)
      {
        puddles.TryGetValue(key, out float p);
        puddles[key] = Math.Min(1f, p + 0.04f);
      }
    }

    /// <summary>
    /// Les archers dans la meteo : ils degagent la neige sous leurs pieds (la trace reste)
    /// et font gicler les flaques.
    /// </summary>
    private void Walkers(Level level)
    {
      foreach (Entity e in level[GameTags.Player])
      {
        Player p = (Player)e;
        if (p.Dead || !p.OnGround || (Math.Abs(p.Speed.X) < 0.3f && !Footprints.JustLanded(p)))
        {
          continue;
        }

        int y = (int)Math.Floor(p.Bottom);
        for (int dx = -3; dx <= 3; dx += 2)
        {
          var key = ((int)(p.X + dx) / 2, y);
          if (snow.TryGetValue(key, out float h) && h > 0.2f)
          {
            // Le pied tasse la neige : il en reste une pellicule, plus sombre qu'autour.
            snow[key] = 0.2f;
          }

          if (puddles.TryGetValue(key, out float depth) && depth > 0.3f && Calc.Random.Chance(0.25f) && splashes.Count < 300)
          {
            splashes.Add(new Splash
            {
              At = new Vector2(p.X + dx, p.Bottom - 1f),
              Speed = new Vector2(Rnd.Between(-1f, 1f) + p.Speed.X * 0.3f, Rnd.Between(-1.8f, -0.8f)),
              Life = 12f,
            });
          }
        }
      }
    }

    private void Lightning(Level level, float dt)
    {
      if (Sky != Sky.Storm)
      {
        return;
      }

      nextFlash -= dt;
      if (nextFlash <= 0f)
      {
        nextFlash = Rnd.Between(360f, 840f) / Math.Min(3f, (float)Math.Sqrt(amount));
        flash?.Strike();
        // Le son arrive apres la lumiere : plus l'eclair est loin, plus il tarde.
        thunderIn = Rnd.Between(15f, 70f);
      }

      if (thunderIn > 0f)
      {
        thunderIn -= dt;
        if (thunderIn <= 0f)
        {
          AmbientSound.PlayOnce("thunder", Rnd.Between(0.6f, 1f));
          level.ScreenShake(4);
        }
      }
    }

    private void Volume()
    {
      if (rainLoop != null)
      {
        rainLoop.Volume = Math.Clamp(Audio.MasterVolume * AmbianceSettings.SoundVolume / 100f * (Sky == Sky.Storm ? 0.7f : 0.5f) * (0.75f + 0.25f * (float)Math.Sqrt(amount)), 0f, 1f);
      }
    }

    /// <summary>La pluie s'arrete avec la manche : Monocle n'appelle pas Removed, on coupe a la main.</summary>
    public static void StopAll()
    {
      foreach (var w in alive)
      {
        w.rainLoop?.Stop();
        w.rainLoop?.Dispose();
        w.rainLoop = null;
      }
      alive.Clear();
    }

    private static readonly List<Weather> alive = new List<Weather>();

    /// <summary>Appele par l'Overlay : hors de l'eclairage des tours.</summary>
    private void RenderOnScreen()
    {
      foreach (var kv in puddles)
      {
        if (kv.Value > 0.3f)
        {
          World.Rect(kv.Key.Item1 * 2, kv.Key.Item2 - 1, 2f, 1f, PuddleColor * (0.25f + 0.35f * kv.Value));
        }
      }

      foreach (var kv in snow)
      {
        float h = kv.Value;
        if (h <= 0f)
        {
          continue;
        }

        if (h <= 0.25f)
        {
          // Tassee par un pas : une pellicule grise, la trace.
          World.Rect(kv.Key.Item1 * 2, kv.Key.Item2 - 1, 2f, 1f, new Color(170, 176, 196) * 0.7f);
          continue;
        }

        float px = (float)Math.Ceiling(h);
        World.Rect(kv.Key.Item1 * 2, kv.Key.Item2 - px, 2f, px, SnowColor);
      }

      bool flake = Sky == Sky.Snow;
      float streak = 3f + MathHelper.Clamp((amount - 1f) * 0.6f, -0.5f, 4f);
      foreach (Drop d in drops)
      {
        if (flake)
        {
          float px = d.Big ? 2f : 1f;
          World.Rect((float)Math.Floor(d.At.X), (float)Math.Floor(d.At.Y), px, px, SnowColor * 0.9f);
        }
        else
        {
          // Un trait dans le sens de la chute, plus long quand il pleut fort.
          Vector2 tail = d.At - Vector2.Normalize(d.Speed) * streak;
          World.Line(tail, d.At, RainColor * 0.65f);
        }
      }

      foreach (Splash s in splashes)
      {
        World.Rect((float)Math.Floor(s.At.X), (float)Math.Floor(s.At.Y), 1f, 1f, RainColor * 0.8f);
      }
    }
  }

  /// <summary>L'eclair : toute la tour blanchit un instant, sur l'interface.</summary>
  internal class WeatherFlash : HUD
  {
    private float light;
    private int pulses;

    public WeatherFlash()
    {
      Depth = 100;
    }

    public void Strike()
    {
      light = 1f;
      pulses = Calc.Random.Chance(0.5f) ? 1 : 0;
    }

    public override void Update()
    {
      base.Update();
      light = Math.Max(0f, light - 0.12f * Engine.TimeMult);
      // Un eclair sur deux double : deux lueurs rapprochees.
      if (light <= 0.4f && pulses > 0)
      {
        pulses--;
        light = 0.8f;
      }
    }

    public override void Render()
    {
      if (light > 0f)
      {
        Draw.Rect(-200f, -10f, 800f, 260f, Color.White * (light * 0.45f));
      }
    }
  }

  /// <summary>
  /// Tirage dans un intervalle. Attention : Calc.Random.Range(a, b) du moteur tire entre
  /// a et a + b, pas entre a et b.
  /// </summary>
  internal static class Rnd
  {
    public static float Between(float a, float b) => a + (b - a) * Calc.Random.NextFloat();
  }
}
