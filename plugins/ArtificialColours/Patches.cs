// Battle-side hooks. Both act only while Artificial Conquest has a usable pending order (order.json,
// not co-op, under 12 hours old) and only in single player.
// - GameSetupConfig.AssignSchemeToSlot postfix, after Artificial Conquest's own: gives each lobby slot
//   the chosen scheme and records it.
// - ArmyPainterSchemeService.GetSchemeFromBattleSlotConfig postfix: returns the recorded scheme for the
//   recorded slots during loading and in battle. Needed for your own slot, where the game prefers the
//   operator's scheme over the slot scheme (found in Conquest Colours 0.1.2).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Assets.Code.ArmyPainter;
using Assets.Code.ArmyPainter.Serialization;
using Assets.Code.GameSetup;
using BepInEx;
using Dow4Shared;
using HarmonyLib;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Factions;

namespace ArtificialColours;

internal static class Patches
{
    const string AcBridgeId = "kronus.conquest.bridge";
    static readonly string AcDir = Path.Combine(Paths.ConfigPath, "KronusBridge");
    static readonly Stopwatch Clock = Stopwatch.StartNew();
    static OrderInfo order;
    static long orderReadAt = -10000;
    static string campaignId, campaignFor;

    readonly struct Slot
    {
        internal readonly int Faction;
        internal readonly string Id;
        internal readonly Role Role;
        internal Slot(int faction, string id, Role role) { Faction = faction; Id = id; Role = role; }
    }

    static readonly Dictionary<int, Slot> Slots = new(); // battle slot id -> recorded scheme
    static string slotsKey;

    internal static void Apply(Harmony h)
    {
        var assign = AccessTools.Method(typeof(GameSetupConfig), nameof(GameSetupConfig.AssignSchemeToSlot));
        h.Patch(assign, postfix: new HarmonyMethod(typeof(Patches), nameof(AfterAssign)) { after = new[] { AcBridgeId }, priority = Priority.Last });
        var resolve = AccessTools.Method(typeof(ArmyPainterSchemeService), nameof(ArmyPainterSchemeService.GetSchemeFromBattleSlotConfig));
        h.Patch(resolve, postfix: new HarmonyMethod(typeof(Patches), nameof(Resolve)));
        var menu = AccessTools.Method(typeof(Assets.Code.UI.com.kingart.dow.ui.ViewModels.MainMenuNavigationViewModel), "OnUpdate");
        if (menu != null) h.Patch(menu, postfix: new HarmonyMethod(typeof(Patches), nameof(MenuTick)));
    }

    // Main menu: keep the MCM dropdowns' scheme lists current (rate-limited inside).
    internal static void MenuTick()
    {
        try { Settings.Refresh(false); }
        catch (Exception e) { if (Plugin.Fresh("menu:" + e.Message)) Plugin.L.LogWarning($"Settings refresh failed: {e}"); }
    }

    // The pending order, re-read at most once a second; null when there is none or it is not usable.
    static OrderInfo Order()
    {
        long now = Clock.ElapsedMilliseconds;
        if (now - orderReadAt < 1000) return order;
        orderReadAt = now;
        try
        {
            var p = Path.Combine(AcDir, "order.json");
            var o = File.Exists(p) ? Logic.ParseOrder(File.ReadAllText(p)) : null;
            long unixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            order = o != null && o.Usable(unixMs) ? o : null;
            if (o != null && order == null && Plugin.Fresh("unusable:" + o.Key))
                Plugin.L.LogInfo($"Order {o.Id}: " + (o.Coop ? "co-op battle, colours left alone." : "older than 12 hours, colours left alone."));
        }
        catch (Exception e)
        {
            order = null;
            if (Plugin.Fresh("order-read:" + e.Message)) Plugin.L.LogInfo($"order.json unreadable ({e.Message}); colours left alone.");
        }
        if (order == null) { Slots.Clear(); slotsKey = null; }
        return order;
    }

    static string CampaignId(OrderInfo o)
    {
        if (campaignFor == o.Key) return campaignId;
        campaignFor = o.Key;
        try
        {
            var p = Path.Combine(AcDir, "saves", "index.json");
            campaignId = File.Exists(p) ? Logic.ParseCampaignId(File.ReadAllText(p)) : null;
        }
        catch { campaignId = null; }
        return campaignId;
    }

    internal static void AfterAssign(GameSetupConfig __instance, GameSetupSlot slot)
    {
        try
        {
            var o = Order();
            if (o == null || __instance == null || slot?.BattleSetup == null) return;
            if (__instance.IsMultiplayer) return;
            string scenario = null;
            try { scenario = __instance.Scenario?.Identifier; } catch { }
            if (scenario != null && o.Scenario != null && scenario != o.Scenario) return;
            if (slotsKey != o.Key) { Slots.Clear(); slotsKey = o.Key; Plugin.Reported.Reset(); }

            int localTeam = int.MinValue, playerFaction = 0;
            var all = __instance.SetupSlots;
            for (int i = 0; all != null && i < all.Count; i++)
            {
                var s = all[i];
                if (s?.BattleSetup != null && s.IsOccupiedByLocalPlayer) { localTeam = (int)s.BattleSetup.ChosenTeam; playerFaction = (int)s.BattleSetup.ChosenFaction; break; }
            }
            var b = slot.BattleSetup;
            var role = Logic.Classify(slot.IsOccupiedByLocalPlayer, slot.IsOccupiedByAI, (int)b.ChosenTeam, localTeam);
            if (role == Role.None || (role != Role.You && localTeam == int.MinValue)) return;
            int faction = (int)b.ChosenFaction, sid = (int)b.BattleSlotId;
            string id = Schemes.IdFor(role, faction, o, CampaignId(o), playerFaction);
            if (id == null) { Slots.Remove(sid); return; }
            if (b.SetSchemeIdentifier != id) b.SetSchemeIdentifier = id;
            Slots[sid] = new Slot(faction, id, role);
            if (Plugin.Fresh($"slot:{o.Key}:{sid}:{id}"))
                Plugin.L.LogInfo($"Order {o.Id}: slot {sid} ({Who(role)}, {Logic.FactionName(faction) ?? ((Faction)faction).ToString()}) wears {id} ({Schemes.TitleOf(faction, id)}); setting \"{Settings.Value(role, faction)}\".");
        }
        catch (Exception e)
        {
            if (Plugin.Fresh("assign:" + e.Message)) Plugin.L.LogWarning($"Slot colours failed; keeping Artificial Conquest's: {e}");
        }
    }

    internal static void Resolve(ArmyPainterSchemeService __instance, BattleSlotId battleSlot, string archetype, ref ArmyPainterSchemeData __result)
    {
        if (Slots.Count == 0) return;
        try
        {
            if (!Slots.TryGetValue((int)battleSlot, out var slot) || string.IsNullOrEmpty(archetype)) return;
            var o = Order();
            if (o == null || o.Key != slotsKey) return;
            string mp = SinglePlayer.WhyNot(__instance._game, __instance._loadingManager, simAfterBattleStarts: true);
            if (mp != null)
            {
                if (Plugin.Fresh("mp:" + mp)) Plugin.L.LogInfo($"Not single player ({mp}); colours left alone.");
                return;
            }
            if (!__instance.TryGetArchetypeFaction(archetype, out var faction) || (int)faction != slot.Faction) return;
            var chosen = Schemes.ById(__instance, slot.Id, slot.Faction);
            if (chosen == null) return;
            if (Plugin.Fresh($"battle:{o.Key}:{battleSlot}:{slot.Id}"))
                Plugin.L.LogInfo($"Battle slot {battleSlot} ({Who(slot.Role)}) wears {slot.Id} ({chosen._Title_k__BackingField}); was {__result?._Identifier_k__BackingField}.");
            __result = chosen;
        }
        catch (Exception e)
        {
            if (Plugin.Fresh("resolve:" + e.Message)) Plugin.L.LogWarning($"Battle colours failed; keeping the game's: {e}");
        }
    }

    static string Who(Role r) => r switch { Role.You => "you", Role.Ally => "AI ally", _ => "enemy" };
}
