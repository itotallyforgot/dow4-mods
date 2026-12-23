// Two reports next to each other, and the numbers behind the chart.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BattleBreakdown;

static class Compare
{
    // mine: only the player at this computer, else everyone on their side.
    internal static Table Of(Report a, Func<string, string> nameA, string headA, Report b, Func<string, string> nameB, string headB, bool mine)
    {
        var t = new Table { Title = $"{headA} and {headB}", Heads = new[] { "", headA, headB, "Difference" } };
        int? sa = mine ? a.Mine ?? -1 : null, sb = mine ? b.Mine ?? -1 : null;
        Line Total(Report r, int? s) { var l = new Line(); foreach (var p in r.Side(s)) l.Add(p.Total); return l; }
        var x = Total(a, sa); var y = Total(b, sb);
        void Head(string name) { t.Groups.Add(t.Rows.Count); t.Rows.Add(new[] { name, "", "", "" }); }
        void Row(string name, double p, double q, Func<double, string> show) => t.Rows.Add(new[] { "    " + name, show(p), show(q), Signed(p - q, show) });
        static string One(double v) => v.ToString("N1", System.Globalization.CultureInfo.InvariantCulture);

        Head("Overall");
        if (a.LastStand && b.LastStand) { Row("Wave", a.Wave, b.Wave, Report.N); Row("Score (whole team)", a.Score, b.Score, Report.N); }
        Row("Time", a.Seconds, b.Seconds, Report.Clock);
        Row("Kills", x.Kills, y.Kills, Report.N); Row("Squads", x.Squads, y.Squads, Report.N);
        Row("Damage", x.Damage, y.Damage, Report.N); Row("Taken", x.Taken, y.Taken, Report.N);
        Row("Lost", x.Lost, y.Lost, Report.N); Row("Downed", x.Downs, y.Downs, Report.N);
        Row("Kills per minute", a.PerMinute(x.Kills, x), b.PerMinute(y.Kills, y), One);
        Row("Damage per second", a.PerMinute(x.Damage, x) / 60, b.PerMinute(y.Damage, y) / 60, Report.DpsText);

        void Both(string head, Dictionary<string, double> p, Dictionary<string, double> q)
        {
            Head(head);
            double At(Dictionary<string, double> d, string k) => d.TryGetValue(k, out var v) ? v : 0;
            foreach (var k in p.Keys.Union(q.Keys).Where(k => At(p, k) + At(q, k) > 0).OrderByDescending(k => Math.Max(At(p, k), At(q, k))).ThenBy(k => k, StringComparer.Ordinal))
                Row(k, At(p, k), At(q, k), Report.N);
        }
        Both("Damage by unit", Units(a, sa, nameA), Units(b, sb, nameB));
        Both("Kills by ability and weapon", Causes(a, sa, nameA), Causes(b, sb, nameB));
        return t;
    }

    static string Signed(double d, Func<double, string> show) { string s = show(Math.Abs(d)); return s == show(0) ? "0" : (d > 0 ? "+" : "-") + s; }

    static Dictionary<string, double> Units(Report r, int? slot, Func<string, string> name)
        => r.Sum(slot, p => p.Units).GroupBy(x => Report.Show(x.Key, name)).ToDictionary(g => g.Key, g => (double)g.Sum(x => x.Value.Damage));

    static Dictionary<string, double> Causes(Report r, int? slot, Func<string, string> name)
        => r.Sum(slot, p => p.Kills).GroupBy(x => Report.CauseName(x.Key.Cause, x.Key.Unit, name)).ToDictionary(g => g.Key, g => (double)g.Sum(x => x.Value.Kills));

    // ---- chart ----

    internal static SortedDictionary<int, (double Kills, double Damage)> Waves(Report r, int? slot)
    {
        var all = new SortedDictionary<int, (double, double)>();
        foreach (int w in r.WaveSeconds.Keys) all[w] = (0, 0);
        foreach (var (w, l) in r.Sum(slot, p => p.Waves)) all[w] = (l.Kills, l.Damage);
        return all;
    }

    // The top of the scale: the next round number, so the lines have round numbers too.
    internal static double Top(double most)
    {
        if (!(most > 0)) return 1;
        double ten = Math.Pow(10, Math.Floor(Math.Log10(most)));
        foreach (double m in new[] { 1, 2, 3, 4, 5, 6, 8, 10 }) if (most <= m * ten * 1.0000001) return Math.Max(1, m * ten);
        return 10 * ten;
    }

    // Wave numbers below the bars: every one, or every 2nd, 5th, 10th and so on when they would touch.
    internal static int LabelEvery(int waves, double width, double label)
    {
        foreach (int n in new[] { 1, 2, 5, 10, 20, 50 }) if (width / Math.Max(1, waves) * n >= label) return n;
        return 100;
    }
}
