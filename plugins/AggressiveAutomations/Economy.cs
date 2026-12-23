// Buys income upgrades on the player's resource points: the first turns a captured point into its income
// building, later ones are its tiers, plus the power generators. From Easy Econ 0.3.2 (ADR 0001).
using System;
using System.Collections.Generic;
using System.Linq;
using KingArt.BattleLib;
using KingArt.BattleLib.Actors;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Public.Upgrades;
using KingArt.BattleLib.Upgrades;
using KingArt.GameLib;

namespace AggressiveAutomations;

static class Economy
{
    // An order counts as bought once the game shows it. The game can refuse one silently, so a refused
    // point waits longer before each retry.
    sealed class Order { public string Option, Owner, Cost; public int Tick, SlotId; public HashSet<int> Before; }
    static readonly Dictionary<int, Order> pending = new();
    static readonly Dictionary<int, int> retryAt = new(), rejects = new();
    static readonly HashSet<(int Entity, int Slot, string Option)> started = new(); // bought, not seen finished yet
    const int ConfirmTicks = 90, FirstRetry = 30, BaseBackoff = 150, MaxBackoff = 3000;

    internal static void Reset() { pending.Clear(); retryAt.Clear(); rejects.Clear(); started.Clear(); }

    // The player switched it on: also where it was cancelled before.
    internal static void Allow(string option) => started.RemoveWhere(s => s.Option == option);

    // One order per pass at most. True when one was placed.
    internal static bool Run(BattleView bv, Game g, Purse purse)
    {
        var me = bv.LocalPlayerBattleSlotId; var ups = bv.UpgradeSystemActor; var ents = bv.EntitySystemActor; var res = bv.ResourceSystemActor;
        int now = bv.CurrentTick;
        Confirm(res, ups, ents, me, now);
        if (!Plugin.BuildOnPoints.Value && !Plugin.UpgradeTiers.Value && !Plugin.Generators.Value && !Learnt.Memory.AnyBuildingOn(Filter.Economy)) { Status.Set(Job.Economy, "off"); return false; }

        int mine = 0, busy = 0;
        (string Name, (int, float)[] Cost, string Why)? next = null; // the cheapest thing it cannot afford yet
        foreach (var kv in res._resourceProducers)
        {
            int e = kv.Key;
            if (!ents.TryGetActor(e, out var info) || info.BattleSlotId != me) { started.RemoveWhere(s => s.Entity == e); continue; }
            mine++;
            if (pending.ContainsKey(e) || ups.TryGetUpgradeProgressActor(e, out _)) { busy++; continue; }
            if (retryAt.TryGetValue(e, out var t) && now < t) continue;
            if (!ups.TryGetUpgradeOptionsActor(e, out var ua)) continue;
            foreach (var slot in ua.UpgradeSlots)
            {
                if (slot.SlotState == UpgradeSlotState.Installed) started.RemoveWhere(s => s.Entity == e && s.Slot == slot.Id);
                if (slot.SlotState != UpgradeSlotState.Free) continue;
                foreach (var opt in slot.UpgradeOptions)
                {
                    if (!Slots.Open(opt) || !Filter.Wanted(opt.Identifier)) continue;
                    if (started.Contains((e, slot.Id, opt.Identifier)))
                    {
                        if (Diag.Fresh($"cancelled-{e}-{opt.Identifier}")) Plugin.L.LogInfo($"{opt.Identifier} on {info.Identifier} (entity {e}) was cancelled; left to you");
                        continue;
                    }
                    var cost = Bank.Price(me, opt);
                    string why = Bank.Waiting(purse, cost);
                    if (why != null)
                    {
                        if (next == null || cost.Sum(c => c.Item2) < next.Value.Cost.Sum(c => c.Item2)) next = (opt.Identifier, cost, why);
                        continue;
                    }
                    if (Plugin.ProbeOnly.Value) { if (Diag.Fresh($"probe-{e}-{opt.Identifier}")) Plugin.L.LogInfo($"probe: would buy {opt.Identifier} on {info.Identifier} for {Bank.Text(cost)}"); continue; }
                    Orders.Send(() => g.StartUpgrade(e, me, opt.ModelId, slot.Id));
                    Bank.Ordered(bv, purse, cost);
                    pending[e] = new Order { Option = opt.Identifier, Owner = info.Identifier, Cost = Bank.Text(cost), Tick = now, SlotId = slot.Id, Before = Producers(res) };
                    if (Plugin.Verbose.Value) Plugin.L.LogInfo($"ordered {opt.Identifier} on {info.Identifier} (entity {e}) for {Bank.Text(cost)}");
                    Status.Set(Job.Economy, "building");
                    return true;
                }
            }
        }
        if (next is { } n)
        {
            string how = purse.Save(n.Cost) ? "saving" : "waiting";
            if (Diag.Fresh($"wait-{n.Name}-{Bank.Text(n.Cost)}")) Plugin.L.LogInfo($"{how} for {n.Name}: {n.Why}");
            Status.Set(Job.Economy, $"{how}, {n.Why}");
        }
        else Status.Set(Job.Economy, mine == 0 ? "hold a resource point to start" : busy > 0 ? "building" : "nothing to buy now");
        if (Diag.Every("summary", 60)) Plugin.L.LogInfo($"economy: points={mine} building={busy}{Convergence.Summary(bv)} reserve={(Bank.ReserveCounts ? "counts" : "not yet")}");
        return false;
    }

    // Part of "after the opening": an income building stands and no point held still lacks its first one.
    // The headquarters may be in this list too, so the building is known by its name.
    internal static bool PointsBuilt(BattleView bv)
    {
        var me = bv.LocalPlayerBattleSlotId; var ups = bv.UpgradeSystemActor; var ents = bv.EntitySystemActor;
        bool built = false;
        foreach (var kv in bv.ResourceSystemActor._resourceProducers)
        {
            int e = kv.Key;
            if (!ents.TryGetActor(e, out var info) || info.BattleSlotId != me) continue;
            built |= info.Identifier?.Contains("_listeningpost") == true;
            if (!ups.TryGetUpgradeOptionsActor(e, out var ua)) continue;
            foreach (var slot in ua.UpgradeSlots)
                if (slot.SlotState != UpgradeSlotState.Installed)
                    foreach (var opt in slot.UpgradeOptions)
                        if (opt.Status == UpgradeOptionModel.UpgradeOptionStatus.Visible && Filter.IsFirstBuild(opt.Identifier) && Filter.Wanted(opt.Identifier)) return false;
        }
        return built;
    }

    // Building on a neutral point replaces the entity under a new id, so a vanished point is matched to a
    // producer of ours that did not exist when the order was placed.
    static void Confirm(ResourceSystemActor res, UpgradeSystemActor ups, EntitySystemActor ents, BattleSlotId me, int now)
    {
        if (pending.Count == 0) return;
        var claimed = new HashSet<int>();
        foreach (var e in pending.Keys.ToList())
        {
            var o = pending[e];
            bool found = ents.TryGetActor(e, out var info);
            if (found && info.BattleSlotId != me) { Done(e); Plugin.L.LogInfo($"lost {o.Owner} (entity {e}) before {o.Option} was built"); continue; }
            if (!found)
            {
                int next = Successor(res, ents, me, o.Before, claimed);
                if (next < 0 && now - o.Tick < ConfirmTicks) continue;
                if (next >= 0) claimed.Add(next);
                Done(e);
                Plugin.L.LogInfo(next >= 0 ? $"bought {o.Option} on {o.Owner} (entity {e}, now {next}) for {o.Cost}" : $"{o.Owner} (entity {e}) vanished after ordering {o.Option}");
                continue;
            }
            bool running = ups.TryGetUpgradeProgressActor(e, out _) || Slots.State(ups, e, o.SlotId) == UpgradeSlotState.Upgrading;
            if (running || !Slots.Free(ups, e, o.SlotId)) { Done(e); if (running) started.Add((e, o.SlotId, o.Option)); Plugin.L.LogInfo($"bought {o.Option} on {o.Owner} (entity {e}) for {o.Cost}"); continue; }
            if (now - o.Tick < ConfirmTicks) continue;
            pending.Remove(e);
            rejects.TryGetValue(e, out var n); rejects[e] = ++n;
            // The first build on a just-captured point is refused once and the retry succeeds.
            int wait = n == 1 ? FirstRetry : Math.Min(BaseBackoff << Math.Min(n - 1, 5), MaxBackoff);
            retryAt[e] = now + wait;
            Plugin.L.LogInfo($"refused {o.Option} on {o.Owner} (entity {e}), attempt {n}, cost {o.Cost}, {Slots.Reason(ups, e, o.SlotId, o.Option)}; retry in {wait} ticks");
        }
        static void Done(int e) { pending.Remove(e); rejects.Remove(e); retryAt.Remove(e); }
    }

    static HashSet<int> Producers(ResourceSystemActor res)
    {
        var ids = new HashSet<int>();
        foreach (var kv in res._resourceProducers) ids.Add(kv.Key);
        return ids;
    }

    static int Successor(ResourceSystemActor res, EntitySystemActor ents, BattleSlotId me, HashSet<int> before, HashSet<int> claimed)
    {
        foreach (var kv in res._resourceProducers)
        {
            int id = kv.Key;
            if (!before.Contains(id) && !claimed.Contains(id) && ents.TryGetActor(id, out var si) && si.BattleSlotId == me) return id;
        }
        return -1;
    }
}

static class Slots
{
    // Null when the game does not list the slot right now.
    internal static UpgradeSlotState? State(UpgradeSystemActor ups, int e, int slotId)
    {
        if (!ups.TryGetUpgradeOptionsActor(e, out var ua)) return null;
        foreach (var s in ua.UpgradeSlots) if (s.Id == slotId) return s.SlotState;
        return null;
    }

    internal static bool Free(UpgradeSystemActor ups, int e, int slotId) => State(ups, e, slotId) == UpgradeSlotState.Free;

    // Whether the game would start it now, price aside. Available and Status stay true for an option whose tier or
    // research is still missing; the game refuses those by the same conditions (UpgradeSystem.StartUpgrade).
    internal static bool Open(UpgradeOptionActor opt)
        => opt.Available && opt.Status == UpgradeOptionModel.UpgradeOptionStatus.Visible && opt.ConditionsActor is null or { AllValid: true };

    // What the game now says about a refused option, so a refusal names its cause in the log.
    internal static string Reason(UpgradeSystemActor ups, int e, int slotId, string option)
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
}
