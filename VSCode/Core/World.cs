using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Dessiner aux coordonnees du monde, mais sur la couche d'interface.
  ///
  /// Tout ce qui est dessine dans le niveau passe par l'eclairage des tours : dans une
  /// tour sombre, la brume, la pluie, les cascades devenaient un gris invisible. Sur
  /// l'interface elles gardent leurs couleurs. La position passe par la matrice de la
  /// camera (le recul du mode Zoom compris) et la taille suit son zoom - d'ou un pixel
  /// agrandi plutot que Draw.Rect, qui arrondit les tailles a l'entier et ferait
  /// disparaitre un demi-pixel.
  ///
  /// Le mod WiderSet decale TOUTE la couche d'interface de 50 pixels vers la droite (son
  /// Layer.Render remplace Matrix.Identity par une translation). En mode Standard le
  /// niveau est decale d'autant au moment de la recopie, donc tout tombe juste ; en mode
  /// Wider le niveau de 420 remplit la cible sans decalage, et notre dessin partait
  /// 50 pixels a droite du monde - la neige a cote des plateformes, les cascades a cote
  /// des trous. On retire ce decalage quand le mode large est actif.
  /// </summary>
  internal static class World
  {
    private static Matrix matrix = Matrix.Identity;
    private static float zoom = 1f;

    private const float WideHudShift = 50f;

    private static bool looked;
    private static PropertyInfo isWide;

    /// <summary>Le mode Wider de WiderSet, lu par reflexion : pas de dependance au mod.</summary>
    public static bool Wide
    {
      get
      {
        if (!looked)
        {
          looked = true;
          try
          {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
              Type t = asm.GetType("Teuria.WiderSet.WiderSetModule", false);
              if (t != null)
              {
                isWide = t.GetProperty("IsWide", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                break;
              }
            }
          }
          catch (Exception e)
          {
            Logger.Info("[Ambiance] WiderSet illisible : " + e.Message);
          }
        }

        try
        {
          return isWide != null && (bool)isWide.GetValue(null);
        }
        catch
        {
          return false;
        }
      }
    }

    public static void Begin(Level level)
    {
      matrix = level.Camera.Matrix;
      if (Wide)
      {
        matrix *= Matrix.CreateTranslation(-WideHudShift, 0f, 0f);
      }

      zoom = level.Camera.Zoom;
    }

    public static Vector2 ToScreen(Vector2 at) => Vector2.Transform(at, matrix);

    public static float Zoom => zoom;

    public static void Rect(float x, float y, float w, float h, Color c)
    {
      Vector2 at = Vector2.Transform(new Vector2(x, y), matrix);
      Draw.SpriteBatch.Draw(Draw.Pixel.Texture2D, at, Draw.Pixel.Rect, c, 0f, Vector2.Zero,
          new Vector2(w * zoom, h * zoom), SpriteEffects.None, 0f);
    }

    public static void Line(Vector2 a, Vector2 b, Color c)
    {
      Draw.Line(Vector2.Transform(a, matrix), Vector2.Transform(b, matrix), c);
    }
  }

  /// <summary>Une couche d'interface qui dessine une entite du monde, hors de l'eclairage.</summary>
  internal class Overlay : HUD
  {
    private readonly Entity owner;
    private readonly Action draw;

    public Overlay(Entity owner, Action draw, int depth)
    {
      this.owner = owner;
      this.draw = draw;
      Depth = depth;
    }

    public override void Update()
    {
      base.Update();
      // Un rat entre dans sa fente, une chauve-souris sort de l'ecran : son dessin part avec.
      if (owner.Scene == null && Scene != null)
      {
        RemoveSelf();
      }
    }

    public override void Render()
    {
      if (owner.Scene is Level level && level.Camera != null)
      {
        World.Begin(level);
        draw();
      }
    }
  }
}
