// The research list: which rows the screen shows, and which topic may start next. No Unity, BepInEx or game
// types, so the checks project can run it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace AggressiveAutomations;

// NotHere: nothing to wait for. No building of the player offers it, the mission keeps it shut, it was cancelled
// in this battle, or it needs another topic first. Waits: on offer, but not available yet.
enum Stand { NotHere, Waits, Ready, Started }

static class ResearchPlan
{
    // The topics that may start now, best first. Strict: only the one whose turn it is, so one that still
    // waits holds up the ones behind it.
    internal static IEnumerable<string> Next(IEnumerable<string> list, Func<string, Stand> stand, bool strict)
    {
        if (!strict) return list.Where(t => stand(t) == Stand.Ready);
        var turn = NextUp(list, stand);
        return turn != null && stand(turn) == Stand.Ready ? new[] { turn } : Array.Empty<string>();
    }

    // The free ones the player did not name come after the list. Strict holds them back until nothing on the list
    // is left to wait for, but among themselves they have no order to keep.
    internal static IEnumerable<string> Next(IReadOnlyCollection<string> own, IEnumerable<string> all, Func<string, Stand> stand, bool strict)
    {
        var first = Next(own, stand, strict);
        return strict && NextUp(own, stand) != null ? first : first.Concat(Next(all.Where(t => !own.Contains(t)), stand, false));
    }

    // The first one that is not started and not out of reach. Null when there is none.
    internal static string NextUp(IEnumerable<string> list, Func<string, Stand> stand)
        => list.FirstOrDefault(t => stand(t) is Stand.Waits or Stand.Ready);

    // What to research, in order: the topics that are on in the player's list, then the free ones it does not name.
    internal static List<string> Wanted(IReadOnlyList<(string Topic, bool On)> list, IEnumerable<string> offered, Func<string, bool> free)
        => Rows(list, offered, _ => true, free).Where(r => r.On).Select(r => r.Topic).ToList();

    // The player's own list in its order, then everything else on offer. Of that only the free topics are on.
    internal static List<(string Topic, bool On, bool Listed)> Rows(IReadOnlyList<(string Topic, bool On)> list, IEnumerable<string> offered, Func<string, bool> mine, Func<string, bool> free)
    {
        var known = new HashSet<string>(list.Select(r => r.Topic), StringComparer.Ordinal);
        return list.Where(r => mine(r.Topic)).Select(r => (r.Topic, r.On, true))
            .Concat(offered.Where(known.Add).Select(t => (t, free(t), false)).OrderByDescending(r => r.Item2)).ToList();
    }
}

static class Layout
{
    const float Gap = 4;

    // Upper edge of a panel that hangs under the strips: moved up when it would leave the screen.
    internal static float Top(float below, float height, float screen) => MathF.Max(Gap, MathF.Min(below, screen - height - Gap));
}
