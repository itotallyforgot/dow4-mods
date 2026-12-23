// The shared bank: who may spend what. No Unity, BepInEx or game types, so the checks project can run it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace AggressiveAutomations;

enum Part { Economy, Reinforce, Upgrades, Research }
// Whose reserve: the global one, which no job may go under, or a job's own.
enum Keeper { All, Economy, Convergences, Reinforce, Upgrades, Research }
enum SpendOrder { EconomyFirst, ArmyFirst, TakeTurns }

static class BankRules
{
    static readonly Part[] Turns = { Part.Economy, Part.Reinforce, Part.Upgrades, Part.Research };

    // Who may spend first this pass. Take turns starts behind the part that bought last.
    internal static Part[] Order(SpendOrder order, Part lastBuyer)
    {
        if (order == SpendOrder.ArmyFirst) return new[] { Part.Reinforce, Part.Upgrades, Part.Research, Part.Economy };
        if (order == SpendOrder.EconomyFirst) return (Part[])Turns.Clone();
        int at = Array.IndexOf(Turns, lastBuyer) + 1;
        var next = new Part[Turns.Length];
        for (int i = 0; i < next.Length; i++) next[i] = Turns[(at + i) % Turns.Length];
        return next;
    }

    // Whether spending the game does by itself (reinforcement) is paused. It starts again only a full gap
    // above where it stopped, so it does not flicker at the line. With a reserve (kept) it stops while one more
    // purchase still fits, because the game asks nobody before it pays.
    internal static bool Paused(bool paused, float free, float gap, bool kept)
    {
        float line = kept ? gap : 0f;
        return free < (paused ? line + gap : line);
    }

    // Least gain per Convergence as a share of new ground. A Convergence earns by new ground, so once the
    // best rate on this map is known the gain says how much ground a spot needs. The stricter rule wins.
    internal static float LeastGround(float minShare, float leastGain, float bestRate)
        => bestRate > 0f ? Math.Max(minShare, Math.Min(1f, leastGain / bestRate)) : minShare;
}

// Orders whose price may not have left the bank yet. Until it has, the price is kept back, so the next pass
// does not spend the same money again. The bank itself tells: it has dropped by about the price.
sealed class InFlight
{
    const int MaxTicks = 45;
    readonly List<(int Tick, int Resource, float Amount, float Before)> orders = new();

    internal void Clear() => orders.Clear();

    internal void Add(int tick, IEnumerable<(int Resource, float Amount)> cost, Func<int, float> have)
    {
        foreach (var (r, amount) in cost)
        {
            if (amount <= 0f) continue;
            float before = have(r);
            foreach (var o in orders) if (o.Resource == r) before -= o.Amount; // those will be charged first
            orders.Add((tick, r, amount, before));
        }
    }

    internal void Claim(int now, Purse purse, Func<int, float> have)
    {
        orders.RemoveAll(o => now - o.Tick > MaxTicks || have(o.Resource) <= o.Before - o.Amount * 0.8f);
        foreach (var o in orders) purse.Claim(new[] { (o.Resource, o.Amount) });
    }
}

// Take turns: the part that bought last waits behind the others, but not forever. Reinforcement never
// counts as a buyer, and unit upgrades and research may have nothing to buy for a whole battle.
sealed class Turn
{
    const int Expires = 300, ExpiresSaving = 1800; // longer while upgrades or research are saving for something
    int since;
    internal Part LastBuyer { get; private set; } = Part.Research;

    internal void Bought(Part part, int now) { LastBuyer = part; since = now; }
    internal Part Now(int now, bool saving) { if (now - since > (saving ? ExpiresSaving : Expires)) Bought(Part.Research, now); return LastBuyer; }
}

// One pass over the bank: what is there, minus the reserve, minus what parts ahead are saving for.
sealed class Purse
{
    readonly Func<int, float> have;
    readonly Func<Keeper, int, float> reserve;
    Keeper who = Keeper.All;
    readonly Dictionary<int, float> claimed = new();

    internal Purse(Func<int, float> have, Func<Keeper, int, float> reserve) { this.have = have; this.reserve = reserve; }

    // The job that asks from now on.
    internal Purse With(Keeper job) { who = job; return this; }

    // What this job must leave in the bank: the higher of the global reserve and its own.
    internal float Floor(int resource) => Math.Max(reserve(Keeper.All, resource), reserve(who, resource));

    internal float Claimed(int resource) => claimed.TryGetValue(resource, out var c) ? c : 0f;

    // What a part may spend now. Below zero when the bank is under the reserve and the claims.
    internal float Free(int resource) => have(resource) - Floor(resource) - Claimed(resource);

    // Null when the cost fits, else the first resource it does not fit in.
    internal (int Resource, float Need, float Has)? Missing(IEnumerable<(int Resource, float Amount)> cost)
    {
        foreach (var (r, amount) in cost)
            if (amount > 0f && Free(r) < amount) return (r, amount + Floor(r) + Claimed(r), have(r));
        return null;
    }

    // Saves for a price. False when only the job's own, higher reserve is in the way: then it buys from what is
    // left over, and holding the price back would take it from the others for nothing. Holds back only the
    // resources the price is short of: a price waiting for Power leaves its Requisition to a buy that costs
    // only Requisition.
    internal bool Save(IReadOnlyCollection<(int Resource, float Amount)> cost)
    {
        foreach (var (r, amount) in cost)
            if (amount > 0f && Floor(r) > reserve(Keeper.All, r) && Free(r) < amount) return false;
        Claim(cost.Where(c => c.Amount > 0f && Free(c.Resource) < c.Amount).ToList());
        return true;
    }

    // Keeps this much for the part that asked. Parts later in the order no longer see it.
    internal void Claim(IEnumerable<(int Resource, float Amount)> cost)
    {
        foreach (var (r, amount) in cost) if (amount > 0f) claimed[r] = Claimed(r) + amount;
    }
}
