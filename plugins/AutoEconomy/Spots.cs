// Where a new Convergence of Dominion could go, as plain geometry: no game, Unity or BepInEx types, so
// AutoEconomy.Checks can test it. It only ranks spots. The game decides legality and income.
using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoEconomy;

internal readonly struct Disc
{
    internal readonly float X, Y, R;
    internal Disc(float x, float y, float r) { X = x; Y = y; R = r; }
    internal bool Contains(float x, float y) => Spots.Dist2(X, Y, x, y) <= R * R;
}

internal readonly struct Spot
{
    internal readonly float X, Y, NewArea; // NewArea: share of the new circle the Matrix does not cover yet, 0 to 1
    internal Spot(float x, float y, float newArea) { X = x; Y = y; NewArea = newArea; }
}

internal static class Spots
{
    const int Angles = 24, Samples = 160;
    // Distance from a circle's centre as a share of its radius. The rim adds the most new area; the
    // inner rings are there for when the rim is blocked.
    static readonly float[] Rings = { 0.96f, 0.82f, 0.66f };

    internal static float Dist2(float ax, float ay, float bx, float by) => (ax - bx) * (ax - bx) + (ay - by) * (ay - by);

    // Share of the circle (x, y, r) that no disc covers, from evenly spread sample points.
    internal static float NewArea(float x, float y, float r, IReadOnlyList<Disc> cover)
    {
        var near = new List<Disc>();
        foreach (var c in cover) if (Dist2(x, y, c.X, c.Y) < (r + c.R) * (r + c.R)) near.Add(c);
        int free = 0;
        for (int i = 0; i < Samples; i++)
        {
            double d = r * Math.Sqrt((i + 0.5) / Samples), a = i * 2.399963229728653; // golden angle
            float px = x + (float)(d * Math.Cos(a)), py = y + (float)(d * Math.Sin(a));
            bool covered = false;
            foreach (var c in near) if (c.Contains(px, py)) { covered = true; break; }
            if (!covered) free++;
        }
        return free / (float)Samples;
    }

    // Up to max spots for a new circle of radius r, best first, at least spacing apart. matrix: circles
    // that stand now, so a spot must be in one. coming: circles still being built; they count as
    // covered but cannot be built on yet. avoid: discs to stay out of. home: ranks near spots first.
    internal static List<Spot> Candidates(IReadOnlyList<Disc> matrix, IReadOnlyList<Disc> coming, IReadOnlyList<Disc> avoid,
        float r, float minNewArea, float spacing, int max, (float x, float y)? home = null)
    {
        var cover = matrix.Concat(coming).ToList();
        var all = new List<Spot>();
        foreach (var m in matrix)
            foreach (var ring in Rings)
                for (int k = 0; k < Angles; k++)
                {
                    double a = 2 * Math.PI * k / Angles;
                    float x = m.X + (float)(m.R * ring * Math.Cos(a)), y = m.Y + (float)(m.R * ring * Math.Sin(a));
                    if (avoid.Any(d => d.Contains(x, y))) continue;
                    float n = NewArea(x, y, r, cover);
                    if (n >= minNewArea) all.Add(new Spot(x, y, n));
                }
        var picked = new List<Spot>();
        foreach (var s in all.OrderByDescending(s => home is { } h ? Score(s.NewArea, MathF.Sqrt(Dist2(h.x, h.y, s.X, s.Y))) : s.NewArea))
        {
            if (picked.Count >= max) break;
            if (picked.All(p => Dist2(p.X, p.Y, s.X, s.Y) >= spacing * spacing)) picked.Add(s);
        }
        return picked;
    }

    // Income (or new area, which it is proportional to) weighed by how far the spot is from home: Convergences are fragile, so a distant
    // one has to earn more to win. At one reach away a spot counts half.
    internal static float Score(float income, float distanceFromHome, float reach = 150f)
        => income / (1f + Math.Max(0f, distanceFromHome) / reach);

    // Past the game's coverage cap (DominionIncomeCurve) new ground pays at a lower rate, down to nothing.
    // True once a spot pays less than half of the best rate seen this battle.
    internal static bool Capped(float rate, float bestRate) => rate < bestRate * 0.5f;

    // The game's preview does not count circles still being built, so a spot beside one looks better
    // than it will be. Scales the preview by what is left once those circles stand.
    internal static float Expected(float preview, float x, float y, float r, IReadOnlyList<Disc> matrix, IReadOnlyList<Disc> coming)
    {
        if (coming.Count == 0) return preview;
        float now = NewArea(x, y, r, matrix);
        return now <= 0f ? 0f : preview * NewArea(x, y, r, matrix.Concat(coming).ToList()) / now;
    }
}
