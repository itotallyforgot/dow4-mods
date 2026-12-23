// Rows on Planetary Conquest's own Settings > Army > Paint page, drawn with its Gfx widgets.
// Screens.DrawForcePaints postfix: one entry button on the line of its "Rivals in this campaign" header.
// Clicking it switches the page to our view (DrawForcePaints prefix draws it in the same area and skips the
// original), which has one `< value >` stepper per army: your army, your AI allies, then each enemy, with the
// same names as the dropdowns in MODS > Conquest Colours, and Back and Reroll. Strings go through Loc.T, so
// any that Planetary Conquest already translates follow its language; the rest stay English.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace ConquestColours;

internal static class SettingsUi
{
    // View rows, and the space above them (intro and column titles) and below them (buttons and footer).
    const float Pitch = 88f, RowH = 80f, Above = 120f, Below = 204f;
    const int MinRows = 3;

    sealed class Row
    {
        internal int Force; // Army value, Picks.AllySlot or Picks.YouSlot
        internal string Name, Value;
        internal bool Active; // in this campaign
        internal bool Locked; // arrows off: no scheme list, or no campaign to say which faction you play
    }

    static bool open, skipPostfix;
    static float pageTop; // ry as the prefix saw it: Planetary Conquest adds to its ry parameter while drawing, so the postfix's copy is the page bottom
    static int page, yourRows = -1;
    static float drawnAt = -100f, textsAt = -100f;
    static int textsVersion = -1;
    static object rowsFor;
    static bool rowsBuilt;
    static readonly List<Row> Rows = new();
    static string backLabel = "Back";

    static string T(string s) => Pc.T(s);

    internal static bool Prefix(float __0, float __1, float __2, float __3)
    {
        skipPostfix = false;
        try
        {
            if (Time.unscaledTime - drawnAt > 0.5f) open = false; // left the page: come back to Planetary Conquest's
            drawnAt = Time.unscaledTime;
            pageTop = __1;
            if (!open) return true;
            skipPostfix = true;
            DrawView(__0, __1, __2, __3);
            return false;
        }
        catch (Exception e)
        {
            open = false;
            skipPostfix = false;
            if (Plugin.Fresh("ui-error:" + e.Message)) Plugin.L.LogWarning($"Rival colours view failed; showing Planetary Conquest's Paint page: {e}");
            return true;
        }
    }

    internal static void Postfix(float __0, float __1, float __2, float __3)
    {
        if (skipPostfix) { skipPostfix = false; return; }
        try
        {
            DrawEntry(__0, pageTop, __2, __3);
        }
        catch (Exception e)
        {
            if (Plugin.Fresh("ui-entry-error:" + e.Message)) Plugin.L.LogWarning($"Rival colours entry button failed: {e}");
        }
    }

    // Right-aligned on the line of Planetary Conquest 0.22's "Rivals in this campaign" title (56 px high at
    // ry + 66 + rows * 100 + 14; its first rival row starts 66 px lower), so it does not depend on how
    // many rivals the campaign has. The title text is short and left-aligned, so the two do not meet.
    static void DrawEntry(float x, float y, float w, float bottom)
    {
        Pc.ReadColours();
        if (yourRows < 0) yourRows = Pc.YourPaintRows();
        float top = y + 66f + yourRows * 100f + 14f - 6f;
        if (top + 68f > bottom) return;
        if (Pc.Button(x + w - 720f, top, 710f, 68f, T("Choose enemy and ally colours"), true, Pc.LookNormal, 28f))
        {
            open = true;
            page = 0;
            rowsBuilt = false;
            Paint.Invalidate();
            Pc.Redraw();
        }
    }

    // Fills Planetary Conquest's area from y to bottom (about 1290 px at 0.22.0); rows page when they
    // do not fit.
    static void DrawView(float x, float y, float w, float bottom)
    {
        Pc.ReadColours();
        var c = Pc.Current();
        if (!rowsBuilt || !ReferenceEquals(c, rowsFor)) BuildRows(c);
        if (textsVersion != Paint.Version || Time.unscaledTime - textsAt > 2f) UpdateTexts(c);

        Pc.Label(x + 10f, y, w - 20f, 64f,
            T("Use < and > to choose the colours of each army. The map changes right away. A battle uses the colours set when it starts. The same settings are lists under MODS > Conquest Colours."),
            26f, Pc.Dim, false, TextAlignmentOptions.Left, false, true);
        Pc.Label(x + 10f, y + 70f, 390f, 44f, T("Army"), 30f, Pc.Gold, true, TextAlignmentOptions.Left, false, false);
        Pc.Label(x + 420f, y + 70f, w - 420f, 44f, T("Colours"), 30f, Pc.Gold, true, TextAlignmentOptions.Left, false, false);

        int perPage = Math.Max(MinRows, (int)((bottom - y - Above - Below) / Pitch));
        int pages = Math.Max(1, (Rows.Count + perPage - 1) / perPage);
        page = Math.Clamp(page, 0, pages - 1);
        int first = page * perPage, shown = Math.Min(perPage, Rows.Count - first);
        for (int i = 0; i < shown; i++)
        {
            var row = Rows[first + i];
            float ry = y + Above + i * Pitch;
            Pc.Label(x + 10f, ry, 390f, RowH, row.Name, 30f, row.Active ? Pc.Text0 : Pc.Dim, false, TextAlignmentOptions.Left, false, true);
            int step = 0;
            if (Pc.Button(x + 420f, ry, 100f, RowH, "<", !row.Locked, Pc.LookNormal, 40f)) step = -1;
            Pc.Panel(x + 530f, ry, w - 640f, RowH);
            Pc.Label(x + 540f, ry, w - 660f, RowH, row.Value, 30f, Pc.Parchment, false, TextAlignmentOptions.Center, false, false);
            if (Pc.Button(x + w - 100f, ry, 100f, RowH, ">", !row.Locked, Pc.LookNormal, 40f)) step = 1;
            if (step != 0 && !row.Locked)
            {
                Settings.Step(row.Force, step); // repaints the map
                Pc.Redraw();
            }
        }

        float by = y + Above + shown * Pitch + 12f;
        if (Pc.Button(x + 420f, by, 440f, 84f, backLabel, true, Pc.LookNormal, 32f))
        {
            open = false;
            Pc.Redraw();
        }
        bool canReroll = c != null && !string.IsNullOrEmpty(Pc.SaveId(c));
        if (Pc.Button(x + 880f, by, 660f, 84f, T("Pick new random colours"), canReroll, Pc.LookGold, 32f))
        {
            Paint.Reroll(c);
            Pc.ClearFigures();
            Pc.Redraw();
        }
        if (pages > 1)
        {
            if (Pc.Button(x + w - 330f, by, 100f, 84f, "<", page > 0, Pc.LookNormal, 40f)) page--;
            Pc.Label(x + w - 230f, by, 130f, 84f, $"{page + 1}/{pages}", 30f, Pc.Parchment, false, TextAlignmentOptions.Center, false, false);
            if (Pc.Button(x + w - 100f, by, 100f, 84f, ">", page < pages - 1, Pc.LookNormal, 40f)) page++;
        }
        Pc.Label(x + 10f, by + 96f, w - 20f, 96f,
            canReroll
                ? T("White rows are armies in this campaign; grey rows only apply to campaigns started with more than 4 forces. Default keeps Planetary Conquest's own paint. Army Painter selection and Same as your paint follow those settings as they change. Random colours stay the same all campaign until you pick new ones, and never copy your own colours; your own army gets new ones every battle.")
                : T("No campaign loaded. You can choose enemy colours here now; your army and AI allies are per faction under MODS > Conquest Colours. Random colours are picked when a campaign starts and then stay the same."),
            24f, Pc.Dim, false, TextAlignmentOptions.Left, false, true);
    }

    static void BuildRows(object c)
    {
        Rows.Clear();
        rowsFor = c;
        rowsBuilt = true;
        backLabel = "< " + T("Paint");
        var forces = new List<int>();
        foreach (object o in Pc.Available())
        {
            int a = Convert.ToInt32(o);
            if (!forces.Contains(a)) forces.Add(a);
            if (a >= 1 && a <= 4 && !forces.Contains(a + 10)) forces.Add(a + 10); // stock faction's second army
        }
        var seats = new List<int>();
        if (c != null)
            foreach (object o in Pc.Seats(c))
                seats.Add(Convert.ToInt32(o));
        foreach (int a in seats)
            if (a > 0 && !forces.Contains(a)) forces.Add(a);
        int player = c == null ? 0 : Pc.Player(c);
        void Add(int force, string name, bool active) => Rows.Add(new Row { Force = force, Name = name, Active = active, Locked = !Settings.Has(force) });
        string own = c == null ? "" : ": " + Pc.GameName(player);
        Add(Picks.YouSlot, T("Your army") + own, c != null);
        Add(Picks.AllySlot, T("AI allies") + own, c != null);
        foreach (int a in forces)
            if (a != player) Add(a, T("Enemy") + ": " + Pc.GameName(a), seats.Contains(a));
        textsVersion = -1;
    }

    static void UpdateTexts(object c)
    {
        textsVersion = Paint.Version;
        textsAt = Time.unscaledTime;
        foreach (var row in Rows)
        {
            row.Value = Describe(c, row);
            if (c != null && !row.Active)
                row.Value += " (" + T("not in this campaign") + ")";
        }
    }

    // The choice by name, then in brackets the scheme it comes down to now when the name does not say it.
    static string Describe(object c, Row row)
    {
        if (row.Locked) return c == null && row.Force < 0 ? T("Load a campaign, or use MODS > Conquest Colours") : T("No schemes to choose from");
        string label = Settings.Label(row.Force);
        var s = Settings.For(row.Force);
        int faction = Paint.FactionOfForce(c, row.Force);
        string you = c == null ? null : Pc.NamesPaint(Pc.Player(c)); // what your army wears, our own choice included
        if (s.Mode == PaintMode.Scheme)
            return row.Force == Picks.AllySlot && s.SchemeId == you ? label + " (" + T("same colours as you") + ")" : label;
        label = T(label);
        if (c == null || !row.Active) return label;
        string id;
        if (row.Force == Picks.YouSlot) id = you;
        else if (s.Mode != PaintMode.Default) id = Paint.IdFor(c, row.Force);
        else if (row.Force == Picks.AllySlot) return Pc.AlliesWearYourPaint() ? label + " (" + T("Your paint") + ")" : label;
        else id = Pc.CampaignPaint(c, row.Force);
        if (string.IsNullOrEmpty(id)) return s.Mode == PaintMode.Default ? label : label + " (" + T("nothing to use, no change") + ")";
        return label + " (" + (Paint.TitleOf(faction, id) ?? T("deleted scheme")) + ")";
    }
}
