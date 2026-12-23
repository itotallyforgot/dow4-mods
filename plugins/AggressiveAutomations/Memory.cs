// What the mod has learnt from the player: per unit type the upgrade picked for each slot, the squad-size
// upgrades to leave and the abilities switched off; the building upgrades switched on or off; and the research
// list: topics in their order, each on or off. Plain text, one fact per line, tab separated. No Unity, BepInEx or game types.
using System;
using System.Collections.Generic;
using System.Linq;

namespace AggressiveAutomations;

sealed class Memory
{
    readonly SortedDictionary<string, string> upgrades = new(StringComparer.Ordinal); // unit TAB slot -> option
    readonly SortedSet<string> skips = new(StringComparer.Ordinal);                   // unit TAB squad-size option it goes without
    readonly SortedDictionary<string, bool> buildings = new(StringComparer.Ordinal);  // building option -> bought by itself
    readonly SortedSet<string> off = new(StringComparer.Ordinal);                     // unit TAB ability
    readonly List<(string Topic, bool On)> research = new();

    internal int Upgrades => upgrades.Count;
    internal int BuildingsOn => buildings.Count(b => b.Value);
    internal bool AnyBuildingOn(Func<string, bool> which) => buildings.Any(b => b.Value && which(b.Key));
    internal int AbilitiesOff => off.Count;
    internal IReadOnlyList<string> Research => research.Where(r => r.On).Select(r => r.Topic).ToList();
    internal IReadOnlyList<(string Topic, bool On)> ResearchList => research;

    internal string Upgrade(string unit, string slot) => upgrades.TryGetValue(unit + "\t" + slot, out var o) ? o : null;

    // Both setters say whether anything changed, so the caller saves only then.
    internal bool SetUpgrade(string unit, string slot, string option)
    {
        if (!Clean(unit) || !Clean(slot) || !Clean(option)) return false;
        bool wasSkipped = skips.Remove(unit + "\t" + option);
        if (Upgrade(unit, slot) == option) return wasSkipped;
        upgrades[unit + "\t" + slot] = option;
        return true;
    }

    internal bool ForgetUpgrade(string unit, string slot) => upgrades.Remove(unit + "\t" + slot);

    internal bool Skipped(string unit, string option) => skips.Contains(unit + "\t" + option);
    internal bool Skip(string unit, string option) => Clean(unit) && Clean(option) && skips.Add(unit + "\t" + option);

    // Null: the player has not said, so the settings decide.
    internal bool? Building(string option) => option != null && buildings.TryGetValue(option, out var on) ? on : null;

    internal bool SetBuilding(string option, bool? on)
    {
        if (!Clean(option) || Building(option) == on) return false;
        if (on is { } wanted) buildings[option] = wanted; else buildings.Remove(option);
        return true;
    }

    internal bool IsOff(string unit, string ability) => off.Contains(unit + "\t" + ability);

    internal bool SetAbility(string unit, string ability, bool on)
        => Clean(unit) && Clean(ability) && (on ? off.Remove(unit + "\t" + ability) : off.Add(unit + "\t" + ability));

    // addOff: a topic that is not on the list gets on it switched off, so that it is not started for being free.
    internal bool SetResearch(string topic, bool wanted, bool addOff = false)
    {
        int at = research.FindIndex(r => r.Topic == topic);
        if (at >= 0 ? research[at].On == wanted : !wanted && !addOff || !Clean(topic)) return false;
        if (at >= 0) research[at] = (topic, wanted); else research.Add((topic, wanted)); // off keeps its place
        return true;
    }

    // Moves a topic past as many others of its faction as by says, up when below zero. The list holds every faction.
    internal bool MoveResearch(string topic, int by, Func<string, bool> sameFaction)
    {
        int at = research.FindIndex(r => r.Topic == topic), to = at;
        if (at < 0) return false;
        int step = Math.Sign(by);
        for (int i = at + step; by != 0 && i >= 0 && i < research.Count; i += step)
            if (sameFaction(research[i].Topic)) { to = i; by -= step; }
        if (to == at) return false;
        var moved = research[at];
        research.RemoveAt(at);
        research.Insert(to, moved);
        return true;
    }

    internal void Clear() { upgrades.Clear(); skips.Clear(); buildings.Clear(); off.Clear(); research.Clear(); }

    static bool Clean(string s) => !string.IsNullOrWhiteSpace(s) && s.IndexOfAny(new[] { '\t', '\n', '\r' }) < 0;

    internal string Write() => string.Concat(
        upgrades.Select(u => $"upgrade\t{u.Key}\t{u.Value}\n").Concat(skips.Select(s => $"skip\t{s}\n"))
            .Concat(buildings.Select(b => $"building\t{b.Key}\t{(b.Value ? "on" : "off")}\n")).Concat(off.Select(a => $"off\t{a}\n"))
            .Concat(research.Select(r => $"research\t{r.Topic}{(r.On ? "" : "\toff")}\n")));

    // Lines it does not understand are skipped, so a damaged file loses only those.
    internal static Memory Read(string text)
    {
        var m = new Memory();
        foreach (var line in (text ?? "").Split('\n'))
        {
            var f = line.TrimEnd('\r').Split('\t');
            if (f.Length == 4 && f[0] == "upgrade") m.SetUpgrade(f[1], f[2], f[3]);
            else if (f.Length == 3 && f[0] == "skip") m.Skip(f[1], f[2]);
            else if (f.Length == 3 && f[0] == "building" && f[2] is ("on" or "off")) m.SetBuilding(f[1], f[2] == "on");
            else if (f.Length == 3 && f[0] == "off") m.SetAbility(f[1], f[2], on: false);
            else if (f[0] == "research" && (f.Length == 2 || f.Length == 3 && f[2] == "off"))
            {
                m.SetResearch(f[1], wanted: true);
                if (f.Length == 3) m.SetResearch(f[1], wanted: false);
            }
        }
        return m;
    }
}

// Reads another plugin's BepInEx cfg, to carry Easy Econ's settings over.
static class Ini
{
    internal static Dictionary<string, string> Read(string text)
    {
        var all = new Dictionary<string, string>(StringComparer.Ordinal);
        string section = "";
        foreach (var raw in (text ?? "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            if (line[0] == '[' && line[^1] == ']') { section = line[1..^1]; continue; }
            int eq = line.IndexOf('=');
            if (eq > 0) all[section + "." + line[..eq].Trim()] = line[(eq + 1)..].Trim();
        }
        return all;
    }
}
