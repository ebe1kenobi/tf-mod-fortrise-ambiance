using System;
using FortRise;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Les accroches du mod : la mort d'un archer (taches, tombe), le debut d'un niveau
  /// (betes, fond sonore) et le changement de scene (le fond sonore s'arrete en quittant
  /// la partie, pas entre deux manches).
  /// </summary>
  public class Hooks : IHookable
  {
    public static void Load(IHarmony harmony)
    {
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Session), nameof(Session.OnPlayerDeath)),
          postfix: new HarmonyMethod(OnPlayerDeath_patch)
      );
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Level), nameof(Level.Begin)),
          postfix: new HarmonyMethod(LevelBegin_patch)
      );
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Level), nameof(Level.Update)),
          postfix: new HarmonyMethod(LevelUpdate_patch)
      );
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Scene), nameof(Scene.Begin)),
          postfix: new HarmonyMethod(SceneBegin_patch)
      );
    }

    public static void OnPlayerDeath_patch(Session __instance, PlayerCorpse corpse, int playerIndex, DeathCause deathType, Vector2 position, int killerIndex)
    {
      try
      {
        Level level = __instance.CurrentLevel;
        if (level == null)
        {
          return;
        }

        Allegiance team = __instance.MatchSettings.TeamMode ? __instance.MatchSettings.GetPlayerAllegiance(playerIndex) : Allegiance.Neutral;
        Color color = ArcherData.GetColorA(playerIndex, team);

        Stains.Burst(level, position, color, deathType == DeathCause.Explosion);

        // Le public : il acclame le tueur, plus fort pour le coup qui finit la manche ;
        // il hue un suicide ou une mort par le decor.
        if (killerIndex >= 0 && killerIndex != playerIndex && __instance.MatchSettings.Mode != Modes.Quest)
        {
          Allegiance kteam = __instance.MatchSettings.TeamMode ? __instance.MatchSettings.GetPlayerAllegiance(killerIndex) : Allegiance.Neutral;
          Crowd.Cheer(ArcherData.GetColorA(killerIndex, kteam), level.Ending);
        }
        else if (__instance.MatchSettings.Mode != Modes.Quest)
        {
          Crowd.Boo();
        }
        if (AmbianceSettings.Tombstones)
        {
          level.Add(new Tombstone(corpse, position, color));
        }
      }
      catch (Exception e)
      {
        Logger.Info("[Ambiance] mort : " + e.Message);
      }
    }

    public static void LevelBegin_patch(Level __instance)
    {
      try
      {
        // Begin revient apres un retour de menu : on ne repeuple pas deux fois.
        foreach (Entity e in __instance.Layers[0].Entities)
        {
          if (e is Footprints)
          {
            AmbientSound.Start(__instance);
            return;
          }
        }

        // La pluie de la manche d'avant s'arrete : chaque manche tire son ciel.
        Weather.StopAll();

        Sky sky = Weather.Choose(__instance);
        Fauna.NewRound();
        // Oiseaux et papillons restent a l'abri quand il pleut ou qu'il neige.
        if (sky == Sky.Clear)
        {
          Critters.Populate(__instance);
        }

        Fauna.Populate(__instance);
        __instance.Add(new Footprints());
        if (sky != Sky.Clear)
        {
          __instance.Add(new Weather(sky));
        }

        bool raining = sky == Sky.Rain || sky == Sky.Storm;
        if (Fog.Wanted(__instance))
        {
          __instance.Add(new Fog(Fog.TintFor(__instance), raining));
        }

        // Sous la pluie, l'eau tombe en cascade des trous du plafond.
        if (raining)
        {
          foreach (var hole in Holes.Find(__instance))
          {
            __instance.Add(new Waterfall(hole));
          }
        }

        AmbientSound.Start(__instance);
      }
      catch (Exception e)
      {
        Logger.Info("[Ambiance] debut de niveau : " + e.Message);
      }
    }

    public static void LevelUpdate_patch()
    {
      AmbientSound.Volume();
      Crowd.Tick(Engine.TimeMult);
    }

    /// <summary>
    /// Entre deux manches on passe par le chargeur de niveau : le son continue. Toute
    /// autre scene - menu, carte des tours, resultats - le coupe.
    /// </summary>
    public static void SceneBegin_patch(Scene __instance)
    {
      if (!(__instance is Level) && !(__instance is LevelLoaderXML))
      {
        AmbientSound.Stop();
        Weather.StopAll();
      }
    }
  }
}
