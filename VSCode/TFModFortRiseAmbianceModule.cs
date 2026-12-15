using System;
using FortRise;
using Microsoft.Extensions.Logging;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Ambiance : un decor qui vit sans toucher au jeu. Taches de couleur et pierres
  /// tombales la ou les archers tombent, fond sonore propre a chaque tour, oiseaux et
  /// papillons qui s'enfuient. Une option d'affichage, active des que le mod l'est.
  /// </summary>
  public class TFModFortRiseAmbianceModule : Mod
  {
    public static TFModFortRiseAmbianceModule Instance;

    private static Type[] Registerables = [
        typeof(TextureRegistry),
    ];

    internal Type[] Hookables = [
        typeof(Hooks),
        typeof(Crowd),
    ];

    public static TFModFortRiseAmbianceSettings Settings =>
        Instance != null ? Instance.GetSettings<TFModFortRiseAmbianceSettings>()! : new TFModFortRiseAmbianceSettings();

    public TFModFortRiseAmbianceModule(IModContent content, IModuleContext context, ILogger logger) : base(content, context, logger)
    {
      Instance = this;
      TFModFortRiseAmbiance.Logger.Init(logger);

      foreach (var hookable in Hookables)
      {
        try
        {
          hookable.GetMethod(nameof(IHookable.Load))!.Invoke(null, [context.Harmony]);
        }
        catch (Exception e)
        {
          TFModFortRiseAmbiance.Logger.Error($"{hookable.Name} non accroche : {e.InnerException?.Message ?? e.Message}");
        }
      }

      foreach (var registerable in Registerables)
      {
        registerable.GetMethod(nameof(IRegisterable.Register))!.Invoke(null, [content, context.Registry]);
      }
    }

    public override ModuleSettings CreateSettings()
    {
      return new TFModFortRiseAmbianceSettings();
    }
  }
}
