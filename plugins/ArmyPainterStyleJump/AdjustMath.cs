// Offset math for the Global Adjust panel. No Unity types, so ArmyPainterStyleJump.Checks can run it.
// An offset is a fraction of a value's own range, -1..1, in the on-screen sense ("more" is +).
using System;

namespace ArmyPainterStyleJump;

static class AdjustMath
{
    // The value for a material: its baseline moved by offset of its range. The baseline is kept by the
    // caller, so an offset that clamped and then returns to 0 restores the baseline exactly.
    internal static float Apply(float baseValue, float offset, float lo, float hi, bool invert)
        => Math.Clamp(baseValue + (invert ? -offset : offset) * (hi - lo), lo, hi);

    // A stored value as the 0..1 fraction its editor slider shows.
    internal static float Display(float v, float lo, float hi, bool invert)
    {
        float f = hi > lo ? Math.Clamp((v - lo) / (hi - lo), 0f, 1f) : 0f;
        return invert ? 1f - f : f;
    }

    // Mouse x over a slider track to an offset; snaps to 0 near the centre so "no change" is easy to hit.
    internal static float OffsetFromMouse(float x, float trackX, float trackW)
    {
        float v = Math.Clamp(2f * (x - trackX) / trackW - 1f, -1f, 1f);
        return MathF.Abs(v) < 0.02f ? 0f : v;
    }

    internal static float Step(float offset, float delta) => Math.Clamp(offset + delta, -1f, 1f);

    // True when something other than the panel changed a value it wrote (game undo, style editor).
    internal static bool Stale(float current, float written) => MathF.Abs(current - written) > 1e-4f;
}
