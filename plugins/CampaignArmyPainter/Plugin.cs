using Assets.Code.ArmyPainter;
using Assets.Code.Campaign;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Dow4Shared;
using HarmonyLib;

namespace CampaignArmyPainter;

[BepInPlugin(Id, "Campaign Colours", Version)]
public sealed class Plugin : BasePlugin
{
    public const string Id = "dow4.campaignarmypainter";
    public const string Version = "0.3.4";
    internal static ManualLogSource L;
    internal static CampaignManager Campaign;
    internal static readonly LogOnce Reported = new();

    public override void Load()
    {
        L = Log;
        Settings.Bind(Config);
        var harmony = new Harmony(Id);
        harmony.PatchAll(typeof(Plugin).Assembly);
        InstallLookup(nameof(ArmyPainterSchemeService.GetSchemeFromBattleSlotConfig),
            nameof(Resolver.NormalGet), nameof(Resolver.AggressiveGet));
        InstallLookup(nameof(ArmyPainterSchemeService.TryGetSchemeWithBattleSlot),
            nameof(Resolver.NormalTry), nameof(Resolver.AggressiveTry), nameof(Resolver.BeforeTry));
        L.LogInfo($"Campaign Colours {Version} loaded. Application: {Settings.Mode.Value}.");
    }

    static void InstallLookup(string method, string normal, string aggressive, string prefix = null)
    {
        var target = AccessTools.Method(typeof(ArmyPainterSchemeService), method)
            ?? throw new System.MissingMethodException(typeof(ArmyPainterSchemeService).FullName, method);
        HookOrder.Install(Id, target, prefix == null ? null : AccessTools.Method(typeof(Resolver), prefix),
            AccessTools.Method(typeof(Resolver), normal), AccessTools.Method(typeof(Resolver), aggressive));
    }
}

[HarmonyPatch(typeof(CampaignManager), nameof(CampaignManager.Init))]
static class CaptureCampaign
{
    static void Prefix(CampaignManager __instance) => Plugin.Campaign = __instance;
}
