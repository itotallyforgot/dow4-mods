// Pure logic for 1.4.0 (no game or Unity types, so ArmyPainterStyleJump.Checks compiles and tests it):
// colour text, checkpoint slots, where the Pivots button and the panels dock, and keyboard focus.
// Design and evidence: dow4/docs/adr/0004-army-painter-style-jump.md
using System;
using System.Collections.Generic;

namespace ArmyPainterStyleJump;

static class ColourText
{
    static int Byte(float v) => (int)Math.Round(Math.Clamp(float.IsNaN(v) ? 0 : v, 0f, 1f) * 255f);

    internal static string Hex(float r, float g, float b) => $"#{Byte(r):X2}{Byte(g):X2}{Byte(b):X2}";

    // A short name a player can read aloud: "black", "dark red", "bone". Rough on purpose.
    internal static string Name(float r, float g, float b)
    {
        r = Math.Clamp(r, 0, 1); g = Math.Clamp(g, 0, 1); b = Math.Clamp(b, 0, 1);
        float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, d = max - min;
        float s = d == 0 ? 0 : d / (1 - Math.Abs(2 * l - 1));
        if (l < 0.1f) return "black";
        if (l > 0.93f && s < 0.3f) return "white";
        float h = 0;
        if (d > 0)
        {
            if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
            if (h < 0) h += 360;
        }
        if (s < 0.12f || d < 0.04f) return l < 0.3f ? "dark grey" : l > 0.7f ? "light grey" : "grey";
        if (h >= 25 && h < 60 && s < 0.5f && l > 0.6f) return "bone";
        if (h >= 10 && h < 45 && l < 0.4f) return l < 0.2f ? "dark brown" : "brown";
        string hue = h < 12 || h >= 345 ? "red" : h < 40 ? "orange" : h < 68 ? "yellow" : h < 160 ? "green"
            : h < 200 ? "teal" : h < 255 ? "blue" : h < 290 ? "purple" : "pink";
        return l < 0.3f ? "dark " + hue : l > 0.72f ? "light " + hue : hue;
    }
}

// Three slots the player fills, plus the last three automatic ones. Automatic ones never replace the
// player's. Newest automatic first in the list.
sealed class CheckpointSlots<T>
{
    internal const int PlayerSlots = 3, AutoSlots = 3;

    internal sealed class Entry
    {
        internal T Value;
        internal string Label;
        internal long Time;
        internal bool Auto;
        internal int Number; // 1 to 3 for the player's
    }

    readonly Entry[] player = new Entry[PlayerSlots];
    readonly List<Entry> auto = new();

    // The first empty player slot, or the oldest when all are full. Returns the slot it went into.
    internal int Keep(T value, long time)
    {
        int at = -1;
        for (int i = 0; i < PlayerSlots; i++) if (player[i] == null) { at = i; break; }
        if (at < 0)
        {
            at = 0;
            for (int i = 1; i < PlayerSlots; i++) if (player[i].Time < player[at].Time) at = i;
        }
        player[at] = new Entry { Value = value, Label = $"Checkpoint {at + 1}", Time = time, Number = at + 1 };
        return at;
    }

    internal bool Full => Array.TrueForAll(player, e => e != null);

    internal void KeepAuto(T value, string label, long time)
    {
        auto.Insert(0, new Entry { Value = value, Label = label, Time = time, Auto = true });
        if (auto.Count > AutoSlots) auto.RemoveAt(auto.Count - 1);
    }

    // Player slots in order (filled only), then automatic ones, newest first.
    internal List<Entry> All()
    {
        var all = new List<Entry>();
        foreach (var e in player) if (e != null) all.Add(e);
        all.AddRange(auto);
        return all;
    }

    internal int Count => All().Count;

    internal void Clear()
    {
        Array.Clear(player);
        auto.Clear();
    }
}

static class DockMath
{
    // Fractions of the screen, from the painter at 2560x1440: the party box ends at 37%, the scheme
    // code button starts at 86% (right 19% of the width). The game's UI scales with the height.
    internal const float PivotsTop = 0.385f, BandTop = 0.43f, BandBottom = 0.845f, ToolTopMin = 0.2f, Margin = 0.015f;

    internal static float RightX(float sw, float w) => MathF.Floor(sw - w - sw * Margin);

    // The Pivots button: right edge, under the party box.
    internal static (float x, float y) Pivots(float sw, float sh, float w, int cfgX, int cfgY)
        => (cfgX > 0 ? cfgX : RightX(sw, w), cfgY > 0 ? cfgY : MathF.Floor(sh * PivotsTop));

    // The tool panel: left of the paint list while that is drawn, else at the right edge; bottom of the
    // band, and never higher than ToolTopMin. A configured X or Y wins.
    internal static (float x, float y) Tool(float sw, float sh, float w, float h, bool listDrawn, float listX, float gap, int cfgX, int cfgY)
    {
        float x = cfgX > 0 ? cfgX : listDrawn ? MathF.Floor(listX - gap - w) : RightX(sw, w);
        float y = cfgY > 0 ? cfgY : MathF.Floor(Math.Max(sh * ToolTopMin, sh * BandBottom - h));
        return (x, y);
    }

    // An old per-panel position is read for one version when the new one is unset.
    internal static int Place(int now, int old) => now > 0 ? now : old;
}

static class FocusMath
{
    // Arrow keys and Tab wrap around; nothing focused yet starts at the first item (or the last going up).
    internal static int Move(int at, int by, int count)
    {
        if (count <= 0) return -1;
        if (at < 0 || at >= count) return by < 0 ? count - 1 : 0;
        return ((at + by) % count + count) % count;
    }
}
