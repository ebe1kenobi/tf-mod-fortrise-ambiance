using FortRise;

namespace TFModFortRiseAmbiance
{
  public class TFModFortRiseAmbianceSettings : ModuleSettings
  {
    public override void Create(ISettingsCreate settings)
    {
      settings.CreateOnOff("Blood", stains, (x) => stains = x);
      settings.CreateOptions("Blood amount", bloodAmount, BloodAmounts, (x) => bloodAmount = x.Item1);
      settings.CreateOptions("Blood colour", bloodColor, BloodColors, (x) => bloodColor = x.Item1);
      settings.CreateOnOff("Gore on explosions", gore, (x) => gore = x);
      settings.CreateOnOff("Tombstones", tombstones, (x) => tombstones = x);
      settings.CreateOnOff("Ambient sounds", sounds, (x) => sounds = x);
      settings.CreateNumber("Ambient volume", soundVolume, (x) => soundVolume = x, 10, 100);
      settings.CreateOnOff("Birds and butterflies", critters, (x) => critters = x);
      settings.CreateOnOff("Bats, rats and cat", fauna, (x) => fauna = x);
      settings.CreateOptions("Weather", weather, WeatherModes, (x) => weather = x.Item1);
      settings.CreateOptions("Weather amount", weatherAmount, WeatherAmounts, (x) => weatherAmount = x.Item1);
      settings.CreateOptions("Ground fog", fog, FogModes, (x) => fog = x.Item1);
      settings.CreateOnOff("Footprints", footprints, (x) => footprints = x);
      settings.CreateOnOff("Dust and debris", debris, (x) => debris = x);
      settings.CreateOnOff("Crowd in the side panels", crowd, (x) => crowd = x);
    }

    public bool stains { get; set; } = true;

    public static readonly string[] BloodAmounts = { "Little", "Normal", "Lots", "Huge", "Insane" };

    public string bloodAmount { get; set; } = "Normal";

    public static readonly string[] BloodColors = { "Red", "Archer" };

    public string bloodColor { get; set; } = "Red";

    public bool gore { get; set; } = true;

    public bool tombstones { get; set; } = true;

    public bool sounds { get; set; } = true;

    public int soundVolume { get; set; } = 60;

    public bool critters { get; set; } = true;

    public bool fauna { get; set; } = true;

    public static readonly string[] WeatherModes = { "Auto", "Random", "Off", "Rain", "Snow", "Storm" };

    public string weather { get; set; } = "Auto";

    public static readonly string[] WeatherAmounts = { "Little", "Normal", "Lots", "Huge", "Insane" };

    public string weatherAmount { get; set; } = "Normal";

    public static readonly string[] FogModes = { "Auto", "Always", "Off" };

    public string fog { get; set; } = "Auto";

    public bool footprints { get; set; } = true;

    public bool debris { get; set; } = true;

    public bool crowd { get; set; } = true;
  }

  /// <summary>Les reglages lus a chaque image, sans repeter le chemin du module.</summary>
  internal static class AmbianceSettings
  {
    private static TFModFortRiseAmbianceSettings S => TFModFortRiseAmbianceModule.Settings;

    public static bool Stains => S.stains;
    public static string BloodAmount => S.bloodAmount;
    public static string BloodColor => S.bloodColor;
    public static bool Gore => S.gore;
    public static bool Tombstones => S.tombstones;
    public static bool Sounds => S.sounds;
    public static float SoundVolume => S.soundVolume;
    public static bool Critters => S.critters;
    public static bool Fauna => S.fauna;
    public static string Weather => S.weather;
    public static string WeatherAmount => S.weatherAmount;
    public static string Fog => S.fog;
    public static bool Footprints => S.footprints;
    public static bool Debris => S.debris;
    public static bool Crowd => S.crowd;
  }
}
