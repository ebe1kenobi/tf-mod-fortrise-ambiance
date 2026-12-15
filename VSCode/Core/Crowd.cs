using System;
using System.Collections.Generic;
using System.Reflection;
using FortRise;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Un public dans les bandes decorees des cotes de l'ecran : trois gradins de
  /// silhouettes au bas de chaque bande, qui dodelinent pendant la manche, se levent et
  /// agitent des drapeaux a la couleur du tueur a chaque kill, et huent un suicide ou une
  /// mort par le decor.
  ///
  /// Les bandes sont peintes par l'ecran lui-meme (Screen.PadRender), en pixels de
  /// fenetre, APRES toute la scene : un public dessine dans le niveau serait cache
  /// dessous. On dessine donc juste apres elles, a leur echelle. Sans bandes (fenetre en
  /// 4:3), il n'y a pas de public.
  /// </summary>
  public class Crowd : IHookable
  {
    private struct Fan
    {
      public float X;
      public int Tier;
      public Color Body;
      public Color Head;
      public float Phase;
      public float Energy;   // plus ou moins demonstratif
      public bool Flag;
    }

    private static readonly AccessTools.FieldRef<Screen, Rectangle> leftPad = AccessTools.FieldRefAccess<Screen, Rectangle>("leftPadDrawRect");
    private static readonly AccessTools.FieldRef<Screen, Rectangle> rightPad = AccessTools.FieldRefAccess<Screen, Rectangle>("rightPadDrawRect");

    private static readonly Color[] Robes =
    {
      new Color(58, 40, 66), new Color(70, 46, 40), new Color(44, 50, 70), new Color(66, 58, 44),
      new Color(52, 36, 52), new Color(40, 56, 52),
    };
    private static readonly Color[] Skins = { new Color(150, 110, 90), new Color(120, 86, 70), new Color(170, 130, 104), new Color(96, 70, 60) };

    private static readonly List<Fan>[] sides = { new List<Fan>(), new List<Fan>() };
    private static float time;
    private static float cheer;       // images restantes d'acclamation
    private static float boo;
    private static Color flagColor = Color.White;
    private static int laidOutFor = -1;

    public static void Load(IHarmony harmony)
    {
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Screen), "PadRender"),
          postfix: new HarmonyMethod(typeof(Crowd), nameof(PadRender_post))
      );
    }

    public static void Tick(float dt)
    {
      time += dt;
      cheer = Math.Max(0f, cheer - dt);
      boo = Math.Max(0f, boo - dt);
    }

    /// <summary>Un archer en abat un autre : le public se leve pour le tueur.</summary>
    public static void Cheer(Color killer, bool big)
    {
      if (!AmbianceSettings.Crowd)
      {
        return;
      }

      flagColor = killer;
      cheer = big ? 150f : 90f;
      boo = 0f;
      AmbientSound.PlayLoud("cheer", big ? 1f : 0.85f);
    }

    /// <summary>Un suicide, une mort par le decor : ca hue.</summary>
    public static void Boo()
    {
      if (!AmbianceSettings.Crowd)
      {
        return;
      }

      boo = 100f;
      cheer = 0f;
      AmbientSound.PlayLoud("boo", 0.85f);
    }

    private static void Layout(int seed)
    {
      var rng = new Random(seed);
      for (int s = 0; s < 2; s++)
      {
        sides[s].Clear();
        for (int tier = 0; tier < 3; tier++)
        {
          for (float x = 3f + tier * 3f + (float)rng.NextDouble() * 2f; x < 50f; x += 6.5f + (float)rng.NextDouble() * 2f)
          {
            sides[s].Add(new Fan
            {
              X = x,
              Tier = tier,
              Body = Robes[rng.Next(Robes.Length)],
              Head = Skins[rng.Next(Skins.Length)],
              Phase = (float)rng.NextDouble() * 100f,
              Energy = 0.5f + (float)rng.NextDouble() * 0.8f,
              Flag = rng.NextDouble() < 0.35,
            });
          }
        }
      }

      laidOutFor = seed;
    }

    public static void PadRender_post(Screen __instance)
    {
      try
      {
        if (!AmbianceSettings.Crowd || !(Engine.Instance?.Scene is Level level) || level.Session?.MatchSettings == null
            || level.Session.MatchSettings.Mode == Modes.Quest || level.Session.MatchSettings.Mode == Modes.DarkWorld)
        {
          return;
        }

        // Seulement autour d'une tour de largeur standard : en mode 8 joueurs (Wider) ou
        // en Zoom, la tour occupe l'ecran et les bandes passeraient par-dessus.
        if (level.Tiles?.Grid == null || level.Tiles.Grid.CellsX * level.Tiles.Grid.CellWidth > 320f)
        {
          return;
        }

        Rectangle left = leftPad(__instance), right = rightPad(__instance);
        if (left.Width <= 0 || left.Height <= 0)
        {
          return;
        }

        if (laidOutFor < 0)
        {
          Layout(1789);
        }

        Draw.SpriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, WindowMatrix());
        DrawSide(sides[0], left, false);
        DrawSide(sides[1], right, true);
        Draw.SpriteBatch.End();
      }
      catch (Exception e)
      {
        Logger.Info("[Ambiance] public : " + e.Message);
      }
    }

    private static bool lookedForUpscale;
    private static PropertyInfo hdLive;
    private static PropertyInfo hdScaling;
    private static PropertyInfo hdFactor;

    /// <summary>
    /// La matrice qui nous laisse dessiner en pixels de FENETRE quoi qu'il arrive.
    ///
    /// Le mod Upscale agrandit tout ce qui s'ouvre par SpriteBatch.Begin (x2 ou x3) pour
    /// remplir sa cible haute definition, et coupe cet agrandissement le temps que l'ecran
    /// dessine ses bandes : entre son prefixe et son postfixe sur PadRender. Notre propre
    /// postfixe passe AVANT ou APRES le sien selon l'ordre de chargement des mods - qui
    /// change d'un lancement a l'autre. Apres, le public sortait deux ou trois fois trop
    /// grand, donc hors de l'ecran : il "disparaissait" un lancement sur deux.
    ///
    /// On ne parie pas sur l'ordre : si Upscale agrandit a cet instant, on ouvre avec
    /// l'echelle inverse, et les deux s'annulent.
    /// </summary>
    private static Matrix WindowMatrix()
    {
      if (!lookedForUpscale)
      {
        lookedForUpscale = true;

        try
        {
          foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
          {
            Type hd = asm.GetType("TFModFortRiseUpscale.HdRender", false);

            if (hd != null)
            {
              const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
              hdLive = hd.GetProperty("Live", flags);
              hdScaling = hd.GetProperty("Scaling", flags);
              hdFactor = hd.GetProperty("Factor", flags);
              break;
            }
          }
        }
        catch (Exception e)
        {
          Logger.Info("[Ambiance] Upscale illisible : " + e.Message);
        }
      }

      try
      {
        if (hdLive != null && hdScaling != null && hdFactor != null
            && (bool)hdLive.GetValue(null) && (bool)hdScaling.GetValue(null))
        {
          float factor = Convert.ToSingle(hdFactor.GetValue(null));

          if (factor > 0f)
          {
            return Matrix.CreateScale(1f / factor, 1f / factor, 1f);
          }
        }
      }
      catch (Exception)
      {
      }

      return Matrix.Identity;
    }

    /// <summary>
    /// Une bande : on dessine en "pixels de jeu" (la bande fait 240 de haut), agrandis a
    /// la taille de la fenetre. Le bas des gradins sort du cadre, comme au bord d'une
    /// tribune.
    /// </summary>
    private static void DrawSide(List<Fan> fans, Rectangle pad, bool mirror)
    {
      float p = pad.Height / 240f;
      float width = pad.Width / p;

      void Rect(float x, float y, float w, float h, Color c)
      {
        float lx = mirror ? width - x - w : x;
        Draw.SpriteBatch.Draw(Draw.Pixel.Texture2D,
            new Rectangle(pad.X + (int)Math.Round(lx * p), pad.Y + (int)Math.Round(y * p), (int)Math.Ceiling(w * p), (int)Math.Ceiling(h * p)),
            Draw.Pixel.Rect, c);
      }

      DrawStand(fans, Rect, width, 196f, 1f);
    }

    private static void DrawStand(List<Fan> fans, Action<float, float, float, float, Color> Rect, float width, float top, float light)
    {
      Color Dim(Color c) => new Color((int)(c.R * light), (int)(c.G * light), (int)(c.B * light));

      // La tribune : trois marches sombres.
      for (int tier = 0; tier < 3; tier++)
      {
        float y = top + tier * 14f;
        Rect(0f, y + 8f, width, 30f, Dim(new Color(26, 18, 28)));
        Rect(0f, y + 8f, width, 1f, Dim(new Color(60, 44, 56)));
      }

      bool cheering = cheer > 0f, booing = boo > 0f;
      for (int i = fans.Count - 1; i >= 0; i--)
      {
        Fan f = fans[i];
        if (f.X > width - 3f)
        {
          continue;
        }

        float baseY = top + (2 - f.Tier) * 14f;  // le premier rang devant, en bas
        float bob = (float)Math.Sin((time + f.Phase) * 0.08f) * 0.6f;
        float jump = 0f;
        bool armsUp = false;
        if (cheering)
        {
          jump = -Math.Abs((float)Math.Sin((time + f.Phase) * 0.25f * f.Energy)) * 4f * f.Energy;
          armsUp = true;
        }
        else if (booing)
        {
          bob = 1.5f;  // tete basse
        }

        float y = baseY + bob + jump;
        float x = f.X;
        Color body = Dim(f.Body), head = Dim(f.Head);

        // Corps, epaules, tete.
        Rect(x - 2f, y + 2f, 5f, 8f, body);
        Rect(x - 1f, y - 2f, 3f, 4f, head);
        if (armsUp)
        {
          Rect(x - 3f, y - 3f, 1f, 5f, body);
          Rect(x + 3f, y - 3f, 1f, 5f, body);
          if (f.Flag)
          {
            // Un drapeau a la couleur du tueur, qui flotte.
            float wave = (float)Math.Sin((time + f.Phase) * 0.4f) * 1f;
            Rect(x + 3f, y - 9f, 1f, 7f, Dim(new Color(120, 100, 80)));
            Rect(x + 4f, y - 9f + wave * 0.5f, 4f, 3f, Dim(flagColor));
          }
        }
        else if (booing)
        {
          // Les pouces vers le bas : deux petits poings sous les epaules.
          Rect(x - 3f, y + 5f, 1f, 2f, body);
          Rect(x + 3f, y + 5f, 1f, 2f, body);
        }
      }
    }
  }
}
