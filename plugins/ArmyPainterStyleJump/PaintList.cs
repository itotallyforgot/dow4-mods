// Paint list for the Advanced Army Painter: every style the shown unit uses, fewest parts first, so a
// zone too small to hover can still be reached. The game keeps the full part-to-style map
// (ArmyPainterAdvancedSlotModule._targetToSlot), so nothing has to be hovered to fill the list.
//
// A row under the pointer becomes the Hover target, which is what makes F, Ctrl+C and Ctrl+V act on it.
// Its parts are outlined with the two calls the game's own style rows use, AddSlotHoverOutline and
// ClearSlotHoverOutline. While the pointer is over the list the game's model hover is paused, because
// it ignores panels and would keep reporting the part behind the list.
//
// Rows can be ticked (the box at the left, or Space with keyboard focus) to set one colour on all of them
// (Colours.cs). Each row shows its colour as a hex value and a short name.
// As in Panel.cs: hit-testing in Update against the rects of the last OnGUI pass, drawing in OnGUI.
// Design and evidence: dow4/docs/adr/0004-army-painter-style-jump.md
using System;
using System.Collections.Generic;
using Assets.Code.ArmyPainter;
using Assets.Code.ArmyPainter.Input;
using Assets.Code.UI.com.kingart.dow.ui.DataBindingItems.ArmyPainter;
using Assets.Code.UI.com.kingart.dow.ui.DataBindingItems.ArmyPainter.Messages;
using Assets.Code.UI.com.kingart.dow.ui.ViewModels;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArmyPainterStyleJump;

static class PaintList
{
    sealed class Row
    {
        internal IArmyPainterMaterialSlot Raw;
        internal AbstractStyleSlotViewModel Slot; // null when the style has no editor
        internal Vector2Int Part;
        internal int Parts;
        internal string Name, Material, Hex;
        internal Color Colour;
        internal string Text; // fitted to the width while drawing; null = fit again
    }

    internal static bool Visible;

    const int Regions = 32; // both halves of a zone id run from 0 to 31
    const int RereadFrames = 15;
    static readonly Vector2Int none = new Vector2Int { m_X = -1, m_Y = -1 }; // the game's "no part"

    static List<Row> rows = new();
    static readonly HashSet<IntPtr> ticked = new();
    static IntPtr mapPtr, unitPtr;
    static int mapVersion, page, pointed = -1;
    static bool inside;
    static int clickFrame = -10;
    static bool clicked;

    static ArmyPainterAdvancedSlotModule Module
    {
        get { var m = Bulk.Adv?.SlotsModule; return m != null && m.IsActive ? m : null; }
    }

    internal static ArmyPainterSceneManager Scene => Hover.Picker?.ArmyPainterSceneManager?.TryCast<ArmyPainterSceneManager>();

    static bool Shown() => Visible && Panel.Gate() && Module != null;

    // True while the pointer is over the list and the list is what it would act on.
    internal static bool Over()
    {
        if (!Visible || lastSh <= 0 || Panel.Dragging || !StyleJumpBehaviour.MouseScreen(out var p)) return false;
        return box.Contains(new Vector2 { x = p.x, y = lastSh - p.y }) && Shown() && !Tools.MenuOver() && !Tools.Took && !Panel.ContainsMouse() && !StyleImport.Over() && !Checkpoints.Over();
    }

    // Where the style import panel docks.
    internal static bool Drawn => Visible && lastSh > 0 && Shown();
    internal static Rect Box => box;

    internal static bool OnRow => pointed >= 0;

    // A click that closes the list or opens an editor takes the list off the screen in the same frame. It
    // stays taken until the button is up, so the game does not also select the part that was behind it.
    internal static bool TookClick()
    {
        if (!clicked) return false;
        if (Time.frameCount - clickFrame <= 1 || Mouse._current_k__BackingField?._leftButton_k__BackingField?.isPressed == true) return true;
        return clicked = false;
    }

    // The style import panel shares this, so its clicks do not select the part behind it either.
    internal static void TakeClick()
    {
        clicked = true;
        clickFrame = Time.frameCount;
    }

    // The pointer moved onto a panel: no part is hovered any more.
    internal static void LeaveModel()
    {
        var m = Bulk.Adv?.SlotsModule;
        if (m != null && !inside) Point(m, -1);
    }

    // ---- contents ----

    static void Fill(ArmyPainterAdvancedSlotModule module)
    {
        var map = module._targetToSlot;
        if (map == null) { Leave(); rows.Clear(); mapPtr = default; return; }
        // Every change to the dictionary raises _version, and the game clears and refills it whenever the
        // unit, the scheme or a part's style changes.
        if (map.Pointer == mapPtr && map._version == mapVersion) return;
        Leave();
        mapPtr = map.Pointer;
        mapVersion = map._version;
        var found = new Dictionary<IntPtr, Row>();
        int zones = 0;
        // Asked zone by zone: TryGetValue on this dictionary is known to work in the game build, while its
        // enumerator may have no native body.
        for (int x = 0; x < Regions; x++)
            for (int y = 0; y < Regions; y++)
            {
                var part = new Vector2Int { m_X = x, m_Y = y };
                if (!map.TryGetValue(part, out var raw) || raw == null) continue;
                zones++;
                if (found.TryGetValue(raw.Pointer, out var row)) { row.Parts++; continue; }
                found[raw.Pointer] = new Row { Raw = raw, Slot = raw.TryCast<AbstractStyleSlotViewModel>(), Part = part, Parts = 1 };
            }
        var list = new List<Row>(found.Values);
        var order = new (int parts, string name, int index)[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            Read(list[i]);
            int own = list[i].Slot?.TargetList?.Count ?? 0;
            if (own > 0) list[i].Parts = own; // the number the hover label shows
            order[i] = (list[i].Parts, list[i].Name, i);
        }
        Array.Sort(order, ListMath.Compare);
        rows = new List<Row>(list.Count);
        foreach (var o in order) rows.Add(list[o.index]);
        ticked.RemoveWhere(t => !found.ContainsKey(t)); // ticks stay on the styles still shown

        var unit = module._selectedArchetype;
        var ptr = unit == null ? IntPtr.Zero : unit.Pointer;
        if (ptr != unitPtr) { unitPtr = ptr; page = 0; }
        int total = map._count - map._freeCount;
        if (zones != total) Plugin.L.LogWarning($"paint list: {total - zones} of {total} zones have an id outside 0 to {Regions - 1} and are not listed");
        if (Plugin.Verbose.Value) Plugin.L.LogInfo($"paint list: {rows.Count} styles on {zones} zones");
    }

    // What a paste, a rename or the style editor can change.
    static void Read(Row r)
    {
        string material = r.Raw.ArmyPainterMaterial?.DisplayName, name = Hover.NameOf(r.Slot, material);
        if (name != r.Name || material != r.Material) r.Text = null;
        r.Name = name;
        r.Material = material;
        var c = r.Raw.Color;
        if (r.Hex == null || c != r.Colour) r.Hex = Colours.Text(c);
        r.Colour = c;
    }

    // ---- pointing at a row ----

    static void Point(ArmyPainterAdvancedSlotModule module, int index)
    {
        pointed = index;
        Hover.Clear();
        var scene = Scene;
        scene?.ClearSlotHoverOutline();
        if (index >= 0)
        {
            var r = rows[index];
            Hover.Set(module, r.Raw, r.Part);
            var parts = r.Slot?.TargetList;
            if (parts != null) scene?.AddSlotHoverOutline(parts);
        }
        // Highlights the style in the game's own list too, as hovering the part on the model does.
        if (scene != null) module.HandleBodyPartHovered(new BodyPartHoveredMessage(scene, index >= 0 ? rows[index].Part : none));
    }

    static void Leave()
    {
        if (!inside) return;
        inside = false;
        try { var m = Bulk.Adv?.SlotsModule; if (m != null) Point(m, -1); else Scene?.ClearSlotHoverOutline(); }
        catch (Exception e) { Plugin.L.LogError($"paint list: could not clear the outline: {e}"); }
        pointed = -1;
        Hover.Clear();
    }

    // Pauses the game's model hover. Its record of the hovered part is set to none (a pick already under
    // way can still land a frame or two later), so the part is not outlined behind the list, and the game
    // reports the part under the pointer again once the pointer leaves.
    internal static bool PausesPicking()
    {
        if (!Over() && !StyleImport.Over() && !Checkpoints.Over() && !Tools.Over()) return false;
        var scene = Scene;
        if (scene != null && scene._hoveredBodyPart.m_X != none.m_X) scene._hoveredBodyPart = none;
        return true;
    }

    internal static void Close()
    {
        Visible = false;
        Leave();
        rows.Clear();
        ticked.Clear();
        mapPtr = unitPtr = default;
        page = 0;
        lastSh = 0; // nothing is clickable until the list has been drawn again
    }

    // ---- input ----

    internal static void Poll(Keyboard kb)
    {
        if (!Panel.Gate()) { Leave(); return; }
        if (StyleJumpBehaviour.Pressed(kb, Plugin.ListKey.Value)) Visible = !Visible;
        if (!Visible && ticked.Count > 0) ticked.Clear();
        var module = Visible ? Module : null;
        if (module == null) { Leave(); return; }
        Fill(module);
        int first = page * perPage, shown = ListMath.Shown(page, rows.Count, perPage);
        if (Time.frameCount % RereadFrames == 0) for (int i = first; i < first + shown; i++) Read(rows[i]);

        if (!Over() || !StyleJumpBehaviour.MouseScreen(out var p)) { Leave(); return; }
        var pos = new Vector2 { x = p.x, y = lastSh - p.y };
        int at = ListMath.RowAt(pos.y, firstRowY, row, shown);
        at = at < 0 ? -1 : first + at;
        if (!inside || at != pointed) { inside = true; Point(module, at); }

        var mouse = Mouse._current_k__BackingField;
        if (mouse?._leftButton_k__BackingField?.wasPressedThisFrame == true)
        {
            clicked = true;
            clickFrame = Time.frameCount;
            if (closeR.Contains(pos)) { Visible = false; Leave(); }
            else if (pages > 1 && backR.Contains(pos)) Turn(-1);
            else if (pages > 1 && nextR.Contains(pos)) Turn(1);
            else if (ticked.Count > 0 && setR.Contains(pos)) SetTicked();
            else if (ticked.Count > 0 && untickR.Contains(pos)) ticked.Clear();
            else if (at >= 0 && pos.x < box.x + pad + sq + pad / 2) Tick(rows[at]);
            else if (at >= 0) Edit(rows[at]);
        }
        else if (at >= 0 && mouse?._rightButton_k__BackingField?.wasPressedThisFrame == true) SelectParts(module, rows[at]);
    }

    static void Turn(int by) => page = ListMath.ClampPage(page + by, rows.Count, perPage);

    static void Tick(Row r)
    {
        if (!ticked.Remove(r.Raw.Pointer)) ticked.Add(r.Raw.Pointer);
    }

    static void SetTicked()
    {
        if (!Colours.Has) { Bulk.Show($"Copy a colour first: Ctrl+Shift+{Plugin.CopyKey.Value} over a part or a row"); return; }
        var slots = new List<IArmyPainterMaterialSlot>();
        foreach (var r in rows) if (ticked.Contains(r.Raw.Pointer)) slots.Add(r.Raw);
        int n = Colours.Set(slots, slots.Count == 1 ? "Set colour on 1 style" : $"Set colour on {slots.Count} styles", out int skipped);
        Bulk.Show(Colours.Report(n, skipped));
        foreach (var r in rows) Read(r);
    }

    static void Edit(Row r)
    {
        if (r.Slot == null) { Bulk.Show($"{r.Name} has no style editor"); return; }
        if (Plugin.Verbose.Value) Plugin.L.LogInfo($"paint list: editing '{r.Name}'");
        Leave();
        r.Slot.ClickEdit();
    }

    // What a right-click on the game's own style row does: select all its parts, ready for another style.
    static void SelectParts(ArmyPainterAdvancedSlotModule module, Row r)
    {
        if (r.Slot == null) { Bulk.Show($"{r.Name} has no parts to select"); return; }
        module.OnSlotClickAlt(r.Slot);
        Bulk.Show($"Selected {r.Parts} {(r.Parts == 1 ? "part" : "parts")} of {r.Name}");
    }

    // ---- layout and drawing (GUI coordinates, top-left origin) ----

    static Rect box, closeR, backR, nextR, setR, untickR;
    static float lastSh, row, pad, firstRowY, sq;
    static int size, pages, perPage = ListMath.MaxRows;
    static Font fittedFont;
    static float fittedWidth;
    static readonly Swatch[] swatches = new Swatch[ListMath.MaxRows];

    // Docked at the right edge, between the party box and the scheme code button (DockMath). The tool
    // panel docks to its left. ListX / ListY override it.
    static void Layout(float sw, float sh, Font font)
    {
        size = Panel.TextSize(font);
        row = MathF.Ceiling(size * 1.8f); pad = MathF.Ceiling(size * 0.7f); sq = MathF.Ceiling(size * 1.1f);
        int footRows = ticked.Count > 0 ? 2 : 1;
        float frame = 2 * pad + (1 + footRows) * row, w = size * 32f, b = row - 4;
        float x = Plugin.ListX.Value > 0 ? Plugin.ListX.Value : DockMath.RightX(sw, w), y;
        int Fitting(float height) => Math.Min(ListMath.RowsThatFit(height - frame, row), Math.Max(1, rows.Count));
        if (Plugin.ListY.Value > 0)
        {
            y = Plugin.ListY.Value;
            perPage = Fitting(sh - y - pad);
        }
        else
        {
            float dock = MathF.Floor(sh * DockMath.BandBottom), top = sh * DockMath.BandTop;
            perPage = Fitting(dock - top);
            y = dock - frame - perPage * row;
        }
        page = ListMath.ClampPage(page, rows.Count, perPage);
        pages = ListMath.Pages(rows.Count, perPage);
        box = new Rect(x, y, w, frame + perPage * row);
        firstRowY = y + pad + row;
        float foot = firstRowY + perPage * row + 2;
        closeR = new Rect(x + w - pad - b, y + pad + 2, b, b);
        backR = new Rect(x + pad, foot, 2 * b, b);
        nextR = new Rect(x + w - pad - 2 * b, foot, 2 * b, b);
        float half = (w - 3 * pad) / 2;
        setR = new Rect(x + pad, foot + row, half, b);
        untickR = new Rect(setR.xMax + pad, foot + row, half, b);
        lastSh = sh;
        if (fittedFont != font || fittedWidth != w) { foreach (var r in rows) r.Text = null; fittedFont = font; fittedWidth = w; }
    }

    internal static void Draw(float sw, float sh)
    {
        if (!Shown()) return;
        var font = Panel.TextFont();
        Layout(sw, sh, font);
        float textH = MathF.Ceiling(size * 1.4f);
        float Wide(string s) => StyleJumpBehaviour.Measure(font, s, size, FontStyle.Normal);
        float Mid(float y, float h) => y + (row - h) / 2;

        Panel.Shade(box, 5);
        GUI.Label(new Rect(box.x + pad, Mid(box.y + pad, textH), box.width - 2 * pad, textH), $"PAINTS ON THIS MODEL   {rows.Count}");
        Panel.Button(closeR, "x", font, size);
        Tools.Add(Tool.List, closeR, () => { Visible = false; Leave(); });
        int first = page * perPage, shown = ListMath.Shown(page, rows.Count, perPage);
        float colourW = Wide("#DDDDDD light purple");
        for (int i = 0; i < shown; i++)
        {
            var r = rows[first + i];
            float y = firstRowY + i * row;
            var rowR = new Rect(box.x + pad / 2, y, box.width - pad, row);
            if (first + i == pointed) Panel.Shade(rowR, 3);
            bool on = ticked.Contains(r.Raw.Pointer);
            var tickR = new Rect(box.x + pad, Mid(y, sq), sq, sq);
            Panel.Shade(tickR, on ? 4 : 2);
            if (on) GUI.Label(new Rect(tickR.x + (sq - Wide("x")) / 2 - 1, Mid(y, textH), sq, textH), "x");
            string count = r.Parts.ToString();
            float countW = Wide(count), swX = tickR.xMax + pad / 2, nameX = swX + sq + pad, countX = box.xMax - pad - countW;
            float hexX = countX - pad - colourW;
            r.Text ??= ListMath.Fit(!string.IsNullOrWhiteSpace(r.Material) && r.Material != r.Name ? $"{r.Name}  ({r.Material})" : r.Name, hexX - pad - nameX, Wide);
            GUI.Label(new Rect(swX, Mid(y, sq), sq, sq), new GUIContent("", (swatches[i] ??= new Swatch()).For(r.Colour), ""));
            // A label wraps at its own width, so each one gets a little more than it was measured at.
            GUI.Label(new Rect(nameX, Mid(y, textH), hexX - nameX, textH), r.Text);
            GUI.Label(new Rect(hexX, Mid(y, textH), colourW + pad, textH), ListMath.Fit(r.Hex, colourW, Wide));
            GUI.Label(new Rect(countX, Mid(y, textH), countW + pad, textH), count);
            var rr = r;
            Tools.Add(Tool.List, rowR, () => Edit(rr), () => Tick(rr));
        }
        if (pages > 1)
        {
            Panel.Button(backR, "<", font, size);
            Panel.Button(nextR, ">", font, size);
            Tools.Add(Tool.List, backR, () => Turn(-1));
            Tools.Add(Tool.List, nextR, () => Turn(1));
        }
        string of = ticked.Count > 0 ? $"{ticked.Count} ticked" + (pages > 1 ? $"   {page + 1} / {pages}" : "")
            : pages > 1 ? $"{page + 1} / {pages}" : "Tick rows to colour them";
        float ofW = Wide(of);
        GUI.Label(new Rect(box.x + (box.width - ofW) / 2, backR.y + (backR.height - textH) / 2, ofW + pad, textH), of);
        if (ticked.Count == 0) return;
        string set = Colours.Has ? $"Set colour  {ColourText.Hex(Colours.Clip.r, Colours.Clip.g, Colours.Clip.b)}" : "Set colour (copy one first)";
        Panel.Button(setR, ListMath.Fit(set, setR.width - sq - pad, Wide), font, size);
        if (Colours.Has) GUI.Label(new Rect(setR.x + 4, setR.y + (setR.height - sq) / 2, sq, sq), new GUIContent("", clipSwatch.For(Colours.Clip), ""));
        Panel.Button(untickR, "Untick", font, size);
        Tools.Add(Tool.List, setR, SetTicked);
        Tools.Add(Tool.List, untickR, () => ticked.Clear());
    }

    static readonly Swatch clipSwatch = new();
}

[HarmonyPatch(typeof(ArmyPainterPartSelectionInputMode), nameof(ArmyPainterPartSelectionInputMode.Update))]
static class PausePicking
{
    static bool Prefix() { try { return !PaintList.PausesPicking(); } catch { return true; } }
}
