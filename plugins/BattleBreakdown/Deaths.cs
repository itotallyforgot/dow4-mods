// Who really killed a model, and with what. The game's removal message pairs the weapon of the death with whoever hit the
// squad last, which is often another unit or player. The game itself decides a death like this (Unit.ScheduleMemberForDeath):
// the killing hit in the model's own damage record, else the squad's strongest hit of that tick. Both name their attacker,
// so we read the same two, in the same order. The second one lasts for one tick, so it is noted as it comes.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using KingArt.BattleLib;
using KingArt.BattleLib.Combat;
using KingArt.BattleLib.Public.Combat;

namespace BattleBreakdown;

static partial class Collector
{
    sealed record Fate(int By, string Cause);

    static readonly Dictionary<int, HashSet<int>> squads = new(); // the living models of each squad
    static readonly Dictionary<int, DamageModelMember> records = new(); // by model. Still readable after the model is gone.
    static readonly Dictionary<int, DamageMetrics> metrics = new(); // by squad
    static readonly Dictionary<int, (int, IntPtr, IntPtr)> noted = new(); // by squad: the strongest hit we noted last
    static readonly Dictionary<int, Blows> blows = new(); // by squad
    static readonly Dictionary<int, Fate> fates = new(), lastFate = new(); // by model, and that of its latest death by squad
    static readonly List<int> reading = new();
    // What was damaged in this tick, and in the one before: a hit late in a tick becomes the strongest of the next.
    static HashSet<int> hit = new(), before = new();
    static int deathAt, strongestAt, weaponAt, abilityAt, own, strongest, guessed, differ;
    static bool noFates; // for the session

    static void ForgetDeaths()
    {
        squads.Clear(); records.Clear(); metrics.Clear(); noted.Clear(); blows.Clear(); fates.Clear(); lastFate.Clear(); hit.Clear(); before.Clear();
        own = strongest = guessed = differ = 0;
    }

    // A number can be used again for something else.
    static void ForgetDeath(int entity)
    {
        records.Remove(entity); metrics.Remove(entity); noted.Remove(entity); blows.Remove(entity); fates.Remove(entity); lastFate.Remove(entity);
    }

    static int Offset<T>(string name)
    {
        var field = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<T>.NativeClassPtr, name);
        return field != IntPtr.Zero ? (int)IL2CPP.il2cpp_field_get_offset(field) : throw new MissingFieldException(typeof(T).Name, name);
    }

    static void Enlist(int model, int from, int to)
    {
        if (from >= 0 && squads.TryGetValue(from, out var old)) old.Remove(model);
        if (!squads.TryGetValue(to, out var now)) squads[to] = now = new();
        now.Add(model);
    }

    static void ReadHits(BattleView bv)
    {
        foreach (int entity in hit)
        {
            if (!before.Contains(entity)) ReadStrongest(bv, entity);
            if (!squads.TryGetValue(entity, out var models)) continue;
            reading.Clear(); reading.AddRange(models); // meeting a killer can add to a squad
            foreach (int model in reading) ReadFate(bv, model);
        }
        foreach (int entity in before) ReadStrongest(bv, entity);
        (hit, before) = (before, hit);
        hit.Clear();
    }

    static void ReadStrongest(BattleView bv, int entity)
    {
        if (noFates) return;
        try
        {
            if (strongestAt == 0)
            {
                // A field's offset counts the object header, also in a struct, where there is none.
                int head = IntPtr.Size * 2;
                weaponAt = Offset<DamageCause>("_weaponIdentifier") - head;
                abilityAt = Offset<DamageCause>("_sourceAbilityIdentifier") - head;
                strongestAt = Offset<DamageMetrics>("_strongestDamageCause");
            }
            if (!metrics.TryGetValue(entity, out var m) || m.EntityId != entity)
            {
                metrics.Remove(entity);
                var combat = Battle.Instance?._combatSystem;
                if (combat == null || !combat.TryGetDamageMetrics(entity, out m) || m == null) return;
                metrics[entity] = m;
            }
            // Only what differs from the last one is read in full.
            var at = m.Pointer + strongestAt;
            int by = Marshal.ReadInt32(at);
            if (by <= 0) return;
            var now = (by, Marshal.ReadIntPtr(at + weaponAt), Marshal.ReadIntPtr(at + abilityAt));
            if (noted.TryGetValue(entity, out var last) && last == now) return;
            noted[entity] = now;
            var c = m._strongestDamageCause;
            if (!blows.TryGetValue(entity, out var list)) blows[entity] = list = new();
            list.Add(Battle.Instance.CurrentTick, by, c._weaponIdentifier, c._sourceAbilityIdentifier, Cause(c));
            Find(bv, by); // known from now on, even if it dies before its victim is removed
        }
        catch (Exception e) { NoFates(e); }
    }

    // Null while it lives. CombatSystem.TryGetMemberDeathCause looks made for this, but its interop wrapper passes room for
    // a pointer where the game writes a 72 byte struct: calling it corrupts the stack.
    static Fate ReadFate(BattleView bv, int model)
    {
        fates.TryGetValue(model, out var fate);
        if (noFates) return fate;
        try
        {
            if (deathAt == 0) deathAt = Offset<DamageModelMember>("DeathCause");
            if (!records.TryGetValue(model, out var record) || record.EntityId != model)
            {
                records.Remove(model);
                if ((record = Record(model)) == null) return fate;
                records[model] = record;
            }
            // The killer's number comes first in the cause. Reading only that keeps this cheap: most models live.
            int by = Marshal.ReadInt32(record.Pointer + deathAt);
            if (by <= 0 || fate?.By == by) return fate;
            fates[model] = fate = new Fate(by, Cause(record.DeathCause));
            Find(bv, by);
        }
        catch (Exception e) { NoFates(e); }
        return fate;
    }

    static string Cause(DamageCause c) =>
        Report.Cause(c._sourceAbilityIdentifier, c._weaponIdentifier, c._sourceWeaponIdentifier, c._areaEffectIdentifier) ?? Report.Way((int)c._type);

    static void NoFates(Exception e)
    {
        noFates = true;
        Plugin.L.LogWarning($"the exact killer cannot be read, so kills go to whoever hit the squad last: {e.GetType().Name}: {e.Message}");
    }

    static DamageModelMember Record(int model)
    {
        var combat = Battle.Instance?._combatSystem;
        if (combat == null || !combat.TryGetDamageModelMemberId(model, out var id)) return null;
        var pool = combat._damageModelMembers;
        return pool != null && pool.IsActive(id) && pool[id] is { } record && record.EntityId == model ? record : null;
    }

    // The weapon and ability are those of the removal message: they pick the hit when the squad took several since.
    static (Seen By, string Cause)? Killer(BattleView bv, int model, int squad, string weapon, string ability)
    {
        var fate = ReadFate(bv, model);
        int died = !noFates && records.TryGetValue(model, out var record) && record.EntityId == model && record.DeadTick > 0 ? record.DeadTick : int.MaxValue;
        fates.Remove(model); records.Remove(model);
        if (squad >= 0 && squads.TryGetValue(squad, out var models)) models.Remove(model);
        var known = Known(bv, fate);
        if (known != null) own++;
        else if ((known = Known(bv, fate = Strongest(squad, died, weapon, ability))) != null) strongest++;
        if (known != null && squad >= 0) lastFate[squad] = fate;
        return known;
    }

    static Fate Strongest(int squad, int tick, string weapon, string ability) =>
        blows.TryGetValue(squad, out var list) && list.Behind(tick, weapon, ability) is { } b ? new Fate(b.By, b.Cause) : null;

    static (Seen By, string Cause)? Known(BattleView bv, Fate f) => f != null && Find(bv, f.By) is { } by && Has(by.Slot) ? (by, f.Cause) : null;
}
