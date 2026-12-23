// Global Adjust panel for the Advanced Army Painter: nudge Dirt, Gloss, Metallic and Emission on every
// style of the scheme, either direction, with live preview and one game undo step per drag or press.
//
// Offsets are relative to a baseline captured when the panel opens (or when something else changed
// the values since the panel last wrote them), so every style keeps its difference from the others and
// returning a slider to 0 restores the baseline exactly. Input is hit-tested in Update from the mouse
// backing fields (Event.current and GUI.HorizontalSlider are stripped); OnGUI only draws boxes and labels.
// Design: dow4/docs/superpowers/specs/2026-12-04-global-adjust-panel-design.md
using System;
using System.Collections.Generic;
using Assets.Code.ArmyPainter.Input;
using Assets.Code.ArmyPainter.Serialization;
using Assets.Code.UI.Ingame.Config;
using Assets.Code.UI.com.kingart.dow.ui.ViewModels;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArmyPainterStyleJump;

static class Panel
{
    internal static bool Visible;
    const int Dirt = 0, Gloss = 1, Metallic = 2, Emission = 3, N = 4;
    static readonly string[] Names = { "Dirt", "Gloss", "Metallic", "Emission" };
    static readonly float[] offset = new float[N];

    // Baseline state, one row per material.
    static List<ArmyPainterMaterial> mats = new();
    static float[][] baseV = Array.Empty<float[]>(), written = Array.Empty<float[]>(), lo = Array.Empty<float[]>(), hi = Array.Empty<float[]>();
    static IntPtr schemePtr;
    static bool captured;
    static int dirtLayer;
    static Bulk.Prop dirtProp;
    static bool dirtInvert;
    static string dirtTitle = "Dirt";

    static int dragging = -1;
    static Rect box, closeR, resetR;
    static readonly Rect[] track = new Rect[N], minus = new Rect[N], plus = new Rect[N];
    static int size;
    static float lastSh;

    // For the paint list, which docks above this panel.
    internal static bool Dragging => dragging >= 0;
    internal static bool Drawn => lastSh > 0;
    internal static Rect Box => box;

    static ArmyPainterAdvancedModule Adv => Bulk.Adv;

    internal static bool Gate()
    {
        var a = Adv;
        return a != null && a.InEditMode && a.CurrentState == ArmyPainterAdvancedModeState.SelectingLayer;
    }

    // ---- values ----

    static float Get(ArmyPainterMaterial m, int ch)
    {
        switch (ch)
        {
            case Dirt: return Bulk.Get(Bulk.Layer(m, dirtLayer), dirtProp);
            case Gloss: return m._SmoothnessValue_k__BackingField;
            case Metallic: return m._MetallicValue_k__BackingField;
            default: return m._EmissionValue_k__BackingField;
        }
    }

    static void Set(ArmyPainterMaterial m, int ch, float v)
    {
        switch (ch)
        {
            case Dirt: Bulk.Set(Bulk.Layer(m, dirtLayer), dirtProp, v); break;
            case Gloss: m._SmoothnessValue_k__BackingField = v; break;
            case Metallic: m._MetallicValue_k__BackingField = v; break;
            default: m._EmissionValue_k__BackingField = v; break;
        }
    }

    static bool Usable(int i, int ch) => ch != Dirt || (dirtLayer > 0 && Bulk.Layer(mats[i], dirtLayer) != null);

    // ---- baseline ----

    static void Capture(ArmyPainterSchemeData scheme, List<ArmyPainterMaterial> list)
    {
        mats = list;
        // ResolveLayer sets dirtLayer; when no layer title matches, 0 marks the Dirt row unusable (n/a).
        if (!Bulk.ResolveLayer(scheme, out dirtLayer, out dirtProp, out dirtTitle, out var slider)) dirtLayer = 0;
        float dlo = 0f, dhi = 1f;
        dirtInvert = false;
        if (slider != null)
        {
            var r = slider._sliderRange;
            if (r.y > r.x) { dlo = r.x; dhi = r.y; }
            dirtInvert = slider._invertValue;
        }
        float emMax = 1f;
        foreach (var m in mats) emMax = Math.Max(emMax, m._EmissionValue_k__BackingField);

        int n = mats.Count;
        baseV = new float[n][]; written = new float[n][]; lo = new float[n][]; hi = new float[n][];
        var seen = new SortedDictionary<string, float[]>();
        for (int i = 0; i < n; i++)
        {
            var m = mats[i];
            bool hsl = m._materialType == ArmyPainterMaterialType.HSL;
            baseV[i] = new float[N]; written[i] = new float[N];
            lo[i] = new[] { dlo, hsl ? -1f : 0f, hsl ? -1f : 0f, hsl ? -1f : 0f }; // HSL stores these as 2v-1 (log: HSL emission min -1)
            hi[i] = new[] { dhi, 1f, 1f, emMax };
            for (int ch = 0; ch < N; ch++)
            {
                if (!Usable(i, ch)) continue;
                float v = Get(m, ch);
                baseV[i][ch] = written[i][ch] = v;
                // Never clip a value that already sits outside the assumed range.
                lo[i][ch] = Math.Min(lo[i][ch], v);
                hi[i][ch] = Math.Max(hi[i][ch], v);
                if (Plugin.Verbose.Value)
                {
                    string k = $"{Names[ch]}/{m._materialType}";
                    if (!seen.TryGetValue(k, out var mm)) seen[k] = mm = new[] { v, v, 0 };
                    mm[0] = Math.Min(mm[0], v); mm[1] = Math.Max(mm[1], v); mm[2]++;
                }
            }
        }
        Array.Clear(offset);
        schemePtr = scheme.Pointer;
        captured = true;
        Plugin.L.LogInfo($"panel: baseline of {n} styles, dirt layer {dirtLayer} '{dirtTitle}' {dirtProp} invert={dirtInvert}");
        if (Plugin.Verbose.Value)
            foreach (var kv in seen) Plugin.L.LogInfo($"panel: {kv.Key} n={kv.Value[2]} min={kv.Value[0]:0.###} max={kv.Value[1]:0.###}");
    }

    // Rebase when the scheme, its styles, or any value the panel wrote changed behind its back.
    static bool EnsureFresh(bool force = false)
    {
        var scheme = Adv?._workingScheme;
        if (scheme == null) return false;
        var list = Bulk.Materials(scheme);
        bool rebase = force || !captured || scheme.Pointer != schemePtr || list.Count != mats.Count;
        for (int i = 0; !rebase && i < list.Count; i++)
        {
            if (list[i].Pointer != mats[i].Pointer) { rebase = true; break; }
            for (int ch = 0; ch < N && !rebase; ch++)
                if (Usable(i, ch) && AdjustMath.Stale(Get(mats[i], ch), written[i][ch])) rebase = true;
        }
        if (rebase) Capture(scheme, list);
        return true;
    }

    // Leaving the painter: hide the panel and drop the baseline, so the next open starts from a fresh
    // capture instead of showing offsets against an old scheme.
    internal static void Close()
    {
        Visible = false;
        EndDrag();
        captured = false;
        autoTaken = false;
        Array.Clear(offset);
    }

    // A checkpoint before the first change after the panel opens; the game's undo step after each change,
    // the way the game and the import record theirs (the newest step is the scheme as it is now). A drag is
    // one step, recorded when it ends.
    static bool autoTaken;

    static void BeforeChange()
    {
        if (!autoTaken) { autoTaken = true; Checkpoints.Auto("Global Adjust"); }
    }

    static void AfterChange()
    {
        var adv = Adv;
        adv?.RevertUtil?.QueueSnapshot(adv._workingScheme);
    }

    static void EndDrag()
    {
        if (dragging < 0) return;
        dragging = -1;
        AfterChange();
    }

    // Opening the panel or restoring a checkpoint: the next change captures a fresh baseline.
    internal static void Rebase()
    {
        captured = false;
        autoTaken = false;
        Array.Clear(offset);
    }

    static void Write(int ch)
    {
        bool inv = ch == Dirt && dirtInvert;
        for (int i = 0; i < mats.Count; i++)
        {
            if (!Usable(i, ch)) continue;
            float v = AdjustMath.Apply(baseV[i][ch], offset[ch], lo[i][ch], hi[i][ch], inv);
            Set(mats[i], ch, v);
            written[i][ch] = v;
        }
        Adv.SlotsModule?._setPreviewDirtyAction?.Invoke();
    }

    static void Notice(int ch)
    {
        bool inv = ch == Dirt && dirtInvert;
        float sum = 0; int n = 0;
        for (int i = 0; i < mats.Count; i++)
        {
            if (!Usable(i, ch)) continue;
            sum += AdjustMath.Display(written[i][ch], lo[i][ch], hi[i][ch], inv);
            n++;
        }
        string title = ch == Dirt ? dirtTitle : Names[ch];
        Bulk.Show($"{title} {Pct(offset[ch])} on {n} styles (avg {(n > 0 ? sum / n * 100 : 0):0}%)");
        Plugin.L.LogInfo($"panel: {title} offset {Pct(offset[ch])} on {n} styles, avg shown {(n > 0 ? sum / n * 100 : 0):0}%");
    }

    static string Pct(float o) => o == 0 ? "0%" : $"{o * 100:+0;-0}%";

    // ---- actions (also used by the Page Up / Page Down keys) ----

    internal static void Step(int ch, float delta)
    {
        if (!Gate() || !EnsureFresh()) return;
        if (ch == Dirt && dirtLayer == 0) { Bulk.Show($"No layer named \"{Plugin.BulkLayerName.Value}\". Set Layer in the config."); return; }
        BeforeChange();
        offset[ch] = AdjustMath.Step(offset[ch], delta);
        Write(ch);
        AfterChange();
        Notice(ch);
    }

    static void Reset()
    {
        if (!EnsureFresh()) return;
        BeforeChange();
        for (int ch = 0; ch < N; ch++) { offset[ch] = 0; Write(ch); }
        AfterChange();
        Bulk.Show("All global adjustments reset");
    }

    // ---- input ----

    internal static void Poll(Keyboard kb)
    {
        if (!Gate()) { EndDrag(); return; }
        if (StyleJumpBehaviour.Pressed(kb, Plugin.PanelKey.Value))
        {
            Tools.Toggle(Tool.Adjust);
            if (Visible) EnsureFresh(force: true);
        }
        if (!Visible) { EndDrag(); return; }
        var cam = Camera.main;
        var btn = Mouse._current_k__BackingField?._leftButton_k__BackingField;
        // The rects come from Draw's Layout in OnGUI: Layout reads GUI.skin, which throws outside OnGUI.
        if (cam == null || btn == null || lastSh <= 0 || !StyleJumpBehaviour.MouseScreen(out var p)) return;
        var pos = new Vector2 { x = p.x, y = lastSh - p.y };

        if (dragging >= 0)
        {
            if (btn.isPressed)
            {
                float o = AdjustMath.OffsetFromMouse(pos.x, track[dragging].x, track[dragging].width);
                if (o != offset[dragging]) { offset[dragging] = o; Write(dragging); }
            }
            else { Notice(dragging); EndDrag(); }
            return;
        }
        if (!btn.wasPressedThisFrame || !box.Contains(pos) || Tools.MenuOver() || Tools.Took) return;
        Tools.MouseUsed();
        if (closeR.Contains(pos)) { Visible = false; return; }
        if (resetR.Contains(pos)) { Reset(); return; }
        float step = Plugin.BulkStep.Value;
        for (int ch = 0; ch < N; ch++)
        {
            if (minus[ch].Contains(pos)) { Step(ch, -step); return; }
            if (plus[ch].Contains(pos)) { Step(ch, step); return; }
            var hit = new Rect(track[ch].x - 6, track[ch].y, track[ch].width + 12, track[ch].height);
            if (!hit.Contains(pos)) continue;
            if (!EnsureFresh()) return;
            if (ch == Dirt && dirtLayer == 0) return;
            BeforeChange();
            dragging = ch;
            offset[ch] = AdjustMath.OffsetFromMouse(pos.x, track[ch].x, track[ch].width);
            Write(ch);
            return;
        }
    }

    internal static bool ContainsMouse()
    {
        if (!Visible || !Gate() || lastSh <= 0 || Tools.MenuOver() || !StyleJumpBehaviour.MouseScreen(out var p)) return false;
        return box.Contains(new Vector2 { x = p.x, y = lastSh - p.y });
    }

    // ---- layout and drawing (GUI coordinates, top-left origin) ----

    // Text can only be sized when the skin's label has rich text on; this game's skin has it off and
    // GUIStyle.fontSize has no setter, so the layout follows the text size actually drawn.
    internal static Font TextFont() { var st = GUI.skin.label; return st.font ?? GUI.skin.font ?? Font.GetDefault(); }

    internal static int TextSize(Font font)
    {
        var st = GUI.skin.label;
        if (st.richText && Plugin.FontSize.Value > 0) return Plugin.FontSize.Value;
        return st.fontSize > 0 ? st.fontSize : (font != null && font.fontSize > 0 ? font.fontSize : 13);
    }

    static float row, pad, valX, labelW;
    static Font layoutFont;
    static (float sw, float sh, int size, int px, int py, bool list, float listX) layoutKey;

    // Default dock: left of the paint list (or at the right edge), at the bottom of the band between the
    // party box and the scheme code button (DockMath). ToolX / ToolY override it; the 1.3.0 PanelX / PanelY
    // are still read when those are 0.
    static void Layout(float sw, float sh)
    {
        lastSh = sh;
        var font = TextFont();
        int sz = TextSize(font);
        layoutFont = font;
        // Rebuild only when the screen, text size or configured position changed (Measure is the
        // costly part); OnGUI calls this several times per frame.
        int px = DockMath.Place(Plugin.ToolX.Value, Plugin.PanelX.Value), py = DockMath.Place(Plugin.ToolY.Value, Plugin.PanelY.Value);
        var key = (sw, sh, sz, px, py, PaintList.Drawn, PaintList.Box.x);
        if (key == layoutKey && row > 0) return;
        layoutKey = key;
        size = sz;
        row = MathF.Ceiling(size * 2.1f); pad = MathF.Ceiling(size * 0.7f);
        float b = row - 6;
        labelW = StyleJumpBehaviour.Measure(font, "Emission", size, FontStyle.Normal) + pad;
        float trackW = size * 14f, valW = StyleJumpBehaviour.Measure(font, "-100%", size, FontStyle.Normal) + pad;
        float w = pad + labelW + b + pad + trackW + pad + b + pad + valW + pad, h = pad + 6 * row + pad;
        var (x, y) = DockMath.Tool(sw, sh, w, h, PaintList.Drawn, PaintList.Box.x, pad, px, py);
        box = new Rect(x, y, w, h);
        closeR = new Rect(x + w - pad - b, y + pad + 3, b, b);
        for (int ch = 0; ch < N; ch++)
        {
            float ry = y + pad + (ch + 1) * row, cx = x + pad + labelW;
            minus[ch] = new Rect(cx, ry + 3, b, b);
            track[ch] = new Rect(cx + b + pad, ry, trackW, row);
            plus[ch] = new Rect(cx + b + pad + trackW + pad, ry + 3, b, b);
        }
        valX = plus[0].xMax + pad;
        resetR = new Rect(x + pad + labelW, y + pad + 5 * row + 3, b + pad + trackW + pad + b, b);
    }

    // GUI.Box in the default skin is translucent; stacking it darkens it (GUI.color is stripped).
    internal static void Shade(Rect r, int times) { for (int i = 0; i < times; i++) GUI.Box(r, ""); }

    internal static void Draw(float sw, float sh)
    {
        if (!Visible || !Gate()) return;
        Layout(sw, sh);
        var font = layoutFont;
        float textH = MathF.Ceiling(size * 1.4f);
        float Mid(float ry) => ry + (row - textH) / 2;

        Shade(box, 5);
        GUI.Label(new Rect(box.x + pad, Mid(box.y + pad), box.width - 2 * pad, textH), "GLOBAL ADJUST");
        Button(closeR, "x", font, size);
        Tools.Add(Tool.Adjust, closeR, () => Visible = false);
        float step = Plugin.BulkStep.Value;
        for (int ch = 0; ch < N; ch++)
        {
            int c = ch;
            Tools.Add(Tool.Adjust, new Rect(minus[ch].x, track[ch].y, plus[ch].xMax - minus[ch].x, row), () => Step(c, step), null, d => Step(c, d * step));
            bool off = ch == Dirt && dirtLayer == 0 && captured;
            float ry = box.y + pad + (ch + 1) * row;
            GUI.Label(new Rect(box.x + pad, Mid(ry), labelW, textH), ch == Dirt ? dirtTitle : Names[ch]);
            Button(minus[ch], "-", font, size);
            Button(plus[ch], "+", font, size);
            var t = track[ch];
            float mid = t.y + t.height / 2;
            Shade(new Rect(t.x, mid - 4, t.width, 8), 3);
            Shade(new Rect(t.x + t.width / 2 - 1, mid - 9, 3, 18), 2);
            float k = MathF.Ceiling(row * 0.6f), tx = t.x + (offset[ch] + 1) / 2 * t.width;
            Shade(new Rect(tx - k / 2, mid - k / 2, k, k), 4);
            GUI.Label(new Rect(valX, Mid(ry), box.xMax - valX - pad, textH), off ? "n/a" : Pct(offset[ch]));
        }
        Button(resetR, "Reset all to start", font, size);
        Tools.Add(Tool.Adjust, resetR, Reset);
    }

    internal static void Button(Rect r, string text, Font font, int size)
    {
        Shade(r, 3);
        float tw = StyleJumpBehaviour.Measure(font, text, size, FontStyle.Normal), th = MathF.Ceiling(size * 1.4f);
        GUI.Label(new Rect(r.x + (r.width - tw) / 2 - 2, r.y + (r.height - th) / 2, tw + 8, th), text);
    }
}

// The game's part picking asks OverUI before selecting; the panel, the paint list and the style import count as UI so clicks on
// them never select a model part (and the hover label and F key stay quiet over the panel).
[HarmonyPatch(typeof(ArmyPainterPartSelectionInputMode), nameof(ArmyPainterPartSelectionInputMode.OverUI))]
static class PanelIsUI
{
    static void Postfix(ref bool __result)
    {
        if (__result) return;
        try { if (Panel.ContainsMouse() || PaintList.Over() || StyleImport.Over() || Checkpoints.Over() || Tools.Over() || PaintList.TookClick()) __result = true; } catch { }
    }
}
