// Style import panel for the Advanced Army Painter: bring custom styles over from another saved scheme,
// undo the last import, and remove the custom styles that no unit uses. The work is in SchemeStyles.cs.
//
// Clicking a style row brings that one style over and puts it on the selected model parts (only adds it
// when nothing is selected). Ticking rows and pressing Add only adds them and paints nothing.
// As in Panel.cs and PaintList.cs: hit-testing in Update against the rects of the last OnGUI pass.
// Design and evidence: dow4/docs/adr/0004-army-painter-style-jump.md
using System;
using System.Collections.Generic;
using Assets.Code.ArmyPainter.Serialization;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArmyPainterStyleJump;

static class StyleImport
{
    sealed class Row
    {
        internal ArmyPainterMaterial Style;
        internal string Id, Name, Text;
        internal float[] Look;
        internal string Detail;
        internal Color Colour;
        internal StyleState State;
    }

    internal static bool Visible;
    const int RereadFrames = 15;

    static List<SchemeStyles.Source> sources = new();
    static int at, page, pointed = -1;
    static List<Row> rows = new();
    static readonly HashSet<string> ticked = new();
    static bool colours, inside;
    static int colourCount;
    static IntPtr schemePtr;

    // "Remove unused styles" asks first: the list of what would go, then Remove or Keep.
    static bool cleaning;
    static List<ArmyPainterMaterial> unused = new();

    static SchemeStyles.Source Current => at < sources.Count ? sources[at] : null;
    static bool Shown() => Visible && Panel.Gate();
    static int ListCount => cleaning ? unused.Count : rows.Count;

    internal static bool Over()
    {
        if (!Visible || lastSh <= 0 || Panel.Dragging || !StyleJumpBehaviour.MouseScreen(out var p)) return false;
        return box.Contains(new Vector2 { x = p.x, y = lastSh - p.y }) && Shown() && !Tools.MenuOver() && !Tools.Took;
    }

    // Read the schemes again on every opening.
    internal static void Reload() => schemePtr = default;

    internal static void Close()
    {
        Visible = false;
        cleaning = false;
        inside = false;
        pointed = -1;
        sources.Clear();
        rows.Clear();
        unused.Clear();
        schemePtr = default;
        lastSh = 0;
        SchemeStyles.Forget();
    }

    // ---- contents ----

    static void Load()
    {
        var scheme = Bulk.Adv._workingScheme;
        schemePtr = scheme.Pointer;
        cleaning = false;
        string was = Current?.Scheme._Identifier_k__BackingField;
        sources = SchemeStyles.Sources(scheme);
        at = Math.Max(0, sources.FindIndex(s => s.Scheme._Identifier_k__BackingField == was));
        Pick(at);
    }

    static void Pick(int index)
    {
        at = index;
        page = 0;
        colours = false;
        rows.Clear();
        ticked.Clear();
        var src = Current;
        if (src == null) return;
        foreach (var m in SchemeStyles.Styles(src.Scheme))
            rows.Add(new Row { Style = m, Id = m._Identifier_k__BackingField, Name = SchemeStyles.NameOf(m), Look = SchemeStyles.Look(m), Detail = SchemeStyles.Detail(m), Colour = m._Color_k__BackingField });
        Restate(0, rows.Count);
        foreach (var r in rows) if (ImportMath.TickedAtFirst(r.State)) ticked.Add(r.Id);
    }

    // Compares rows with the edited scheme again: a style edited or added since changes its state.
    static void Restate(int first, int count)
    {
        var scheme = Bulk.Adv._workingScheme;
        var here = SchemeStyles.ById(scheme);
        var saved = SchemeStyles.SavedById(scheme);
        for (int i = first; i < first + count && i < rows.Count; i++)
        {
            var r = rows[i];
            bool there = here.TryGetValue(r.Id, out var mine);
            saved.TryGetValue(r.Id, out var before);
            var state = ImportMath.State(there, there && ImportMath.SameLook(r.Look, r.Detail, SchemeStyles.Look(mine, before), SchemeStyles.Detail(mine, before)));
            if (state != r.State) r.Text = null;
            r.State = state;
        }
        var src = Current;
        colourCount = src != null && src.Own ? SchemeStyles.MainColours(src.Scheme, scheme).Count : 0;
    }

    static int StylesHere() => Bulk.Adv._workingScheme._AdvancedStyles_k__BackingField?.Count ?? 0;

    // ---- actions ----

    static (List<int> add, List<int> update, int over) Plan()
    {
        var states = rows.ConvertAll(r => r.State);
        return ImportMath.Plan(states, i => ticked.Contains(rows[i].Id), StylesHere());
    }

    static void Add()
    {
        Restate(0, rows.Count);
        var (add, update, over) = Plan();
        var here = SchemeStyles.ById(Bulk.Adv._workingScheme);
        var pairs = new List<(ArmyPainterMaterial, ArmyPainterMaterial)>();
        foreach (int i in update) pairs.Add((rows[i].Style, here[rows[i].Id]));
        var main = colours && Current.Own ? SchemeStyles.MainColours(Current.Scheme, Bulk.Adv._workingScheme) : new();
        pairs.AddRange(main);
        if (add.Count == 0 && pairs.Count == 0) { Bulk.Show(over > 0 ? ImportMath.Report(0, 0, 0, over) : "Nothing ticked"); return; }
        SchemeStyles.Bring(add.ConvertAll(i => rows[i].Style), pairs, paint: false);
        string report = ImportMath.Report(add.Count, update.Count, main.Count, over);
        Bulk.Show(report);
        Plugin.L.LogInfo($"import: {report} from '{Current.Name}'");
        colours = false;
        Restate(0, rows.Count);
    }

    // A click on the row itself: bring this one style and put it on the selected parts.
    static void Click(Row r)
    {
        Restate(rows.IndexOf(r), 1);
        int selected = SchemeStyles.SelectedParts;
        string partsText(int n) => n == 1 ? "1 part" : $"{n} parts";
        switch (r.State)
        {
            case StyleState.New:
                if (StylesHere() >= ImportMath.MaxStyles) { Bulk.Show($"No room: a scheme holds {ImportMath.MaxStyles} custom styles"); return; }
                int painted = SchemeStyles.Bring(new List<ArmyPainterMaterial> { r.Style }, new(), paint: true);
                Bulk.Show(painted > 0 ? $"Added {r.Name} and painted {partsText(painted)}" : $"Added {r.Name}");
                Plugin.L.LogInfo($"import: added '{r.Name}' from '{Current.Name}', painted {painted} parts");
                break;
            case StyleState.Same:
                if (selected == 0) { Bulk.Show($"{r.Name} is already here. Select parts to paint them with it."); return; }
                Bulk.Show($"Painted {partsText(SchemeStyles.PaintOnly(r.Id))} with {r.Name}");
                break;
            default:
                Bulk.Show($"{r.Name} is here but differs. Tick it and press Update to replace it.");
                return;
        }
        Restate(0, rows.Count);
    }

    static void Undo()
    {
        Bulk.Show(SchemeStyles.UndoLast() ? "Last import undone" : "Nothing to undo");
        Restate(0, rows.Count);
    }

    static void AskClean()
    {
        unused = SchemeStyles.Unused();
        if (unused.Count == 0) { Bulk.Show("Every custom style is used by some unit"); return; }
        cleaning = true;
        page = 0;
    }

    static void Clean()
    {
        int n = SchemeStyles.RemoveUnused(unused);
        cleaning = false;
        page = 0;
        Bulk.Show(n == 1 ? "Removed 1 unused style" : $"Removed {n} unused styles");
        Plugin.L.LogInfo($"import: removed {n} unused styles");
        Restate(0, rows.Count);
    }

    // ---- input ----

    internal static void Poll(Keyboard kb)
    {
        SchemeStyles.Watch(thorough: Time.frameCount % RereadFrames == 0);
        if (!Panel.Gate()) { inside = false; return; }
        if (StyleJumpBehaviour.Pressed(kb, Plugin.ImportKey.Value)) Tools.Toggle(Tool.Import);
        if (!Visible) return;
        var scheme = Bulk.Adv._workingScheme;
        if (scheme == null) return;
        if (scheme.Pointer != schemePtr) Load();
        int first = page * perPage, shown = ListMath.Shown(page, ListCount, perPage);
        if (!cleaning && Time.frameCount % RereadFrames == 0) Restate(first, shown);

        if (!Over() || !StyleJumpBehaviour.MouseScreen(out var p)) { inside = false; pointed = -1; return; }
        if (!inside)
        {
            inside = true;
            PaintList.LeaveModel(); // the part behind the panel is not hovered
        }
        var pos = new Vector2 { x = p.x, y = lastSh - p.y };
        int rowAt = ListMath.RowAt(pos.y, firstRowY, row, shown);
        pointed = rowAt < 0 || pos.x < box.x + pad || pos.x > box.xMax - pad ? -1 : first + rowAt;

        if (Mouse._current_k__BackingField?._leftButton_k__BackingField?.wasPressedThisFrame != true) return;
        PaintList.TakeClick();
        Tools.MouseUsed();
        if (closeR.Contains(pos)) { Visible = false; cleaning = false; return; }
        if (backR.Contains(pos)) { page = ListMath.ClampPage(page - 1, ListCount, perPage); return; }
        if (nextR.Contains(pos)) { page = ListMath.ClampPage(page + 1, ListCount, perPage); return; }
        if (cleaning)
        {
            if (actR.Contains(pos)) Clean();
            else if (undoR.Contains(pos)) { cleaning = false; page = 0; }
            return;
        }
        if (prevR.Contains(pos) && sources.Count > 1) { Pick(ImportMath.Turn(at, -1, sources.Count)); return; }
        if (followR.Contains(pos) && sources.Count > 1) { Pick(ImportMath.Turn(at, 1, sources.Count)); return; }
        if (allR.Contains(pos)) { foreach (var r in rows) if (r.State != StyleState.Same) ticked.Add(r.Id); return; }
        if (noneR.Contains(pos)) { ticked.Clear(); return; }
        if (coloursR.Contains(pos) && colourCount > 0) { colours = !colours; return; }
        if (actR.Contains(pos) && rows.Count + colourCount > 0) { Add(); return; }
        if (undoR.Contains(pos) && SchemeStyles.CanUndo) { Undo(); return; }
        if (cleanR.Contains(pos)) { AskClean(); return; }
        if (pointed < 0) return;
        var hit = rows[pointed];
        if (pos.x < box.x + pad + sq + pad / 2) { if (hit.State != StyleState.Same && !ticked.Remove(hit.Id)) ticked.Add(hit.Id); }
        else Click(hit);
    }

    // ---- layout and drawing (GUI coordinates, top-left origin) ----

    static Rect box, closeR, prevR, followR, backR, nextR, allR, noneR, coloursR, actR, undoR, cleanR;
    static float lastSh, row, pad, firstRowY, sq;
    static int size, perPage = ListMath.MaxRows;
    static Font fittedFont;
    static readonly Swatch[] swatches = new Swatch[ListMath.MaxRows];
    const int HeadRows = 3, FootRows = 4;

    // Docked like every tool (DockMath.Tool): left of the paint list while that is open, else at the right
    // edge. ToolX / ToolY override it; the 1.3.0 ImportX / ImportY are still read when those are 0.
    static void Layout(float sw, float sh, Font font)
    {
        size = Panel.TextSize(font);
        row = MathF.Ceiling(size * 1.8f); pad = MathF.Ceiling(size * 0.7f); sq = MathF.Ceiling(size * 1.1f);
        float frame = 2 * pad + (HeadRows + FootRows) * row, w = size * 30f, b = row - 4;
        int Fitting(float height) => Math.Min(ListMath.RowsThatFit(height - frame, row), Math.Max(ListMath.MinRows, ListCount));
        int cx = DockMath.Place(Plugin.ToolX.Value, Plugin.ImportX.Value), cy = DockMath.Place(Plugin.ToolY.Value, Plugin.ImportY.Value);
        perPage = cy > 0 ? Fitting(sh - cy - pad) : Fitting(sh * (DockMath.BandBottom - DockMath.ToolTopMin));
        var (x, y) = DockMath.Tool(sw, sh, w, frame + perPage * row, PaintList.Drawn, PaintList.Box.x, pad, cx, cy);
        page = ListMath.ClampPage(page, ListCount, perPage);
        box = new Rect(x, y, w, frame + perPage * row);
        float R(int i) => y + pad + i * row + 2;
        closeR = new Rect(x + w - pad - b, R(0), b, b);
        prevR = new Rect(x + pad, R(1), 2 * b, b);
        followR = new Rect(x + w - pad - 2 * b, R(1), 2 * b, b);
        firstRowY = y + pad + HeadRows * row;
        float foot = firstRowY + perPage * row;
        float F(int i) => foot + i * row + 2;
        float third = (w - 2 * pad - 2 * pad) / 3;
        allR = new Rect(x + pad, F(0), third * 0.6f, b);
        noneR = new Rect(allR.xMax + pad, F(0), third * 0.6f, b);
        backR = new Rect(x + w - pad - 2 * b - pad - size * 4.5f - 2 * b, F(0), 2 * b, b);
        nextR = new Rect(x + w - pad - 2 * b, F(0), 2 * b, b);
        coloursR = new Rect(x + pad, F(1), w - 2 * pad, b);
        float half = (w - 3 * pad) / 2;
        actR = new Rect(x + pad, F(2), half, b);
        undoR = new Rect(actR.xMax + pad, F(2), half, b);
        cleanR = new Rect(x + pad, F(3), w - 2 * pad, b);
        lastSh = sh;
        if (fittedFont != font) { foreach (var r in rows) r.Text = null; fittedFont = font; }
    }

    internal static void Draw(float sw, float sh)
    {
        if (!Shown()) return;
        var font = Panel.TextFont();
        Layout(sw, sh, font);
        float textH = MathF.Ceiling(size * 1.4f);
        float Wide(string s) => StyleJumpBehaviour.Measure(font, s, size, FontStyle.Normal);
        float Mid(float y, float h) => y + (row - h) / 2;
        void Line(int i, string text) { float y = box.y + pad + i * row; GUI.Label(new Rect(box.x + pad, Mid(y, textH), box.width - 2 * pad, textH), ListMath.Fit(text, box.width - 3 * pad, Wide)); }
        void Centre(Rect r, string text) { string t = ListMath.Fit(text, r.width, Wide); float tw = Wide(t); GUI.Label(new Rect(r.x + (r.width - tw) / 2 - 2, r.y + (r.height - textH) / 2, tw + 8, textH), t); }
        void Tick(Rect r, bool on) { Panel.Shade(r, 2); if (on) Centre(r, "x"); }

        Panel.Shade(box, 5);
        GUI.Label(new Rect(box.x + pad, Mid(box.y + pad, textH), box.width - 2 * pad, textH), cleaning ? "REMOVE UNUSED STYLES" : "BRING STYLES FROM");
        Panel.Button(closeR, "x", font, size);
        Tools.Add(Tool.Import, closeR, () => { Visible = false; cleaning = false; });
        int first = page * perPage, shown = ListMath.Shown(page, ListCount, perPage);
        if (ListMath.Pages(ListCount, perPage) > 1)
        {
            Tools.Add(Tool.Import, backR, () => page = ListMath.ClampPage(page - 1, ListCount, perPage));
            Tools.Add(Tool.Import, nextR, () => page = ListMath.ClampPage(page + 1, ListCount, perPage));
        }

        if (cleaning)
        {
            Line(1, unused.Count == 1 ? "No unit in this scheme uses this style." : $"No unit in this scheme uses these {unused.Count}.");
            Line(2, "Leaving without saving brings them back.");
            for (int i = 0; i < shown; i++)
            {
                var m = unused[first + i];
                float y = firstRowY + i * row;
                GUI.Label(new Rect(box.x + pad, Mid(y, sq), sq, sq), new GUIContent("", (swatches[i] ??= new Swatch()).For(m._Color_k__BackingField), ""));
                GUI.Label(new Rect(box.x + 2 * pad + sq, Mid(y, textH), box.width - 3 * pad - sq, textH), ListMath.Fit(SchemeStyles.NameOf(m), box.width - 4 * pad - sq, Wide));
            }
            Pages(font, Wide, textH);
            Panel.Button(actR, unused.Count == 1 ? "Remove 1 style" : $"Remove {unused.Count} styles", font, size);
            Panel.Button(undoR, "Keep them", font, size);
            Tools.Add(Tool.Import, actR, Clean);
            Tools.Add(Tool.Import, undoR, () => { cleaning = false; page = 0; });
            return;
        }

        var src = Current;
        if (src == null)
        {
            Line(1, SchemeStyles.Unreadable ? "Could not read your saved schemes. Details are in the log." : "No other saved scheme has custom styles.");
        }
        else
        {
            if (sources.Count > 1)
            {
                Panel.Button(prevR, "<", font, size); Panel.Button(followR, ">", font, size);
                Tools.Add(Tool.Import, prevR, () => Pick(ImportMath.Turn(at, -1, sources.Count)));
                Tools.Add(Tool.Import, followR, () => Pick(ImportMath.Turn(at, 1, sources.Count)));
            }
            Centre(new Rect(prevR.xMax + pad, prevR.y, followR.x - prevR.xMax - 2 * pad, prevR.height), src.Name);
            string where = src.Own ? src.Faction : $"{src.Faction}, may look different";
            float y2 = box.y + pad + 2 * row;
            Centre(new Rect(box.x + pad, Mid(y2, textH) - (row - textH) / 2, box.width - 2 * pad, row), $"{where}   {at + 1} / {sources.Count}");
        }

        for (int i = 0; i < shown; i++)
        {
            var r = rows[first + i];
            float y = firstRowY + i * row;
            if (first + i == pointed) Panel.Shade(new Rect(box.x + pad / 2, y, box.width - pad, row), 3);
            if (r.State != StyleState.Same) Tick(new Rect(box.x + pad, Mid(y, sq), sq, sq), ticked.Contains(r.Id));
            float swX = box.x + pad + sq + pad / 2;
            GUI.Label(new Rect(swX, Mid(y, sq), sq, sq), new GUIContent("", (swatches[i] ??= new Swatch()).For(r.Colour), ""));
            string state = ImportMath.Describe(r.State);
            float stateW = Wide(state), nameX = swX + sq + pad / 2, stateX = box.xMax - pad - stateW;
            r.Text ??= ListMath.Fit(r.Name, stateX - pad - nameX, Wide);
            GUI.Label(new Rect(nameX, Mid(y, textH), stateX - nameX, textH), r.Text);
            GUI.Label(new Rect(stateX, Mid(y, textH), stateW + pad, textH), state);
            var rr = r;
            Tools.Add(Tool.Import, new Rect(box.x + pad / 2, y, box.width - pad, row), () => Click(rr),
                () => { if (rr.State != StyleState.Same && !ticked.Remove(rr.Id)) ticked.Add(rr.Id); });
        }

        if (rows.Count > 0)
        {
            Panel.Button(allR, "All", font, size); Panel.Button(noneR, "None", font, size);
            Tools.Add(Tool.Import, allR, () => { foreach (var r in rows) if (r.State != StyleState.Same) ticked.Add(r.Id); });
            Tools.Add(Tool.Import, noneR, () => ticked.Clear());
        }
        Pages(font, Wide, textH);
        if (src != null && src.Own && colourCount > 0)
        {
            Tick(new Rect(coloursR.x, coloursR.y + (coloursR.height - sq) / 2, sq, sq), colours);
            Tools.Add(Tool.Import, coloursR, () => colours = !colours);
            GUI.Label(new Rect(coloursR.x + sq + pad, coloursR.y + (coloursR.height - textH) / 2, coloursR.width - sq - pad, textH),
                $"Also bring the main colours ({colourCount} differ)");
        }
        else if (src != null)
        {
            GUI.Label(new Rect(coloursR.x, coloursR.y + (coloursR.height - textH) / 2, coloursR.width, textH), src.Own ? "Main colours already match" : "Main colours: same faction only");
        }
        if (src != null)
        {
            var (add, update, _) = Plan();
            Panel.Button(actR, ImportMath.AddLabel(add.Count, update.Count, colours && colourCount > 0), font, size);
            Tools.Add(Tool.Import, actR, Add);
        }
        if (SchemeStyles.CanUndo) { Panel.Button(undoR, "Undo last import", font, size); Tools.Add(Tool.Import, undoR, Undo); }
        Panel.Button(cleanR, "Remove unused styles...", font, size);
        Tools.Add(Tool.Import, cleanR, AskClean);
    }

    static void Pages(Font font, Func<string, float> wide, float textH)
    {
        int pages = ListMath.Pages(ListCount, perPage);
        if (pages < 2) return;
        Panel.Button(backR, "<", font, size);
        Panel.Button(nextR, ">", font, size);
        string of = $"{page + 1} / {pages}";
        float ofW = wide(of), mid = (backR.xMax + nextR.x) / 2;
        GUI.Label(new Rect(mid - ofW / 2 - 2, backR.y + (backR.height - textH) / 2, ofW + 8, textH), of);
    }
}
