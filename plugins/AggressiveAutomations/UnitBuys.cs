// Unit upgrades: buys the one the player picked last for that unit type and slot, and by itself only upgrades
// that add models to the squad, where the slot offers nothing else (its own switch).
// Each slot of each squad is bought at most once, so a cancelled upgrade stays cancelled.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using KingArt.BattleLib;
using KingArt.BattleLib.Actors;
using KingArt.BattleLib.Public.Actors;
using KingArt.BattleLib.Public.Upgrades;
using KingArt.BattleLib.Upgrades;
using KingArt.GameLib;

namespace AggressiveAutomations;

static class UnitBuys
{
    sealed class Order { public string Option, Unit, Cost; public int Tick, Slot; }
    static readonly Dictionary<int, Order> pending = new();
    static readonly HashSet<(int Entity, int Slot)> settled = new();          // bought, or the player's business
    static readonly Dictionary<(int Entity, int Slot), (int N, int At)> refused = new();
    const int ConfirmTicks = 90, RetryTicks = 300, MaxRefusals = 4;

    internal static bool Saving { get; private set; } // saving for the price of a pick

    internal static void Reset() { Saving = false; pending.Clear(); settled.Clear(); refused.Clear(); }

    // One order per pass at most. True when one was placed.
    internal static bool Run(BattleView bv, Game g, Purse purse)
    {
        Saving = false;
        string built = BuildingBuys.Waits;
        if (Others.Upgrades != null) { Status.Set(Job.Upgrades, Others.Upgrades); return false; }
        var ups = bv.UpgradeSystemActor; var ents = bv.EntitySystemActor; var me = bv.LocalPlayerBattleSlotId;
        int now = bv.CurrentTick;
        Confirm(bv, now);
        if (!Plugin.UnitUpgrades.Value) { Status.Set(Job.Upgrades, "off"); return false; }
        if (Learnt.Memory.Upgrades == 0 && !Plugin.SquadSizes.Value) { Status.Set(Job.Upgrades, built ?? (Learnt.Memory.BuildingsOn > 0 ? "on" : "pick or right-click an upgrade to teach it")); return false; }

        var units = bv.UnitSystemActor.GetAllUnitEntityIDs();
        string waits = null;
        // A slot that was ever in use is the player's business: freed means cancelled or removed. All squads
        // first, because the loop below stops at the first purchase.
        for (int i = 0; i < units.Count; i++)
        {
            int e = units[i];
            if (!ents.TryGetActor(e, out var info) || info.BattleSlotId != me || !ups.TryGetUpgradeOptionsActor(e, out var ua)) continue;
            foreach (var slot in ua.UpgradeSlots) if (slot.SlotState != UpgradeSlotState.Free) settled.Add((e, slot.Id));
        }
        for (int i = 0; i < units.Count; i++)
        {
            int e = units[i];
            if (pending.ContainsKey(e) || !ents.TryGetActor(e, out var info) || info.BattleSlotId != me) continue;
            if (!ups.TryGetUpgradeOptionsActor(e, out var ua)) continue;
            if (ups.TryGetUpgradeProgressActor(e, out _)) continue;
            foreach (var (name, slot) in Named(ua))
            {
                if (slot.SlotState != UpgradeSlotState.Free || settled.Contains((e, slot.Id))) continue;
                string pick = Pick(info.Identifier, name, ua, slot);
                if (pick == null || (refused.TryGetValue((e, slot.Id), out var no) && now < no.At)) continue;
                foreach (var opt in slot.UpgradeOptions)
                {
                    if (opt.Identifier != pick) continue;
                    if (!Slots.Open(opt)) break; // not unlocked yet
                    var cost = Bank.Price(me, opt);
                    string why = Bank.Waiting(purse, cost);
                    if (why != null)
                    {
                        // The first pick it cannot afford saves; the rest of the squads still get looked at, so a
                        // pick short of Power does not hold up one that costs only Requisition.
                        if (waits == null) { Saving = purse.Save(cost); waits = $"{(Saving ? "saving" : "waiting")}, {why}"; }
                        break;
                    }
                    if (Plugin.ProbeOnly.Value) { if (Diag.Fresh($"probe-{e}-{pick}")) Plugin.L.LogInfo($"probe: would buy {pick} for {info.Identifier} (entity {e}), {Bank.Text(cost)}"); break; }
                    Orders.Send(() => g.StartUpgrade(e, me, opt.ModelId, slot.Id));
                    Bank.Ordered(bv, purse, cost);
                    pending[e] = new Order { Option = pick, Unit = info.Identifier, Cost = Bank.Text(cost), Tick = now, Slot = slot.Id };
                    if (Plugin.Verbose.Value) Plugin.L.LogInfo($"ordered {pick} for {info.Identifier} (entity {e}) for {Bank.Text(cost)}");
                    Status.Set(Job.Upgrades, "buying");
                    return true;
                }
            }
        }
        Status.Set(Job.Upgrades, built ?? waits ?? $"on, {Learnt.Memory.Upgrades + Learnt.Memory.BuildingsOn} picks known");
        return false;
    }

    // What this slot gets by itself: the player's pick, else the squad-size upgrade. Null for nothing.
    internal static string Pick(string unit, string name, EntityUpgradesActor ua, EntityUpgradeSlotActor slot)
        => Learnt.Memory.Upgrade(unit, name) ?? (Plugin.SquadSizes.Value ? Choices.Size(Learnt.Memory, unit, Offers(ua, slot), Sizes.Grows) : null);

    // Everything the slot could take. Slots that share a choice (all but the single ones) count as one, and
    // offer nothing more once one of them is in use.
    static HashSet<string> Offers(EntityUpgradesActor ua, EntityUpgradeSlotActor slot)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in ua.UpgradeSlots)
        {
            if (s.Id != slot.Id && ((int)slot.SlotType == 0 || s.SlotType != slot.SlotType || s.SlotTag != slot.SlotTag)) continue;
            if (s.Id != slot.Id && s.SlotState != UpgradeSlotState.Free) return new HashSet<string>();
            foreach (var opt in s.UpgradeOptions) ids.Add(opt.Identifier);
        }
        return ids;
    }

    internal static (string Name, EntityUpgradeSlotActor Slot)? Find(EntityUpgradesActor ua, int slotId)
    {
        foreach (var named in Named(ua)) if (named.Slot.Id == slotId) return named;
        return null;
    }

    // The player switched an upgrade on: also for squads where that slot was cancelled or refused before.
    internal static void Allow(BattleView bv, string unit, string name)
    {
        foreach (int e in settled.Concat(refused.Keys).Select(s => s.Entity).Distinct().ToList())
        {
            if (!bv.EntitySystemActor.TryGetActor(e, out var info) || info.Identifier != unit || !bv.UpgradeSystemActor.TryGetUpgradeOptionsActor(e, out var ua)) continue;
            foreach (var (n, slot) in Named(ua)) if (n == name) { settled.Remove((e, slot.Id)); refused.Remove((e, slot.Id)); }
        }
    }

    static void Confirm(BattleView bv, int now)
    {
        var ups = bv.UpgradeSystemActor;
        foreach (var e in pending.Keys.ToList())
        {
            var o = pending[e];
            if (!bv.EntitySystemActor.TryGetActor(e, out _)) { pending.Remove(e); continue; }
            if (ups.TryGetUpgradeProgressActor(e, out _) || !Slots.Free(ups, e, o.Slot))
            {
                pending.Remove(e); settled.Add((e, o.Slot)); refused.Remove((e, o.Slot));
                Plugin.L.LogInfo($"bought {o.Option} for {o.Unit} (entity {e}), {o.Cost}");
                continue;
            }
            if (now - o.Tick < ConfirmTicks) continue;
            pending.Remove(e);
            refused.TryGetValue((e, o.Slot), out var r);
            refused[(e, o.Slot)] = (r.N + 1, now + RetryTicks * (r.N + 1));
            if (r.N + 1 >= MaxRefusals) settled.Add((e, o.Slot));
            Plugin.L.LogInfo($"refused {o.Option} for {o.Unit} (entity {e}), attempt {r.N + 1}, {Slots.Reason(ups, e, o.Slot, o.Option)}{(r.N + 1 >= MaxRefusals ? "; giving up on this squad" : "")}");
        }
    }

    // Slot ids belong to one squad. The tag plus its place among equal tags names the same slot on every
    // squad of a type.
    static List<(string Name, EntityUpgradeSlotActor Slot)> Named(EntityUpgradesActor ua)
    {
        var slots = new List<EntityUpgradeSlotActor>();
        foreach (var s in ua.UpgradeSlots) slots.Add(s);
        var seen = new Dictionary<string, int>();
        var named = new List<(string, EntityUpgradeSlotActor)>();
        foreach (var s in slots.OrderBy(s => s.Id))
        {
            string tag = string.IsNullOrEmpty(s.SlotTag) ? "slot" : s.SlotTag;
            seen.TryGetValue(tag, out int n);
            seen[tag] = n + 1;
            named.Add(($"{tag}#{n}", s));
        }
        return named;
    }

    // The player picked an upgrade in the HUD. Buildings are ignored.
    internal static void Picked(Game g, int entity, UpgradeOptionId option, int slotId)
    {
        var bv = g.BattleView;
        if (bv == null || !bv.UnitSystemActor.IsUnit(entity, out _)) return;
        if (!bv.EntitySystemActor.TryGetActor(entity, out var info) || info.BattleSlotId != bv.LocalPlayerBattleSlotId) return;
        settled.Add((entity, slotId));
        if (!bv.UpgradeSystemActor.TryGetUpgradeOptionsActor(entity, out var ua)) return;
        foreach (var (name, slot) in Named(ua))
        {
            if (slot.Id != slotId) continue;
            foreach (var opt in slot.UpgradeOptions)
                if (opt.ModelId == option) { if (Plugin.On) Learnt.Upgrade(info.Identifier, name, opt.Identifier); return; }
        }
        Diag.Once("pick-unknown", $"an upgrade pick on {info.Identifier} was not found in slot {slotId}");
    }
}

// The HUD's upgrade clicks, first picks and replacements. Main thread, after the game queued its command.
[HarmonyPatch(typeof(Game), nameof(Game.StartUpgrade))]
static class UpgradePicked
{
    static void Postfix(Game __instance, int entityId, UpgradeOptionId upgradeOptionId, int upgradeSlotId) => Read(__instance, entityId, upgradeOptionId, upgradeSlotId);

    internal static void Read(Game g, int entity, UpgradeOptionId option, int slot)
    {
        if (Orders.Ours || Status.Battle == null) return;
        try { UnitBuys.Picked(g, entity, option, slot); }
        catch (Exception e) { Diag.Once("pick-fail", $"could not read an upgrade pick: {e.GetType().Name}: {e.Message}"); }
    }
}

[HarmonyPatch(typeof(Game), nameof(Game.ReplaceUpgrade))]
static class UpgradeReplaced
{
    static void Postfix(Game __instance, int entityId, UpgradeOptionId upgradeOptionId, int upgradeSlotId) => UpgradePicked.Read(__instance, entityId, upgradeOptionId, upgradeSlotId);
}
