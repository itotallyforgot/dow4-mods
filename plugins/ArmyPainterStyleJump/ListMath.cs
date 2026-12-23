// Order, paging and layout of the paint list. No Unity types, so ArmyPainterStyleJump.Checks can run it.
using System;

namespace ArmyPainterStyleJump;

static class ListMath
{
    internal const int MaxRows = 12, MinRows = 3;

    // Fewest parts first, since those are the hard ones to hover; then by name, then in the order found.
    internal static int Compare((int parts, string name, int index) a, (int parts, string name, int index) b)
    {
        int c = a.parts.CompareTo(b.parts);
        if (c == 0) c = string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
        return c != 0 ? c : a.index.CompareTo(b.index);
    }

    internal static int Pages(int count, int perPage) => Math.Max(1, (count + perPage - 1) / perPage);
    internal static int ClampPage(int page, int count, int perPage) => Math.Clamp(page, 0, Pages(count, perPage) - 1);
    internal static int Shown(int page, int count, int perPage) => Math.Clamp(count - page * perPage, 0, perPage);

    // Row index on the page under y, or -1.
    internal static int RowAt(float y, float firstRowY, float rowH, int shown)
    {
        if (y < firstRowY) return -1;
        int i = (int)((y - firstRowY) / rowH);
        return i < shown ? i : -1;
    }

    internal static int RowsThatFit(float height, float rowH) => Math.Clamp((int)(height / rowH), MinRows, MaxRows);

    // The longest start of the text that fits, with dots when it was cut.
    internal static string Fit(string text, float max, Func<string, float> measure)
    {
        if (string.IsNullOrEmpty(text) || measure(text) <= max) return text;
        int lo = 0, hi = text.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (measure(Cut(text, mid)) <= max) lo = mid; else hi = mid - 1;
        }
        return Cut(text, lo);
    }

    static string Cut(string text, int length) => text.Substring(0, length).TrimEnd() + "...";
}
