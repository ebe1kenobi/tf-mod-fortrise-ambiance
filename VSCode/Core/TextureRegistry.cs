using FortRise;
using Monocle;

namespace TFModFortRiseAmbiance;

public class TextureRegistry : IRegisterable
{
  private static ISubtextureEntry tomb, bird, butterfly, bat, rat, cat;

  public static Subtexture Tomb => tomb?.Subtexture;

  /// <summary>Oiseau, 4 images de 7 x 7 : repos, picore, ailes hautes, ailes basses.</summary>
  public static Subtexture Bird => bird?.Subtexture;

  /// <summary>Papillon, 2 images de 5 x 4, blanc : il se teinte au dessin.</summary>
  public static Subtexture Butterfly => butterfly?.Subtexture;

  /// <summary>Chauve-souris, 3 images de 7 x 5 : pendue, ailes hautes, ailes basses.</summary>
  public static Subtexture Bat => bat?.Subtexture;

  /// <summary>Rat, 2 images de course de 7 x 4.</summary>
  public static Subtexture Rat => rat?.Subtexture;

  /// <summary>Chat, 5 images de 11 x 7 : endormi, assis, dos rond, course x2.</summary>
  public static Subtexture Cat => cat?.Subtexture;

  public static void Register(IModContent content, IModRegistry registry)
  {
    tomb = registry.Subtextures.RegisterTexture(content.Root.GetRelativePath("Content/Atlas/tomb.png"));
    bird = registry.Subtextures.RegisterTexture(content.Root.GetRelativePath("Content/Atlas/bird.png"));
    butterfly = registry.Subtextures.RegisterTexture(content.Root.GetRelativePath("Content/Atlas/butterfly.png"));
    bat = registry.Subtextures.RegisterTexture(content.Root.GetRelativePath("Content/Atlas/bat.png"));
    rat = registry.Subtextures.RegisterTexture(content.Root.GetRelativePath("Content/Atlas/rat.png"));
    cat = registry.Subtextures.RegisterTexture(content.Root.GetRelativePath("Content/Atlas/cat.png"));
  }
}
