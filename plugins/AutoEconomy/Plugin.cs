// Easy Econ (internal name Auto Economy) for Dawn of War IV.
// Buys income upgrades on the local player's resource points (the first one turns a captured
// point into its income structure; later ones are the income tiers), using the same
// Game.StartUpgrade call the HUD's upgrade buttons use. Necrons also get their free-standing income
// building placed (Convergence.cs). Single player only.
// Design and evidence: dow4/docs/adr/0001-auto-economy-plugin.md
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingArt.BattleLib;
using KingArt.BattleLib.Actors;
using KingArt.BattleLib.Public.Upgrades;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.GameLib;
using Dow4Shared;
using UnityEngine;

namespace AutoEconomy;

[BepInPlugin(Guid, "Easy Econ", Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "dow4.autoeconomy";
    public const string Version = "0.4.0";

    internal static ManualLogSource L;
    internal static ConfigEntry<bool> Enabled, ProbeOnly, Verbose, DumpUpgradeTable, BuildConvergences, Glow;
    // Runtime on/off: seeded from Enabled (the saved starting state) and flipped by the hotkey, which
    // never writes the cfg. Changing Enabled in the cfg or MCM sets it again.
    internal static volatile bool On;
    internal static ConfigEntry<string> Toggle, IncludePatterns, ExcludePatterns;
    internal static ConfigEntry<float> ReserveRequisition, ReservePower, ReserveDominion, AvoidEnemyRange;
    internal static ConfigEntry<int> IntervalTicks, MaxConvergences, MinNewGround;

    public override void Load()
    {
        L = Log;
        // MCM layout: what you use first, then buying rules, then Debug (collapsed). cfg sections unchanged.
        const string Main = "Easy Econ", Reserves = "Reserves", Necrons = "Necron Convergences", Rules = "Buying rules", Debug = "Debug";
        Enabled = Config.Bind("General", "Enabled", true, McmLayout.Desc(
            "Starting state of auto economy. Toggle in game with the hotkey.", Main, 100, "Enabled"));
        Toggle = Config.Bind("General", "ToggleHotkey", "Ctrl+F9", McmLayout.Desc(
            "Ctrl/Shift/Alt plus F1-F12 or a letter. Auto Cast by Default uses Ctrl+F6 to F8.", Main, 90, "On/off hotkey"));
        Glow = Config.Bind("General", "RightClickGlow", true, McmLayout.Desc(
            "The income upgrades and Convergences this mod buys glow like an ability on autocast. Right-click one to switch it on or off for all your buildings; that works without the glow too.", Main, 80, "Glow on automatic buttons"));
        ReserveRequisition = Config.Bind("Spending", "ReserveRequisition", 0f, McmLayout.Desc(
            "Requisition to keep in the bank after a purchase. Default 0: economy upgrades buy first, before reinforcements and units drain the bank.", Reserves, 100, "Keep Requisition"));
        ReservePower = Config.Bind("Spending", "ReservePower", 0f, McmLayout.Desc(
            "Power to keep in the bank after a purchase. Default 0: early Power is scarce, and holding it back stalls the income upgrades that raise it.", Reserves, 90, "Keep Power"));
        ReserveDominion = Config.Bind("Spending", "ReserveDominion", 0f, McmLayout.Desc(
            "Dominion to keep in the bank after a purchase (Necrons). Default 0, for the same reason as Power.", Reserves, 80, "Keep Dominion"));
        IncludePatterns = Config.Bind("Filter", "IncludePatterns", "*_listeningpost*,*_powergenerator*", McmLayout.Desc(
            "Upgrade identifiers to buy, comma separated, * wildcards, case insensitive. The default matches each faction's requisition building and its tiers (Listening Post, Sensorium, Protocol Relay and the Ork equivalent) and the three power generators, nothing else.", Rules, 100, "Buy upgrades matching"));
        ExcludePatterns = Config.Bind("Filter", "ExcludePatterns", "*turret*,*defen*,*weapon*,*shield*,*bunker*", McmLayout.Desc(
            "Upgrade identifiers never to buy, checked after IncludePatterns. Switching an upgrade off with a right-click adds it here.", Rules, 90, "Never buy matching"));
        IntervalTicks = Config.Bind("Spending", "IntervalTicks", 10, McmLayout.Desc(
            "Simulation ticks between passes. Lower buys sooner after income arrives.", Rules, 80, "Ticks between checks"));
        BuildConvergences = Config.Bind("Convergence", "BuildConvergences", true, McmLayout.Desc(
            "Necrons: place Convergences of Dominion by themselves at the edge of your Power Matrix. They come first: upgrades wait while a good spot is open.", Necrons, 100, "Build Convergences"));
        MinNewGround = Config.Bind("Convergence", "MinNewGround", 30, McmLayout.Desc(
            "Skip a spot where less than this percentage of the new circle is ground your Matrix does not cover yet. A Convergence earns by that ground. The best spots have about 55 to 60.", Necrons, 90, "Least new ground (%)", new AcceptableValueRange<int>(5, 60)));
        MaxConvergences = Config.Bind("Convergence", "MaxConvergences", 20, McmLayout.Desc(
            "Stop while this many of your Convergences stand, counting ones you placed yourself.", Necrons, 80, "Most at one time", new AcceptableValueRange<int>(0, 60)));
        AvoidEnemyRange = Config.Bind("Convergence", "AvoidEnemyRange", 45f, McmLayout.Desc(
            "Stay this far from enemies you can see. The Matrix circle of one Convergence has a radius of 46. 0 ignores enemies.", Necrons, 70, "Distance from enemies"));
        ProbeOnly = Config.Bind("General", "ProbeOnly", false, McmLayout.Desc(
            "Log every upgrade option on your resource points, and where a Convergence would go, without buying anything. For checking the buying rules.", Debug, 100, "Probe only (buy nothing)"));
        Verbose = Config.Bind("Debug", "VerboseLogging", false, McmLayout.Desc(
            "Log each purchase and skipped option.", Debug, 90, "Verbose logging"));
        DumpUpgradeTable = Config.Bind("Debug", "DumpUpgradeTable", false, McmLayout.Desc(
            "Write every structure upgrade option for all factions, with what the filter would buy, to BepInEx/AutoEconomy-upgrades.tsv on the first battle of each launch.", Debug, 80, "Dump upgrade table"));
        McmLayout.ConnectWhenLoaded(this, new Dictionary<string, int> { { Main, 90 }, { Reserves, 80 }, { Necrons, 70 }, { Rules, 50 }, { Debug, McmLayout.DebugOrder } }, L);
        On = Enabled.Value;
        Enabled.SettingChanged += (_, _) => On = Enabled.Value;
        Hotkey.Parse();
        Toggle.SettingChanged += (_, _) => Hotkey.Parse();
        Filter.Compile();
        IncludePatterns.SettingChanged += (_, _) => Filter.Compile();
        ExcludePatterns.SettingChanged += (_, _) => Filter.Compile();
        var harmony = new Harmony(Guid);
        harmony.PatchAll(typeof(Plugin).Assembly);
        RightClick.Install(harmony, L, Clicks.Ready, () => Glow.Value, Clicks.Look);
        AddComponent<HotkeyBehaviour>();
        L.LogInfo($"Easy Econ {Version} loaded: enabled={Enabled.Value} probeOnly={ProbeOnly.Value} hotkey={Toggle.Value}");
    }

    // Amount of a resource to keep in the bank after a purchase. Resources without a setting keep none.
    internal static float Reserve(ResourceType r) => r switch
    {
        ResourceType.Requisition => ReserveRequisition.Value,
        ResourceType.Power => ReservePower.Value,
        ResourceType.Dominion => ReserveDominion.Value,
        _ => 0f,
    };
}

// Orders are placed from this postfix on purpose. BattleView.NextTick implements
// IPlaybackView.NextTick (beside Interpolate(frameProgress, deltaTime)): the view consuming the frames
// that SimulationThreadRunner's own thread computed (it runs MessageSubs.Receive on them). The HUD's
// upgrade buttons, the only callers of Game.StartUpgrade, are on that same side, and StartUpgrade only
// queues a StartUpgradeCommand that the simulation runs on a later tick. ADR 0007 first blamed
// in-tick Game calls for a crash, then traced it to a HarmonyX trampoline on a sim worker thread.
[HarmonyPatch(typeof(BattleView), nameof(BattleView.NextTick))]
static class EcoTick
{
    static bool convFailed;

    static void Postfix(BattleView __instance, int tick)
    {
        if (Diag.Fresh("hook-tick")) Plugin.L.LogInfo($"hook: BattleView.NextTick is firing (tick {tick})");
        bool newBattle;
        try { newBattle = Gate.NewBattle(__instance, tick); }
        catch (Exception e) { Diag.Once("tick-fail", $"battle check failed: {e.GetType().Name}: {e.Message}"); return; }
        if (newBattle) { Eco.Reset(); Convergence.Reset(); convFailed = false; }
        bool pass = tick % Math.Max(1, Plugin.IntervalTicks.Value) == 0;
        if (!pass && !(Convergence.Busy && tick % 5 == 0)) return; // a search takes several steps
        try
        {
            Dump.Once();
            var g = Clicks.Battle = Gate.Open(__instance);
            if (g == null) return;
            // Convergences first. Their own catch: if a game update breaks placement, the upgrades keep working.
            bool holdDominion = false;
            if (!convFailed) try { holdDominion = Convergence.Run(__instance, g); }
            catch (Exception e) { convFailed = true; Plugin.L.LogError($"Convergence placement failed and is off for this battle: {e}"); }
            if (pass) Eco.Run(__instance, g, holdDominion);
        }
        catch (Exception e) { Plugin.L.LogError($"pass failed: {e}"); }
    }
}

// Single-player gate: battle conditions from Cheeky Cheats (Context.Refresh, Rules.GateOpen), copied so
// the plugins stay independent, plus the shared fail-closed SinglePlayer check. It is evaluated on every pass, inside the tick it acts on, so there is no
// cached open state for a new battle or a pause to make stale. Anything unreadable counts as closed.
static class Gate
{
    static IntPtr lastView;
    static int lastTick = -1, battle;

    // A BattleView not seen yet, or a tick count that went back (a new battle in a reused view).
    internal static bool NewBattle(BattleView v, int tick)
    {
        bool fresh = v.Pointer != lastView || tick < lastTick;
        if (fresh) { lastView = v.Pointer; battle++; }
        lastTick = tick;
        return fresh;
    }

    // The Game when every condition holds, else null with the first failed condition logged once per battle.
    internal static Game Open(BattleView v)
    {
        var g = ResolveGame();
        string why = !Plugin.On ? "disabled (Enabled=false or toggled off)"
            : g == null ? "no Game from UpgradeSlotUiUtil._gameReference"
            : !OwnsView(g, v) ? "Game does not own this BattleView yet (previous battle's Game)"
            : !(g.IsBattleRunning && v.SystemActorsReady && !v.GameFinished) ? "not in a running battle"
            : SinglePlayer.WhyNot(g);
        if (why != null) { Diag.Once($"gate-{battle}-{why}", $"battle {battle}: gate closed: {why}"); return null; }
        Diag.Once($"gate-{battle}-open", $"battle {battle}: gate open");
        return g;
    }

    // Game.BattleView is the ticking view: the resolved Game belongs to this battle.
    static bool OwnsView(Game g, BattleView v)
    {
        try { var gv = g.BattleView; return gv != null && gv.Pointer == v.Pointer; }
        catch { return false; }
    }

    // Game has no static instance and Game.Update is never called in this build (0.1.1 log). The HUD's
    // upgrade buttons reach it through this static ServiceReference, so use the same one.
    static Game ResolveGame()
    {
        try
        {
            return Services.Get(Code.UI.com.kingart.dow.ui.DataBindingItems.InGameHud.Upgrades.UpgradeSlotUiUtil._gameReference,
                e => Diag.Once("ref-value", $"ServiceReference.Value failed, using _service: {e.GetType().Name}: {e.Message}"));
        }
        catch (Exception e) { Diag.Once("ref-fail", $"Game lookup failed: {e.GetType().Name}: {e.Message}"); return null; }
    }
}

static class Eco
{
    // An order is only logged as started once the game shows it (progress actor or slot no longer
    // free). The game can reject an order silently (0.1.2 log: the same build ordered twice on one
    // point), so a rejected point waits longer before each retry.
    sealed class Order { public string Option, Owner, Cost, Bank; public int Tick, SlotId; public HashSet<int> Before; }
    static readonly Dictionary<int, Order> pending = new();   // entityId -> order awaiting confirmation
    static readonly Dictionary<int, int> retryAt = new();     // entityId -> tick a rejected point may be tried again
    static readonly Dictionary<int, int> rejects = new();     // entityId -> consecutive rejections
    const int ConfirmTicks = 90, FirstRetry = 30, BaseBackoff = 150, MaxBackoff = 3000;
    static readonly HashSet<string> probed = new();

    // Per-battle state; called on the first tick of each battle.
    internal static void Reset() { pending.Clear(); retryAt.Clear(); rejects.Clear(); probed.Clear(); Diag.Reset(); }

    // Order confirmation stays a poll. UpgradeSystemActor.HandleUpgradeStartedMessage only creates the
    // progress actor this poll already reads, and no message reports a silent refusal, which is what
    // the timeout and backoff are for. Game.HandleUpgradeStarted is a 16-byte body with no calls.
    // holdDominion: a Convergence has first claim on the Dominion, so buy nothing that costs any.
    internal static void Run(BattleView bv, Game g, bool holdDominion)
    {
        var me = bv.LocalPlayerBattleSlotId;
        var res = bv.ResourceSystemActor;
        var ups = bv.UpgradeSystemActor;
        var ents = bv.EntitySystemActor;
        int now = bv.CurrentTick;
        Confirm(res, ups, ents, me, now);
        int producers = 0, mine = 0, busy = 0, withOptions = 0;
        var owners = Diag.Due("summary", 60) ? new HashSet<string>() : null; // only the logged passes list them
        bool probe = Plugin.ProbeOnly.Value || Plugin.Verbose.Value;

        foreach (var kv in res._resourceProducers)
        {
            int e = kv.Key;
            producers++;
            if (!ents.TryGetActor(e, out var info)) continue;
            if (info.BattleSlotId != me) { owners?.Add($"{info.Identifier}@{info.BattleSlotId}"); continue; }
            mine++;
            if (ups.TryGetUpgradeProgressActor(e, out _)) { busy++; continue; }
            if (pending.ContainsKey(e)) continue;
            if (retryAt.TryGetValue(e, out var t) && now < t) continue;
            if (!ups.TryGetUpgradeOptionsActor(e, out var ua)) { if (Diag.Fresh("noopts-" + info.Identifier)) Plugin.L.LogInfo($"point {info.Identifier} (entity {e}) has no upgrade options actor"); continue; }
            withOptions++;

            foreach (var slot in ua.UpgradeSlots)
            {
                foreach (var opt in slot.UpgradeOptions)
                {
                    bool? wanted = null; // the filter runs at most once per option
                    if (probe) { wanted = Filter.Wanted(opt.Identifier); Probe(info.Identifier, slot, opt, wanted.Value); }
                    if (Plugin.ProbeOnly.Value) continue;
                    if (slot.SlotState != UpgradeSlotState.Free) continue;
                    if (!opt.Available || opt.Status != UpgradeOptionModel.UpgradeOptionStatus.Visible) continue;
                    if (opt.ConditionsActor is { AllValid: false }) continue; // tier or research still missing; the game refuses the order
                    if (!(wanted ?? Filter.Wanted(opt.Identifier))) continue;
                    var cost = RealCost(me, opt);
                    if (holdDominion && cost != null && cost.Any(c => c.TypeOfResource == ResourceType.Dominion)) continue;
                    var shortBy = Shortfall(res, me, cost);
                    if (shortBy != null)
                    {
                        if (Diag.Fresh($"wait-{e}-{opt.Identifier}-{Cost(cost)}")) Plugin.L.LogInfo($"waiting: {opt.Identifier} on {info.Identifier} (entity {e}) {shortBy}");
                        continue;
                    }
                    g.StartUpgrade(e, me, opt.ModelId, slot.Id);
                    pending[e] = new Order { Option = opt.Identifier, Owner = info.Identifier, Cost = Cost(cost), Tick = now, SlotId = slot.Id, Before = ProducerIds(res), Bank = Bank(res, me, cost) };
                    if (Plugin.Verbose.Value) Plugin.L.LogInfo($"ordered {opt.Identifier} on {info.Identifier} (entity {e}) for {Cost(cost)}");
                    return; // one order per pass; actors catch up next tick
                }
            }
        }
        if (Diag.Every("summary", 60)) Plugin.L.LogInfo($"pass: me={me} producers={producers} mine={mine} upgrading={busy} withOptions={withOptions} others=[{string.Join(", ", owners.Take(8))}]{Convergence.Summary(bv)}");
    }

    // A build on a neutral point replaces the entity (bdg_com_requisition_s1 becomes
    // bdg_{faction}_listeningpost_s1 under a new id), so a vanished point is matched to a producer
    // of ours that did not exist when the order was placed before it is called gone.
    static void Confirm(ResourceSystemActor res, UpgradeSystemActor ups, EntitySystemActor ents, KingArt.BattleLib.Factions.BattleSlotId me, int now)
    {
        if (pending.Count == 0) return;
        var claimed = new HashSet<int>();
        foreach (var e in pending.Keys.ToList())
        {
            var o = pending[e];
            bool found = ents.TryGetActor(e, out var info);
            if (found && info.BattleSlotId != me)
            {
                pending.Remove(e);
                Plugin.L.LogInfo($"lost {o.Option} on {o.Owner} (entity {e}): point now held by slot {info.BattleSlotId}");
                continue;
            }
            if (!found)
            {
                int succ = Successor(res, ents, me, o.Before, claimed);
                if (succ >= 0)
                {
                    claimed.Add(succ); pending.Remove(e); rejects.Remove(e); retryAt.Remove(e);
                    string now2 = ents.TryGetActor(succ, out var si) ? si.Identifier : "?";
                    Plugin.L.LogInfo($"bought {o.Option} on {o.Owner} (entity {e}, now {now2} entity {succ}) for {o.Cost}");
                    continue;
                }
                if (now - o.Tick < ConfirmTicks) continue;
                pending.Remove(e);
                Plugin.L.LogInfo($"gone {o.Option} on {o.Owner} (entity {e}): point vanished and no new point of ours appeared");
                continue;
            }
            if (ups.TryGetUpgradeProgressActor(e, out _) || !SlotFree(ups, e, o.SlotId))
            {
                pending.Remove(e); rejects.Remove(e); retryAt.Remove(e);
                Plugin.L.LogInfo($"bought {o.Option} on {o.Owner} (entity {e}) for {o.Cost}");
                continue;
            }
            if (now - o.Tick < ConfirmTicks) continue;
            pending.Remove(e);
            rejects.TryGetValue(e, out var n); rejects[e] = ++n;
            // The first build on a just-captured point is refused once and the retry succeeds
            // (3 battles, 0.1.4), so the first retry is quick and later ones back off.
            int wait = n == 1 ? FirstRetry : Math.Min(BaseBackoff << Math.Min(n - 1, 5), MaxBackoff);
            retryAt[e] = now + wait;
            Plugin.L.LogInfo($"rejected {o.Option} on {o.Owner} (entity {e}), attempt {n}; retry in {wait} ticks. " +
                             $"cost {o.Cost}, bank at order {o.Bank}, {Reason(ups, e, o.SlotId, o.Option)}");
        }
    }

    static HashSet<int> ProducerIds(ResourceSystemActor res)
    {
        var ids = new HashSet<int>();
        foreach (var kv in res._resourceProducers) ids.Add(kv.Key);
        return ids;
    }

    static int Successor(ResourceSystemActor res, EntitySystemActor ents, KingArt.BattleLib.Factions.BattleSlotId me, HashSet<int> before, HashSet<int> claimed)
    {
        if (before == null) return -1;
        foreach (var kv in res._resourceProducers)
        {
            int id = kv.Key;
            if (before.Contains(id) || claimed.Contains(id)) continue;
            if (ents.TryGetActor(id, out var si) && si.BattleSlotId == me) return id;
        }
        return -1;
    }

    static bool SlotFree(UpgradeSystemActor ups, int e, int slotId)
    {
        if (!ups.TryGetUpgradeOptionsActor(e, out var ua)) return false;
        foreach (var s in ua.UpgradeSlots) if (s.Id == slotId) return s.SlotState == UpgradeSlotState.Free;
        return false;
    }

    // Null when affordable; otherwise what is missing and roughly how long income takes to cover it.
    // Not ResourceSystemActor.CanPayResources: it takes no reserve, and CanPayResource reads the same
    // per-slot bank (GetBattleSlotResources) as GetResource, so this is the same test plus the reserve.
    internal static string Shortfall(ResourceSystemActor res, KingArt.BattleLib.Factions.BattleSlotId me, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<ResourceCost> cost)
    {
        if (cost == null) return null;
        var parts = new List<string>();
        foreach (var c in cost)
        {
            float reserve = Plugin.Reserve(c.TypeOfResource);
            float have = res.GetResource(me, c.TypeOfResource), need = c.Amount + reserve;
            if (have >= need) continue;
            float rate = res.GetResourceNetIncomePerSecond(me, c.TypeOfResource);
            string eta = rate > 0.01f ? $", about {Math.Ceiling((need - have) / rate)}s at +{rate:0.#}/s" : ", no net income";
            parts.Add($"needs {need:0} {c.TypeOfResource} ({c.Amount:0} + {reserve:0} reserve), has {have:0}{eta}");
        }
        return parts.Count == 0 ? null : string.Join("; ", parts);
    }

    internal static string Cost(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<ResourceCost> cost)
        => cost == null ? "free" : string.Join(" + ", cost.Select(c => $"{c.Amount:0} {c.TypeOfResource}"));

    // UpgradeCost on the option actor is the base price. The game charges the modified price from
    // UpgradeSystem.GetUpgradeCost, which can be higher (repeated Necron rejections at the base
    // price, 2026-12-07), so affordability is checked against that.
    // This is a read-only main-thread read of simulation state (Battle.Instance._upgradeSystem), the
    // one place this plugin touches the sim directly. It stays because no view-side cost includes the
    // modifiers. Worst case, a read racing a sim tick sees a stale price: the order is refused, logged
    // as a reject, and the point backs off before the next try. Nothing is written.
    static ModifiedResourceCostSet costSet;
    static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<ResourceCost> RealCost(KingArt.BattleLib.Factions.BattleSlotId me, UpgradeOptionActor opt)
    {
        var baseCost = opt.UpgradeCost;
        try
        {
            var us = Battle.Instance?._upgradeSystem;
            if (us == null) { Diag.Once("cost-nosys", "cost: no UpgradeSystem, using base prices"); return baseCost; }
            costSet ??= new ModifiedResourceCostSet();
            costSet.Clear();
            us.GetUpgradeCost(me, opt.ModelId, costSet);
            var real = costSet.ToArray();
            if ((real == null || real.Length == 0) && baseCost != null && baseCost.Length > 0)
            {
                Diag.Once("cost-empty-" + opt.Identifier, $"cost: {opt.Identifier} modified price is empty, using base {Cost(baseCost)}");
                return baseCost;
            }
            string realText = Cost(real);
            if (realText != Cost(baseCost) && Diag.Fresh($"cost-{opt.Identifier}-{realText}"))
                Plugin.L.LogInfo($"cost: {opt.Identifier} base {Cost(baseCost)}, game charges {realText}");
            return real;
        }
        catch (Exception ex)
        {
            Diag.Once("cost-fail", $"cost: GetUpgradeCost failed, using base prices: {ex.GetType().Name}: {ex.Message}");
            return baseCost;
        }
    }

    static string Bank(ResourceSystemActor res, KingArt.BattleLib.Factions.BattleSlotId me, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<ResourceCost> cost)
        => cost == null ? "-" : string.Join(" + ", cost.Select(c => $"{res.GetResource(me, c.TypeOfResource):0.#} {c.TypeOfResource}"));

    // What the game now says about the refused option, so a refusal names its cause in the log.
    static string Reason(UpgradeSystemActor ups, int e, int slotId, string option)
    {
        try
        {
            if (!ups.TryGetUpgradeOptionsActor(e, out var ua)) return "no options actor";
            foreach (var s in ua.UpgradeSlots)
            {
                if (s.Id != slotId) continue;
                foreach (var o in s.UpgradeOptions)
                    if (o.Identifier == option)
                        return $"slot {s.SlotState}, status {o.Status}, available {o.Available}, unavailable {o.UnavailableReason}, locked {o.LockedReason}";
            }
            return "option no longer listed";
        }
        catch (Exception ex) { return $"reason lookup failed: {ex.GetType().Name}"; }
    }

    // Runs only with ProbeOnly or VerboseLogging on: each option once per battle.
    static void Probe(string owner, EntityUpgradeSlotActor slot, UpgradeOptionActor opt, bool wanted)
    {
        string key = owner + "|" + slot.SlotTag + "|" + opt.Identifier;
        if (!probed.Add(key)) return;
        Plugin.L.LogInfo($"probe owner={owner} slot={slot.Id}:{slot.SlotTag}:{slot.SlotState} option={opt.Identifier} " +
                         $"status={opt.Status} available={opt.Available} cost={Cost(opt.UpgradeCost)} wanted={wanted}");
    }
}

// One-time and periodic diagnostics, so a silent early exit names itself in the log. One-time keys
// clear per battle (Eco.Reset), so a later battle logs its own wait, cost and gate lines.
static class Diag
{
    static readonly LogOnce once = new();
    static readonly Dictionary<string, int> counts = new();

    internal static void Once(string key, string msg) => once.Info(Plugin.L, key, msg);

    // True the first time a key is seen this battle; build the message only then.
    internal static bool Fresh(string key) => once.Fresh(key, Plugin.L);

    internal static void Reset() => once.Reset();

    // Whether the next Every(key, n) call will log, without counting it.
    internal static bool Due(string key, int n) { counts.TryGetValue(key, out var c); return c % n == 0; }

    // Counts a call; true on every n-th, starting with the first.
    internal static bool Every(string key, int n)
    {
        counts.TryGetValue(key, out var c);
        counts[key] = c + 1;
        return c % n == 0;
    }
}

// Include/exclude patterns, compiled when the settings change instead of on every match.
static class Filter
{
    static Regex[] incR = Array.Empty<Regex>(), excR = Array.Empty<Regex>(), rules = Array.Empty<Regex>(); // rules: the never patterns with a wildcard

    internal static void Compile()
    {
        incR = Build(Plugin.IncludePatterns.Value);
        excR = Build(Plugin.ExcludePatterns.Value);
        rules = Build(string.Join(',', Never.Where(p => p.Contains('*'))));
    }

    // One of the upgrades this mod looks after, switched on or not. In the never list a full name is the
    // player's right-click, and a pattern is a rule that a click does not change.
    internal static bool Known(string id) => !string.IsNullOrEmpty(id) && incR.Any(r => r.IsMatch(id)) && !rules.Any(r => r.IsMatch(id));

    internal static void Switch(string id, bool on)
        => Plugin.ExcludePatterns.Value = string.Join(',', on ? Never.Where(p => !p.Equals(id, StringComparison.OrdinalIgnoreCase)) : Never.Append(id));

    static string[] Never => (Plugin.ExcludePatterns.Value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    internal static bool Wanted(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        var inc = incR; var exc = excR;
        return inc.Any(r => r.IsMatch(id)) && !exc.Any(r => r.IsMatch(id));
    }

    static Regex[] Build(string s) => (s ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(p => new Regex("^" + Regex.Escape(p).Replace(@"\*", ".*") + "$", RegexOptions.IgnoreCase))
        .ToArray();
}

// The on/off hotkey. Parsed when the setting changes; polled every frame by HotkeyBehaviour, so it
// works while paused and catches short taps. It flips Plugin.On only and never saves the cfg.
static class Hotkey
{
    sealed class Chord { public UnityEngine.InputSystem.Key Key; public bool Ctrl, Shift, Alt; }
    static Chord chord;

    internal static void Parse()
    {
        var text = Plugin.Toggle.Value ?? "";
        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        if (!Enum.TryParse<UnityEngine.InputSystem.Key>(parts.Last(), true, out var key))
        {
            chord = null;
            Plugin.L.LogWarning($"ToggleHotkey '{text}' not understood; the on/off hotkey is off until it is fixed.");
            return;
        }
        chord = new Chord
        {
            Key = key,
            Ctrl = parts.Contains("Ctrl", StringComparer.OrdinalIgnoreCase),
            Shift = parts.Contains("Shift", StringComparer.OrdinalIgnoreCase),
            Alt = parts.Contains("Alt", StringComparer.OrdinalIgnoreCase),
        };
    }

    internal static void Poll()
    {
        var c = chord;
        var kb = Keys.Current;
        if (c == null || kb == null || !kb[c.Key].wasPressedThisFrame) return;
        if ((c.Ctrl && !kb.ctrlKey.isPressed) || (c.Shift && !kb.shiftKey.isPressed) || (c.Alt && !kb.altKey.isPressed)) return;
        Plugin.On = !Plugin.On;
        Plugin.L.LogInfo($"auto economy {(Plugin.On ? "ON" : "OFF")} (hotkey; the saved Enabled setting is unchanged)");
    }
}

public class HotkeyBehaviour : MonoBehaviour
{
    public HotkeyBehaviour(IntPtr ptr) : base(ptr) { }

    bool failLogged;

    void Update()
    {
        try { Hotkey.Poll(); RightClick.Update(); }
        catch (Exception e)
        {
            if (!failLogged) { failLogged = true; Plugin.L.LogWarning($"hotkey poll failed (logged once): {e.GetType().Name}: {e.Message}"); }
        }
    }
}
