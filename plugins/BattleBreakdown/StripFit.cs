// Size, lines and font of the strip. The player picks the box; the font follows from it, and a box too
// small for readable text grows instead of cutting it off. Units are those of a 1920 x 1080 screen.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BattleBreakdown;

readonly struct Fit { internal readonly float Width, Height, Font; internal readonly int Lines; internal Fit(float w, float h, float f, int n) { Width = w; Height = h; Font = f; Lines = n; } }

static class StripFit
{
    internal const int MinWidth = 120, MaxWidth = 900, MinHeight = 24, MaxHeight = 160;
    internal const float MinFont = 14, MaxFont = 34, Gap = 1.1f, LineHeight = 1.3f, PadX = 16, PadY = 4, MinTextAlpha = .7f;
    internal static readonly (string Name, int Width, int Height)[] Shapes = { ("Line", 560, 32), ("Block", 330, 58), ("Column", 170, 130) };

    // widths: each part's width at font size 1, measured with the widest text it can hold, so the font does
    // not jump while the numbers grow.
    internal static Fit Of(float width, float height, IReadOnlyList<float> widths, float line = LineHeight)
    {
        width = Math.Clamp(width, MinWidth, MaxWidth); height = Math.Clamp(height, MinHeight, MaxHeight);
        Fit best = default; float bestGrow = float.MaxValue;
        for (int lines = 1; lines <= widths.Count; lines++)
        {
            if (Math.Ceiling(widths.Count / Math.Ceiling(widths.Count / (double)lines)) != lines) continue; // full rows, only the last may be shorter
            float widest = Rows(widths, lines).Max();
            float font = Math.Min((width - PadX) / widest, (height - PadY) / (lines * line));
            float f = Math.Clamp(font, MinFont, MaxFont);
            float w = Math.Max(width, f * widest + PadX), h = Math.Max(height, f * lines * line + PadY);
            float grow = w / width * (h / height);
            if (grow < bestGrow - .001f || grow < bestGrow + .001f && f > best.Font) { best = new Fit(w, h, f, lines); bestGrow = grow; }
        }
        return best;
    }

    static IEnumerable<float> Rows(IReadOnlyList<float> widths, int lines)
    {
        int per = Per(widths.Count, lines);
        for (int i = 0; i < lines; i++) yield return widths.Skip(i * per).Take(per).Sum() + Gap * (Math.Min(per, widths.Count - i * per) - 1);
    }

    static int Per(int parts, int lines) => (parts + lines - 1) / lines;

    internal static string Join(IReadOnlyList<string> parts, int lines)
    {
        int per = Math.Max(1, Per(parts.Count, Math.Max(1, lines)));
        return string.Join("\n", Enumerable.Range(0, (parts.Count + per - 1) / per).Select(i => string.Join("   ", parts.Skip(i * per).Take(per))));
    }

    internal static string Shape(int width, int height) => Shapes.FirstOrDefault(s => s.Width == width && s.Height == height).Name ?? "Custom";

    internal static (string Name, int Width, int Height) NextShape(int width, int height)
        => Shapes[(Array.FindIndex(Shapes, s => s.Width == width && s.Height == height) + 1) % Shapes.Length];

    internal static float TextAlpha(int opacity) => Math.Max(opacity / 100f, MinTextAlpha);
}
