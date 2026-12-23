// Painter Pivots (internal name Army Painter Style Jump) for Dawn of War IV.
// In the Advanced painter, labels the style the hovered model piece uses and opens that style's
// editor on a hotkey. The editor opens through the slot's own ClickEdit, which publishes the same
// ArmyPainterMaterialStartEditMessage as its Edit button, so edits reach every piece using the style.
// G opens the Global Adjust panel (Panel.cs), L the list of paints on the model (PaintList.cs), I the style import
// (StyleImport.cs). Ctrl+C / Ctrl+V copy and paste the hovered piece's style through the game's own copy/paste,
// and the copy is kept for pasting into other schemes (StyleClip.cs); Ctrl+Shift+C / V copy and paste the
// colour only, and ticked list rows take one colour at once (Colours.cs). K keeps and restores checkpoints
// (Checkpoints.cs). The Pivots button lists every tool; at most the list plus one tool are open, and Tab
// drives them from the keyboard (Tools.cs). J (or a button) duplicates an own scheme in Basic or Advanced
// through the game's own copy path (SchemeCopy.cs).
// Menu only: nothing happens outside the painter screen.
// Design and evidence: dow4/docs/adr/0004-army-painter-style-jump.md
using System.Collections.Generic;
using Dow4Shared;
using System;
using Assets.Code.ArmyPainter.Input;
using Assets.Code.UI.com.kingart.dow.ui.DataBindingItems.ArmyPainter;
using Assets.Code.UI.com.kingart.dow.ui.DataBindingItems.ArmyPainter.Messages;
using Assets.Code.UI.com.kingart.dow.ui.ViewModels;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ArmyPainterStyleJump;

[BepInPlugin(Guid, "Painter Pivots", Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "dow4.armypainterstylejump";
    public const string Version = "1.4.1";

    internal static ManualLogSource L;
    internal static ConfigEntry<Key> Hotkey, BulkUpKey, BulkDownKey, CopyKey, PasteKey, PanelKey, ListKey, ImportKey, DuplicateKey, CheckpointKey;
    internal static ConfigEntry<float> BulkStep;
    internal static ConfigEntry<int> BulkLayer;
    internal static ConfigEntry<string> BulkLayerName;
    internal static ConfigEntry<bool> ShowLabel, Verbose, CopyNeedsCtrl, ShowDuplicateButton, ShowPivots, ShowToolKeys;
    internal static ConfigEntry<int> OffsetX, OffsetY, FontSize, PanelX, PanelY, ListX, ListY, ImportX, ImportY, DuplicateX, DuplicateY, ToolX, ToolY, PivotsX, PivotsY;

    public override void Load()
    {
        L = Log;
        // MCM layout: features first, then placement, then Debug (collapsed). cfg sections unchanged.
        const string Jump = "Hover and edit", Copy = "Copy and paste", Paints = "Paint list", Import = "Style import", Keep = "Checkpoints", Dup = "Duplicate scheme", Adjust = "Global Adjust", Layout = "Label and panel position", Debug = "Debug";
        ShowLabel = Config.Bind("General", "ShowLabel", true, McmLayout.Desc("Show the hovered piece's style next to the cursor.", Jump, 100, "Show hover label"));
        ShowToolKeys = Config.Bind("Label", "ShowToolKeys", true, McmLayout.Desc("Add a third line to the hover label with the tool keys. Off shows the bare label.", Jump, 95, "Show tool keys on the label"));
        ShowPivots = Config.Bind("Pivots", "ShowButton", true, McmLayout.Desc("Show the Pivots button in the Advanced painter. It lists every tool with its key.", Jump, 85, "Show Pivots button"));
        Hotkey = Config.Bind("General", "Hotkey", Key.F, McmLayout.Desc("While hovering a model piece in the Advanced painter, opens the editor for the style that piece uses.", Jump, 90, "Edit style key"));
        CopyKey = Config.Bind("CopyPaste", "CopyKey", Key.C, McmLayout.Desc("While hovering a model piece in the Advanced painter, copies the style that piece uses.", Copy, 100, "Copy key"));
        PasteKey = Config.Bind("CopyPaste", "PasteKey", Key.V, McmLayout.Desc("While hovering a model piece, pastes the copied style onto the style that piece uses.", Copy, 90, "Paste key"));
        CopyNeedsCtrl = Config.Bind("CopyPaste", "RequireCtrl", true, McmLayout.Desc("Copy and paste keys need Ctrl held (Ctrl+C / Ctrl+V).", Copy, 80, "Require Ctrl"));
        ListKey = Config.Bind("List", "ListKey", Key.L, McmLayout.Desc("In the Advanced painter, shows or hides the list of every paint on the current model, fewest parts first.", Paints, 100, "Paint list key"));
        ImportKey = Config.Bind("Import", "ImportKey", Key.I, McmLayout.Desc("In the Advanced painter, shows or hides the panel that brings custom styles over from another saved scheme.", Import, 100, "Style import key"));
        CheckpointKey = Config.Bind("Checkpoints", "Key", Key.K, McmLayout.Desc("In the Advanced painter, shows or hides the checkpoints: copies of the scheme you keep while editing and can go back to.", Keep, 100, "Checkpoints key"));
        // Named Key, not DuplicateKey: 1.3.0 wrote D under the old name, and D also moves the camera.
        DuplicateKey = Config.Bind("Duplicate", "Key", Key.J, McmLayout.Desc("On one of your own schemes (Basic or Advanced, not while editing), starts a copy to work from. The original stays as it is; Save Scheme keeps the copy.", Dup, 100, "Duplicate scheme key"));
        ShowDuplicateButton = Config.Bind("Duplicate", "ShowButton", true, McmLayout.Desc("Show a Duplicate scheme button under the scheme name while duplicating is possible.", Dup, 90, "Show duplicate button"));
        PanelKey = Config.Bind("Panel", "PanelKey", Key.G, McmLayout.Desc("In the Advanced painter, shows or hides the Global Adjust panel (Dirt, Gloss, Metallic, Emission on every style).", Adjust, 100, "Panel key"));
        BulkUpKey = Config.Bind("Bulk", "RaiseKey", Key.PageUp, McmLayout.Desc("In the Advanced painter, raises the bulk layer (Dirt by default) on every style of the scheme.", Adjust, 90, "Raise layer key"));
        BulkDownKey = Config.Bind("Bulk", "LowerKey", Key.PageDown, McmLayout.Desc("Lowers the bulk layer on every style of the scheme.", Adjust, 80, "Lower layer key"));
        BulkStep = Config.Bind("Bulk", "Step", 0.1f, McmLayout.Desc("Change per key press (0.1 = 10%).", Adjust, 70, "Step per press", new AcceptableValueRange<float>(0.01f, 1f)));
        BulkLayerName = Config.Bind("Bulk", "LayerName", "Dirt", McmLayout.Desc("Bulk keys act on the effect layer whose on-screen title contains this text (as shown in the style editor).", Adjust, 60, "Layer name"));
        BulkLayer = Config.Bind("Bulk", "Layer", 0, McmLayout.Desc("Effect layer 1-4 to use instead of matching LayerName. 0 = match by name.", Adjust, 50, "Layer number", new AcceptableValueRange<int>(0, 4)));
        OffsetX = Config.Bind("Label", "LabelOffsetX", 20, McmLayout.Desc("Label position right of the cursor, in pixels.", Layout, 100, "Label offset X"));
        OffsetY = Config.Bind("Label", "LabelOffsetY", 16, McmLayout.Desc("Label position below the cursor, in pixels.", Layout, 90, "Label offset Y"));
        FontSize = Config.Bind("Label", "LabelFontSize", 20, McmLayout.Desc("Label text size in pixels. 0 uses the game's default label size.", Layout, 80, "Label font size"));
        PanelX = Config.Bind("Panel", "PanelX", 0, McmLayout.Desc("Old (1.3.0) Global Adjust left edge, still read this version when Tool X is 0.", Layout, 12, "Old: Panel X"));
        PanelY = Config.Bind("Panel", "PanelY", 0, McmLayout.Desc("Old (1.3.0) Global Adjust top edge, still read this version when Tool Y is 0.", Layout, 11, "Old: Panel Y"));
        ListX = Config.Bind("List", "ListX", 0, McmLayout.Desc("Paint list left edge in pixels. 0 = docked at the right edge.", Layout, 50, "Paint list X"));
        ListY = Config.Bind("List", "ListY", 0, McmLayout.Desc("Paint list top edge in pixels. 0 = docked at the right edge, under the party box.", Layout, 40, "Paint list Y"));
        ToolX = Config.Bind("Tools", "ToolX", 0, McmLayout.Desc("Left edge of the open tool (Global Adjust, style import, checkpoints, keys) in pixels. 0 = docked left of the paint list.", Layout, 70, "Tool X"));
        ToolY = Config.Bind("Tools", "ToolY", 0, McmLayout.Desc("Top edge of the open tool in pixels. 0 = docked beside the paint list.", Layout, 60, "Tool Y"));
        PivotsX = Config.Bind("Pivots", "ButtonX", 0, McmLayout.Desc("Pivots button left edge in pixels. 0 = right edge, under the party box.", Layout, 35, "Pivots button X"));
        PivotsY = Config.Bind("Pivots", "ButtonY", 0, McmLayout.Desc("Pivots button top edge in pixels. 0 = under the party box.", Layout, 34, "Pivots button Y"));
        ImportX = Config.Bind("Import", "ImportX", 0, McmLayout.Desc("Old (1.3.0) style import left edge, still read this version when Tool X is 0.", Layout, 9, "Old: Style import X"));
        ImportY = Config.Bind("Import", "ImportY", 0, McmLayout.Desc("Old (1.3.0) style import top edge, still read this version when Tool Y is 0.", Layout, 8, "Old: Style import Y"));
        DuplicateX = Config.Bind("Duplicate", "ButtonX", 0, McmLayout.Desc("Duplicate button left edge in pixels. 0 = under the scheme name.", Layout, 20, "Duplicate button X"));
        DuplicateY = Config.Bind("Duplicate", "ButtonY", 0, McmLayout.Desc("Duplicate button top edge in pixels. 0 = under the scheme name.", Layout, 19, "Duplicate button Y"));
        Verbose = Config.Bind("Debug", "VerboseLogging", false, McmLayout.Desc("Log each newly hovered style, each jump and why the label or hotkey is held back.", Debug, 100, "Verbose logging"));
        McmLayout.ConnectWhenLoaded(this, new Dictionary<string, int> { { Jump, 90 }, { Copy, 80 }, { Paints, 75 }, { Import, 72 }, { Keep, 71 }, { Dup, 70 }, { Adjust, 69 }, { Layout, 40 }, { Debug, McmLayout.DebugOrder } }, Log);
        new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);
        StyleJumpBehaviour.Instance = AddComponent<StyleJumpBehaviour>();
        L.LogInfo($"Painter Pivots {Version} loaded: hotkey={Hotkey.Value} label={ShowLabel.Value} bulk={BulkUpKey.Value}/{BulkDownKey.Value} on '{BulkLayerName.Value}' copy={(CopyNeedsCtrl.Value ? "Ctrl+" : "")}{CopyKey.Value}/{PasteKey.Value} panel={PanelKey.Value} list={ListKey.Value} import={ImportKey.Value} checkpoints={CheckpointKey.Value} duplicate={DuplicateKey.Value}");
    }
}

static class Hover
{
    internal static ArmyPainterAdvancedSlotModule Module;
    internal static ArmyPainterPartSelectionInputMode Picker;
    internal static AbstractStyleSlotViewModel Slot; // null when the piece's slot is not an editable style row
    internal static IArmyPainterMaterialSlot Raw;
    internal static string Name, Material;
    internal static Color Swatch;
    internal static int Parts;

    internal static ArmyPainterCopyPasteSection Section; // the game's own copy/paste for the hovered slot

    internal static void Clear() { Module = null; Slot = null; Raw = null; Section = null; }

    static int refreshedFrame = -1;

    // Re-read what a paste or the style editor can change, so the label shows the new colour without
    // re-hovering. Called after a paste and when the label is drawn, at most once per frame unless forced.
    internal static void Refresh(bool force = false)
    {
        if (Raw == null) return;
        int f = Time.frameCount;
        if (!force && f == refreshedFrame) return;
        refreshedFrame = f;
        Swatch = Raw.Color;
        Material = Raw.ArmyPainterMaterial?.DisplayName;
    }

    internal static void Set(ArmyPainterAdvancedSlotModule module, IArmyPainterMaterialSlot raw, Vector2Int part)
    {
        if (Raw != null && Raw.Pointer == raw.Pointer) return;
        Module = module;
        Raw = raw;
        Slot = raw.TryCast<AbstractStyleSlotViewModel>();
        Section = Slot?._CopyPasteSection_k__BackingField ?? raw.TryCast<AdvancedModeSimpleColorSlotViewModel>()?._CopyPasteSection_k__BackingField;
        Swatch = raw.Color;
        Material = raw.ArmyPainterMaterial?.DisplayName;
        Parts = Slot?.TargetList?.Count ?? 0;
        Name = NameOf(Slot, Material);
        if (Plugin.Verbose.Value)
            Plugin.L.LogInfo($"hover part=({part.x},{part.y}) title='{Slot?.Title}' button='{Slot?.ButtonText}' id='{Slot?.Identifier}' " +
                             $"material='{Material}' parts={Parts} editable={Slot != null} type={raw.TryCast<Il2CppSystem.Object>()?.GetIl2CppType().FullName}");
    }

    internal static string NameOf(AbstractStyleSlotViewModel slot, string material)
        => First(slot?.Title, slot?.ButtonText, slot?.Identifier, material, "(unnamed style)");

    static string First(params string[] s) => Array.Find(s, x => !string.IsNullOrWhiteSpace(x));
}

[HarmonyPatch(typeof(ArmyPainterAdvancedSlotModule), nameof(ArmyPainterAdvancedSlotModule.HandleBodyPartHovered))]
static class OnPartHovered
{
    static void Postfix(ArmyPainterAdvancedSlotModule __instance, BodyPartHoveredMessage obj)
    {
        try
        {
            if (PaintList.Over() || StyleImport.Over()) return; // a list row is the hover target, not the part behind a panel
            var map = __instance._targetToSlot;
            if (obj == null || !__instance.IsActive || map == null
                || !map.TryGetValue(obj.BodyPart, out var raw) || raw == null) { Hover.Clear(); return; }
            Hover.Set(__instance, raw, obj.BodyPart);
            StyleJumpBehaviour.Wake();
        }
        catch (Exception e) { Hover.Clear(); Plugin.L.LogError($"hover failed: {e}"); }
    }
}

[HarmonyPatch(typeof(ArmyPainterAdvancedSlotModule), nameof(ArmyPainterAdvancedSlotModule.Cleanup))]
static class OnSlotsCleanup { static void Postfix() => Hover.Clear(); }

[HarmonyPatch(typeof(ArmyPainterAdvancedModule), nameof(ArmyPainterAdvancedModule.OnHide))]
static class OnAdvancedHide { static void Postfix() { PaintList.Close(); StyleImport.Close(); Hover.Clear(); Bulk.Drop(); Panel.Close(); Tools.Close(); } }

[HarmonyPatch(typeof(ArmyPainterViewModel), nameof(ArmyPainterViewModel.CopySelectedSlot))]
static class SkipGameCopy
{
    static bool Prefix(ref bool __result)
    {
        if (!StyleJumpBehaviour.OwnsCopyPaste()) return true;
        if (Plugin.Verbose.Value) Plugin.L.LogInfo("game copy skipped: hover copy handles it");
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(ArmyPainterViewModel), nameof(ArmyPainterViewModel.PasteSelectedSlot))]
static class SkipGamePaste
{
    static bool Prefix(ref bool __result)
    {
        if (!StyleJumpBehaviour.OwnsCopyPaste()) return true;
        if (Plugin.Verbose.Value) Plugin.L.LogInfo("game paste skipped: hover paste handles it");
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(ArmyPainterPartSelectionInputMode), nameof(ArmyPainterPartSelectionInputMode.Update))]
static class GrabPicker { static void Postfix(ArmyPainterPartSelectionInputMode __instance) => Hover.Picker = __instance; }

public class StyleJumpBehaviour : MonoBehaviour
{
    public StyleJumpBehaviour(IntPtr ptr) : base(ptr) { }

    // Disabled outside the painter so Update and OnGUI cost nothing in battle. Wake comes from the
    // Harmony hooks (GrabAdvanced every painter frame, and each hover), which run whether or not
    // this component is enabled, so it can always be switched back on.
    internal static StyleJumpBehaviour Instance;
    static bool awake = true, canSleep = true;

    // Runs inside game update hooks: never throws.
    internal static void Wake()
    {
        if (awake || Instance == null) return;
        awake = true;
        try { Instance.enabled = true; }
        catch (Exception e) { Plugin.L.LogError($"could not re-enable the painter component: {e}"); }
    }

    static bool guiSeen;
    static string lastBlock;
    static int readyFrame = -1;
    static bool readyValue;

    // The gate, evaluated once per frame (Update and every OnGUI event of that frame share it).
    static bool Ready()
    {
        int f = Time.frameCount;
        if (f == readyFrame) return readyValue;
        readyFrame = f;
        var why = Blocked();
        if (why != lastBlock && Plugin.Verbose.Value) Plugin.L.LogInfo($"gate: {why ?? "open"}");
        lastBlock = why;
        return readyValue = why == null;
    }

    // The game build strips many Unity getters (Keyboard.current, Mouse.current, Event.current,
    // Screen.width/height, GUIStyle's constructor and CalcSize, GUI.color, InputField.isFocused).
    // Calling one throws "Method unstripping failed". Everything below reads backing fields or calls
    // methods confirmed to have native bodies in the xref cache (ADR 0004). Keyboard: Keys.Current (Shared).

    internal static bool MouseScreen(out Vector2 pos)
    {
        pos = default;
        var m = Mouse._current_k__BackingField;
        var ctl = m?._position_k__BackingField;
        if (ctl == null) return false;
        pos = ctl.ReadValue();
        return true;
    }

    static string Blocked()
    {
        var m = Hover.Module;
        if (m == null || !m.IsActive) return "slot module inactive";
        var adv = m._parent;
        // InEditMode only means the Advanced editor is open. Browsing styles is SelectingLayer;
        // EditingLayer is a style editor already open, the decal states are the decal tab.
        if (adv == null || adv.CurrentState != ArmyPainterAdvancedModeState.SelectingLayer) return $"state {adv?.CurrentState}";
        // The game's own test from part picking; uGUI's IsPointerOverGameObject is always true here
        // because the painter screen is a full-screen canvas.
        var picker = Hover.Picker;
        if (!PaintList.OnRow && picker != null && MouseScreen(out var pos) && picker.OverUI(pos)) return "pointer over UI";
        return Typing() ? "text field focused" : null;
    }

    internal static bool TypingNow() => Typing();

    static bool Typing()
    {
        try
        {
            var go = EventSystem.current?.currentSelectedGameObject;
            if (go == null) return false;
            var tmp = go.GetComponent(Il2CppInterop.Runtime.Il2CppType.Of<TMPro.TMP_InputField>())?.TryCast<TMPro.TMP_InputField>();
            if (tmp != null && tmp.m_AllowInput) return true;
            var ui = go.GetComponent(Il2CppInterop.Runtime.Il2CppType.Of<UnityEngine.UI.InputField>())?.TryCast<UnityEngine.UI.InputField>();
            return ui != null && ui.m_AllowInput;
        }
        catch { return false; } // a style editor (EditingLayer) already blocks the hex field
    }

    static bool Held(Keyboard kb, Key a, Key b) => kb[a].isPressed || kb[b].isPressed;

    // A single key without Ctrl or Alt, and not while typing. None switches a key off.
    internal static bool Pressed(Keyboard kb, Key key)
        => kb != null && key != Key.None && kb[key].wasPressedThisFrame && !Held(kb, Key.LeftCtrl, Key.RightCtrl) && !Held(kb, Key.LeftAlt, Key.RightAlt) && !Typing();

    void Update()
    {
        var kb0 = Keys.Current;
        if (SchemeCopy.Vm != null)
        {
            try { SchemeCopy.Poll(kb0); } catch (Exception e) { if (++dupFailures <= 3) Plugin.L.LogError($"duplicate failed: {e}"); }
            try { Checkpoints.Watch(); } catch (Exception e) { if (++keepFailures <= 3) Plugin.L.LogError($"checkpoints failed: {e}"); }
        }
        else if (Checkpoints.Count > 0) Checkpoints.Clear("left the painter");
        if (Bulk.Adv != null)
        {
            // The menu first (it lies on top), then the list: each leaves clicks it does not own alone.
            try { Tools.Poll(kb0); } catch (Exception e) { if (++toolFailures <= 3) Plugin.L.LogError($"tools input failed: {e}"); }
            try { PaintList.Poll(kb0); } catch (Exception e) { if (++listFailures <= 3) Plugin.L.LogError($"paint list input failed: {e}"); }
            try { Checkpoints.Poll(kb0); } catch (Exception e) { if (++keepFailures <= 3) Plugin.L.LogError($"checkpoints input failed: {e}"); }
            try { StyleImport.Poll(kb0); } catch (Exception e) { if (++importFailures <= 3) Plugin.L.LogError($"style import failed: {e}"); }
            try { Panel.Poll(kb0); } catch (Exception e) { if (++panelFailures <= 3) Plugin.L.LogError($"panel input failed: {e}"); }
            try { Bulk.Poll(kb0); } catch (Exception e) { if (++jumpFailures <= 3) Plugin.L.LogError($"bulk poll failed: {e}"); }
        }
        else if (Hover.Raw == null && SchemeCopy.Vm == null)
        {
            // Not in the painter: nothing to poll or draw until a hook wakes this component.
            if (canSleep)
            {
                try { awake = false; enabled = false; }
                catch (Exception e) { awake = true; canSleep = false; Plugin.L.LogError($"could not disable the painter component, staying on: {e}"); }
            }
            return;
        }
        if (Hover.Raw == null) return;
        try { CopyPaste(kb0); } catch (Exception e) { if (++jumpFailures <= 3) Plugin.L.LogError($"copy/paste failed: {e}"); }
        if (Hover.Slot == null) return;
        try
        {
            var kb = kb0;
            if (kb == null || !kb[Plugin.Hotkey.Value].wasPressedThisFrame) return;
            if (Held(kb, Key.LeftCtrl, Key.RightCtrl) || Held(kb, Key.LeftAlt, Key.RightAlt)) return;
            if (!Ready()) return;
            var slot = Hover.Slot;
            if (Plugin.Verbose.Value) Plugin.L.LogInfo($"jump: editing '{Hover.Name}'");
            slot.ClickEdit();
        }
        catch (Exception e) { if (++jumpFailures <= 3) Plugin.L.LogError($"jump failed: {e}"); }
    }

    static int jumpFailures;

    static bool CtrlOk(Keyboard kb) => Held(kb, Key.LeftCtrl, Key.RightCtrl) == Plugin.CopyNeedsCtrl.Value && !Held(kb, Key.LeftAlt, Key.RightAlt) && !Held(kb, Key.LeftShift, Key.RightShift);

    // Ctrl+Shift with the copy or paste key: the colour only.
    static bool ColourKeys(Keyboard kb) => Held(kb, Key.LeftCtrl, Key.RightCtrl) && Held(kb, Key.LeftShift, Key.RightShift) && !Held(kb, Key.LeftAlt, Key.RightAlt);

    // Copy or paste the hovered piece's style through its slot's own ArmyPainterCopyPasteSection,
    // the same TryCopy/TryPaste the game's copy and paste buttons call, so the game checks the
    // payload type, applies the paste and records the undo step. StyleClip keeps the copied values.
    static void CopyPaste(Keyboard kb)
    {
        if (kb == null) return;
        bool copy = kb[Plugin.CopyKey.Value].wasPressedThisFrame, paste = !copy && kb[Plugin.PasteKey.Value].wasPressedThisFrame;
        if (!(copy || paste)) return;
        if (ColourKeys(kb))
        {
            if (!Ready()) return;
            if (copy) { Colours.Copy(Hover.Swatch, Hover.Name); return; }
            if (!Colours.Has) { Bulk.Show($"No colour copied yet: Ctrl+Shift+{Plugin.CopyKey.Value} over a part first"); return; }
            int n = Colours.Set(new List<IArmyPainterMaterialSlot> { Hover.Raw }, $"pasting a colour on {Hover.Name}", out int skipped);
            try { Hover.Refresh(force: true); } catch { }
            Bulk.Show(n > 0 ? $"Pasted the colour {Colours.Text(Colours.Clip)} onto {Hover.Name}" : Colours.Report(n, skipped));
            return;
        }
        if (!CtrlOk(kb) || !Ready()) return;
        var sec = Hover.Section;
        if (sec == null) { Bulk.Show($"{Hover.Name} has no copy/paste"); return; }
        if (copy)
        {
            bool ok = StyleClip.Copy(sec, Hover.Name);
            Bulk.Show(ok ? $"Copied {Hover.Name}" : $"Could not copy {Hover.Name}");
        }
        else
        {
            bool ok = StyleClip.Paste(sec, out var copiedName);
            if (ok) { try { Hover.Refresh(force: true); } catch { } }
            Bulk.Show(ok ? $"Pasted {copiedName ?? "style"} onto {Hover.Name}" : $"Nothing to paste onto {Hover.Name}");
        }
        if (Plugin.Verbose.Value) Plugin.L.LogInfo($"{(copy ? "copy" : "paste")}: '{Hover.Name}'");
    }

    // True while one of this mod's copy/paste keys is down over a hovered piece: the game's own
    // copy/paste of the selected part (bound to the same keys, ArmyPainterCopyPaste input layer)
    // is then skipped so one press never copies or pastes twice.
    internal static bool OwnsCopyPaste()
    {
        var kb = Keys.Current;
        if (kb == null || Hover.Raw == null) return false;
        if (!(kb[Plugin.CopyKey.Value].isPressed || kb[Plugin.PasteKey.Value].isPressed)) return false;
        if (!ColourKeys(kb) && (Hover.Section == null || !CtrlOk(kb))) return false;
        return Blocked() == null;
    }

    void OnGUI()
    {
        if (!guiSeen && Plugin.Verbose.Value) { guiSeen = true; Plugin.L.LogInfo("OnGUI running"); }
        Tools.BeginDraw();
        // Basic painter or not editing: only the duplicate button and the notice.
        if (SchemeCopy.Vm != null && dupDrawFailures == 0)
        {
            try { var c3 = Camera.main; if (c3 != null) SchemeCopy.Draw(c3.pixelWidth, c3.pixelHeight); }
            catch (Exception e) { ++dupDrawFailures; Plugin.L.LogError($"duplicate button drawing failed, hiding it: {e}"); }
        }
        // The list first: the tool docks beside it.
        if (Bulk.Adv != null && listDrawFailures == 0)
        {
            try { var c1 = Camera.main; if (c1 != null) PaintList.Draw(c1.pixelWidth, c1.pixelHeight); }
            catch (Exception e) { ++listDrawFailures; PaintList.Close(); Plugin.L.LogError($"paint list drawing failed, hiding it: {e}"); }
        }
        if (Bulk.Adv != null && panelDrawFailures == 0)
        {
            try { var c0 = Camera.main; if (c0 != null) Panel.Draw(c0.pixelWidth, c0.pixelHeight); }
            catch (Exception e) { if (++panelDrawFailures == 1) { Panel.Visible = false; Plugin.L.LogError($"panel drawing failed, hiding it: {e}"); } }
        }
        if (Bulk.Adv != null && importDrawFailures == 0)
        {
            try { var c2 = Camera.main; if (c2 != null) StyleImport.Draw(c2.pixelWidth, c2.pixelHeight); }
            catch (Exception e) { ++importDrawFailures; StyleImport.Visible = false; Plugin.L.LogError($"style import drawing failed, hiding it: {e}"); }
        }
        if (Bulk.Adv != null && keepDrawFailures == 0)
        {
            try { var c4 = Camera.main; if (c4 != null) Checkpoints.Draw(c4.pixelWidth, c4.pixelHeight); }
            catch (Exception e) { ++keepDrawFailures; Checkpoints.Visible = false; Plugin.L.LogError($"checkpoints drawing failed, hiding them: {e}"); }
        }
        // Last of the panels: the Pivots button and its menu lie on top, then the keyboard focus frame.
        if (Bulk.Adv != null && toolDrawFailures == 0)
        {
            try { var c5 = Camera.main; if (c5 != null) { Tools.Draw(c5.pixelWidth, c5.pixelHeight); Tools.DrawFocus(); } }
            catch (Exception e) { ++toolDrawFailures; Tools.Close(); Plugin.L.LogError($"Pivots button drawing failed, hiding it: {e}"); }
        }
        Tools.EndDraw();
        if (SchemeCopy.Vm != null || Bulk.Adv != null)
        {
            try { var c6 = Camera.main; if (c6 != null) Bulk.DrawToast(c6.pixelWidth); }
            catch (Exception e) { if (++toastFailures == 1) Plugin.L.LogError($"notice drawing failed: {e}"); }
        }
        if (labelFailures > 0) return;
        if (Hover.Raw == null || !Plugin.ShowLabel.Value || PaintList.OnRow) return;
        try
        {
            if (!Ready()) return;
            var cam = Camera.main;
            if (cam == null || !MouseScreen(out var p)) return;
            try { Hover.Refresh(); } catch { }
            float sw0 = cam.pixelWidth, sh0 = cam.pixelHeight;
            var mouse = new Vector2 { x = p.x, y = sh0 - p.y }; // screen (bottom-left) to GUI (top-left)
            string line1 = Hover.Name;
            if (!string.IsNullOrWhiteSpace(Hover.Material) && Hover.Material != Hover.Name) line1 += $"  ({Hover.Material})";
            string cp = Hover.Section == null ? "" : $"   [{(Plugin.CopyNeedsCtrl.Value ? "Ctrl+" : "")}{Plugin.CopyKey.Value}/{Plugin.PasteKey.Value}] copy/paste";
            string line2 = (Hover.Slot != null ? $"{Hover.Parts} parts   [{Plugin.Hotkey.Value}] edit" : "not an editable style") + cp;
            string line3 = Plugin.ShowToolKeys.Value ? ToolKeys() : null;
            // Font size: GUIStyle.fontSize has no setter and GUI.matrix is stripped, so the size comes
            // from rich text <size> tags when the skin's label supports them (same rule as the panel).
            var font = Panel.TextFont();
            int size = Panel.TextSize(font);
            bool rich = GUI.skin.label.richText && Plugin.FontSize.Value > 0;
            float lineH = MathF.Ceiling(size * 1.3f), pad = MathF.Ceiling(size * 0.4f), sq = MathF.Ceiling(size * 1.1f);
            float textW = Math.Max(Measure(font, line1, size, FontStyle.Bold), Measure(font, line2, size, FontStyle.Normal));
            if (line3 != null) textW = Math.Max(textW, Measure(font, line3, size, FontStyle.Normal));
            float w = pad + sq + pad + textW + pad, h = pad + (line3 != null ? 3 : 2) * lineH + pad;
            float x = mouse.x + Plugin.OffsetX.Value, y = mouse.y + Plugin.OffsetY.Value;
            if (x + w > sw0) x = mouse.x - Plugin.OffsetX.Value - w;
            if (y + h > sh0) y = mouse.y - Plugin.OffsetY.Value - h;
            Panel.Shade(new Rect(x, y, w, h), 2);
            GUI.Label(new Rect(x + pad, y + (h - sq) / 2, sq, sq), new GUIContent("", labelSwatch.For(Hover.Swatch), ""));
            float tx = x + pad + sq + pad, tw = textW + pad;
            GUI.Label(new Rect(tx, y + pad, tw, lineH), rich ? $"<size={size}><b>{line1}</b></size>" : line1);
            GUI.Label(new Rect(tx, y + pad + lineH, tw, lineH), rich ? $"<size={size}>{line2}</size>" : line2);
            if (line3 != null) GUI.Label(new Rect(tx, y + pad + 2 * lineH, tw, lineH), rich ? $"<size={size}>{line3}</size>" : line3);
        }
        catch (Exception e)
        {
            // Never clear the hover here: the hotkey must keep working even if drawing fails.
            if (++labelFailures == 1) Plugin.L.LogError($"label failed, hiding it: {e}");
        }
    }

    // Width from the font's own glyph advances (CharacterInfo.width is a plain field), since
    // GUIStyle.CalcSize is stripped. Unmeasured characters fall back to an average width.
    internal static float Measure(Font font, string text, int size, FontStyle fs)
    {
        float total = 0;
        bool ok = font != null;
        if (ok) { try { font.RequestCharactersInTexture(text, size, fs); } catch { ok = false; } }
        foreach (char ch in text)
        {

            CharacterInfo ci = default;
            if (ok && font.GetCharacterInfo(ch, out ci, size, fs) && ci.width > 0) total += ci.width;
            else total += size * 0.55f;
        }
        return MathF.Ceiling(total);
    }

    static int labelFailures, panelFailures, panelDrawFailures, listFailures, listDrawFailures, importFailures, importDrawFailures, dupFailures, dupDrawFailures,
        keepFailures, keepDrawFailures, toolFailures, toolDrawFailures, toastFailures;

    // The label's optional third line: the tool keys, as on the Pivots menu.
    static string ToolKeys()
    {
        var parts = new List<string>();
        void One(Key k, string what) { if (k != Key.None) parts.Add($"{k} {what}"); }
        One(Plugin.ListKey.Value, "paints");
        One(Plugin.PanelKey.Value, "adjust");
        One(Plugin.ImportKey.Value, "import");
        One(Plugin.CheckpointKey.Value, "checkpoints");
        return parts.Count == 0 ? null : string.Join("   ", parts);
    }
    static readonly Swatch labelSwatch = new();
}

// A 32 by 32 square of one colour with a black edge, repainted only when the colour changes.
class Swatch
{
    Texture2D swatch;
    static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color> swatchPx;
    float sr = -1, sg = -1, sb = -1;

    internal Texture2D For(Color c)
    {
        c.a = 1f;
        if (swatch != null && c.r == sr && c.g == sg && c.b == sb) return swatch;
        if (swatch == null) { swatch = new Texture2D(32, 32); swatch.hideFlags = HideFlags.HideAndDontSave; }
        // One SetPixels call instead of 1024 SetPixel calls. SetPixels(Color[]) rather than
        // SetPixels32: the interop shows SetPixels32's native target with no xrefs (likely stripped),
        // while SetPixels(Color[]) has game callers. Row-major from the bottom row; the border is symmetric.
        swatchPx ??= new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color>(32 * 32);
        for (int j = 0; j < 32; j++)
            for (int i = 0; i < 32; i++)
                swatchPx[j * 32 + i] = i < 2 || j < 2 || i > 29 || j > 29 ? Color.black : c;
        swatch.SetPixels(swatchPx);
        swatch.Apply();
        sr = c.r; sg = c.g; sb = c.b;
        return swatch;
    }
}
