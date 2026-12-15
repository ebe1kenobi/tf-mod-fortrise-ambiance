using System;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Une petite pierre tombale la ou un archer est tombe, avec une fleur a la couleur du
  /// joueur. Elle reste jusqu'a la fin de la manche.
  ///
  /// Elle suit le cadavre tant qu'il bouge - il est projete, il tombe - et se plante la
  /// ou il s'arrete, posee sur le sol. Un cadavre qui disparait (lave, explosion) la
  /// laisse a sa derniere place, descendue jusqu'au sol.
  ///
  /// Derriere les archers et leurs cadavres : c'est du decor.
  /// </summary>
  internal class Tombstone : Entity
  {
    private const float MaxWait = 120f;

    private readonly PlayerCorpse corpse;
    private readonly Color color;
    private Vector2 last;
    private float still;
    private float wait;
    private bool planted;
    private float rise;

    public Tombstone(PlayerCorpse corpse, Vector2 at, Color color) : base(at, 0)
    {
      this.corpse = corpse;
      this.color = color;
      last = at;
      Depth = 10;
      Visible = false;
    }

    public override void Update()
    {
      base.Update();
      if (!(Scene is Level level))
      {
        return;
      }

      if (planted)
      {
        rise = Math.Min(1f, rise + 0.08f * Engine.TimeMult);
        return;
      }

      wait += Engine.TimeMult;
      bool gone = corpse == null || corpse.Scene != Scene;
      if (!gone)
      {
        Vector2 now = corpse.Position;
        still = Vector2.Distance(now, last) < 0.2f ? still + Engine.TimeMult : 0f;
        last = now;
      }

      if (gone || still > 20f || wait > MaxWait)
      {
        Plant(level, last);
      }
    }

    /// <summary>Descend jusqu'au premier sol sous le cadavre, trente pixels au plus.</summary>
    private void Plant(Level level, Vector2 at)
    {
      Vector2 p = at.Floor();
      for (int dy = 0; dy < 30; dy++)
      {
        if (level.CollideCheck(p + new Vector2(0f, dy + 1f), GameTags.Solid))
        {
          Position = p + new Vector2(0f, dy + 1f);
          planted = true;
          Visible = true;
          return;
        }
      }

      // Pas de sol en dessous (un gouffre) : pas de tombe en l'air.
      RemoveSelf();
    }

    public override void Render()
    {
      Subtexture tomb = TextureRegistry.Tomb;
      if (tomb == null)
      {
        return;
      }

      // Elle sort de terre : on la dessine enfoncee, puis de moins en moins.
      float sink = (1f - Ease.CubeOut(rise)) * tomb.Height;
      Vector2 top = new Vector2(X - tomb.Width / 2f, Y - tomb.Height + sink).Floor();
      int visible = tomb.Height - (int)sink;
      if (visible <= 0)
      {
        return;
      }

      Draw.Texture(tomb, new Rectangle(0, 0, tomb.Width, visible), top, Color.White);

      // La fleur au pied, a la couleur du joueur.
      if (rise >= 1f)
      {
        Draw.Rect(top.X + tomb.Width, Y - 3f, 1f, 3f, Calc.HexToColor("3A8A3A"));
        Draw.Rect(top.X + tomb.Width - 1f, Y - 4f, 3f, 1f, color);
        Draw.Rect(top.X + tomb.Width, Y - 5f, 1f, 3f, color);
      }
    }
  }
}
