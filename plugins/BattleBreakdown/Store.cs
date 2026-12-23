// A report as a file that can be opened again. One line per entry, fields separated by tabs. The first line
// alone is enough for the list of earlier reports. Unknown lines are skipped, so a newer file still opens.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BattleBreakdown;

sealed class Entry
{
    internal string Path, Map, Result;
    internal DateTime Started;
    internal bool LastStand, Done;
    internal int Wave, Kills;
    internal double Score, Seconds, Damage;
    internal string Key => Started.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
}

static class Store
{
    internal const string Extension = ".report";
    const string Mark = "battle-report", Version = "1";
    static readonly CultureInfo C = CultureInfo.InvariantCulture;

    internal static string Write(Report r, Func<string, string> name, Func<string, Kind> kind)
    {
        var b = new StringBuilder();
        void Put(params object[] fields) => b.Append(string.Join("\t", fields.Select(Text))).Append('\n');
        void Line(Line l, params object[] fields) => Put(fields.Concat(new object[] { l.Kills, l.Squads, l.Damage, l.Taken, l.Lost, l.Downs, l.From == double.MaxValue ? -1.0 : l.From }).ToArray());
        var us = r.Ours();
        Put(Mark, Version, r.Started.ToString("yyyy-MM-ddTHH:mm:ss", C), r.LastStand, r.Map, r.Wave, r.Score, r.Seconds, us.Kills, us.Damage, r.Done, r.Result, r.Unclaimed);
        HashSet<string> ids = new(), units = new(); // only units, vehicles and buildings have a class
        foreach (var p in r.Players.Values) { if (p.Commander != null) units.Add(p.Commander); units.UnionWith(p.Units.Keys); units.UnionWith(p.Enemies.Keys); foreach (var k in p.Kills.Keys) { units.Add(k.Unit); ids.Add(k.Cause); units.Add(k.Victim); } }
        ids.UnionWith(units);
        ids.Remove(Report.Other); ids.ExceptWith(Report.Ways.Keys);
        foreach (var id in ids) Put("N", id, name(id), (int)(units.Contains(id) ? kind(id) : Kind.None));
        foreach (var (wave, seconds) in r.WaveSeconds) Put("T", wave, seconds);
        foreach (var p in r.Players.Values)
        {
            Line(p.Total, "P", p.Slot, p.Ours, p.Me, p.Name);
            if (p.Commander != null) Put("H", p.Slot, p.Commander);
            if (p.Colour >= 0) Put("C", p.Slot, p.Colour.ToString("X6", C));
            if (p.Best is { } best) Put("B", p.Slot, p.Fought, best.Dps, best.Wave, best.Unit);
            foreach (var (id, l) in p.Units) Line(l, "U", p.Slot, id);
            foreach (var (id, l) in p.Enemies) Line(l, "E", p.Slot, id);
            foreach (var (wave, l) in p.Waves) Line(l, "W", p.Slot, wave);
            foreach (var (k, l) in p.Kills) Line(l, "K", p.Slot, k.Unit, k.Cause, k.Victim);
        }
        return b.ToString();
    }

    // Null when it is not a report this version can read.
    internal static Entry Head(string line)
    {
        try
        {
            var f = Fields(line);
            if (f.Length < 12 || f[0] != Mark || f[1] != Version) return null;
            return new Entry { Started = DateTime.Parse(f[2], C), LastStand = bool.Parse(f[3]), Map = f[4], Wave = Int(f[5]), Score = Num(f[6]), Seconds = Num(f[7]), Kills = Int(f[8]), Damage = Num(f[9]), Done = bool.Parse(f[10]), Result = f[11] };
        }
        catch (Exception e) when (e is FormatException or OverflowException) { return null; }
    }

    internal static Report Read(string text)
    {
        var lines = text.Split('\n');
        if (Head(lines[0]) is not { } h) return null;
        var r = new Report { Started = h.Started, LastStand = h.LastStand, Map = h.Map, Wave = h.Wave, Score = (float)h.Score, Seconds = h.Seconds, Result = h.Done ? h.Result : "Not finished.", Done = true, Known = new() };
        try
        {
            foreach (var line in lines.Skip(1))
            {
                var f = Fields(line);
                Player P() => r.Of(Int(f[1]));
                switch (f[0])
                {
                    case "N": r.Known[f[1]] = (f[2], Kinds.From(Int(f[3]))); break;
                    case "T": r.WaveSeconds[Int(f[1])] = Num(f[2]); break;
                    case "P": var p = P(); p.Ours = bool.Parse(f[2]); p.Me = bool.Parse(f[3]); p.Name = f[4]; p.Total.Add(Counts(f, 5)); break;
                    case "H": P().Commander = f[2]; break;
                    case "C": P().Colour = int.Parse(f[2], NumberStyles.HexNumber, C); break;
                    case "B": P().Fought = Num(f[2]); P().Best = new Best { Dps = Num(f[3]), Wave = Int(f[4]), Unit = f[5] }; break;
                    case "U": P().Units[f[2]] = Counts(f, 3); break;
                    case "E": P().Enemies[f[2]] = Counts(f, 3); break;
                    case "W": P().Waves[Int(f[2])] = Counts(f, 3); break;
                    case "K": P().Kills[(f[2], f[3], f[4])] = Counts(f, 5); break;
                }
            }
        }
        catch (Exception e) when (e is FormatException or OverflowException or IndexOutOfRangeException) { return null; }
        return r;
    }

    static Line Counts(string[] f, int at)
    {
        double from = Num(f[at + 6]);
        return new Line { Kills = Int(f[at]), Squads = Int(f[at + 1]), Damage = (float)Num(f[at + 2]), Taken = (float)Num(f[at + 3]), Lost = Int(f[at + 4]), Downs = Int(f[at + 5]), From = from < 0 ? double.MaxValue : from };
    }

    static string Text(object o) => o switch
    {
        float f => f.ToString("R", C), double d => d.ToString("R", C), IFormattable n => n.ToString(null, C),
        _ => (o?.ToString() ?? "").Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", ""),
    };

    static string[] Fields(string line) => line.TrimEnd('\r').Split('\t').Select(Plain).ToArray();

    static string Plain(string s)
    {
        if (!s.Contains('\\')) return s;
        var b = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
            if (s[i] != '\\' || i + 1 == s.Length) b.Append(s[i]);
            else { char c = s[++i]; b.Append(c == 't' ? '\t' : c == 'n' ? '\n' : c); }
        return b.ToString();
    }

    static int Int(string s) => int.Parse(s, C);
    static double Num(string s) => double.Parse(s, NumberStyles.Float, C);

    // Through a second file, so a crash while writing cannot spoil the last good one.
    internal static void Save(string path, string text)
    {
        File.WriteAllText(path + ".new", text);
        File.Move(path + ".new", path, true);
    }

    // Newest first. File names start with the date.
    internal static List<Entry> List(string folder, int most = 200)
    {
        var all = new List<Entry>();
        if (!Directory.Exists(folder)) return all;
        foreach (var path in Directory.GetFiles(folder, "*" + Extension).OrderByDescending(Path.GetFileName, StringComparer.Ordinal))
        {
            if (all.Count == most) break;
            string first;
            try { using var f = new StreamReader(path); first = f.ReadLine() ?? ""; }
            catch (IOException) { continue; }
            if (Head(first) is { } e) { e.Path = path; all.Add(e); }
        }
        return all;
    }

    // running: the key of the battle still going on. Its row shows the last save, from the start of the wave.
    internal static Table Table(List<Entry> all, string running = null)
    {
        var t = new Table { Title = "Earlier reports", Heads = new[] { "Battle", "Wave", "Score", "Kills", "Damage", "Time" }, Total = all.Count };
        foreach (var e in all)
            t.Rows.Add(new[] { e.Started.ToString("d MMM yyyy HH:mm", C) + "  " + (e.LastStand ? "Last Stand" : Pretty.Name(e.Map)) + (e.Done ? "" : e.Key == running ? " (this battle)" : " (cut short)"), e.LastStand ? Report.N(e.Wave) : "", e.LastStand ? Report.N(e.Score) : "", Report.N(e.Kills), Report.N(e.Damage), Report.Clock(e.Seconds) });
        return t;
    }
}
