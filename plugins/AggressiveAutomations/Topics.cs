// What one battle knows about each research topic: which ones the player started, and which ones the mod
// leaves alone. No Unity, BepInEx or game types, so the checks project can run it.
using System;
using System.Collections.Generic;

namespace AggressiveAutomations;

sealed class Topics
{
    readonly HashSet<string> clicked = new(StringComparer.Ordinal);          // the player asked for it, not seen running yet
    readonly Dictionary<string, int> running = new(StringComparer.Ordinal);  // topic -> the building it runs in
    readonly HashSet<string> left = new(StringComparer.Ordinal);             // cancelled in this battle

    internal bool AnyClicked => clicked.Count > 0;
    internal bool Left(string topic) => left.Contains(topic);

    // A click on the research button: on a topic that runs or waits in the queue it cancels, else it starts.
    internal void Clicked(string topic, bool cancels)
    {
        if (cancels) { clicked.Remove(topic); left.Add(topic); }
        else clicked.Add(topic);
    }

    // The mod was refused too often.
    internal void Leave(string topic) => left.Add(topic);

    // The player switched it on in the list.
    internal void Allow(string topic) => left.Remove(topic);

    // What the battle shows now. building: where it runs or waits, below zero when nowhere. True when this is a
    // start the player asked for, so a click the game refused teaches nothing.
    internal bool Seen(string topic, int building, bool done, Func<int, bool> stands)
    {
        if (building >= 0 || done)
        {
            if (done) running.Remove(topic); else running[topic] = building;
            if (!clicked.Remove(topic)) return false;
            left.Remove(topic);
            return true;
        }
        // Gone without being finished: cancelled, unless its building was lost.
        if (running.Remove(topic, out int where) && stands(where)) left.Add(topic);
        return false;
    }
}
