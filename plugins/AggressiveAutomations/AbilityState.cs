// One ability of one unit: what the mod wants, what the player did, what is still on its way.
// No game types, so the checks project can run every sequence.
using System.Collections.Generic;

namespace AggressiveAutomations;

sealed class AbilityState
{
    internal const int AnswerTicks = 60, MaxTries = 3;

    internal bool Base;           // what it should be when the bank allows it
    internal bool Last;           // what it was when last looked at
    internal bool Paused;         // off because of the bank
    internal bool Hands;          // the player decided: hands off
    internal bool GaveUp;         // the game would not keep it
    bool? wanted;                 // an order is on its way
    int due, tries;

    // learntOff: the player switched this off for the unit type before. That counts for new units only;
    // one that was already there when a save was loaded keeps what it has.
    internal AbilityState(bool on, bool learntOff, bool alreadyThere) { Last = on; Base = !learntOff || (alreadyThere && on); }

    // The game took the ability away and gave it anew, as an upgrade can. It starts switched off, which is
    // not the player's doing. What the player had switched off stays off.
    internal static AbilityState Again(AbilityState old, bool on, bool learntOff)
    {
        var s = new AbilityState(on, learntOff, alreadyThere: false);
        if (old.Hands && !old.Last && !old.GaveUp) { s.Base = old.Base; s.Hands = true; }
        return s;
    }

    // The player's click has landed: what it is now is what the player wants. On while the bank says no
    // also means hands off, or the next pass would switch it off again.
    internal void Clicked(bool on, bool bankSaysNo)
    {
        wanted = null; tries = 0; GaveUp = false; Paused = false;
        Hands = !on || bankSaysNo;
        Last = on;
        if (on) Base = true;
    }

    // What to order now, or null. Call Sent once the order is placed.
    internal bool? Step(bool on, int now, bool managed, bool bankSaysNo)
    {
        if (wanted is { } w)
        {
            if (on == w) { wanted = null; tries = 0; Last = on; }
            else if (now < due) return null;
            else if (now > due + AnswerTicks) Clicked(on, false); // the mod was off meanwhile: the player changed it since
            else if (++tries >= MaxTries) { wanted = null; Hands = GaveUp = true; Last = on; return null; }
            else wanted = null; // ask again below
        }
        else if (on != Last)
        {
            // Not our order and no click seen: a group order or a mission script. Same meaning as a click.
            Clicked(on, Paused);
        }
        if (Hands) return null;
        if (!managed && !Paused) { Last = on; return null; } // switched off in the menu: leave it as it is
        bool pause = managed && Base && bankSaysNo, want = Base && !pause;
        if (on != want) return want;
        Paused = pause; Last = on;
        return null;
    }

    internal void Sent(bool want, int now) { wanted = want; due = now + AnswerTicks; Paused = !want && Base; }

    // The mod is switched off. True when the ability must be given back, also if the order that pauses it
    // has not landed yet. What the player decided is kept for when the mod is switched on again.
    internal bool Release(int now)
    {
        bool back = Paused && !Hands;
        Paused = false; wanted = null; tries = 0;
        if (back) Sent(true, now);
        return back;
    }
}

// Orders on their way, so they can be told from the player's when they arrive. Written on the main
// thread, read on the simulation's.
sealed class Marks
{
    readonly Dictionary<(bool On, string Ability, int Entity), int> waiting = new();

    internal void Put(bool on, string ability, int entity)
    {
        lock (waiting) { waiting.TryGetValue((on, ability, entity), out int n); waiting[(on, ability, entity)] = n + 1; }
    }

    internal bool Take(bool on, string ability, int entity)
    {
        lock (waiting)
        {
            if (!waiting.TryGetValue((on, ability, entity), out int n)) return false;
            if (n > 1) waiting[(on, ability, entity)] = n - 1; else waiting.Remove((on, ability, entity));
            return true;
        }
    }

    internal void Clear() { lock (waiting) waiting.Clear(); }
}
