// The list of earlier reports: open one, or put it next to the one on the screen.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace BattleBreakdown;

static partial class Panel
{
    static Report opened, other; // opened: an earlier report instead of the current one; other: the one to compare with
    static List<Entry> saved = new();
    static GameObject[] rowButtons;
    static bool mine; // compare only the player at this computer

    static Report Shown => opened ?? Collector.Now;
    // The game's code in place of its name, when the name heading is set to it.
    static Func<string, string> NameOf => look.Codes ? Code : Shown.Known != null ? Shown.NameOf : Names.Of;
    static Func<string, string> OtherName => look.Codes ? Code : other.NameOf;
    static string Code(string id) => id;
    static Func<string, Kind> KindOf => Shown.Known != null ? Shown.KindOf : Names.KindOf;
    static string Title(Report r) => r == Collector.Now && Collector.Live ? "This battle" : r.When;

    static bool LoadList() { saved = Store.List(Collector.Folder); return saved.Count > 0; }

    static Report Load(Entry e)
    {
        Report r = null; string why = "not a report this version can read";
        try { r = Store.Read(File.ReadAllText(e.Path)); } catch (IOException x) { why = x.Message; }
        if (r == null) { Say("That report cannot be opened."); Plugin.L.LogWarning($"{Path.GetFileName(e.Path)}: {why}"); }
        return r;
    }

    static void OpenEntry(Entry e)
    {
        if (Collector.Now?.Key == e.Key) opened = null;
        else if (Load(e) is { } r) opened = r;
        else return;
        if (other?.Key == Shown.Key) other = null;
        player = null; Go(View.Players);
    }

    static void CompareEntry(Entry e)
    {
        if (other?.Key == e.Key) { other = null; Draw(); return; }
        if (Shown == null) { OpenEntry(e); Go(View.Earlier); Say("Opened. Now choose one to compare it with."); return; }
        if (Shown.Key == e.Key) { Say("This is the report on the screen. Choose another one."); return; }
        if (Load(e) is not { } r) return;
        other = r; Go(View.Compare);
    }

    static void EarlierBar(float y)
    {
        Label(dialog, saved.Count == 0 ? "No saved reports yet." : "Open a report, or compare it with the one on the screen.", -Width / 2 + 290, y, 540, 32, 17, Dim, body, left: true);
        if (other != null) Button(dialog, "Stop comparing", Width / 2 - 340, y, 160, 32, () => { other = null; Draw(); }, size: 17);
        if (opened != null && Collector.Now != null) Button(dialog, Collector.Live ? "Back to this battle" : "Back to the last battle", Width / 2 - 130, y, 220, 32, () => { opened = null; if (other?.Key == Collector.Now.Key) other = null; player = null; Go(View.Players); }, size: 17);
    }

    static void CompareBar(float y)
    {
        Label(dialog, $"{Title(Shown)} next to {Title(other)}. Choose another one under Earlier.", -Width / 2 + 340, y, 640, 32, 17, Dim, body, left: true);
        if (Shown.Mine != null && other.Mine != null) Button(dialog, mine ? "Only me" : "Whole team", Width / 2 - 250, y, 140, 32, () => { mine = !mine; page = 0; Draw(); }, tint: mine ? Gold : Slate, size: 17);
        else mine = false;
        Button(dialog, "Stop comparing", Width / 2 - 90, y, 140, 32, () => { other = null; Go(View.Players); }, size: 17);
    }

    static void RowButtons(float y)
    {
        rowButtons = new GameObject[Lines * 2];
        for (int i = 0; i < Lines; i++)
        {
            int line = i;
            void At(Action<Entry> act) { int at = page * Lines + line; if (at < saved.Count) act(saved[at]); }
            rowButtons[i] = Button(dialog, "Open", Width / 2 - 182, y - RowHeight * (i + 1), 80, RowHeight - 4, () => At(OpenEntry), size: 17).gameObject;
            rowButtons[Lines + i] = Button(dialog, "Compare", Width / 2 - 82, y - RowHeight * (i + 1), 108, RowHeight - 4, () => At(CompareEntry), size: 17).gameObject;
        }
    }

    // In the list, gold is the report on the screen and blue the one it is compared with.
    static Color RowColour(Table table, int at)
    {
        if (view != View.Earlier) return table.Groups.Contains(at) ? Gold : Ink;
        if (at >= saved.Count) return Ink;
        return Shown?.Key == saved[at].Key ? Gold : other?.Key == saved[at].Key ? OtherText : Ink;
    }
}
