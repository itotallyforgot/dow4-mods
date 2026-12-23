// Colour only: copy the colour of a hovered part or list row (Ctrl+Shift+C), paste it onto the hovered
// style (Ctrl+Shift+V), or set it on every ticked row of the paint list ("Set colour").
//
// Only the style's base colour changes (ArmyPainterMaterial._Color). Material, gloss, metal, effect
// layers, pattern and the gradient's own colours stay as they are, so on a gradient this is its first
// colour. HSL styles have no colour of their own (they shift the hue of the piece's texture) and are skipped.
// Every change keeps an automatic checkpoint first and records one game undo step after it, as the game does.
// Design and evidence: dow4/docs/adr/0004-army-painter-style-jump.md
using System.Collections.Generic;
using Assets.Code.ArmyPainter.Serialization;
using Assets.Code.UI.Ingame.Config;
using Assets.Code.UI.com.kingart.dow.ui.DataBindingItems.ArmyPainter;
using UnityEngine;

namespace ArmyPainterStyleJump;

static class Colours
{
    internal static bool Has;
    internal static Color Clip;

    internal static string Text(Color c) => $"{ColourText.Hex(c.r, c.g, c.b)} {ColourText.Name(c.r, c.g, c.b)}";

    internal static void Copy(Color c, string from)
    {
        c.a = 1f;
        Clip = c;
        Has = true;
        Bulk.Show($"Copied the colour {Text(c)} from {from}");
    }

    // Returns how many styles changed. Base colours and custom styles alike, through the slot's material.
    internal static int Set(List<IArmyPainterMaterialSlot> slots, string what, out int skipped)
    {
        skipped = 0;
        var mats = new List<ArmyPainterMaterial>();
        var seen = new HashSet<System.IntPtr>();
        foreach (var s in slots)
        {
            var m = s?.ArmyPainterMaterial;
            if (m == null || !seen.Add(m.Pointer)) continue;
            if (m._materialType == ArmyPainterMaterialType.HSL) { skipped++; continue; }
            mats.Add(m);
        }
        if (mats.Count == 0) return 0;
        Checkpoints.Auto(what);
        foreach (var m in mats)
        {
            var c = Clip;
            c.a = m._Color_k__BackingField.a;
            m._Color_k__BackingField = c;
        }
        SchemeStyles.Finish();
        Plugin.L.LogInfo($"colour: {Text(Clip)} on {mats.Count} styles ({what}), {skipped} HSL skipped");
        return mats.Count;
    }

    internal static string Report(int n, int skipped)
    {
        string done = n == 1 ? "Set the colour on 1 style" : $"Set the colour on {n} styles";
        if (n == 0) done = "Nothing to colour";
        return skipped == 0 ? done : $"{done}; {skipped} HSL {(skipped == 1 ? "style" : "styles")} skipped (no colour of their own)";
    }
}
