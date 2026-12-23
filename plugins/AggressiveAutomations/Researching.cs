// Research: starts the topics that are on in the player's list, in its order, and then the free ones (their own
// switch). A topic gets on the list when the player starts it, right-clicks it or switches it on there.
// One topic per building at a time; the game's own queue stays the player's. A cancelled topic is switched off.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using KingArt.BattleLib;
using KingArt.BattleLib.Actors;
using KingArt.BattleLib.Public.Actors;
using KingArt.BattleLib.Research;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Systems;
using KingArt.GameLib;
using KingArt.UI.DataBindingItems.InGameHud.Research;

namespace AggressiveAutomations;

static class Researching
{
    sealed class Order { public string Topic, Cost; public int Entity, Tick; }
    static Order pending;
    static Topics topics = new();
    static readonly Dictionary<string, (int N, int At)> refused = new();
    internal static readonly HashSet<string> OnOffer = new(StringComparer.Ordinal); // topics seen in the player's buildings in this battle
    internal static readonly HashSet<string> Done = new(StringComparer.Ordinal);    // finished in this battle
    const int ConfirmTicks = 90, RetryTicks = 300, MaxRefusals = 4;

    internal static bool Saving { get; private set; } // waiting for the price of a topic

    internal static void Reset() { Saving = false; pending = null; topics = new Topics(); refused.Clear(); OnOffer.Clear(); Done.Clear(); }

    // Whether it is started by itself. Cancelled in this battle counts as no.
    internal static bool On(string topic)
    {
        foreach (var r in Learnt.Memory.ResearchList) if (r.Topic == topic) return r.On && !topics.Left(topic);
        return Free(topic) && !topics.Left(topic);
    }

    internal static bool Free(string topic) => Plugin.TakeFree.Value && ResearchCatalog.Free(topic);

    internal static void Allow(string topic) { topics.Allow(topic); refused.Remove(topic); }

    // One order per pass at most. True when one was placed.
    internal static bool Run(BattleView bv, Game g, Purse purse)
    {
        Saving = false;
        int now = bv.CurrentTick;
        if (Learnt.Memory.Research.Count == 0 && !topics.AnyClicked && !Plugin.TakeFree.Value)
        {
            Status.Set(Job.Research, Plugin.RepeatResearch.Value ? "start a topic or set the order" : "off");
            return false;
        }

        var ents = bv.EntitySystemActor; var me = bv.LocalPlayerBattleSlotId;
        bool Mine(int e) => ents.TryGetActor(e, out var i) && i.BattleSlotId == me;
        var seen = new Dictionary<string, (int Building, bool Done)>(StringComparer.Ordinal); // every topic on offer
        var open = new HashSet<string>(StringComparer.Ordinal); // not shut by the mission
        var free = new Dictionary<string, (int Entity, ResearchOptionActor Option)>(StringComparer.Ordinal); // and where it could start now
        foreach (var (entity, options) in Buildings(bv, Mine))
        {
            bool busy = false;
            foreach (var o in options) busy |= o.QueuePosition >= 0;
            foreach (var o in options)
            {
                string id = o.Identifier;
                if (string.IsNullOrEmpty(id)) continue;
                seen.TryGetValue(id, out var s);
                bool known = seen.ContainsKey(id);
                int at = o.QueuePosition >= 0 ? entity : known ? s.Building : -1;
                seen[id] = (at, o.IsResearched || s.Done);
                OnOffer.Add(id);
                if (o.IsResearched) Done.Add(id);
                if (o.Status == ResearchOptionModel.ResearchOptionStatus.Visible) open.Add(id);
                if (!busy && !free.ContainsKey(id) && Ready(o)) free[id] = (entity, o);
            }
        }
        foreach (var (id, s) in seen)
            if (topics.Seen(id, s.Building, s.Done, Mine)) Learnt.Research(id);
        Confirm(now, seen, Mine);

        if (!Plugin.RepeatResearch.Value) { Status.Set(Job.Research, "off"); return false; }
        if (pending != null) { Status.Set(Job.Research, "starting"); return false; }
        bool Started(string id) => seen.TryGetValue(id, out var s) && (s.Building >= 0 || s.Done);
        Stand Stands(string id)
        {
            if (Started(id)) return Stand.Started;
            if (!open.Contains(id) || topics.Left(id)) return Stand.NotHere;
            if (free.ContainsKey(id)) return refused.TryGetValue(id, out var no) && now < no.At ? Stand.Waits : Stand.Ready;
            return ResearchCatalog.Needs(id) is { } first && !Started(first) ? Stand.NotHere : Stand.Waits;
        }
        var own = Learnt.Memory.Research;
        var list = ResearchPlan.Wanted(Learnt.Memory.ResearchList, seen.Keys, Free);
        bool strict = Plugin.ResearchOrder.Value == Plugin.Strict;
        int runs = list.Count(id => seen.TryGetValue(id, out var s) && s.Building >= 0 && !s.Done);
        int more = list.Count(id => seen.ContainsKey(id) && !Started(id) && !topics.Left(id));
        string waits = null, saves = null;
        foreach (var id in ResearchPlan.Next(own, list, Stands, strict))
        {
            var f = free[id];
            var cost = Bank.Cost(f.Option.BuildCost);
            if (purse.Missing(cost) is { } m)
            {
                string why = Bank.Waiting(purse, cost);
                // Only what income refills is worth saving for. Waaagh, for one, depends on the army.
                if ((ResourceType)m.Resource is not (ResourceType.Requisition or ResourceType.Power or ResourceType.Dominion)) { waits ??= why; continue; }
                // The first topic it cannot afford saves; the rest are still looked at, so one short of Power does
                // not hold up one that costs only Requisition.
                if (saves == null) { Saving = purse.Save(cost); saves = $"{(Saving ? "saving" : "waiting")}, {why}"; }
                continue;
            }
            if (Plugin.ProbeOnly.Value) { if (Diag.Fresh($"probe-{id}")) Plugin.L.LogInfo($"probe: would research {id} (entity {f.Entity}), {Bank.Text(cost)}"); continue; }
            Orders.Send(() => g.StartResearch(f.Entity, me, f.Option.ModelId));
            Bank.Ordered(bv, purse, cost);
            pending = new Order { Topic = id, Entity = f.Entity, Cost = Bank.Text(cost), Tick = now };
            if (Plugin.Verbose.Value) Plugin.L.LogInfo($"ordered research {id} (entity {f.Entity}) for {pending.Cost}");
            Status.Set(Job.Research, "starting");
            return true;
        }
        string turn = strict ? ResearchPlan.NextUp(own, Stands) : null;
        string then = turn != null ? $", next: {ResearchCatalog.Name(turn)}" : runs > 0 && more > 0 ? $", {more} more to do" : more > 0 ? $", {more} not available yet" : runs > 0 ? "" : $", {list.Count} known";
        Status.Set(Job.Research, saves ?? (waits != null ? $"waiting, {waits}" : (runs > 0 ? "researching" : "on") + then));
        return false;
    }

    // Finished buildings of the player that research. Listed by the structure table, as Convergence does.
    static IEnumerable<(int Entity, List<ResearchOptionActor> Options)> Buildings(BattleView bv, Func<int, bool> mine)
    {
        var structs = bv.StructureSystemActor; var rs = bv.ResearchSystemActor;
        var all = new List<(int, List<ResearchOptionActor>)>();
        foreach (var kv in structs._entityIdToStructureActorId)
        {
            int e = kv.Key;
            if (!mine(e) || !rs.TryGetResearchOptionsActor(e, out var ra) || ra?.ResearchOptions == null) continue;
            if (!structs.IsStructure(e, out var sid) || structs.GetStructureActor(sid).CurrentPhase != StructurePhase.FinishedStructure) continue;
            var options = new List<ResearchOptionActor>();
            foreach (var o in ra.ResearchOptions) if (o is { Initialized: true }) options.Add(o);
            all.Add((e, options));
        }
        return all;
    }

    // The same conditions that light up the game's own button.
    static bool Ready(ResearchOptionActor o)
        => o.Status == ResearchOptionModel.ResearchOptionStatus.Visible && o.IsAvailable && !o.IsResearched && !o.IsOtherResearching
        && o.GlobalConditionsActor is null or { AllValid: true } && o.LocalConditionsActor is null or { AllValid: true };

    static void Confirm(int now, Dictionary<string, (int Building, bool Done)> seen, Func<int, bool> mine)
    {
        if (pending == null) return;
        var o = pending;
        if (seen.TryGetValue(o.Topic, out var s) && (s.Building >= 0 || s.Done))
        {
            pending = null; refused.Remove(o.Topic);
            Plugin.L.LogInfo($"researching {o.Topic} (entity {o.Entity}), {o.Cost}");
            return;
        }
        if (!mine(o.Entity)) { pending = null; return; }
        if (now - o.Tick < ConfirmTicks) return;
        pending = null;
        refused.TryGetValue(o.Topic, out var r);
        refused[o.Topic] = (r.N + 1, now + RetryTicks * (r.N + 1));
        bool stop = r.N + 1 >= MaxRefusals;
        if (stop) topics.Leave(o.Topic);
        Plugin.L.LogInfo($"refused research {o.Topic} (entity {o.Entity}), attempt {r.N + 1}, {o.Cost}{(stop ? "; left alone for this battle" : "")}");
    }

    // The player used a research button, by mouse or key.
    internal static void Clicked(Game g, ResearchOptionActor o)
    {
        var bv = g.BattleView;
        if (bv == null || o == null || o.BattleSlotId != bv.LocalPlayerBattleSlotId || string.IsNullOrEmpty(o.Identifier)) return;
        bool cancels = o.QueuePosition >= 0;
        topics.Clicked(o.Identifier, cancels);
        if (cancels) Learnt.NoResearch(o.Identifier);
    }
}

// The HUD sends its own command and never calls Game.StartResearch, so the button itself is what is watched.
// Before it runs, because the topic's state then still says whether the click starts or cancels it.
[HarmonyPatch(typeof(ResearchItemViewModel), nameof(ResearchItemViewModel.Execute))]
static class ResearchClicked
{
    static void Prefix(ResearchItemViewModel __instance)
    {
        if (!Plugin.On || Status.Battle == null) return;
        try { Researching.Clicked(Status.Battle, __instance.ResearchOptionActor); }
        catch (Exception e) { Diag.Once("research-click", $"could not read a research click: {e.GetType().Name}: {e.Message}"); }
    }
}
