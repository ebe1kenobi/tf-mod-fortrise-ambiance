using System;
using System.Collections.Generic;
using System.IO;
using FortRise;
using Microsoft.Xna.Framework.Audio;
using Monocle;
using TowerFall;

namespace TFModFortRiseAmbiance
{
  /// <summary>
  /// Un fond sonore par tour, sous la musique : le vent sur Twilight Spire, l'eau sur
  /// Sunken City, le feu sur Towerforge, la foret la nuit sur Thornwood, les gouttes de
  /// la grotte sur Moonstone. Une boucle de dix secondes, fondue sur elle-meme, jouee a
  /// bas volume pendant la manche.
  ///
  /// Chargees a la premiere manche : le moteur audio existe forcement, et une partie
  /// sans le mod active ne lit rien.
  /// </summary>
  internal static class AmbientSound
  {
    private static readonly Dictionary<string, string> ByTheme = new Dictionary<string, string>
    {
      ["SacredGround"] = "forest",
      ["TwilightSpire"] = "wind",
      ["Backfire"] = "fire",
      ["Flight"] = "wind",
      ["Mirage"] = "wind",
      ["Thornwood"] = "forest",
      ["KingsCourt"] = "fire",
      ["FrostfangKeep"] = "wind",
      ["SunkenCity"] = "water",
      ["Moonstone"] = "cave",
      ["TowerForge"] = "fire",
      ["Ascension"] = "wind",
      ["GauntletA"] = "cave",
      ["GauntletB"] = "cave",
      ["TheAmaranth"] = "forest",
      ["Dreadwood"] = "forest",
      ["Darkfang"] = "cave",
      ["Cataclysm"] = "cave",
      ["DarkGauntlet"] = "cave",
    };

    private static readonly Dictionary<string, SoundEffect> loaded = new Dictionary<string, SoundEffect>();
    private static SoundEffectInstance playing;
    private static string playingName;

    public static void Start(Level level)
    {
      if (!AmbianceSettings.Sounds)
      {
        Stop();
        return;
      }

      string id = level?.Session?.MatchSettings?.LevelSystem?.Theme?.ID ?? "";
      if (!ByTheme.TryGetValue(id, out string name))
      {
        name = "wind";
      }

      SoundEffect sound = Load(name);
      if (sound == null)
      {
        return;
      }

      // La meme tour d'une manche a l'autre : la boucle continue, sans couture.
      if (playing != null && playingName == name && playing.State == SoundState.Playing)
      {
        return;
      }

      Stop();
      playing = sound.CreateInstance();
      playing.IsLooped = true;
      playingName = name;
      Volume();
      playing.Play();
    }

    /// <summary>Suit le volume general et le reglage du mod, a chaque image.</summary>
    public static void Volume()
    {
      if (playing != null)
      {
        playing.Volume = Math.Clamp(Audio.MasterVolume * AmbianceSettings.SoundVolume / 100f * 0.6f, 0f, 1f);
      }
    }

    /// <summary>Une instance a part d'un son du mod (la pluie, par-dessus le fond de la tour).</summary>
    public static SoundEffectInstance Instance(string name)
    {
      return Load(name)?.CreateInstance();
    }

    /// <summary>
    /// Le public : il ne suit pas le volume d'ambiance, fait pour un fond discret - une
    /// clameur doit se faire entendre par-dessus la musique.
    /// </summary>
    public static void PlayLoud(string name, float volume)
    {
      SoundEffect sound = Load(name);
      if (sound != null && Audio.MasterVolume > 0f && AmbianceSettings.Sounds)
      {
        sound.Play(Math.Clamp(Audio.MasterVolume * volume, 0f, 1f), 0f, 0f);
      }
    }

    /// <summary>Un son joue une fois (le tonnerre, le chat).</summary>
    public static void PlayOnce(string name, float volume)
    {
      SoundEffect sound = Load(name);
      if (sound != null && Audio.MasterVolume > 0f && AmbianceSettings.Sounds)
      {
        sound.Play(Math.Clamp(Audio.MasterVolume * AmbianceSettings.SoundVolume / 100f * volume, 0f, 1f), 0f, 0f);
      }
    }

    public static void Stop()
    {
      if (playing != null)
      {
        playing.Stop();
        playing.Dispose();
        playing = null;
        playingName = null;
      }
    }

    private static SoundEffect Load(string name)
    {
      if (loaded.TryGetValue(name, out SoundEffect cached))
      {
        return cached;
      }

      SoundEffect sound = null;
      try
      {
        IModContent content = TFModFortRiseAmbianceModule.Instance.ModContent;
        if (content.TryGetResource($"Content/SFX/{name}.wav", out IResourceInfo res))
        {
          using Stream stream = res.Stream;
          using var ms = new MemoryStream();
          stream.CopyTo(ms);
          ms.Position = 0;
          sound = SoundEffect.FromStream(ms);
        }
      }
      catch (Exception e)
      {
        Logger.Info($"[Ambiance] {name}.wav illisible : {e.Message}");
      }

      loaded[name] = sound;
      return sound;
    }
  }
}
