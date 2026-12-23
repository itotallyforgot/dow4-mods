// Conquest Colours: Army Painter schemes for AI rival forces and AI allies in Planetary Conquest.
// Extends Planetary Conquest 0.22.x (Nexus 49, local.dow4.conquest) through Harmony patches and
// reflection only; its DLL is never modified. See dow4/docs/adr/0010-conquest-colours.md.
using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Dow4Shared;

namespace ConquestColours;

[BepInPlugin(Id, "Conquest Colours", Version)]
[BepInDependency(ConquestId, BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BasePlugin
{
    public const string Id = "dow4.conquestcolours";
    public const string Version = "0.2.4";
    internal const string ConquestId = "local.dow4.conquest";
    // Series checked against 0.22.0. Its settings screen moved the paint rows to Settings > Army > Paint
    // (Screens.DrawForcePaints, absent before 0.22), so 0.19 to 0.21 stay with Conquest Colours 0.1.3.
    internal static readonly string[] ConquestSeries = { "0.22." };
    internal static ManualLogSource L;
    // One-time log lines; cleared when a conquest battle starts so each battle logs its own.
    internal static readonly LogOnce Reported = new();
    internal static string ConquestVersion;

    public override void Load()
    {
        L = Log;
        // Gate before touching any Planetary Conquest type, so a missing DLL cannot throw here.
        string why = ConquestMissing();
        if (why != null)
        {
            L.LogWarning($"Conquest Colours {Version} inactive, nothing patched: {why}");
            return;
        }
        try
        {
            Boot.Start(this);
        }
        catch (Exception e)
        {
            L.LogError($"Conquest Colours {Version} inactive, nothing patched: start failed ({e.GetType().Name}: {e.Message})");
        }
    }

    static string ConquestMissing()
    {
        try
        {
            var plugins = IL2CPPChainloader.Instance?.Plugins;
            if (plugins == null || !plugins.TryGetValue(ConquestId, out var info) || info == null)
                return $"Planetary Conquest ({ConquestId}) is not loaded.";
            ConquestVersion = info.Metadata?.Version?.ToString() ?? "";
            if (!Array.Exists(ConquestSeries, v => ConquestVersion.StartsWith(v, StringComparison.Ordinal)))
                return $"Planetary Conquest {ConquestVersion} found; this build supports 0.22.x only (use Conquest Colours 0.1.3 for 0.19.x to 0.21.x).";
            return null;
        }
        catch (Exception e)
        {
            return $"could not read the loaded plugin list ({e.GetType().Name}: {e.Message}).";
        }
    }

    internal static void Once(string key, string message) => Reported.Info(L, key, message);
    internal static bool Fresh(string key) => Reported.Fresh(key, L);
}
