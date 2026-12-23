// Building upgrades outside the economy: buys the ones the player switched on with a right-click, on every
// building that offers them, and those that cost nothing. Nothing else. Part of the Upgrades job and its bank.
using System;
using System.Collections.Generic;
using System.Linq;
using KingArt.BattleLib;
using KingArt.BattleLib.Actors;
using KingArt.BattleLib.Public.Actors;
using KingArt.BattleLib.Public.Upgrades;
using KingArt.BattleLib.Systems;
using KingArt.BattleLib.Upgrades;
using KingArt.GameLib;

namespace AggressiveAutomations;

static class BuildingBuys
{
    sealed class Order { public string Option, Owner, Cost; public int Tick, Slot; }
    static readonly Dictionary<int, Order> pending = new();
    static readonly HashSet<(int Entity, int Slot, string Option)> settled = new(); // was in that slot once, so freed means cancelled
    static readonly Dictionary<(int Entity, string Option), (int N, int At)> refused = new();
    const int ConfirmTicks = 90, RetryTicks = 300, MaxRefusals = 4;

    internal static bool Saving { get; private set; }
    internal static string Waits { get; private set; } // for the status line, null when nothing waits

    internal static void Reset() { Saving = false; Waits = null; pending.Clear(); settled.Clear(); refused.Clear(); }

    // The player switched it on: also where it was cancelled or refused before.
    internal static void Allow(string option)
    {
        settled.RemoveWhere(s => s.Option == option);
        foreach (var key in refused.Keys.Where(k => k.Option == option).ToList()) refused.Remove(key);
    }

    // One order per pass at most. True when one was placed.
    internal static bool Run(BattleView bv, Game g, Purse purse)
    {
        Saving = false; Waits = null;
        var ups = bv.UpgradeSystemActor; var ents = bv.EntitySystemActor; var structs = bv.StructureSystemActor; var me = bv.LocalPlayerBattleSlotId;
        int now = bv.CurrentTick;
        Confirm(bv, now);
        if (!Plugin.UnitUpgrades.Value || Learnt.Memory.BuildingsOn == 0 && !Plugin.TakeFree.Value) return false;

        foreach (var kv in structs._entityIdToStructureActorId)
        {
            int e = kv.Key;
            if (pending.ContainsKey(e) || !ents.TryGetActor(e, out var info) || info.BattleSlotId != me || !ups.TryGetUpgradeOptionsActor(e, out var ua)) continue;
            foreach (var slot in ua.UpgradeSlots) if (slot.SlotState != UpgradeSlotState.Free && !string.IsNullOrEmpty(slot.SlottedUpgrade)) settled.Add((e, slot.Id, slot.SlottedUpgrade));
            if (ups.TryGetUpgradeProgressActor(e, out _)) continue;
            if (!structs.IsStructure(e, out var sid) || structs.GetStructureActor(sid).CurrentPhase != StructurePhase.FinishedStructure) continue;
            foreach (var slot in ua.UpgradeSlots)
            {
                if (slot.SlotState != UpgradeSlotState.Free) continue;
                foreach (var opt in slot.UpgradeOptions)
                {
                    string id = opt.Identifier;
                    if (!Slots.Open(opt) || Filter.Economy(id) || settled.Contains((e, slot.Id, id)) || !On(me, slot, opt)) continue;
                    if (refused.TryGetValue((e, id), out var no) && (now < no.At || no.N >= MaxRefusals)) continue;
                    var cost = Bank.Price(me, opt);
                    if (Bank.Waiting(purse, cost) is { } why)
                    {
                        if (Waits == null) { Saving = purse.Save(cost); Waits = $"{(Saving ? "saving" : "waiting")}, {why}"; }
                        continue;
                    }
                    if (Plugin.ProbeOnly.Value) { if (Diag.Fresh($"probe-{e}-{id}")) Plugin.L.LogInfo($"probe: would buy {id} for {info.Identifier} (entity {e}), {Bank.Text(cost)}"); continue; }
                    Orders.Send(() => g.StartUpgrade(e, me, opt.ModelId, slot.Id));
                    Bank.Ordered(bv, purse, cost);
                    pending[e] = new Order { Option = id, Owner = info.Identifier, Cost = Bank.Text(cost), Tick = now, Slot = slot.Id };
                    if (Plugin.Verbose.Value) Plugin.L.LogInfo($"ordered {id} for {info.Identifier} (entity {e}) for {Bank.Text(cost)}");
                    return true;
                }
            }
        }
        return false;
    }

    // Whether this option is bought by itself: the player's own word, else what the settings say.
    internal static bool On(KingArt.BattleLib.Factions.BattleSlotId me, EntityUpgradeSlotActor slot, UpgradeOptionActor opt)
        => Learnt.Memory.Building(opt.Identifier) ?? Anyway(me, slot, opt);

    // Without a word from the player only what is free, and only where the slot offers no choice.
    internal static bool Anyway(KingArt.BattleLib.Factions.BattleSlotId me, EntityUpgradeSlotActor slot, UpgradeOptionActor opt)
    {
        if (!Plugin.TakeFree.Value) return false;
        foreach (var other in slot.UpgradeOptions) if (other.Identifier != opt.Identifier && other.Status == UpgradeOptionModel.UpgradeOptionStatus.Visible) return false;
        return Bank.Free(Bank.Price(me, opt));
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
                pending.Remove(e); settled.Add((e, o.Slot, o.Option)); refused.Remove((e, o.Option));
                Plugin.L.LogInfo($"bought {o.Option} for {o.Owner} (entity {e}), {o.Cost}");
                continue;
            }
            if (now - o.Tick < ConfirmTicks) continue;
            pending.Remove(e);
            refused.TryGetValue((e, o.Option), out var r);
            refused[(e, o.Option)] = (r.N + 1, now + RetryTicks * (r.N + 1));
            Plugin.L.LogInfo($"refused {o.Option} for {o.Owner} (entity {e}), attempt {r.N + 1}, {Slots.Reason(ups, e, o.Slot, o.Option)}{(r.N + 1 >= MaxRefusals ? "; giving up on this building" : "")}");
        }
    }
}
