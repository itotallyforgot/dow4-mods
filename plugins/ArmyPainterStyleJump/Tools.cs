// The Pivots button, its menu of tools, the Keys page, and keyboard use of the panels.
//
// At most two panels are open: the paint list plus one tool (Global Adjust, style import, checkpoints or
// the Keys page). Opening another tool replaces the tool, never the list.
//
// Keyboard: Tab (Shift+Tab back) starts a visible focus in the open panels; then the arrow keys move it,
// Enter or Space uses the focused control (Space ticks a list row), Left and Right step a focused slider,
// and Escape closes the menu, then the tool, then the list. A mouse click ends keyboard focus. Escape is
// taken from the game's own back input (ArmyPainterViewModel.BackInput) only while it closes one of these.
// Every panel adds its controls to Items while it draws, in drawing order: menu, list, tool.
// Design and evidence: dow4/docs/adr/0004-army-painter-style-jump.md
using Dow4Shared;
using System;
using System.Collections.Generic;
using Assets.Code.UI.com.kingart.dow.ui.ViewModels;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ArmyPainterStyleJump;

enum Tool { None, Adjust, Import, Checkpoints, Keys, Menu, List }

static class Tools
{
    internal sealed class Item
    {
        internal Tool Owner;
        internal Rect R;
        internal Action Enter, Space;
        internal Action<int> Step;
    }

    internal static readonly List<Item> Items = new();
    static readonly List<Item> drawing = new();
    static bool menuOpen, keysOpen, focusOn;
    static int focus = -1;
    static int escapeFrame = -10, tookFrame = -10;

    // True in the frame this menu or the Keys page took a click, so nothing under it acts on it too.
    internal static bool Took => tookFrame == Time.frameCount;

    // ---- which tool is open ----

    internal static Tool Current => Panel.Visible ? Tool.Adjust : StyleImport.Visible ? Tool.Import : Checkpoints.Visible ? Tool.Checkpoints : keysOpen ? Tool.Keys : Tool.None;

    internal static void Toggle(Tool t) => Show(Current == t ? Tool.None : t);

    internal static void Show(Tool t)
    {
        bool adjustWas = Panel.Visible, importWas = StyleImport.Visible;
        Panel.Visible = t == Tool.Adjust;
        StyleImport.Visible = t == Tool.Import;
        Checkpoints.Visible = t == Tool.Checkpoints;
        keysOpen = t == Tool.Keys;
        if (Panel.Visible && !adjustWas) Panel.Rebase();
        if (StyleImport.Visible && !importWas) StyleImport.Reload();
        menuOpen = false;
    }

    internal static void Close()
    {
        menuOpen = keysOpen = focusOn = false;
        Checkpoints.Visible = false;
        focus = -1;
        lastSh = 0;
    }

    static bool AnyOpen => menuOpen || Current != Tool.None || PaintList.Visible;

    // ---- items, rebuilt by every drawing pass ----

    internal static void BeginDraw() => drawing.Clear();

    internal static void Add(Tool owner, Rect r, Action enter, Action space = null, Action<int> step = null)
        => drawing.Add(new Item { Owner = owner, R = r, Enter = enter, Space = space, Step = step });

    // Called once the frame's panels are drawn: the menu first, then the list, then the tool.
    internal static void EndDraw()
    {
        Items.Clear();
        foreach (var o in new[] { Tool.Menu, Tool.List })
            foreach (var i in drawing) if (i.Owner == o) Items.Add(i);
        foreach (var i in drawing) if (i.Owner != Tool.Menu && i.Owner != Tool.List) Items.Add(i);
        if (focus >= Items.Count) focus = Items.Count - 1;
    }

    internal static void MouseUsed() => focusOn = false;

    // ---- Escape ----

    // Closes the top one of: menu, tool, list. False when none of them is open.
    static bool Escape()
    {
        if (Time.frameCount - escapeFrame <= 1) return true; // already taken this press
        if (!Panel.Gate() || !AnyOpen) return false;
        escapeFrame = Time.frameCount;
        if (menuOpen) menuOpen = false;
        else if (Current != Tool.None) Show(Tool.None);
        else PaintList.Visible = false;
        if (!AnyOpen) focusOn = false;
        focus = 0;
        return true;
    }

    internal static bool TakesBack() { try { return Escape(); } catch { return false; } }

    // ---- input ----

    internal static bool MenuOver() => menuOpen && lastSh > 0 && StyleJumpBehaviour.MouseScreen(out var p) && menuBox.Contains(new Vector2 { x = p.x, y = lastSh - p.y });

    internal static bool Over()
    {
        if (!Panel.Gate() || lastSh <= 0 || !StyleJumpBehaviour.MouseScreen(out var p)) return false;
        var pos = new Vector2 { x = p.x, y = lastSh - p.y };
        return (Plugin.ShowPivots.Value && pivotsR.Contains(pos)) || (menuOpen && menuBox.Contains(pos)) || (keysOpen && keysBox.Contains(pos));
    }

    static bool Held(Keyboard kb, Key a, Key b) => kb[a].isPressed || kb[b].isPressed;

    // The keyboard is ours only while no text field has focus and neither Ctrl nor Alt is held.
    internal static bool KeysFree(Keyboard kb)
        => kb != null && !StyleJumpBehaviour.TypingNow() && !Held(kb, Key.LeftCtrl, Key.RightCtrl) && !Held(kb, Key.LeftAlt, Key.RightAlt);

    internal static void Poll(Keyboard kb)
    {
        if (!Panel.Gate()) { menuOpen = false; focusOn = false; return; }
        var mouse = Mouse._current_k__BackingField;
        if (mouse?._leftButton_k__BackingField?.wasPressedThisFrame == true || mouse?._rightButton_k__BackingField?.wasPressedThisFrame == true)
        {
            focusOn = false;
            if (lastSh > 0 && StyleJumpBehaviour.MouseScreen(out var p))
            {
                var pos = new Vector2 { x = p.x, y = lastSh - p.y };
                bool onMenu = menuOpen && menuBox.Contains(pos), onButton = Plugin.ShowPivots.Value && pivotsR.Contains(pos), onKeys = keysOpen && keysBox.Contains(pos);
                if (onButton || onMenu || onKeys) { PaintList.TakeClick(); tookFrame = Time.frameCount; }
                if (onButton) menuOpen = !menuOpen;
                else if (onMenu || onKeys)
                {
                    foreach (var i in Items)
                        if ((i.Owner == Tool.Menu || i.Owner == Tool.Keys) && i.R.Contains(pos)) { i.Enter(); break; }
                }
                else menuOpen = false;
            }
        }
        if (!KeysFree(kb)) return;
        if (kb[Key.Escape].wasPressedThisFrame) Escape();
        if (!AnyOpen) { focusOn = false; return; }
        bool back = Held(kb, Key.LeftShift, Key.RightShift);
        if (kb[Key.Tab].wasPressedThisFrame)
        {
            if (!focusOn) { focusOn = true; focus = FocusMath.Move(-1, back ? -1 : 1, Items.Count); }
            else focus = FocusMath.Move(focus, back ? -1 : 1, Items.Count);
            Quiet();
            return;
        }
        if (!focusOn || Items.Count == 0) return;
        if (focus < 0 || focus >= Items.Count) focus = 0;
        var it = Items[focus];
        if (kb[Key.DownArrow].wasPressedThisFrame) focus = FocusMath.Move(focus, 1, Items.Count);
        else if (kb[Key.UpArrow].wasPressedThisFrame) focus = FocusMath.Move(focus, -1, Items.Count);
        else if (kb[Key.LeftArrow].wasPressedThisFrame) it.Step?.Invoke(-1);
        else if (kb[Key.RightArrow].wasPressedThisFrame) it.Step?.Invoke(1);
        else if (kb[Key.Enter].wasPressedThisFrame || kb[Key.NumpadEnter].wasPressedThisFrame) it.Enter?.Invoke();
        else if (kb[Key.Space].wasPressedThisFrame) (it.Space ?? it.Enter)?.Invoke();
        else return;
        Quiet();
    }

    // While the keyboard drives these panels, the game's own UI selection is cleared so its navigation
    // and submit keys have nothing to act on.
    static void Quiet()
    {
        try { EventSystem.current?.SetSelectedGameObject(null); } catch { }
    }

    // ---- menu ----

    static void MenuPick(Tool t)
    {
        menuOpen = false;
        if (t == Tool.List) PaintList.Visible = !PaintList.Visible;
        else Toggle(t);
    }

    static string K(Key k) => k == Key.None ? "" : k.ToString();

    // ---- layout and drawing ----

    static Rect pivotsR, menuBox, keysBox;
    static float lastSh;

    internal static void Draw(float sw, float sh)
    {
        if (!Panel.Gate()) return;
        var font = Panel.TextFont();
        int size = Panel.TextSize(font);
        float row = MathF.Ceiling(size * 1.8f), pad = MathF.Ceiling(size * 0.7f), b = row - 4, textH = MathF.Ceiling(size * 1.4f);
        float Wide(string s) => StyleJumpBehaviour.Measure(font, s, size, FontStyle.Normal);
        float Mid(float ry) => ry + (row - textH) / 2;
        lastSh = sh;

        if (keysOpen) DrawKeys(sw, sh, font, size, row, pad, b, textH, Wide);

        if (!Plugin.ShowPivots.Value) { menuOpen = false; return; }
        string title = menuOpen ? "Pivots  ^" : "Pivots  v";
        float bw = Wide("Pivots  v") + 2 * pad;
        var (bx, by) = DockMath.Pivots(sw, sh, bw, Plugin.PivotsX.Value, Plugin.PivotsY.Value);
        pivotsR = new Rect(bx, by, bw, b);
        Panel.Button(pivotsR, title, font, size);
        Add(Tool.Menu, pivotsR, () => menuOpen = !menuOpen);
        if (!menuOpen) return;

        var entries = new (string name, string key, Action pick)[]
        {
            ("Paints", K(Plugin.ListKey.Value), () => MenuPick(Tool.List)),
            ("Adjust", K(Plugin.PanelKey.Value), () => MenuPick(Tool.Adjust)),
            ("Import styles", K(Plugin.ImportKey.Value), () => MenuPick(Tool.Import)),
            ("Duplicate scheme", K(Plugin.DuplicateKey.Value), () => { menuOpen = false; Bulk.Show($"Duplicate works on the scheme list: leave the editor, pick one of your schemes, press {K(Plugin.DuplicateKey.Value)}"); }),
            ("Checkpoints", K(Plugin.CheckpointKey.Value), () => MenuPick(Tool.Checkpoints)),
            ("Keys", "", () => MenuPick(Tool.Keys)),
        };
        float keyW = 0, nameW = 0;
        foreach (var e in entries) { nameW = Math.Max(nameW, Wide(e.name)); keyW = Math.Max(keyW, Wide(e.key)); }
        float mw = Math.Max(bw, pad + nameW + 2 * pad + keyW + pad), mh = pad + entries.Length * row + pad;
        float mx = MathF.Min(bx, sw - mw - 2), my = pivotsR.yMax + 2;
        menuBox = new Rect(mx, my, mw, mh);
        Panel.Shade(menuBox, 6);
        for (int i = 0; i < entries.Length; i++)
        {
            var r = new Rect(mx + pad / 2, my + pad + i * row, mw - pad, row);
            var e = entries[i];
            GUI.Label(new Rect(mx + pad, Mid(r.y), nameW + pad, textH), e.name);
            float kw = Wide(e.key);
            GUI.Label(new Rect(mx + mw - pad - kw, Mid(r.y), kw + pad, textH), e.key);
            Add(Tool.Menu, r, e.pick);
        }
    }

    static void DrawKeys(float sw, float sh, Font font, int size, float row, float pad, float b, float textH, Func<string, float> wide)
    {
        string ctrl = Plugin.CopyNeedsCtrl.Value ? "Ctrl+" : "";
        var lines = new (string key, string what)[]
        {
            (K(Plugin.Hotkey.Value), "edit the hovered style"),
            ($"{ctrl}{K(Plugin.CopyKey.Value)} / {K(Plugin.PasteKey.Value)}", "copy, paste a whole style"),
            ($"Ctrl+Shift+{K(Plugin.CopyKey.Value)} / {K(Plugin.PasteKey.Value)}", "copy, paste the colour only"),
            (K(Plugin.ListKey.Value), "paint list"),
            (K(Plugin.PanelKey.Value), "Global Adjust"),
            ($"{K(Plugin.BulkUpKey.Value)} / {K(Plugin.BulkDownKey.Value)}", $"{Plugin.BulkLayerName.Value} up, down"),
            (K(Plugin.ImportKey.Value), "style import"),
            (K(Plugin.CheckpointKey.Value), "checkpoints"),
            (K(Plugin.DuplicateKey.Value), "duplicate (on the scheme list)"),
            ("Tab", "keyboard focus, then arrows"),
            ("Space / Enter", "tick a row / use"),
            ("Escape", "close the top panel"),
        };
        float keyW = 0, whatW = 0;
        foreach (var l in lines) { keyW = Math.Max(keyW, wide(l.key)); whatW = Math.Max(whatW, wide(l.what)); }
        float w = pad + keyW + 2 * pad + whatW + pad, h = 2 * pad + (lines.Length + 1) * row;
        var (x, y) = DockMath.Tool(sw, sh, w, h, PaintList.Drawn, PaintList.Box.x, pad, Plugin.ToolX.Value, Plugin.ToolY.Value);
        keysBox = new Rect(x, y, w, h);
        float Mid(float ry) => ry + (row - textH) / 2;
        Panel.Shade(keysBox, 5);
        GUI.Label(new Rect(x + pad, Mid(y + pad), w - 2 * pad, textH), "KEYS");
        var closeR = new Rect(x + w - pad - b, y + pad + 2, b, b);
        Panel.Button(closeR, "x", font, size);
        Add(Tool.Keys, closeR, () => Toggle(Tool.Keys));
        for (int i = 0; i < lines.Length; i++)
        {
            float ry = y + pad + (i + 1) * row;
            GUI.Label(new Rect(x + pad, Mid(ry), keyW + pad, textH), lines[i].key);
            GUI.Label(new Rect(x + 3 * pad + keyW, Mid(ry), whatW + pad, textH), lines[i].what);
        }
    }

    // A frame around the focused control, drawn last.
    internal static void DrawFocus()
    {
        if (!focusOn || focus < 0 || focus >= Items.Count || !Panel.Gate()) return;
        var r = Items[focus].R;
        const float t = 3;
        for (int k = 0; k < 2; k++)
        {
            Panel.Shade(new Rect(r.x - t, r.y - t, r.width + 2 * t, t), 4);
            Panel.Shade(new Rect(r.x - t, r.yMax, r.width + 2 * t, t), 4);
            Panel.Shade(new Rect(r.x - t, r.y, t, r.height), 4);
            Panel.Shade(new Rect(r.xMax, r.y, t, r.height), 4);
        }
    }
}

// Escape closes this mod's top panel instead of leaving the painter, and only then.
[HarmonyPatch(typeof(ArmyPainterViewModel), nameof(ArmyPainterViewModel.BackInput))]
static class EscapeClosesPanels
{
    static bool Prefix(bool value, bool handled, ref bool __result)
    {
        if (!value || handled || !Tools.KeysFree(Keys.Current) || !Tools.TakesBack()) return true;
        __result = true;
        return false;
    }
}
