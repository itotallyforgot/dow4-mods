// Autocast and reinforcement: both are the same switch in the game, the "auto" state of an ability.
// New units and newly gained abilities are switched on once. Abilities that cost resources, which is how
// the game reinforces, are switched off while the bank is at the reserve and on again above it.
// Whatever the player switches is left as the player wants it, and can be learnt for the unit type.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using KingArt.BattleLib;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Actors;
using KingArt.BattleLib.Control;
using KingArt.BattleLib.Control.Actions;
using KingArt.BattleLib.Control.Commands;
using KingArt.BattleLib.Resources;
using KingArt.Data;
using KingArt.GameLib;

namespace AggressiveAutomations;

static class Abilities
{
    sealed class State { public AbilityState Rule; public AbilityType Type; public int Seen, Number; }

    static readonly Dictionary<(int Entity, string Ability), State> states = new();
    static readonly Dictionary<string, bool> canAuto = new();
    static readonly Dictionary<string, HashSet<int>> paidWith = new();      // ability -> resources it has asked for
    static readonly Dictionary<int, float> dearest = new();                 // resource -> highest single price seen
    static readonly Dictionary<int, bool> paused = new();                   // resource -> paid abilities are off
    static readonly Dictionary<(int Entity, string Ability), (int Due, bool Learn)> clicks = new();
    static Il2CppSystem.Collections.Generic.List<IAbilityActor> list;
    static int nextScan, stamp, now;
    static bool loaded;                                                     // this battle came from a save
    static bool reinforced;                                                 // Auto-reinforce was on in this battle

    const int ScanTicks = 30, LearnTicks = 30, LoadedTicks = 300, MaxOrders = 20;

    internal static void Reset()
    {
        states.Clear(); Sent.Clear(); paused.Clear(); clicks.Clear(); dearest.Clear(); paidWith.Clear();
        nextScan = stamp = 0; list = null; loaded = reinforced = false;
    }

    static bool IsReinforcement(string ability) => ability.Contains("reinforcement", StringComparison.OrdinalIgnoreCase);
    static bool Managed(string ability, AbilityType type) => IsReinforcement(ability) ? Plugin.Reinforce.Value || Stopped
        : Plugin.AutoCast.Value && (!Plugin.Kinds.TryGetValue(type, out var kind) || kind.Value);

    // Auto-reinforce switched off during the battle: squads stop, as at the reserve, and go on when it is
    // switched on again. Never on in this battle: they are not touched.
    static bool Stopped => reinforced && !Plugin.Reinforce.Value;

    // The bank rule for spending the game does by itself. Runs at Reinforce's place in the order, so it
    // sees the claims of the jobs ahead of it.
    internal static void Watch(Purse purse)
    {
        if (Others.Abilities != null) return;
        string why = null;
        foreach (var (r, price) in dearest)
        {
            paused.TryGetValue(r, out var was);
            float free = purse.Free(r);
            bool stop = paused[r] = BankRules.Paused(was, free, Math.Clamp(price, 5f, 50f), purse.Floor(r) > 0f);
            if (stop != was) { nextScan = 0; if (Plugin.Verbose.Value) Plugin.L.LogInfo($"paid abilities {(stop ? "pause" : "resume")}: {free:0} {(ResourceType)r} free"); }
            if (stop) why ??= purse.Claimed(r) > 0f ? $"paused, another job is saving {(ResourceType)r}" : $"paused, keeping {purse.Floor(r):0} {(ResourceType)r}";
        }
        Status.Set(Job.Reinforce, !Plugin.Reinforce.Value ? "off" : why ?? "on");
    }

    static bool BankSaysNo(string ability)
        => paidWith.TryGetValue(ability, out var rs) && rs.Any(r => paused.TryGetValue(r, out var p) && p);

    internal static void Scan(BattleView bv, Game g)
    {
        if (Others.Abilities != null) { Status.Set(Job.AutoCast, Others.Abilities); Status.Set(Job.Reinforce, Others.Abilities); return; }
        now = bv.CurrentTick;
        if (Plugin.Reinforce.Value) reinforced = true;
        if (now < nextScan) return;
        if (++stamp == 1) loaded = now > LoadedTicks;
        int orders = 0;
        nextScan = now; // stays if this throws, so the next pass tries again and failures count in a row
        int next = now + ScanTicks;
        Each(bv, (entity, unit, a) =>
        {
            string id = a.Identifier;
            var key = (entity, id);
            Price(a, id);
            bool on = a.IsAutoExecuting(), bankNo = BankSaysNo(id) || Stopped && IsReinforcement(id);
            int number = (int)a.AbilityId;
            if (!states.TryGetValue(key, out var s))
                states[key] = s = new State { Type = a.AbilityType, Number = number, Rule = new AbilityState(on, Learnt.Memory.IsOff(unit, id), loaded && stamp == 1 && !Plugin.IntoSaves.Value) };
            else if (s.Number != number)
            {
                s.Number = number; s.Rule = AbilityState.Again(s.Rule, on, Learnt.Memory.IsOff(unit, id));
                if (Plugin.Verbose.Value) Plugin.L.LogInfo($"{id} (entity {entity}) was given anew");
            }
            s.Seen = stamp;

            if (clicks.TryGetValue(key, out var click))
            {
                if (now < click.Due) return; // it may not have landed yet
                clicks.Remove(key);
                s.Rule.Clicked(on, bankNo);
                if (click.Learn) Learnt.Ability(unit, id, on);
            }
            bool gaveUp = s.Rule.GaveUp;
            var want = s.Rule.Step(on, now, Managed(id, s.Type), bankNo);
            if (s.Rule.GaveUp && !gaveUp && Diag.Fresh("refuse-" + id)) Plugin.L.LogInfo($"{id} on {unit} does not stay {(on ? "off" : "on")}; left alone");
            if (want is not { } w) return;
            if (orders >= MaxOrders) { next = now + 5; return; } // the rest next time
            orders++;
            Order(g, entity, id, s, w);
        });
        nextScan = next;
        // Only when the unit is gone or no longer the player's: one failed read must not forget a choice.
        foreach (var gone in states.Where(s => s.Value.Seen != stamp).Select(s => s.Key).ToList())
            if (!bv.EntitySystemActor.TryGetActor(gone.Entity, out var left) || left.BattleSlotId != bv.LocalPlayerBattleSlotId) states.Remove(gone);
        foreach (var gone in clicks.Where(c => now > c.Value.Due + 150).Select(c => c.Key).ToList()) clicks.Remove(gone);
        Status.Set(Job.AutoCast, Plugin.AutoCast.Value ? "on" : "off");
        if (Diag.Every("abilities", 20)) Plugin.L.LogInfo($"abilities: {states.Count} on your side, {states.Values.Count(s => s.Rule.Last)} automatic, {states.Values.Count(s => s.Rule.Paused)} paused, {states.Values.Count(s => s.Rule.Hands)} left to you ({string.Join(", ", states.Values.GroupBy(s => s.Type).Select(k => $"{k.Key} {k.Count(s => s.Rule.Last)}/{k.Count()}"))})");
    }

    static void Order(Game g, int entity, string id, State s, bool want)
    {
        if (Plugin.ProbeOnly.Value) { if (Diag.Fresh($"probe-{entity}-{id}-{want}")) Plugin.L.LogInfo($"probe: would switch {id} (entity {entity}) {(want ? "on" : "off")}"); return; }
        Switch(g, want, s.Type, id, entity);
        s.Rule.Sent(want, now);
        if (Plugin.Verbose.Value) Plugin.L.LogInfo($"switching {id} (entity {entity}) {(want ? "on" : "off")}");
    }

    internal static readonly Marks Sent = new(); // our switches the simulation has not run yet

    static void Switch(Game g, bool on, AbilityType type, string id, int entity)
    {
        Sent.Put(on, id, entity);
        Orders.Send(() => g.ToggleAutoAbility(on, type, id, entity, false));
    }

    // Every ability of the player's own units and structures that the game allows on auto.
    // One that fails is skipped; only when all of them fail does the job count as failed.
    static void Each(BattleView bv, Action<int, string, IAbilityActor> run)
    {
        var me = bv.LocalPlayerBattleSlotId; var ents = bv.EntitySystemActor; var abilities = bv.AbilitySystemActor;
        var ids = new List<int>();
        var units = bv.UnitSystemActor.GetAllUnitEntityIDs();
        for (int i = 0; i < units.Count; i++) ids.Add(units[i]);
        foreach (var kv in bv.StructureSystemActor._entityIdToStructureActorId) ids.Add(kv.Key);
        list ??= new Il2CppSystem.Collections.Generic.List<IAbilityActor>();
        int done = 0; Exception failed = null;
        foreach (int e in ids)
        {
            try
            {
                if (!ents.TryGetActor(e, out var info) || info.BattleSlotId != me) continue;
                string unit = info.Identifier;
                list.Clear();
                abilities.GetAbilities(e, list);
                for (int i = 0; i < list.Count; i++)
                {
                    var a = list[i];
                    if (a == null) continue;
                    string id = a.Identifier;
                    if (string.IsNullOrEmpty(id) || a.AbilityType is AbilityType.None or AbilityType.Retreat || !CanAuto(id, a.AbilityType) || Filter.LeaveAlone(id)) continue;
                    run(e, unit, a);
                }
                done++;
            }
            catch (Exception x) { failed = x; Diag.Once("ability-" + x.GetType().Name, $"an ability of entity {e} was skipped: {x}"); }
        }
        if (failed != null && done == 0) throw new InvalidOperationException("no unit's abilities could be read", failed);
    }

    // The field the game's own switch looks at. Without it the game refuses auto, whoever asks.
    static bool CanAuto(string id, AbilityType type)
    {
        if (canAuto.TryGetValue(id, out var can)) return can;
        if (AbstractAbilityData.TryGetData(id, out var data) && data != null)
        {
            can = data.CanAutoExecute;
            try { if (data.GetSimulationData() is { } sim) can = !string.IsNullOrWhiteSpace(sim.AutoAbilityInfoIdentifier); }
            catch (Exception e) { Diag.Once("canauto", $"{id}: using the menu's answer on auto-cast: {e.GetType().Name}: {e.Message}"); }
        }
        if (!can) Plugin.L.LogInfo($"{id} ({type}): the game has no auto-cast for it");
        return canAuto[id] = can;
    }

    static void Price(IAbilityActor a, string id)
    {
        foreach (var (r, amount) in Bank.Cost(a.ResourceCost))
        {
            if (amount <= 0f) continue;
            if (!paidWith.TryGetValue(id, out var rs)) paidWith[id] = rs = new HashSet<int>();
            if (rs.Add(r) && Diag.Fresh($"paid-{id}-{r}")) Plugin.L.LogInfo($"{id} costs {amount:0.#} {(ResourceType)r}: it follows the reserve");
            if (!dearest.TryGetValue(r, out var top) || amount > top) dearest[r] = amount;
        }
    }

    // A click is read a second later from what the ability then is, not from what was clicked. While the mod
    // is off it still counts for that unit, but teaches nothing.
    internal static void Clicked(Game g, int entity, string ability)
    {
        if (string.IsNullOrEmpty(ability) || g.BattleView is not { } bv) return;
        clicks[(entity, ability)] = (bv.CurrentTick + LearnTicks, Plugin.On);
        if (Plugin.Verbose.Value) Plugin.L.LogInfo($"you switched {ability} (entity {entity})");
    }

    // Automations switched off, or this job failed: give back what the bank rule had paused.
    internal static void Release(BattleView bv, Game g)
    {
        now = bv.CurrentTick; nextScan = 0;
        paused.Clear();
        int n = 0;
        foreach (var ((entity, id), s) in states)
        {
            if (Stopped && IsReinforcement(id)) continue; // off because the player said so, not the bank
            if (!s.Rule.Release(now) || Plugin.ProbeOnly.Value) continue;
            Switch(g, true, s.Type, id, entity);
            n++;
        }
        if (n > 0) Plugin.L.LogInfo($"switched {n} paused abilities back on");
    }
}

// The HUD's autocast clicks. Runs on the main thread, after the game has queued its command.
[HarmonyPatch(typeof(Game), nameof(Game.ToggleAutoAbility))]
static class AbilityClicked
{
    static void Postfix(Game __instance, string identifier, int ownerEntityId)
    {
        if (Orders.Ours || Status.Battle == null) return;
        try { Abilities.Clicked(__instance, ownerEntityId, identifier); }
        catch (Exception e) { Diag.Once("click-fail", $"could not read an autocast click: {e.GetType().Name}: {e.Message}"); }
    }
}

// The game's command takes the unit it is given only as an example: it switches the ability on every unit
// the player has selected, and on none when nothing is selected. For our own orders this puts in the same
// action with just our unit. Runs on the simulation's side; our orders exist in single player only.
[HarmonyPatch(typeof(ToggleAutoAbilityCommandExecutor), nameof(ToggleAutoAbilityCommandExecutor.Execute))]
static class SwitchOneUnit
{
    static bool told;

    static bool Prefix(ToggleAutoAbilityCommand command)
    {
        bool ours = false;
        try
        {
            bool on = command.Toggle; string id = command.Identifier; int entity = command.OwnerEntityId;
            ours = Abilities.Sent.Take(on, id, entity);
            if (!ours) return true;
            var only = new Il2CppSystem.Collections.Generic.List<int>();
            only.Add(entity);
            Battle.Actions.Add(new ToggleAbilitiesAutoExecuteAction(only, on, command.Type, id, entity, false).Cast<IAction>());
        }
        catch (Exception e)
        {
            if (!told) { told = true; Plugin.L.LogError($"could not switch one unit's ability: {e}"); }
        }
        return !ours; // never let one of ours fall through to the player's selection
    }
}
