// Colours and fill patterns of the wave chart. No game types, so the checks can run it.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace BattleBreakdown;

enum Marking { Solid, Rising, Dots, Falling, Cross }

static class ChartLook
{
    // Colour-blind safe on the report's dark background, in this order. Next to each other in a stack every pair
    // stays apart for red-green and blue-yellow colour blindness, and the first three also against each other.
    // Checked with the dataviz palette validator (dark mode, surface #090b0f): see ADR 0020.
    internal static readonly int[] Safe = { 0x338CED, 0xE76624, 0x00A888, 0xD28E05, 0xE24D8B, 0x0AAC23, 0x9887EF, 0xEB6263 };

    // own: the colour the game gave each player, -1 when unknown. safe: the colour-blind safe set instead.
    // A colour follows the player's place in the team, so choosing one player does not repaint the others.
    internal static int[] Colours(IReadOnlyList<int> own, bool safe)
    {
        var all = new int[own.Count];
        for (int i = 0; i < own.Count; i++) all[i] = safe || own[i] < 0 ? Safe[i % Safe.Length] : own[i];
        return all;
    }

    // The first bar stays plain, so with one player nothing changes.
    internal static Marking For(int index, bool patterns) => patterns ? (Marking)(index % 5) : Marking.Solid;

    internal const int Tile = 8; // pixels of one repeat of a pattern

    // The marked pixels of a pattern tile. y grows upwards, as in a texture.
    internal static bool Marked(Marking fill, int x, int y)
    {
        int up = ((x - y) % Tile + Tile) % Tile, down = (x + y) % Tile;
        return fill switch
        {
            Marking.Rising => up < 3,
            Marking.Falling => down < 3,
            Marking.Dots => x % Tile is >= 2 and < 5 && y % Tile is >= 2 and < 5,
            Marking.Cross => up < 2 || down < 2,
            _ => false,
        };
    }

    // Stripes in black on a light bar and in white on a dark one, so they show on any player colour.
    internal static bool LightMarks(int colour) => Luminance(colour) < .3;

    internal static double Luminance(int c)
    {
        static double L(int v) { double s = v / 255.0; return s <= .04045 ? s / 12.92 : Math.Pow((s + .055) / 1.055, 2.4); }
        return .2126 * L(c >> 16 & 255) + .7152 * L(c >> 8 & 255) + .0722 * L(c & 255);
    }

    internal static int Rgb(float r, float g, float b)
    {
        static int B(float v) => (int)Math.Round(Math.Clamp(float.IsNaN(v) ? 0 : v, 0, 1) * 255);
        return B(r) << 16 | B(g) << 8 | B(b);
    }

    internal static string Hex(int c) => "#" + c.ToString("X6", CultureInfo.InvariantCulture);
}
