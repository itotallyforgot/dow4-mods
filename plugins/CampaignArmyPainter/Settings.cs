using System.Collections.Concurrent;
using BepInEx.Configuration;

namespace CampaignArmyPainter;

internal static class Settings
{
    static readonly ConcurrentDictionary<RuleKey, ConfigEntry<string>> Rows = new();
    static ConfigFile config;
    static bool legacyAllFactions;
    internal static ConfigEntry<bool> Enabled, LastStand, RandomEachBattle;
    internal static ConfigEntry<ApplicationMode> Mode;

    internal static void Bind(ConfigFile file)
    {
        config = file;
        Enabled = file.Bind("General", "Enabled", true, "Apply Campaign Colours to battle armies.");
        legacyAllFactions = file.Bind("General", "AllFactions", false,
            "Legacy 0.2 setting. Supplies the initial choice for ally and enemy primaries.").Value;
        Mode = file.Bind("General", "Application", ApplicationMode.Normal,
            "Normal applies early in the scheme lookup. Aggressive applies at the end of the Harmony chain.");
        LastStand = file.Bind("General", "LastStandWaves", true, "Apply enemy primaries to Last Stand AI waves.");
        RandomEachBattle = file.Bind("General", "RandomEachBattle", false,
            "Random from all and Random from mine pick new schemes every time a battle loads, for your army, allies and enemies. Off keeps them until you press Reroll recent mode.");
    }

    internal static ConfigEntry<string> Row(RuleKey key) => Rows.GetOrAdd(key, BindRow);

    static ConfigEntry<string> BindRow(RuleKey key)
    {
        string section = key.Role switch { Role.YourArmy => "Your army", Role.Ally => "Allies", Role.Story => "Story forces", _ => "Enemies" };
        string name = key.Role == Role.Story ? Forces.Names(key.Faction)[key.Rank - 1] : Rules.RankName(key.Rank);
        return config.Bind($"{section}.{key.Faction}", name,
            Rules.Default(key, legacyAllFactions), "Choose this scheme under Army Painter.");
    }
}
