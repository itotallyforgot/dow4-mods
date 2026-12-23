// Battle Breakdown for Dawn of War IV: who killed what, with which ability, during and after a Last Stand run.
// It only reads the messages the game sends its own screens. It gives no orders and changes nothing.
// Evidence for the game calls: dow4/docs/adr/0020-battle-breakdown.md.
using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Dow4Shared;
using HarmonyLib;

namespace BattleBreakdown;

[BepInPlugin(Guid, "Battle Breakdown", Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "dow4.battlebreakdown";
    public const string Version = "0.5.0";

    internal static ManualLogSource L;
    internal static ConfigEntry<bool> Enabled, Live, SaveFile, OtherBattles, Verbose, SafeColours, Patterns, Codes;
    internal static ConfigEntry<string> OpenKey, InBattle, DpsColumn;
    internal static ConfigEntry<int> StripWidth, StripHeight, StripOpacity;

    public override void Load()
    {
        L = Log;
        const string Start = "Start here", Look = "Strip or button", Chart = "Wave chart", Debug = "Debug";
        Enabled = Config.Bind("Report", "Enabled", true, McmLayout.Desc(
            "Count kills, damage and losses. Takes effect in the next battle.", Start, 100, "Battle Breakdown on"));
        InBattle = DockChoice.Bind(Config, "Report", "InBattle", DockChoice.Strip, McmLayout.Desc(
            "What you see while it counts. Strip: a line at the top with the running totals. Button: a small BB beside the game's menu button. Both open the report. The key works without them. Also on the report.",
            Look, 100, "Show in battle", new AcceptableValueList<string>(DockChoice.All)), was: "ShowStrip");
        Live = Config.Bind("Strip", "DamagePerSecond", true, McmLayout.Desc(
            "Your own damage per second over the last 10 seconds. The arrow shows whether that is above or below your average while fighting, by more than a tenth. Also on the report.", Look, 95, "Your damage per second"));
        var full = StripFit.Shapes[0];
        StripWidth = Config.Bind("Strip", "Width", full.Width, McmLayout.Desc(
            "Width on a 1920 x 1080 screen; it scales with yours. The font follows the size, and a narrow, tall strip puts its numbers below each other. Also on the report.", Look, 90, "Width", new AcceptableValueRange<int>(StripFit.MinWidth, StripFit.MaxWidth)));
        StripHeight = Config.Bind("Strip", "Height", full.Height, McmLayout.Desc(
            "Height on a 1920 x 1080 screen. A strip too small for readable text is drawn a little larger.", Look, 80, "Height", new AcceptableValueRange<int>(StripFit.MinHeight, StripFit.MaxHeight)));
        StripOpacity = Config.Bind("Strip", "Opacity", 100, McmLayout.Desc(
            "Of the background, in percent. 0 leaves only the text. The text itself never goes below 70.", Look, 70, "Opacity", new AcceptableValueRange<int>(0, 100)));
        foreach (var e in new ConfigEntry<int>[] { StripWidth, StripHeight, StripOpacity }) e.SettingChanged += (_, _) => Panel.Soon();
        Live.SettingChanged += (_, _) => Panel.Soon();
        InBattle.SettingChanged += (_, _) => Panel.Soon();
        OpenKey = Config.Bind("Report", "OpenKey", "Ctrl+F11", McmLayout.Desc(
            "Opens and closes the report, also after the battle. Ctrl, Shift or Alt plus F1 to F12 or a letter. Empty: no key.", Start, 80, "Report key"));
        SaveFile = Config.Bind("Report", "SaveFile", true, McmLayout.Desc(
            "Save each report as a text file in BepInEx/BattleBreakdowns. It has the display names of the players in it.", Start, 70, "Save each report"));
        OtherBattles = Config.Bind("Report", "OtherBattles", false, McmLayout.Desc(
            "Also count campaign, skirmish and conquest battles. Single player only, so it never shows what an opponent is doing. Takes effect in the next battle.", Start, 60, "Other battles too"));
        DpsColumn = Config.Bind("Report", "DpsColumn", nameof(Rate.Match), McmLayout.Desc(
            "What the DPS column of the Players and Units tables counts. Match: since the first hit. Wave: since the wave began, in Last Stand. Minute: the last 60 seconds. Wave and Minute need the battle running, so a finished report shows Match. Also in the column's heading.",
            Start, 50, "DPS column", new AcceptableValueList<string>(Enum.GetNames(typeof(Rate)))));
        Codes = Config.Bind("Report", "ShowCodes", false, McmLayout.Desc(
            "Show the codes the game's files use for units, weapons and abilities, in place of the names you see in the game. Also in the name column's heading.", Start, 45, "Codes for names"));
        DpsColumn.SettingChanged += (_, _) => Panel.ReadLook();
        Codes.SettingChanged += (_, _) => Panel.ReadLook();
        Panel.ReadLook();
        SafeColours = Config.Bind("Chart", "ColourBlindColours", false, McmLayout.Desc(
            "Bars in colours that stay apart with colour blindness, instead of the colour the game gave each player. Also on the chart.", Chart, 100, "Colour-blind colours"));
        Patterns = Config.Bind("Chart", "Patterns", false, McmLayout.Desc(
            "Stripes, dots and cross-hatching on the bars, so players and runs can be told apart without colour. Also on the chart.", Chart, 90, "Patterns on bars"));
        SafeColours.SettingChanged += (_, _) => Panel.Restyle();
        Patterns.SettingChanged += (_, _) => Panel.Restyle();
        Verbose = Config.Bind("Debug", "VerboseLogging", false, McmLayout.Desc(
            "Log each wave and how long counting takes.", Debug, McmLayout.DebugOrder, "Verbose logging"));

        Panel.ReadKey();
        OpenKey.SettingChanged += (_, _) => Panel.ReadKey();
        new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);
        AddComponent<Frame>();
        L.LogInfo($"Battle Breakdown {Version} loaded: on={Enabled.Value}, other battles={OtherBattles.Value}, key {OpenKey.Value}");
        McmLayout.ConnectWhenLoaded(this, new Dictionary<string, int> { [Start] = 100, [Look] = 90, [Chart] = 85, [Debug] = McmLayout.DebugOrder }, L);
    }
}
