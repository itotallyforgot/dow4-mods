// Kills and damage per wave as bars, each with its own scale. For a team on "Everyone" each bar is the team's total,
// split by player in the player's colour. With a second report its bars stand next to these. Objects are made once
// per number of waves; live updates only change heights and texts.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BattleBreakdown;

static partial class Panel
{
    // Both pass the colour checks on the dark background, also for colour-blind eyes. Text stays in text colours.
    static readonly Color ThisBar = new(.722f, .518f, .122f), OtherBar = new(.310f, .525f, .851f), OtherText = new(.58f, .74f, .97f), Grid = new(1f, 1f, 1f, .10f);
    const float PlotLeft = -Width / 2 + 120, PlotWidth = Width - 160, PlotHeight = 212;

    sealed class Series
    {
        internal string Name, Short; internal int Rgb; internal Marking Fill; // Short: without the commander, beside numbers
        internal Func<SortedDictionary<int, (double Kills, double Damage)>> Data;
        internal TextMeshProUGUI Key; // its name in the legend, with its numbers while a wave is pointed at
        internal Color Colour => new((Rgb >> 16 & 255) / 255f, (Rgb >> 8 & 255) / 255f, (Rgb & 255) / 255f);
    }
    sealed class Bar { internal RectTransform Rect; internal RawImage Marks; }
    sealed class Plot { internal float Base; internal Bar[][] Bars; internal TextMeshProUGUI Top, Half; internal Func<(double Kills, double Damage), double> Pick; }

    static bool chart, stacked, restyle;
    static Series[] series;
    static Plot[] plots;
    static Button[] slots;
    static int[] waves;
    static TextMeshProUGUI readout;
    static int hover = -1;
    static Texture2D[] tiles;

    static bool ChartOn => chart && view == View.Waves;
    static bool SideBySide => !stacked && series is { Length: > 1 };

    // The colour or pattern setting changed outside the report.
    internal static void Restyle() { restyle = true; next = 0; }

    // The same choice of player in the other report: everyone, or the player at this computer.
    static bool OtherFits => other is { LastStand: true } && (Report.IsGroup(player) || player == Shown.Mine && other.Mine != null);
    static SortedDictionary<int, (double Kills, double Damage)> OtherWaves() => OtherFits ? Compare.Waves(other, Report.IsGroup(player) ? player : other.Mine) : new();

    static Series[] MakeSeries()
    {
        bool marks = Plugin.Patterns.Value;
        stacked = false;
        if (OtherWaves().Count > 0)
            return new[]
            {
                new Series { Name = Title(Shown), Rgb = ChartLook.Rgb(ThisBar.r, ThisBar.g, ThisBar.b), Fill = ChartLook.For(0, marks), Data = () => Compare.Waves(Shown, player) },
                new Series { Name = Title(other), Rgb = ChartLook.Rgb(OtherBar.r, OtherBar.g, OtherBar.b), Fill = ChartLook.For(1, marks), Data = OtherWaves },
            };
        bool ai = player == Report.Ai;
        var team = Shown.Players.Values.Where(p => p.Ours != ai).OrderBy(p => p.Slot).ToList();
        var colours = ChartLook.Colours(team.Select(p => p.Colour).ToList(), Plugin.SafeColours.Value);
        var names = Shown.Owners(NameOf); var plain = Shown.Owners();
        Series Of(int i) { int slot = team[i].Slot; return new Series { Name = names[slot], Short = plain[slot], Rgb = colours[i], Fill = ChartLook.For(i, marks), Data = () => Compare.Waves(Shown, slot) }; }
        var picked = Shown.Side(player).ToHashSet();
        var shown = Enumerable.Range(0, team.Count).Where(i => picked.Contains(team[i])).ToList(); // places in the whole team, for the colours
        if (Report.IsGroup(player) && shown.Count > 1) { stacked = true; return shown.Select(Of).ToArray(); }
        return shown.Count == 1 ? new[] { Of(shown[0]) } : new[] { new Series { Name = Title(Shown), Rgb = ChartLook.Rgb(ThisBar.r, ThisBar.g, ThisBar.b), Data = () => Compare.Waves(Shown, player) } };
    }

    static SortedDictionary<int, (double Kills, double Damage)>[] Data() => series.Select(s => s.Data()).ToArray();
    static int[] WavesOf(SortedDictionary<int, (double Kills, double Damage)>[] data) => data.SelectMany(d => d.Keys).Distinct().OrderBy(w => w).ToArray();

    static void DrawChart(float y)
    {
        series = MakeSeries();
        var data = Data();
        waves = WavesOf(data);
        bool sides = SideBySide;
        readout = Label(dialog, "", 60, y, Width - 420, 30, 19, Ink, body);
        if (sides)
        {
            Swatch(-Width / 2 + 34, y, series[0]);
            Label(dialog, series[0].Name, -Width / 2 + 110, y, 130, 30, 17, Ink, body, left: true);
            Swatch(-Width / 2 + 184, y, series[1]);
            Label(dialog, series[1].Name, -Width / 2 + 260, y, 130, 30, 17, Ink, body, left: true);
            readout.rectTransform.anchoredPosition = new Vector2(150, y); readout.rectTransform.sizeDelta = new Vector2(Width - 540, 30);
        }
        hover = -1;
        float step = PlotWidth / Math.Max(1, waves.Length);
        plots = new[] { ("Kills", (Func<(double Kills, double Damage), double>)(v => v.Kills)), ("Damage", v => v.Damage) }.Select((m, i) =>
        {
            float floor = y - 36 - PlotHeight - i * (PlotHeight + 48);
            var p = new Plot { Base = floor, Pick = m.Item2 };
            Label(dialog, m.Item1, PlotLeft + 60, floor + PlotHeight + 14, 120, 24, 18, Gold, body, left: true);
            foreach (float part in new[] { 0f, .5f, 1f })
            {
                Rect(dialog, "line", PlotLeft + PlotWidth / 2, floor + PlotHeight * part, PlotWidth, part == 0 ? 2 : 1, Centre).gameObject.AddComponent<Image>().color = Grid;
                var tick = Label(dialog, part == 0 ? "0" : "", PlotLeft - 52, floor + PlotHeight * part, 86, 22, 16, Dim, body);
                tick.alignment = TextAlignmentOptions.Right;
                if (part == 1) p.Top = tick; else if (part == .5f) p.Half = tick;
            }
            float room = Math.Min(step - 2, 44), bar = Math.Max(1, sides ? (room - 2) / 2 : room); // a gap of 2 between bars
            p.Bars = series.Select((s, k) => waves.Select((_, n) => MakeBar(s, PlotLeft + step * (n + .5f) + (!sides ? 0 : k == 0 ? -(bar + 2) / 2 : (bar + 2) / 2), floor, bar)).ToArray()).ToArray();
            return p;
        }).ToArray();

        float low = plots[^1].Base;
        int every = Compare.LabelEvery(waves.Length, PlotWidth, 34);
        for (int n = 0; n < waves.Length; n++)
            if (n == 0 || waves[n] % every == 0 && (n + .5f) * step >= 34) Label(dialog, waves[n].ToString(), PlotLeft + step * (n + .5f), low - 16, 40, 22, 16, Dim, body);
        Label(dialog, "Wave", PlotLeft - 40, low - 16, 60, 22, 16, Dim, body);

        // Who is who, below the waves. While a wave is pointed at, each name carries that player's numbers.
        if (stacked)
        {
            float each = Math.Min(440, (Width - 80) / series.Length);
            for (int k = 0; k < series.Length; k++)
            {
                float left = -Width / 2 + 40 + each * k;
                Swatch(left + 8, low - 50, series[k]);
                series[k].Key = Label(dialog, series[k].Name, left + 24 + (each - 34) / 2, low - 50, each - 34, 26, 16, Ink, body, left: true);
                series[k].Key.enableAutoSizing = true; series[k].Key.fontSizeMin = 13; series[k].Key.fontSizeMax = 16;
            }
        }

        // One tall invisible area per wave, so a thin bar is as easy to point at as a thick one.
        slots = waves.Select((_, n) =>
        {
            int at = n;
            return Button(dialog, "", PlotLeft + step * (n + .5f), (plots[0].Base + PlotHeight + low) / 2, step, plots[0].Base + PlotHeight - low, () => hover = at, tint: new Color(1, 1, 1, .012f)).GetComponent<Button>();
        }).ToArray();

        float foot = -Height / 2 + 28;
        bool safe = Plugin.SafeColours.Value, marks = Plugin.Patterns.Value;
        if (!sides) Button(dialog, safe ? "Colours: colour-blind" : "Colours: players", Width / 2 - 290, foot, 200, 34, () => { Plugin.SafeColours.Value = !safe; Draw(); }, tint: safe ? Gold : Slate, size: 17);
        Button(dialog, marks ? "Patterns: on" : "Patterns: off", Width / 2 - 100, foot, 160, 34, () => { Plugin.Patterns.Value = !marks; Draw(); }, tint: marks ? Gold : Slate, size: 17);
        FillChart();
    }

    static Bar MakeBar(Series s, float x, float y, float w)
    {
        var r = Rect(dialog, "bar", x, y, w, 0, Centre);
        r.pivot = new Vector2(.5f, 0);
        r.gameObject.AddComponent<Image>().color = s.Colour;
        return new Bar { Rect = r, Marks = s.Fill == Marking.Solid ? null : Marks(r, s, w, 0) };
    }

    // The pattern over a bar or a legend key: a small tile repeated, dark on light colours and light on dark ones.
    static RawImage Marks(RectTransform on, Series s, float w, float h)
    {
        var r = Rect(on, "marks", 0, 0, w, h, new Vector2(.5f, 0));
        r.pivot = new Vector2(.5f, 0);
        var marks = r.gameObject.AddComponent<RawImage>();
        marks.texture = TileOf(s.Fill);
        marks.raycastTarget = false;
        marks.color = ChartLook.LightMarks(s.Rgb) ? new Color(1, 1, 1, .7f) : new Color(0, 0, 0, .6f);
        Size(marks, w, h);
        return marks;
    }

    static void Size(RawImage marks, float w, float h)
    {
        marks.rectTransform.sizeDelta = new Vector2(w, h);
        marks.uvRect = new UnityEngine.Rect(0, 0, w / ChartLook.Tile, h / ChartLook.Tile);
    }

    static void Swatch(float x, float y, Series s)
    {
        var key = Rect(dialog, "key", x, y - 8, 16, 16, Centre);
        key.pivot = new Vector2(.5f, 0);
        key.gameObject.AddComponent<Image>().color = s.Colour;
        if (s.Fill != Marking.Solid) Marks(key, s, 16, 16);
    }

    // Made once and kept: a few bytes each.
    static Texture2D TileOf(Marking fill)
    {
        tiles ??= new Texture2D[Enum.GetValues(typeof(Marking)).Length];
        if (tiles[(int)fill] != null) return tiles[(int)fill];
        var t = new Texture2D(ChartLook.Tile, ChartLook.Tile, TextureFormat.RGBA32, false) { name = "Battle Breakdown " + fill };
        t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Point; t.hideFlags = HideFlags.HideAndDontSave;
        for (int x = 0; x < ChartLook.Tile; x++)
            for (int y = 0; y < ChartLook.Tile; y++) t.SetPixel(x, y, new Color(1, 1, 1, ChartLook.Marked(fill, x, y) ? 1 : 0));
        t.Apply();
        return tiles[(int)fill] = t;
    }

    static void FillChart()
    {
        var data = Data();
        if (!WavesOf(data).SequenceEqual(waves)) { Draw(); return; } // a new wave
        foreach (var p in plots)
        {
            double V(int k, int n) => data[k].TryGetValue(waves[n], out var x) ? p.Pick(x) : 0;
            double most = 0;
            for (int n = 0; n < waves.Length; n++)
                most = Math.Max(most, stacked ? Enumerable.Range(0, series.Length).Sum(k => V(k, n)) : Enumerable.Range(0, series.Length).Max(k => V(k, n)));
            double top = Compare.Top(most);
            p.Top.text = Report.N(top); p.Half.text = top % 2 != 0 ? "" : Report.N(top / 2);
            for (int n = 0; n < waves.Length; n++)
            {
                float under = 0; // the players already stacked below
                for (int k = 0; k < series.Length; k++)
                {
                    double v = V(k, n);
                    float h = v <= 0 ? 0 : Math.Max(2, (float)(v / top) * PlotHeight); // a small value stays visible
                    var b = p.Bars[k][n];
                    float shown = h;
                    if (stacked)
                    {
                        // A gap of 2 above each part that has another on top, so the parts read as parts.
                        if (h > 3 && Enumerable.Range(k + 1, series.Length - k - 1).Any(o => V(o, n) > 0)) shown = h - 2;
                        b.Rect.anchoredPosition = new Vector2(b.Rect.anchoredPosition.x, p.Base + under);
                        under += h;
                    }
                    b.Rect.sizeDelta = new Vector2(b.Rect.sizeDelta.x, shown);
                    if (b.Marks != null) Size(b.Marks, b.Rect.sizeDelta.x, shown);
                }
            }
        }
        Read(data);
    }

    static void Read(SortedDictionary<int, (double Kills, double Damage)>[] data)
    {
        bool at = waves.Length > 0 && hover >= 0 && hover < waves.Length;
        int w = at ? waves[hover] : 0;
        string One(SortedDictionary<int, (double Kills, double Damage)> d) => d.TryGetValue(w, out var v) ? $"{Report.N(v.Kills)} kills, {Report.N(v.Damage)} damage" : "not reached";
        if (stacked)
        {
            double all = data.Sum(d => d.TryGetValue(w, out var v) ? v.Damage : 0);
            for (int k = 0; k < series.Length; k++)
                series[k].Key.text = !at ? series[k].Name
                    : series[k].Short + ": " + One(data[k]) + (all > 0 && data[k].TryGetValue(w, out var v) ? $" ({100 * v.Damage / all:0}%)" : "");
        }
        if (waves.Length == 0) { readout.text = "No waves yet."; return; }
        if (!at) { readout.text = "Point at a wave to see its numbers."; return; }
        if (stacked)
        {
            double kills = data.Sum(d => d.TryGetValue(w, out var v) ? v.Kills : 0), damage = data.Sum(d => d.TryGetValue(w, out var v) ? v.Damage : 0);
            readout.text = $"Wave {w}: {Report.N(kills)} kills, {Report.N(damage)} damage in all";
        }
        else readout.text = data.Length == 1 ? $"Wave {w}: {One(data[0])}" : $"Wave {w}:  {One(data[0])}   |   {One(data[1])}";
    }

    // Every frame: the name under the button, and with the chart open which wave the pointer is on.
    internal static void Hover()
    {
        if (!failed && root != null) button.Hover();
        if (!open || !ChartOn || slots == null) return;
        int now = Array.FindIndex(slots, s => s.isPointerInside);
        if (now < 0 || now == hover) return;
        hover = now;
        Read(Data());
    }
}
