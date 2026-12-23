using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Dow4Shared;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using KingArt.BattleLib;
using KingArt.BattleLib.Actors;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Public.Upgrades;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.GameLib;
using UnityEngine;

namespace AggressiveAutomations;

// Orders are placed from this postfix on purpose: BattleView.NextTick runs on the main thread, the same
// side as the HUD buttons, and the Game calls only queue commands that the simulation runs on a later
// tick (ADR 0001).
[HarmonyPatch(typeof(BattleView), nameof(BattleView.NextTick))]
static class Tick
{
    static readonly HashSet<string> broken = new(); // jobs that kept failing; off for the rest of this battle
    static readonly Dictionary<string, int> failures = new(); // in a row
    const int MaxFailures = 3;
    static Turn turn = new();
    static bool wasOn;

    static void Postfix(BattleView __instance, int tick)
    {
        bool fresh;
        try { fresh = Gate.NewBattle(__instance, tick); }
        catch (Exception e) { Diag.Once("tick-fail", $"battle check failed: {e.GetType().Name}: {e.Message}"); return; }
        if (fresh)
        {
            Diag.Reset(); Status.Reset(); Bank.Reset(); Economy.Reset(); Convergence.Reset(); Abilities.Reset(); UnitBuys.Reset(); BuildingBuys.Reset(); Researching.Reset();
            broken.Clear(); failures.Clear(); turn = new Turn(); wasOn = false;
        }
        bool pass = tick % Math.Max(1, Plugin.Interval.Value) == 0;
        if (!pass && !(Convergence.Busy && tick % 5 == 0)) return; // a search for a spot takes several steps
        try
        {
            var g = Gate.Open(__instance);
            Status.Battle = g;
            if (g == null) return;
            Others.HoldEasyEcon();
            if (!Plugin.On)
            {
                if (wasOn) { wasOn = false; Abilities.Release(__instance, g); }
                return;
            }
            wasOn = true;
            if (broken.Contains("Reinforce") && broken.Add("Abilities") || broken.Contains("Abilities") && broken.Add("Reinforce")) Abilities.Release(__instance, g);
            if (pass) Pass(__instance, g); else Guard("Convergences", () => Convergence.Run(__instance, g, null), whole: false);
        }
        catch (Exception e) { Diag.Once("pass-fail", $"pass failed: {e}"); }
    }

    static void Pass(BattleView bv, Game g)
    {
        int now = bv.CurrentTick;
        var purse = Bank.Open(bv);
        foreach (var part in BankRules.Order(Plugin.Order, turn.Now(now, UnitBuys.Saving || BuildingBuys.Saving || Researching.Saving)))
            switch (part)
            {
                case Part.Economy:
                    if (Others.Economy != null) { Status.Set(Job.Economy, Others.Economy); Status.Set(Job.Convergences, Others.Economy); break; }
                    bool built = false;
                    Guard("Convergences", () => built = Convergence.Run(bv, g, purse.With(Keeper.Convergences)));
                    Guard("Economy", () => built |= Economy.Run(bv, g, purse.With(Keeper.Economy)));
                    if (built) turn.Bought(Part.Economy, now);
                    break;
                case Part.Reinforce:
                    Guard("Reinforce", () => Abilities.Watch(purse.With(Keeper.Reinforce)));
                    break;
                case Part.Upgrades:
                    bool bought = false;
                    Guard("Building upgrades", () => bought = BuildingBuys.Run(bv, g, purse.With(Keeper.Upgrades)));
                    if (bought) { Status.Set(Job.Upgrades, "buying"); turn.Bought(Part.Upgrades, now); break; }
                    Guard("Unit upgrades", () => { if (UnitBuys.Run(bv, g, purse.With(Keeper.Upgrades))) turn.Bought(Part.Upgrades, now); });
                    break;
                case Part.Research:
                    Guard("Research", () => { if (Researching.Run(bv, g, purse.With(Keeper.Research))) turn.Bought(Part.Research, now); });
                    break;
            }
        Guard("Abilities", () => Abilities.Scan(bv, g));
    }

    // One job failing, for example after a game update, must not stop the others.
    // whole: the job ran in full, so its going well ends a row of failures.
    static void Guard(string job, Action run, bool whole = true)
    {
        if (broken.Contains(job)) return;
        try { run(); if (whole) failures.Remove(job); }
        catch (Exception e)
        {
            failures.TryGetValue(job, out int n);
            failures[job] = ++n;
            if (n == 1) Diag.Once($"fail-{job}-{e.GetType().Name}", $"{job} failed, trying again: {e}");
            if (n < MaxFailures) return;
            broken.Add(job);
            Plugin.L.LogError($"{job} failed {n} times in a row and is off for this battle: {e}");
            Status.Broken(job);
        }
    }
}

// True while this mod is calling a Game order, so the hooks that learn from the player's clicks skip it.
static class Orders
{
    internal static bool Ours { get; private set; }

    internal static void Send(Action order)
    {
        Ours = true;
        try { order(); } finally { Ours = false; }
    }
}

// Battle conditions plus the shared single-player check, read on every pass. Anything unreadable is closed.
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

    // The Game when every condition holds, else null with each reason logged once per battle.
    internal static Game Open(BattleView v)
    {
        var g = ResolveGame();
        string why = g == null ? "no Game from UpgradeSlotUiUtil._gameReference"
            : !OwnsView(g, v) ? "Game does not own this BattleView yet (previous battle's Game)"
            : !(g.IsBattleRunning && v.SystemActorsReady && !v.GameFinished) ? "not in a running battle"
            : SinglePlayer.WhyNot(g);
        Diag.Once($"gate-{why}", $"battle {battle}: " + (why == null ? "gate open" : "gate closed: " + why));
        return why == null ? g : null;
    }

    static bool OwnsView(Game g, BattleView v)
    {
        try { var gv = g.BattleView; return gv != null && gv.Pointer == v.Pointer; }
        catch { return false; }
    }

    // Game has no static instance. The HUD's upgrade buttons reach it through this reference.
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

// The game side of the bank: reads the resources, applies the reserve once it counts, and names prices.
static class Bank
{
    static bool opened; // the opening is over; stays so for the battle
    static readonly InFlight inFlight = new();

    internal static void Reset() { opened = false; inFlight.Clear(); }

    // An order was placed: its price stays back until the game has charged it.
    internal static void Ordered(BattleView bv, Purse purse, (int, float)[] cost)
    {
        cost = cost.Where(c => ResourceTypeExtensions.IsSubtractable((ResourceType)c.Item1)).ToArray(); // Waaagh is never charged
        purse.Claim(cost);
        inFlight.Add(bv.CurrentTick, cost, Have(bv));
    }

    static Func<int, float> Have(BattleView bv)
    {
        var me = bv.LocalPlayerBattleSlotId; var res = bv.ResourceSystemActor;
        return r => res.GetResource(me, (ResourceType)r);
    }

    internal static bool ReserveCounts => Plugin.ReserveStarts.Value != Plugin.AfterOpening || opened;

    internal static float Reserve(Keeper who, int resource) => !ReserveCounts ? 0f : who != Keeper.All ? Plugin.Own.TryGetValue((who, (ResourceType)resource), out var own) ? own.Value : 0f : (ResourceType)resource switch
    {
        ResourceType.Requisition => Plugin.KeepRequisition.Value,
        ResourceType.Power => Plugin.KeepPower.Value,
        ResourceType.Dominion => Plugin.KeepDominion.Value,
        _ => 0f,
    };

    internal static Purse Open(BattleView bv)
    {
        if (!opened && Plugin.ReserveStarts.Value == Plugin.AfterOpening && Economy.PointsBuilt(bv) && Convergence.OpeningDone)
        {
            opened = true;
            Plugin.L.LogInfo("the opening is over: the reserve counts from now on");
        }
        var have = Have(bv);
        var purse = new Purse(have, Reserve);
        inFlight.Claim(bv.CurrentTick, purse, have);
        return purse;
    }

    // Null when affordable. Otherwise what it waits for, in a player's words.
    internal static string Waiting(Purse purse, (int, float)[] cost)
    {
        if (purse.Missing(cost) is not { } m) return null;
        var name = (ResourceType)m.Resource;
        float reserve = purse.Floor(m.Resource);
        return reserve > 0f ? $"{m.Has:0} of {m.Need:0} {name}, keeping {reserve:0}" : $"{m.Has:0} of {m.Need:0} {name}";
    }

    internal static (int, float)[] Cost(Il2CppStructArray<ResourceCost> cost)
        => cost == null ? Array.Empty<(int, float)>() : cost.Select(c => ((int)c.TypeOfResource, (float)c.Amount)).ToArray();

    // Costs nothing that is spent.
    internal static bool Free((int, float)[] cost) => cost.All(c => c.Item2 <= 0f || !ResourceTypeExtensions.IsSubtractable((ResourceType)c.Item1));

    internal static string Text((int, float)[] cost)
        => cost.Length == 0 ? "free" : string.Join(" + ", cost.Select(c => $"{c.Item2:0} {(ResourceType)c.Item1}"));

    // UpgradeCost on the option is the base price. The game charges the modified price from
    // UpgradeSystem.GetUpgradeCost, which can be higher (ADR 0001, Necrons), so that is what counts.
    // A read-only look at simulation state from the main thread: at worst a stale price, and a refusal.
    static ModifiedResourceCostSet costSet;
    internal static (int, float)[] Price(BattleSlotId me, UpgradeOptionActor opt)
    {
        var basePrice = Cost(opt.UpgradeCost);
        try
        {
            var us = Battle.Instance?._upgradeSystem;
            if (us == null) { Diag.Once("cost-nosys", "price: no UpgradeSystem, using base prices"); return basePrice; }
            costSet ??= new ModifiedResourceCostSet();
            costSet.Clear();
            us.GetUpgradeCost(me, opt.ModelId, costSet);
            var real = Cost(costSet.ToArray());
            return real.Length == 0 ? basePrice : real;
        }
        catch (Exception ex) { Diag.Once("cost-fail", $"price: GetUpgradeCost failed, using base prices: {ex.GetType().Name}: {ex.Message}"); return basePrice; }
    }
}

enum Job { Economy, Convergences, AutoCast, Reinforce, Upgrades, Research }

// One line per job for the strip and the panel.
static class Status
{
    static readonly string[] text = new string[6];
    internal static Game Battle; // set while the gate is open

    internal static void Reset() { Array.Clear(text); Battle = null; }

    // Ticks stop both when a battle is paused and when it is left, so the game itself is asked.
    internal static bool InBattle()
    {
        if (Battle == null) return false;
        try { if (KingArt.BattleLib.Battle.Instance != null && Battle.IsBattleRunning && Battle.BattleView is { GameFinished: false }) return true; }
        catch (Exception e) { Diag.Once("inbattle", $"battle state unreadable: {e.GetType().Name}: {e.Message}"); }
        Battle = null;
        return false;
    }

    internal static void Set(Job job, string s) => text[(int)job] = s;
    internal static string Of(Job job) => text[(int)job] ?? "starting";
    internal static void Broken(string job)
    {
        const string s = "stopped by an error, see the log";
        if (job == "Economy") Set(Job.Economy, s);
        else if (job == "Convergences") Set(Job.Convergences, s);
        else if (job is "Unit upgrades" or "Building upgrades") Set(Job.Upgrades, s);
        else if (job == "Research") Set(Job.Research, s);
        else { Set(Job.AutoCast, s); Set(Job.Reinforce, s); }
    }
}

// One-time and periodic log lines. One-time keys clear per battle.
static class Diag
{
    static readonly LogOnce once = new();
    static readonly Dictionary<string, int> counts = new();

    internal static void Once(string key, string msg) => once.Info(Plugin.L, key, msg);
    internal static bool Fresh(string key) => once.Fresh(key, Plugin.L);
    internal static void Reset() { once.Reset(); counts.Clear(); }

    // Counts a call; true on every n-th, starting with the first.
    internal static bool Every(string key, int n)
    {
        counts.TryGetValue(key, out var c);
        counts[key] = c + 1;
        return c % n == 0;
    }
}

// The patterns from Debug, compiled when they change, and the three Economy switches.
static class Filter
{
    static Regex[] buy = Array.Empty<Regex>(), never = Array.Empty<Regex>(), leave = Array.Empty<Regex>();

    internal static void Compile()
    {
        buy = Build(Plugin.IncludePatterns.Value);
        never = Build(Plugin.ExcludePatterns.Value);
        leave = Build(Plugin.ExcludeAbilities.Value);
    }

    // Names in the game: upg_nec_listeningpost, upg_nec_listeningpost_upgrade1, upg_nec_powergenerator1.
    internal static bool IsFirstBuild(string id) => !Has(id, "_powergenerator") && !Has(id, "_upgrade");

    // Whether the Economy job looks after it at all.
    internal static bool Economy(string id) => !string.IsNullOrEmpty(id) && buy.Any(r => r.IsMatch(id)) && !never.Any(r => r.IsMatch(id));

    // The player's right-click on that upgrade counts before the three switches.
    internal static bool Wanted(string id) => Economy(id) && (Learnt.Memory.Building(id) ?? Switched(id));

    internal static bool Switched(string id)
        => Has(id, "_powergenerator") ? Plugin.Generators.Value : Has(id, "_upgrade") ? Plugin.UpgradeTiers.Value : Plugin.BuildOnPoints.Value;

    internal static bool LeaveAlone(string ability) => leave.Any(r => r.IsMatch(ability));

    static bool Has(string id, string part) => id != null && id.Contains(part, StringComparison.OrdinalIgnoreCase);

    static Regex[] Build(string s) => (s ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(p => new Regex("^" + Regex.Escape(p).Replace(@"\*", ".*") + "$", RegexOptions.IgnoreCase)).ToArray();
}

// The keys. Polled every frame, so they work while paused and catch short taps.
static class Hotkey
{
    static readonly List<(Chord Chord, UnityEngine.InputSystem.Key Key, Action Press)> keys = new();

    internal static void Parse()
    {
        keys.Clear();
        Add("On/off", Plugin.Toggle.Value, Flip);
        Add("Strip or button", Plugin.StripKey.Value, () => InBattle(Panel.FlipStrip));
        Add("Auto-cast", Plugin.AutoCastKey.Value, () => Switch(Plugin.AutoCast, "Auto-cast"));
        Add("Auto-reinforce", Plugin.ReinforceKey.Value, () => Switch(Plugin.Reinforce, "Auto-reinforce"));
    }

    static void Add(string name, string text, Action press)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Trim().Equals("None", StringComparison.OrdinalIgnoreCase)) return;
        if (Chord.Read(text) is { } c && Enum.TryParse<UnityEngine.InputSystem.Key>(c.Key, true, out var key) && key != UnityEngine.InputSystem.Key.None)
            keys.Add((c, key, press));
        else Plugin.L.LogWarning($"{name} key '{text}' not understood; it is off until it is fixed.");
    }

    internal static void Poll()
    {
        var kb = Keys.Current;
        if (kb == null) return;
        foreach (var (chord, key, press) in keys)
        {
            if (!kb[key].wasPressedThisFrame || !chord.Held(kb.ctrlKey.isPressed, kb.shiftKey.isPressed, kb.altKey.isPressed)) continue;
            press();
            return; // a press can change the settings, and with them this list
        }
    }

    internal static void Flip()
    {
        Plugin.On = !Plugin.On;
        Plugin.L.LogInfo($"automations {(Plugin.On ? "ON" : "OFF")} (the saved setting is unchanged)");
        Panel.Say($"Automations {(Plugin.On ? "on" : "off")}");
    }

    static void InBattle(Action run) { if (Status.InBattle()) run(); }

    // With Auto Cast by Default installed these parts are off here, and its own keys are the same two.
    static void Switch(BepInEx.Configuration.ConfigEntry<bool> setting, string name) => InBattle(() =>
    {
        if (Others.Abilities != null) return;
        setting.Value = !setting.Value;
        Plugin.L.LogInfo($"{name} {(setting.Value ? "ON" : "OFF")} by key");
        Panel.Say($"{name} {(setting.Value ? "on" : "off")}");
    });
}

public class Frame : MonoBehaviour
{
    public Frame(IntPtr ptr) : base(ptr) { }
    bool failLogged;

    void Update()
    {
        try { Hotkey.Poll(); Panel.Update(); Panel.Hover(); RightClick.Update(); }
        catch (Exception e)
        {
            if (!failLogged) { failLogged = true; Plugin.L.LogWarning($"key or panel failed (logged once): {e}"); }
        }
    }
}
