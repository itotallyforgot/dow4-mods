// Ctrl+C / Ctrl+V across schemes: the copied style's values are kept from the moment of Ctrl+C.
// Design and evidence: dow4/docs/adr/0004-army-painter-style-jump.md
using Assets.Code.ArmyPainter;
using Assets.Code.ArmyPainter.Serialization;
using Assets.Code.UI.com.kingart.dow.ui.DataBindingItems.ArmyPainter;

namespace ArmyPainterStyleJump;

// Keeps the style taken with Ctrl+C. The game's own copy is a reference to the live style, and it is
// dropped whenever editing starts or ends, so on its own it never reaches another scheme.
static class StyleClip
{
    static ArmyPainterMaterial held;
    static ArmyPainterMaterialCopyFlags flags;
    static string name;

    static ArmyPainterMaterialCopyPayload Payload(ArmyPainterCopyClipboard clip) => clip?._CopiedPayload_k__BackingField?.TryCast<ArmyPainterMaterialCopyPayload>();

    static void Put(ArmyPainterCopyClipboard clip) => clip._CopiedPayload_k__BackingField = new ArmyPainterMaterialCopyPayload(held, flags).TryCast<IAbstractArmyPainterCopyPayload>();

    internal static bool Copy(ArmyPainterCopyPasteSection section, string styleName)
    {
        if (!section.TryCopy()) return false;
        name = styleName;
        held = null;
        var clip = section.CopyClipBoard;
        var copied = Payload(clip);
        if (copied?._CopiedMaterial_k__BackingField == null) return true; // one of the simple colours
        held = SchemeStyles.Clone(copied._CopiedMaterial_k__BackingField);
        flags = copied._CopyFlags_k__BackingField;
        Put(clip); // values as they were at Ctrl+C, even if the style is edited before pasting
        return true;
    }

    // The held style is only lent to the game for this one paste. Left in place it would also feed the
    // game's paste onto selected parts, which looks the style up by id in a scheme that may not have it.
    internal static bool Paste(ArmyPainterCopyPasteSection section, out string pasted)
    {
        var clip = section.CopyClipBoard;
        var there = clip?._CopiedPayload_k__BackingField;
        bool lend = held != null && clip != null && there == null;
        var now = Payload(clip)?._CopiedMaterial_k__BackingField;
        pasted = lend || held == null || (now != null && now.Pointer == held.Pointer) ? name : null; // null: copied with the game's button
        if (lend) Put(clip);
        try { return section.TryPaste(); }
        finally { if (lend) clip._CopiedPayload_k__BackingField = null; }
    }
}
