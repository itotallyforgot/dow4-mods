// Artificial Colours: Army Painter schemes for your army, AI allies and enemies in Artificial Conquest
// (Nexus 46) battles. Harmony postfixes on the game's lobby and scheme lookup only; Artificial
// Conquest's files are never touched. See dow4/docs/adr/0012-artificial-colours.md.
using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Dow4Shared;
using HarmonyLib;

namespace ArtificialColours;

[BepInPlugin(Id, "Artificial Colours", Version)]
[BepInDependency("kronus.conquest.bridge", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BasePlugin
{
    public const string Id = "dow4.artificialcolours";
    public const string Version = "0.1.6";
    internal static ManualLogSource L;
    internal static Plugin Instance;
    // One-time log lines; cleared when a new Artificial Conquest order is seen so each battle logs its own.
    internal static readonly LogOnce Reported = new();

    public override void Load()
    {
        L = Log;
        Instance = this;
        try
        {
            Settings.Init(Config);
            Patches.Apply(new Harmony(Id));
            bool ac = IL2CPPChainloader.Instance?.Plugins?.ContainsKey("kronus.conquest.bridge") == true;
            L.LogInfo($"Artificial Colours {Version} loaded" + (ac ? "." : "; Artificial Conquest is not loaded, so it stays idle.") +
                      " Choose colours in MODS > Artificial Colours (lists fill in at the main menu).");
        }
        catch (Exception e)
        {
            L.LogError($"Artificial Colours {Version} inactive: start failed ({e.GetType().Name}: {e.Message})");
        }
    }

    internal static bool Fresh(string key) => Reported.Fresh(key, L);
}
