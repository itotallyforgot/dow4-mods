// The counting and the tables. No game types, so the checks can run it. Entities arrive here already
// resolved to a slot number and an identifier; names are looked up only when a table is drawn.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace BattleBreakdown;

enum View { Players, Units, Abilities, Enemies, Waves, Compare, Earlier }

// One row of counts. What each number means is the same in every table it appears in.
sealed class Line
{
    internal int Kills, Squads;      // enemy models, vehicles and buildings killed; whole enemy squads wiped out
    internal float Damage, Taken;    // to enemies, from enemies
    internal int Lost, Downs;        // own models, vehicles and buildings lost; heroes downed
    internal double From = double.MaxValue; // battle time of the first kill or damage: rates count from there
    internal Recent Recent; // while the battle runs
    internal float WaveDamage; internal int WaveOf = -1; // damage in wave WaveOf, the last one it hit in
    internal double Last;   // damage inside the DPS column's window, filled in when a live table is made

    internal void Active(double now) { if (now < From) From = now; }

    internal void InWave(int wave, float amount) { if (WaveOf != wave) { WaveOf = wave; WaveDamage = 0; } WaveDamage += amount; }

    internal void Add(Line o)
    {
        Kills += o.Kills; Squads += o.Squads; Damage += o.Damage; Taken += o.Taken; Lost += o.Lost; Downs += o.Downs; Last += o.Last;
        Active(o.From);
    }
}

sealed partial class Player
{
    internal readonly int Slot;
    internal string Name;
    internal bool Ours, Me; // Me: the player at this computer
    internal string Commander; // the first hero the game gave this player, as a code
    internal int Colour = -1;  // 0xRRGGBB, the colour the game gives this player's units; -1 when unknown
    internal readonly Line Total = new();
    internal readonly Dictionary<string, Line> Units = new(), Enemies = new();
    internal readonly Dictionary<(string Unit, string Cause, string Victim), Line> Kills = new();
    internal readonly Dictionary<int, Line> Waves = new();
    internal bool Idle => Total is { Kills: 0, Damage: 0, Taken: 0, Lost: 0 };
    internal Player(int slot) { Slot = slot; Name = "Player " + slot; }
    // Name as drawn: without what the font cannot draw, such as emoji. Nothing left reads as You, Ally or Opponent.
    internal string Shown => Readable(Name, Me ? "You" : Ours ? "Ally" : "Opponent");
    internal static Func<char, bool> Drawable; // set by the screen from its font; null draws everything
    internal static string Readable(string name, string none)
    {
        if (Drawable == null || string.IsNullOrEmpty(name)) return name;
        var b = new StringBuilder();
        foreach (char c in name) b.Append(char.IsWhiteSpace(c) ? ' ' : !char.IsSurrogate(c) && Drawable(c) ? c : ' '); // the game's fonts have nothing past U+FFFF
        var s = string.Join(" ", b.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return s.Any(char.IsLetterOrDigit) ? s : none;
    }
}

sealed class Table
{
    internal string Title;
    internal string[] Heads;
    internal readonly List<string[]> Rows = new();
    internal readonly HashSet<int> Groups = new(); // rows that are the total of the rows below them
    internal int Total; // rows of the whole table without any filter
    internal bool Owners; // the second column says whose it is
    internal int Rate = -1, Name = -1; // the DPS column and the name column, whose headings switch what they show
}

sealed partial class Report
{
    internal const string Other = "?"; // the game named no ability or weapon, or the unit is unknown

    internal readonly Dictionary<int, Player> Players = new();
    internal readonly SortedDictionary<int, double> WaveSeconds = new();
    internal DateTime Started = DateTime.Now;
    internal string Map = "", Result = "";
    internal bool LastStand, Done;
    internal double Seconds;
    internal float Score;
    internal int Wave, Unclaimed; // kills of a unit by nobody the game named

    // Of a saved report: what its codes were called and classed when it was saved.
    internal Dictionary<string, (string Name, Kind Kind)> Known;
    internal string NameOf(string id) => Known != null && Known.TryGetValue(id, out var k) ? k.Name : Pretty.Name(id);
    internal Kind KindOf(string id) => Known != null && Known.TryGetValue(id, out var k) ? k.Kind : Kind.None;
    internal string Key => Started.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
    internal string When => Started.ToString("d MMM HH:mm", CultureInfo.InvariantCulture);
    internal int? Mine => Players.Values.FirstOrDefault(p => p.Me)?.Slot;

    internal bool Empty => Players.Values.All(p => p.Total.Kills == 0 && p.Total.Damage == 0 && p.Total.Lost == 0);

    internal Player Of(int slot)
    {
        if (!Players.TryGetValue(slot, out var p)) Players[slot] = p = new Player(slot);
        return p;
    }

    static Line At<K>(Dictionary<K, Line> all, K key)
    {
        if (!all.TryGetValue(key, out var l)) all[key] = l = new Line();
        return l;
    }

    internal void Time(double seconds)
    {
        double was = Seconds;
        Seconds += seconds;
        foreach (var p in Players.Values) p.Pass(was, Seconds, Wave);
        if (!LastStand) return;
        WaveSeconds.TryGetValue(Wave, out var s);
        WaveSeconds[Wave] = s + seconds;
    }

    // whole: a squad was wiped out. Its models were already counted one by one.
    internal void Kill(int slot, string unit, string cause, string victim, bool whole)
    {
        var p = Of(slot);
        unit ??= Other; cause ??= Other; victim ??= Other;
        foreach (var l in new[] { p.Total, At(p.Units, unit), At(p.Kills, (unit, cause, victim)), At(p.Enemies, victim), At(p.Waves, Wave) })
        {
            l.Active(Seconds);
            if (whole) l.Squads++; else l.Kills++;
        }
    }

    // The first hero seen of a player is the one they chose: later ones are bought in the battle.
    internal void Hero(int slot, string unit) { if (!string.IsNullOrEmpty(unit)) Of(slot).Commander ??= unit; }

    internal void Loss(int slot, string unit)
    {
        var p = Of(slot);
        p.Total.Lost++; At(p.Units, unit ?? Other).Lost++; At(p.Waves, Wave).Lost++;
    }

    internal void Down(int slot, string hero)
    {
        var p = Of(slot);
        p.Total.Downs++; At(p.Units, hero ?? Other).Downs++; At(p.Waves, Wave).Downs++;
    }

    internal void Damage(int slot, string unit, int victimSlot, string victim, float amount)
    {
        if (!(amount > 0) || float.IsInfinity(amount)) return;
        unit ??= Other; victim ??= Other;
        var p = Of(slot);
        p.Total.Active(Seconds); At(p.Units, unit).Active(Seconds);
        p.Total.Damage += amount; At(p.Units, unit).Damage += amount; At(p.Enemies, victim).Damage += amount; At(p.Waves, Wave).Damage += amount;
        p.Total.InWave(Wave, amount); p.Units[unit].InWave(Wave, amount);
        p.Hit(unit, Seconds, amount);
        var v = Of(victimSlot);
        v.Total.Taken += amount; At(v.Units, victim).Taken += amount; At(v.Enemies, unit).Taken += amount; At(v.Waves, Wave).Taken += amount;
    }

    internal Line Ours() { var all = new Line(); foreach (var p in Side(null)) all.Add(p.Total); return all; }

    // In place of a slot: the players' side, or the computer's (in Last Stand, the waves).
    internal const int Humans = -2, Ai = -3;
    internal static bool IsGroup(int? slot) => slot is null or Humans or Ai;

    // Null or Humans: everyone on the player's side.
    internal IEnumerable<Player> Side(int? slot) => slot switch
    {
        null or Humans => Players.Values.Where(p => p.Ours),
        Ai => Players.Values.Where(p => !p.Ours && !p.Idle),
        { } s => Players.Values.Where(p => p.Slot == s),
    };

    internal Dictionary<K, Line> Sum<K>(int? slot, Func<Player, Dictionary<K, Line>> pick)
    {
        var sum = new Dictionary<K, Line>();
        foreach (var p in Side(slot)) foreach (var (key, line) in pick(p)) At(sum, key).Add(line);
        return sum;
    }

    // kind: the game's class of a unit, vehicle or building. Type and weight filter units by their own class,
    // and abilities by the class of the enemy they killed.
    internal Table Table(View view, int? slot, Func<string, string> name, Func<string, Kind> kind = null, Look look = null)
    {
        kind ??= _ => Kind.None; look ??= new Look();
        var t = new Table();
        string Name(string id) => Show(id, name);
        var owners = Owners(); var named = Owners(name); // named: with the commander, where the column is wide enough
        t.Owners = view is View.Units or View.Abilities && HasOwners(slot);
        string[] Heads(string first, params string[] rest) => (t.Owners ? rest.Prepend("Player") : rest).Prepend(first).ToArray();
        // One row per player: the same unit of two players is two rows.
        IEnumerable<(string Owner, K Key, Line Line)> Each<K>(Func<Player, Dictionary<K, Line>> pick)
            => Side(slot).SelectMany(p => pick(p).Select(x => (t.Owners ? owners[p.Slot] : "", x.Key, x.Value)));
        var rate = look.RateFor(LastStand);
        // The damage inside the window the DPS column is set to. Rows that add several lines up add this too.
        void Window(Line l) => l.Last = rate switch { Rate.Minute => l.Recent?.Sum(Seconds, Recent.Long) ?? 0, Rate.Wave => l.WaveOf == Wave ? l.WaveDamage : 0, _ => 0 };
        if (view != View.Waves) t.Name = 0;
        switch (view)
        {
            case View.Players:
                t.Title = "Players"; t.Heads = new[] { "Player", "Kills", "Squads", "Damage", "Share", "Taken", "Lost", "Downed", "Kills/min", "DPS" };
                t.Rate = t.Heads.Length - 1;
                var shown = Players.Values.Where(p => !p.Ours && !p.Idle).OrderBy(p => p.Slot).ToList();
                var enemy = shown.Zip(Number(shown.Select(p => p.Shown).ToList())).ToDictionary(x => x.First, x => x.Second);
                bool Keep(Player p) => slot switch { Humans => p.Ours, Ai => !p.Ours && !p.Idle, _ => p.Ours || !p.Idle }; // both sides unless filtered
                foreach (var p in Players.Values) Window(p.Total);
                Put(t, Players.Values.Where(Keep).OrderByDescending(p => p.Ours).ThenByDescending(p => p.Total.Kills).ThenByDescending(p => p.Total.Damage)
                    .Select(p => Full(p.Ours ? named[p.Slot] : enemy[p] + " (enemy)", p.Total, Side(null).Contains(p) ? Ours().Damage : shown.Sum(o => o.Total.Damage), rate)).ToList(), look);
                break;
            case View.Units:
                t.Title = "Units"; t.Heads = Heads("Unit", "Kills", "Squads", "Damage", "Share", "Taken", "Lost", "Downed", "Kills/min", "DPS");
                t.Rate = t.Heads.Length - 1;
                var units = Each(p => p.Units).ToList();
                foreach (var u in units) Window(u.Line);
                float dealt = units.Where(x => Kinds.Passes(kind(x.Key), look.Type, look.Weight)).Sum(x => x.Line.Damage);
                Grouped(t, units.Select(x => (Name(x.Key), x.Owner, kind(x.Key), "", x.Line)), look, (n, l) => Full(n, l, dealt, rate));
                break;
            case View.Abilities:
                t.Title = "Kills by ability and weapon"; t.Heads = Heads("Ability or weapon", "Kills", "Squads", "Share");
                var kills = Each(p => p.Kills).Select(x => (CauseName(x.Key.Cause, x.Key.Unit, name), x.Owner, kind(x.Key.Victim), Name(x.Key.Unit), x.Line)).ToList();
                int total = kills.Where(x => Kinds.Passes(x.Item3, look.Type, look.Weight)).Sum(x => x.Line.Kills);
                Grouped(t, kills, look, (n, l) =>
                {
                    return new Row(n, F(l.Kills), F(l.Squads), Share(l.Kills, total));
                });
                break;
            case View.Enemies:
                t.Title = "Enemies"; t.Heads = new[] { "Enemy", "Killed", "Squads", "Damage to it", "Damage from it" };
                Grouped(t, Sum(slot, p => p.Enemies).Select(x => (Name(x.Key), "", kind(x.Key), "", x.Value)), look, (n, l) => new Row(n, F(l.Kills), F(l.Squads), F(l.Damage), F(l.Taken)));
                break;
            case View.Waves:
                t.Title = "Waves"; t.Heads = new[] { "Wave", "Time", "Kills", "Squads", "Damage", "Share", "Taken", "Lost", "Downed" };
                var waves = Sum(slot, p => p.Waves); int? whole = slot == Ai ? Ai : null; var team = Sum(whole, p => p.Waves);
                // Everyone on a team of several: each wave's total, then each player's part of it, to compare wave by wave.
                var each = IsGroup(slot) && Side(slot).Skip(1).Any() ? Side(slot).OrderBy(p => p.Slot).ToList() : null;
                Line Of(Dictionary<int, Line> d, int w) => d.TryGetValue(w, out var x) ? x : new Line();
                double Secs(int w) => WaveSeconds.TryGetValue(w, out var y) ? y : 0;
                // share: of the team's damage in that wave; empty where it would always be all of it
                Row WaveRow(string name, Line l, int w, string time, bool share)
                    => new(name, (Secs(w), time), F(l.Kills), F(l.Squads), F(l.Damage), share ? Share(l.Damage, Of(team, w).Damage) : (100, ""), F(l.Taken), F(l.Lost), F(l.Downs));
                var totals = waves.Keys.Union(WaveSeconds.Keys).OrderBy(w => w).Select(w => { var r = WaveRow(w.ToString(CultureInfo.InvariantCulture), Of(waves, w), w, Clock(Secs(w)), Side(slot).Count() < Side(whole).Count()); r.First = w; return r; }).ToList();
                if (each == null) { Put(t, totals, look); break; }
                foreach (var g in Sorted(totals, look))
                {
                    int w = (int)g.First;
                    t.Groups.Add(t.Rows.Count);
                    t.Rows.Add(g.Cells.Select(c => c.Text).Prepend(g.Name).ToArray());
                    Put(t, each.Select(p => WaveRow(named[p.Slot], Of(p.Waves, w), w, "", true)).ToList(), look, "    ");
                }
                t.Total = totals.Count;
                break;
        }
        return t;
    }

    // Whose unit or ability it is only says something when several players are shown.
    internal bool HasOwners(int? slot) => IsGroup(slot) && Side(slot).Skip(1).Any();

    // Our players by slot, with the commander they chose. Computer allies can share a name: numbered, or their rows would be one.
    internal Dictionary<int, string> Owners(Func<string, string> name = null)
    {
        var all = Players.Values.OrderBy(p => p.Slot).ToList();
        var ours = all.Where(p => p.Ours).ToList();
        string With(Player p, string n) => name != null && p.Commander != null ? $"{n} ({Show(p.Commander, name)})" : n;
        return ours.Zip(Number(ours.Select(p => p.Shown).ToList())).Select(x => (x.First, With(x.First, x.Second))).Concat(all.Where(p => !p.Ours).Select(p => (p, p.Shown))).ToDictionary(x => x.Item1.Slot, x => x.Item2);
    }

    internal static string Show(string id, Func<string, string> name) => id == Other ? "Not named by the game" : Ways.TryGetValue(id, out var way) ? way : name(id);

    // No ability or weapon named: the unit that did it says more than one row for all.
    // The first one the game filled in: ability, weapon, the weapon behind a blast, the blast itself.
    internal static string Cause(params string[] ids) => Array.Find(ids, i => !string.IsNullOrEmpty(i));

    // How it was done, for a killing hit with no ability or weapon named. The numbers are the game's DamageCause.DamageType.
    internal static string Way(int type) => (type & 8) != 0 ? "~time" : (type & 4) != 0 ? "~area" : type == 2 ? "~melee" : type == 1 ? "~ranged" : null;
    internal static readonly Dictionary<string, string> Ways = new() { ["~time"] = "damage over time", ["~area"] = "area damage", ["~melee"] = "melee", ["~ranged"] = "ranged" };

    internal static string CauseName(string cause, string unit, Func<string, string> name)
        => Ways.TryGetValue(cause, out var way) && unit != Other ? $"{name(unit)} ({way})" : cause == Other && unit != Other ? name(unit) + " (cause not named)" : Show(cause, name);

    sealed class Row
    {
        internal readonly string Name; internal readonly (double Key, string Text)[] Cells;
        internal double First = double.NaN; // sorts the first column by number instead of by name
        internal Row(string name, params (double, string)[] cells) { Name = name; Cells = cells; }
    }

    static (double, string) F(double n) => (n, N(n));
    static (double, string) Share(double part, double whole)
        => whole <= 0 ? (0, "") : (100 * part / whole, (100 * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + "%");
    // all: the damage this row's is a share of.
    Row Full(string name, Line l, double all, Rate rate)
    {
        double dps = PerSecond(l, rate);
        return new(name, F(l.Kills), F(l.Squads), F(l.Damage), Share(l.Damage, all), F(l.Taken), F(l.Lost), F(l.Downs), Rated(l.Kills, l, "N1"), (dps, DpsText(dps)));
    }

    // Per minute since this player or unit first did something, so a late start is no handicap. At least half
    // a minute, or one early hit would look like a record.
    internal double PerMinute(double amount, Line l) => l.From > Seconds ? 0 : amount / Math.Max(.5, (Seconds - l.From) / 60);
    (double, string) Rated(double amount, Line l, string format) { double v = PerMinute(amount, l); return (v, v.ToString(format, CultureInfo.InvariantCulture)); }

    // Damage per second. Match: since the first hit, as the rates per minute. Wave and the last minute: the damage
    // Window put in Last, over the seconds of that window, at least ten so the first hit is no record.
    internal double PerSecond(Line l, Rate rate) => rate == Rate.Match ? PerMinute(l.Damage, l) / 60 : l.Last / Span(rate);
    internal double Span(Rate rate) => rate == Rate.Wave ? Math.Max(10, WaveSeconds.TryGetValue(Wave, out var s) ? s : 0) : Math.Clamp(Seconds, 10, Recent.Long);
    internal static string DpsText(double v) => v <= 0 ? "0" : v.ToString(v < 100 ? "N1" : "N0", CultureInfo.InvariantCulture);

    static List<Row> Sorted(List<Row> rows, Look look)
    {
        int c = look.Column;
        if (c < 0 || rows.Count == 0 || c > rows[0].Cells.Length) return rows;
        if (c == 0)
        {
            var up = rows.OrderBy(r => double.IsNaN(r.First) ? 0 : r.First).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
            if (look.Flip) up.Reverse();
            return up;
        }
        if (double.IsNaN(rows[0].Cells[c - 1].Key)) // text: names from A
        {
            string Text(Row r) => r.Cells[c - 1].Text;
            return (look.Flip ? rows.OrderByDescending(Text, StringComparer.OrdinalIgnoreCase) : rows.OrderBy(Text, StringComparer.OrdinalIgnoreCase)).ToList();
        }
        return (look.Flip ? rows.OrderBy(r => r.Cells[c - 1].Key) : rows.OrderByDescending(r => r.Cells[c - 1].Key)).ToList();
    }

    static void Put(Table t, List<Row> rows, Look look, string indent = "")
    {
        t.Total += indent.Length == 0 ? rows.Count : 0;
        foreach (var r in Sorted(rows, look)) t.Rows.Add(r.Cells.Select(c => c.Text).Prepend(indent + r.Name).ToArray());
    }

    // Variants of one unit or weapon often share a display name. They belong in one row, for each owner.
    static List<(string Name, string Owner, Line Line)> Merge(IEnumerable<(string Name, string Owner, Line Line)> all)
    {
        var sum = new Dictionary<(string, string), Line>();
        foreach (var (name, owner, line) in all) At(sum, (name, owner)).Add(line);
        return sum.Select(x => (x.Key.Item1, x.Key.Item2, x.Value)).OrderByDescending(x => x.Value.Kills).ThenByDescending(x => x.Value.Damage).ThenByDescending(x => x.Value.Squads)
            .ThenBy(x => x.Item1, StringComparer.Ordinal).ThenBy(x => x.Item2, StringComparer.Ordinal).ToList();
    }

    static void Grouped(Table t, IEnumerable<(string Name, string Owner, Kind Kind, string Unit, Line Line)> all, Look look, Func<string, Line, Row> row)
    {
        var items = all.ToList();
        int whole = items.Select(x => (x.Name, x.Owner)).Distinct().Count();
        items = items.Where(x => Kinds.Passes(x.Kind, look.Type, look.Weight)).ToList();
        Row Make(string name, string owner, Line line)
        {
            var r = row(name, line);
            return t.Owners ? new Row(name, r.Cells.Prepend((double.NaN, owner)).ToArray()) : r;
        }
        if (look.Group == Group.Off)
            Put(t, Merge(items.Select(x => (x.Name, x.Owner, x.Line))).Select(x => Make(x.Name, x.Owner, x.Line)).ToList(), look);
        else
        {
            string Key((string Name, string Owner, Kind Kind, string Unit, Line Line) x) => look.Group switch
            {
                Group.Type => Kinds.Type(x.Kind)?.ToString() ?? Kinds.Label(Kind.None),
                Group.Unit when x.Unit.Length > 0 => x.Unit,
                _ => Kinds.Label(x.Kind),
            };
            var members = items.GroupBy(Key).ToDictionary(g => g.Key, g => Merge(g.Select(x => (x.Name, x.Owner, x.Line))));
            // A group is named after its owner only when it has just one.
            string Whose(string group) => members[group].Select(x => x.Owner).Distinct().Take(2).ToList() is { Count: 1 } one ? one[0] : "";
            var totals = Merge(items.Select(x => (Key(x), "", x.Line))).Select(x => Make(x.Name, Whose(x.Name), x.Line)).ToList();
            foreach (var g in Sorted(totals, look))
            {
                t.Groups.Add(t.Rows.Count);
                t.Rows.Add(g.Cells.Select(c => c.Text).Prepend(g.Name).ToArray());
                Put(t, members[g.Name].Select(x => Make(x.Name, x.Owner, x.Line)).ToList(), look, "    ");
            }
        }
        t.Total = whole;
    }

    internal static string N(double n) => Math.Round(n).ToString("N0", CultureInfo.InvariantCulture);
    internal static string Clock(double s) => s >= 3600 ? $"{(int)s / 3600}:{(int)s / 60 % 60:00}:{(int)s % 60:00}" : $"{(int)s / 60}:{(int)s % 60:00}";

    internal string Headline() => string.Join("   ", Parts());

    // live: with the damage per second of the player at this computer. The rest is the whole team's.
    internal string[] Parts(bool live = false)
    {
        var us = Ours();
        return Put(LastStand, $"Wave {Wave}", $"{N(us.Kills)} kills", live ? LivePart() : null, $"{N(us.Damage)} damage", Clock(Seconds));
    }

    static string[] Put(bool lastStand, string wave, params string[] rest) => rest.Prepend(lastStand ? wave : null).Where(x => x != null).ToArray();

    // The widest text each part is expected to hold.
    internal static string[] Widest(bool lastStand, bool live = false)
        => Put(lastStand, "Wave 88", "88,888 kills", live ? "8,888 dps " + (Below.Length > Above.Length ? Below : Above) : null, "8,888,888 damage", "8:88:88");

    // Enemy players the game has only a code for: what they fight with, numbered when there are several.
    internal static List<string> Number(IReadOnlyList<string> names)
        => names.Select((n, i) => names.Count(x => x == n) == 1 ? n : $"{n} {names.Take(i + 1).Count(x => x == n)}").ToList();

    internal string Unnamed(Func<string, string> name)
    {
        var all = Sum(null, p => p.Kills).Where(x => x.Key.Cause == Other).GroupBy(x => x.Key.Unit == Other ? Other : name(x.Key.Unit)).Select(g => (g.Key, N: g.Sum(x => x.Value.Kills)));
        var text = string.Join(", ", all.OrderByDescending(x => x.N).Select(x => $"{x.Key} {x.N}"));
        return text.Length == 0 ? "none" : text;
    }

    internal string Text(Func<string, string> name, Func<string, Kind> kind = null)
    {
        var b = new StringBuilder();
        b.AppendLine($"Battle Breakdown, {Started:yyyy-MM-dd HH:mm}");
        b.AppendLine($"{(LastStand ? "Last Stand" : "Battle")} on {Map}. {(Done ? Result : "Not finished yet.")}".TrimEnd());
        b.AppendLine(Headline() + (LastStand ? $"   score {N(Score)}" : ""));
        if (Pace(name) is { Length: > 0 } pace) b.AppendLine(pace);
        Write(b, Table(View.Players, null, name));
        var ours = Players.Values.Where(p => p.Ours && (p.Total.Kills > 0 || p.Total.Damage > 0)).ToList();
        if (LastStand) Write(b, Table(View.Waves, null, name));
        foreach (int? slot in ours.Count > 1 ? ours.Select(p => (int?)p.Slot).Prepend(null) : new int?[] { null })
            foreach (var view in new[] { View.Units, View.Abilities, View.Enemies })
            {
                var t = Table(view, slot, name, kind, new Look { Group = kind == null ? Group.Off : view == View.Abilities ? Group.Unit : Group.Class });
                if (ours.Count > 1) t.Title += slot is { } s ? ": " + Players[s].Shown : ": everyone";
                Write(b, t);
            }
        return b.ToString();
    }

    // One table as text, for the clipboard.
    internal string Text(Table t) { var b = new StringBuilder(Headline()).AppendLine(); Write(b, t); return b.ToString().TrimEnd(); }

    internal static string Plain(Table t) { var b = new StringBuilder(); Write(b, t); return b.ToString().Trim(); }

    static void Write(StringBuilder b, Table t)
    {
        b.AppendLine().AppendLine(t.Title).AppendLine(new string('-', t.Title.Length));
        var all = t.Rows.Prepend(t.Heads).ToList();
        var width = Enumerable.Range(0, t.Heads.Length).Select(i => all.Max(r => r[i].Length)).ToArray();
        foreach (var r in all) b.AppendLine(string.Join("  ", r.Select((c, i) => i == 0 || i == 1 && t.Owners ? c.PadRight(width[i]) : c.PadLeft(width[i]))).TrimEnd());
    }
}

// Readable names from identifiers, for what the game has no display name for:
// abi_spm_general_unit_heal becomes "General Unit Heal".
static class Pretty
{
    static readonly HashSet<string> factions = new(StringComparer.OrdinalIgnoreCase) { "spm", "ork", "nec", "adm", "com", "tls", "neu", "imp", "tyr" };
    static readonly HashSet<string> codes = new(StringComparer.OrdinalIgnoreCase) { "unit", "model", "vehicle", "structure", "ability", "weapon" };
    static readonly HashSet<string> noise = new(StringComparer.OrdinalIgnoreCase) { "tls", "default", "base" }; // variants, not names

    // The game gives units without a name of their own the one of the Bomb Squig Horde, such as a servo-skull.
    internal const string Squig = "unit_ork_bombsquig_standard_default";
    internal static bool Placeholder(string id) => id.StartsWith("unit_", StringComparison.Ordinal) && !id.Contains("squig", StringComparison.OrdinalIgnoreCase);

    internal static string Name(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return Report.Other;
        var words = id.Split('_', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (words.Count > 1 && (words[0].Length == 3 || codes.Contains(words[0]))) words.RemoveAt(0);
        if (words.Count > 1 && factions.Contains(words[0])) words.RemoveAt(0);
        while (words.Count > 1 && noise.Contains(words[^1])) words.RemoveAt(words.Count - 1);
        if (words.Count == 0) return id;
        return string.Join(" ", words.Select(w =>
        {
            if (w.Length > 4 && w.EndsWith("uniq", StringComparison.OrdinalIgnoreCase)) w = w[..^4];
            return char.ToUpperInvariant(w[0]) + System.Text.RegularExpressions.Regex.Replace(w[1..], "(?<=[a-z])(?=[A-Z])", " ");
        }));
    }
}
