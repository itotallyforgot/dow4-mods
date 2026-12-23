// "Duplicate scheme": on one of the player's own schemes, start a copy to work from, the way the game
// already does for an official scheme. Pure rules are in CopyName.cs.
//
// The game's path, reused as is: on an official scheme its create buttons call
// ArmyPainterViewModel.SetupSchemeCreation(advanced). That enters editing on the working scheme (already
// a copy of the selected one, made by LoadSelectedScheme), puts the name in the rename field and sets
// the identifier the next save uses to "<selected id>_<new short guid>". Nothing is written until Save
// Scheme: CreateSchemeAsync then stamps id, title, faction and editor kind on the working scheme, drops
// its share code because the id changed, and saves it as a new file. Discard Changes leaves nothing.
// We call it on an own scheme, where the game only offers Edit (which saves over the original), and
// replace the suggested name with "<name> copy".
// Design and evidence: dow4/docs/adr/0004-army-painter-style-jump.md
using System;
using System.Collections.Generic;
using Assets.Code.ArmyPainter.Serialization;
using Assets.Code.UI.com.kingart.dow.ui.ViewModels;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArmyPainterStyleJump;

[HarmonyPatch(typeof(ArmyPainterViewModel), nameof(ArmyPainterViewModel.OnUpdate))]
static class GrabPainter { static void Postfix(ArmyPainterViewModel __instance) => SchemeCopy.Grab(__instance); }

static class SchemeCopy
{
    // The painter's view model, valid while its OnUpdate keeps running (the painter screen is open,
    // Basic or Advanced). Same freshness rule as Bulk.Adv.
    const int MaxAgeFrames = 2;
    static ArmyPainterViewModel vm;
    static int vmFrame;
    internal static ArmyPainterViewModel Vm => vm != null && Time.frameCount - vmFrame <= MaxAgeFrames ? vm : null;

    internal static void Grab(ArmyPainterViewModel v)
    {
        vm = v;
        vmFrame = Time.frameCount;
        StyleJumpBehaviour.Wake();
    }

    static bool offered;
    static int offerFrame = -1;
    static Rect button;
    static float lastSh;

    // Whether the game shows Edit Scheme right now, read once per frame.
    internal static bool Offered()
    {
        int f = Time.frameCount;
        if (f == offerFrame) return offered;
        offerFrame = f;
        var v = Vm;
        offered = false;
        if (v == null) return false;
        var sel = v._selectedPreset;
        if (sel == null || sel._schemeData == null || v._showBrowser) return false;
        offered = CopyName.Offered(v._inEditMode, (int)v._currentArmyPainterEditorMode, v._selectedPresetIsRoot, v.IsEditButtonVisible());
        return offered;
    }

    internal static bool Over() => Offered() && lastSh > 0 && StyleJumpBehaviour.MouseScreen(out var m) && button.Contains(new Vector2(m.x, lastSh - m.y));

    internal static void Poll(Keyboard kb)
    {
        if (!Offered()) return;
        bool key = StyleJumpBehaviour.Pressed(kb, Plugin.DuplicateKey.Value);
        bool click = !key && Plugin.ShowDuplicateButton.Value && Mouse._current_k__BackingField?._leftButton_k__BackingField?.wasPressedThisFrame == true && Over();
        if (key || click) Duplicate(Vm);
    }

    static void Duplicate(ArmyPainterViewModel v)
    {
        var src = v._selectedPreset._schemeData;
        string from = v._selectedPreset._TitleWithoutExtention_k__BackingField;
        if (string.IsNullOrWhiteSpace(from)) from = src._Title_k__BackingField;
        string name = CopyName.Next(from, Titles(v, src));
        bool advanced = v._currentArmyPainterEditorMode == ArmyPainterEditorMode.Advanced;

        v.SetupSchemeCreation(advanced);
        offerFrame = -1; // editing now: no button from this frame on
        if (!v._inEditMode) { Bulk.Show($"Could not start a copy of {from}"); return; }
        // The game's working copy drops each custom style's pattern and radial position: take them from the
        // original before the copy is shown, so Save keeps them.
        var copy = v._workingScheme;
        if (copy != null) SchemeStyles.CopyRestAll(src, copy);
        Bulk.Adv?.SlotsModule?._setPreviewDirtyAction?.Invoke();
        var kind = advanced ? ArmyPainterSchemeType.Advanced : ArmyPainterSchemeType.Base;
        foreach (var b in new[] { v._SelectedPresetButton_k__BackingField, v._PreviewRootPresetButton_k__BackingField })
        {
            if (b == null) continue;
            b.RenameablePreset = name;
            b.RefreshPresetTitle(kind);
        }
        Bulk.Show($"Working on {name}. Save Scheme keeps it, Discard Changes drops it.");
        Plugin.L.LogInfo($"duplicate: '{from}' -> '{name}' ({(advanced ? "advanced" : "basic")}), new id {v._editedIdentifier}");
    }

    // Names of the saved schemes of this faction, so the copy gets a free one.
    static List<string> Titles(ArmyPainterViewModel v, ArmyPainterSchemeData src)
    {
        var titles = new List<string>();
        var service = v._armyPainterSchemeService;
        if (service == null) return titles;
        var list = new Il2CppSystem.Collections.Generic.List<ArmyPainterSchemeData>();
        service.GetCustomSchemes(src._Faction_k__BackingField, list, null);
        for (int i = 0; i < list.Count; i++) if (list[i] != null) titles.Add(list[i]._Title_k__BackingField);
        return titles;
    }

    // A small button under the game's scheme name row, only while the game shows Edit Scheme.
    internal static void Draw(float sw, float sh)
    {
        lastSh = sh;
        if (!Plugin.ShowDuplicateButton.Value || !Offered()) { button = default; return; }
        var font = Panel.TextFont();
        int size = Panel.TextSize(font);
        string key = Plugin.DuplicateKey.Value == Key.None ? "" : $" [{Plugin.DuplicateKey.Value}]";
        string text = "Duplicate scheme" + key;
        float w = StyleJumpBehaviour.Measure(font, text, size, FontStyle.Normal) + 28, h = MathF.Ceiling(size * 1.9f);
        float x = Plugin.DuplicateX.Value > 0 ? Plugin.DuplicateX.Value : sw * 0.44f - w / 2;
        float y = Plugin.DuplicateY.Value > 0 ? Plugin.DuplicateY.Value : sh * 0.19f;
        button = new Rect(x, y, w, h);
        Panel.Button(button, text, font, size);
    }
}
