// The battle strip or button, and the quick settings it opens. DoW4 MCM holds every setting but is closed during
// battles, so the ones worth changing mid-battle are here too: what runs, who spends first, the reserve,
// and the research list.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using Dow4Shared;
using KingArt.BattleLib.Resources;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace AggressiveAutomations;

static class Panel
{
    static readonly Color Gold = new(.94f, .79f, .42f), Ink = new(.92f, .91f, .87f), Slate = new(.16f, .19f, .23f);
    static readonly Color Dim = new(.62f, .62f, .60f), Backdrop = new(.035f, .045f, .058f, .95f);
    static readonly Vector2 Centre = new(.5f, .5f), Top = new(.5f, 1f);

    static GameObject root;
    static RectTransform strip, dialog;
    static TextMeshProUGUI stripText;
    static readonly Dictionary<Job, TextMeshProUGUI> lines = new();
    static TMP_FontAsset body, heading;
    static bool failed, open, research; // research: the list is shown instead of the settings
    static int page;
    static float nextText, noticeUntil;
    static string notice, shownAs = DockChoice.Strip; // shownAs: what the key brings back
    static DockButton button;
    static long dock;

    const float Width = 760, Height = 860, StripHeight = 32;
    const int RowsPerPage = 24;

    internal static void Update()
    {
        if (failed) return;
        try
        {
            if (!DockBoard.Moved(ref dock) && Time.unscaledTime < nextText) return;
            nextText = Time.unscaledTime + .5f;
            bool told = Time.unscaledTime < noticeUntil; // what a key did shows for a moment, also without the strip
            string mode = Plugin.InBattle.Value;
            bool battle = (mode != DockChoice.Hidden || told || open) && Status.InBattle();
            bool line = battle && (told || mode == DockChoice.Strip), small = battle && mode == DockChoice.Button;
            if (root == null) { if (!battle) return; Create(); }
            long now = Environment.TickCount64;
            // The distance counts as part of the strip, so strips of the other mods stay below it.
            float down = Plugin.StripFromTop.Value;
            DockBoard.Put(DockBoard.Automations, line ? DockBoard.Strip : small ? DockBoard.Button : DockBoard.Nothing, StripHeight + down, now);
            if (open && (!battle || DockBoard.Replaced(DockBoard.Automations))) Close();
            if (root.activeSelf != battle) root.SetActive(battle);
            if (!battle) return;
            if (strip.gameObject.activeSelf != line) strip.gameObject.SetActive(line);
            strip.anchoredPosition = new Vector2(0, -DockBoard.StripTop(DockBoard.Automations, now) - down - StripHeight / 2);
            string headline = Headline();
            button.Show(small, DockBoard.ButtonAt(DockBoard.Automations, now), Plugin.On ? Gold : Dim, $"Aggressive Automations: {headline}", false);
            Place(now);
            stripText.text = told ? notice : headline;
            stripText.color = Plugin.On ? Gold : Dim;
            foreach (var (job, text) in lines) if (text != null) text.text = Status.Of(job);
        }
        catch (Exception e)
        {
            failed = true;
            Plugin.L.LogWarning($"battle strip off for this session: {e}");
            if (root != null) root.SetActive(false);
        }
    }

    internal static void Say(string text)
    {
        notice = text; noticeUntil = Time.unscaledTime + 2f; nextText = 0;
        if (open) Draw();
    }

    internal static void FlipStrip()
    {
        if (Plugin.InBattle.Value != DockChoice.Hidden) { shownAs = Plugin.InBattle.Value; Plugin.InBattle.Value = DockChoice.Hidden; if (open) Close(); }
        else Plugin.InBattle.Value = shownAs;
        Plugin.L.LogInfo($"in battle: {Plugin.InBattle.Value}, by key");
        nextText = noticeUntil = 0;
    }

    internal static void Hover() { if (!failed && root != null) button.Hover(); }

    // The quick settings start below whatever strips are on the screen.
    static void Place(long now)
    {
        if (dialog == null) return;
        float screen = root.GetComponent<RectTransform>().rect.height;
        dialog.anchoredPosition = new Vector2(0, -Layout.Top(DockBoard.BelowStrips(now) + 4, Height, screen) - Height / 2);
    }

    static readonly (Job Job, string Name)[] Jobs =
    {
        (Job.Convergences, "Convergences"), (Job.Economy, "Economy"), (Job.Reinforce, "Reinforce"),
        (Job.Upgrades, "Upgrades"), (Job.Research, "Research"), (Job.AutoCast, "Auto-cast"),
    };

    // The first job that is holding back, or that all is well.
    static string Headline()
    {
        if (!Plugin.On) return "Automations off";
        foreach (var (job, name) in Jobs)
        {
            string s = Status.Of(job);
            if (s.StartsWith("saving") || s.StartsWith("waiting") || s.StartsWith("paused") || s.StartsWith("stopped")) return $"{name}: {s}";
        }
        return "Automations on";
    }

    static void Create()
    {
        root = new GameObject("Aggressive Automations UI") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(root);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 80;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        root.AddComponent<GraphicRaycaster>();
        body = FindFont("Saira-Regular SDF");
        heading = FindFont("Grenze-SemiBold SDF") ?? body;
        strip = Button(root.GetComponent<RectTransform>(), "Automations", 0, -20, 460, StripHeight, Toggle, Top, size: 18);
        stripText = strip.GetComponentInChildren<TextMeshProUGUI>();
        button = new DockButton(root.GetComponent<RectTransform>(), "AA", heading, body, Toggle);
        Plugin.L.LogInfo($"strip and button created (fonts: {body?.name ?? "default"}, {heading?.name ?? "default"})");
    }

    static TMP_FontAsset FindFont(string name)
    {
        foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) if (font != null && font.name == name) return font;
        return null;
    }

    static void Open() { open = true; research = false; DockBoard.Opened(DockBoard.Automations); Draw(); }
    static void Toggle() { if (open) Close(); else Open(); }

    static void Close()
    {
        open = false; lines.Clear();
        if (dialog == null) return;
        dialog.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(dialog.gameObject);
        dialog = null;
    }

    static void Draw()
    {
        Close(); open = true; nextText = 0;
        dialog = Rect(root.GetComponent<RectTransform>(), "Quick settings", 0, 0, Width, Height, Top);
        Place(Environment.TickCount64);
        dialog.gameObject.AddComponent<Image>().color = Backdrop;
        float y = Height / 2 - 38;
        if (research) { DrawResearch(y); return; }
        Label(dialog, "Aggressive Automations", -155, y, 390, 50, 34, Gold, heading, left: true);
        Button(dialog, "Show: " + Plugin.InBattle.Value.ToLowerInvariant(), 165, y, 170, 38, () =>
        {
            Plugin.InBattle.Value = DockChoice.Next(Plugin.InBattle.Value);
            if (Plugin.InBattle.Value == DockChoice.Hidden) Say(string.IsNullOrWhiteSpace(Plugin.StripKey.Value) ? "Hidden: change it back in the settings" : $"Hidden: {Plugin.StripKey.Value} brings it back");
            else { shownAs = Plugin.InBattle.Value; Draw(); }
        }, size: 19);
        Button(dialog, "Close", 310, y, 100, 38, Close);

        y -= 54;
        Button(dialog, Plugin.On ? "Automations on" : "Automations off", -250, y, 220, 40, () => { Hotkey.Flip(); Draw(); }, tint: Plugin.On ? Gold : Slate);
        Label(dialog, "Who spends first", -30, y, 180, 40, 20, Ink, body);
        Button(dialog, Plugin.SpendFirst.Value, 210, y, 250, 40, () => { Next(Plugin.SpendFirst, Plugin.SpendChoices); Draw(); });

        y -= 44;
        Label(dialog, "Strip distance from the top", -190, y, 320, 32, 20, Ink, body, left: true);
        Number(210, y, Plugin.StripFromTop, 20, Plugin.InBattle.Value == DockChoice.Strip);

        y -= 48;
        Label(dialog, "Keep in the bank", -250, y, 200, 36, 24, Gold, heading, left: true);
        foreach (var (x, name) in new[] { (-40f, "Requisition"), (130f, "Power"), (290f, "Dominion") }) Label(dialog, name, x, y, 150, 30, 19, Ink, body);
        y -= 36;
        Reserves(ref y, "All jobs", Plugin.KeepRequisition, Plugin.KeepPower, Plugin.KeepDominion, true);
        foreach (var (job, _, name) in Plugin.OwnJobs)
            Reserves(ref y, name, Plugin.Own[(job, ResourceType.Requisition)], Plugin.Own[(job, ResourceType.Power)], Plugin.Own[(job, ResourceType.Dominion)], false);
        Label(dialog, "No job goes below All jobs. A higher number for one job counts for that job only.", 0, y + 4, 700, 26, 17, Dim, body, left: true);
        y -= 38;
        Label(dialog, "Reserve starts", -285, y, 150, 40, 20, Ink, body);
        Button(dialog, Plugin.ReserveStarts.Value, -110, y, 190, 40, () => { Next(Plugin.ReserveStarts, Plugin.StartChoices); Draw(); });
        Label(dialog, "Least gain per\nConvergence", 95, y, 190, 48, 18, Ink, body);
        var gain = Plugin.LeastGain;
        Button(dialog, "-", 215, y, 36, 40, () => { Step(gain, -.1f); Draw(); });
        Label(dialog, gain.Value.ToString("0.0#", CultureInfo.InvariantCulture), 270, y, 64, 40, 22, Gold, body);
        Button(dialog, "+", 325, y, 36, 40, () => { Step(gain, .1f); Draw(); });

        y -= 56;
        Label(dialog, "Jobs", -120, y, 460, 36, 24, Gold, heading, left: true);
        y -= 40;
        Line(ref y, "Economy", Job.Economy, Plugin.BuildOnPoints, Plugin.UpgradeTiers, Plugin.Generators);
        Line(ref y, "Convergences", Job.Convergences, Plugin.Convergences);
        Line(ref y, "Auto-cast", Job.AutoCast, Plugin.AutoCast);
        Line(ref y, "Auto-reinforce", Job.Reinforce, Plugin.Reinforce);
        Line(ref y, "Upgrades", Job.Upgrades, Plugin.UnitUpgrades);
        Button(dialog, "Set the order", 300, y, 130, 34, () => { research = true; page = 0; Draw(); }, size: 18);
        Line(ref y, "Research", Job.Research, 390, Plugin.RepeatResearch);
        Button(dialog, "Forget everything", 260, -Height / 2 + 26, 200, 34, () => { Learnt.ForgetEverything(); Draw(); }, size: 18);
        Label(dialog, $"Learnt: {Learnt.Memory.Upgrades + Learnt.Memory.BuildingsOn} upgrades, {Learnt.Memory.Research.Count} research, {Learnt.Memory.AbilitiesOff} abilities off", -110, -Height / 2 + 26, 480, 34, 18, Dim, body, left: true);
    }

    // The topics of the player's faction. Those that are on are researched from top to bottom.
    static void DrawResearch(float y)
    {
        var rows = ResearchCatalog.Rows();
        int pages = Math.Max(1, (rows.Count + RowsPerPage - 1) / RowsPerPage);
        page = Math.Min(page, pages - 1);
        Label(dialog, "Research order", -155, y, 390, 50, 34, Gold, heading, left: true);
        Button(dialog, "Back", 195, y, 110, 38, () => { research = false; Draw(); });
        Button(dialog, "Close", 310, y, 100, 38, Close);

        y -= 50;
        Line(ref y, "Research", Job.Research, Plugin.RepeatResearch);
        Button(dialog, "Order: " + Plugin.ResearchOrder.Value.ToLowerInvariant(), -265, y, 190, 34, () => { Next(Plugin.ResearchOrder, Plugin.OrderChoices); Draw(); }, size: 19);
        Label(dialog, Plugin.ResearchOrder.Value == Plugin.Strict ? "Nothing behind the next topic starts before it does." : "A later topic can go first while the next one waits.", 105, y, 520, 34, 18, Dim, body, left: true);

        y -= 40;
        if (rows.Count == 0) Label(dialog, "Nothing to show yet. Research a topic once and it appears here.", 0, y, 700, 34, 20, Ink, body);
        int number = rows.Take(page * RowsPerPage).Count(r => r.On);
        foreach (var row in rows.Skip(page * RowsPerPage).Take(RowsPerPage))
        {
            string topic = row.Topic;
            if (row.On) Label(dialog, (++number).ToString(), -348, y, 36, 27, 18, Gold, body);
            var name = Label(dialog, row.Name, -175, y, 300, 27, 18, row.On ? Ink : Dim, body, left: true);
            name.enableAutoSizing = true; name.fontSizeMax = 18; name.fontSizeMin = 13; // long names shrink first
            Label(dialog, row.Building, 65, y, 170, 27, 16, Dim, body, left: true);
            Button(dialog, row.On ? "On" : "Off", 182, y, 54, 26, () => { Learnt.SwitchResearch(topic, !row.On); Draw(); }, tint: row.On ? Gold : Slate, size: 17);
            if (row.Listed || row.On) // a free topic gets on the list when it is moved
            {
                Button(dialog, "Up", 236, y, 44, 26, () => { Learnt.MoveResearch(topic, -1); Draw(); }, size: 17);
                if (row.Listed) Button(dialog, "Down", 290, y, 56, 26, () => { Learnt.MoveResearch(topic, 1); Draw(); }, size: 17);
                Button(dialog, "Top", 344, y, 44, 26, () => { Learnt.MoveResearch(topic, int.MinValue); Draw(); }, size: 17);
            }
            y -= 27;
        }

        y = -Height / 2 + 26;
        Label(dialog, "Topics that are on are researched from top to bottom.", -110, y, 480, 34, 18, Dim, body, left: true);
        if (pages > 1) Button(dialog, $"Page {page + 1} of {pages}", 260, y, 200, 34, () => { page = (page + 1) % pages; Draw(); }, size: 18);
    }

    static void Line(ref float y, string name, Job job, params ConfigEntry<bool>[] switches) => Line(ref y, name, job, 520, switches);

    static void Line(ref float y, string name, Job job, float wide, params ConfigEntry<bool>[] switches)
    {
        bool on = switches.Any(s => s.Value);
        Button(dialog, name, -265, y, 190, 34, () => { foreach (var s in switches) s.Value = !on; Draw(); }, tint: on ? Gold : Slate, size: 19);
        lines[job] = Label(dialog, Status.Of(job), -155 + wide / 2, y, wide, 34, 18, Ink, body, left: true);
        y -= 39;
    }

    // One row of reserves. A job's own number is grey while the global one is as high or higher, so does the keeping.
    static void Reserves(ref float y, string name, ConfigEntry<int> requisition, ConfigEntry<int> power, ConfigEntry<int> dominion, bool global)
    {
        Label(dialog, name, -250, y, 200, 32, 20, global ? Gold : Ink, body, left: true);
        Number(-40, y, requisition, 50, global || requisition.Value > Plugin.KeepRequisition.Value);
        Number(130, y, power, 25, global || power.Value > Plugin.KeepPower.Value);
        Number(290, y, dominion, 5, global || dominion.Value > Plugin.KeepDominion.Value);
        y -= 35;
    }

    static void Number(float x, float y, ConfigEntry<int> setting, int step, bool counts)
    {
        Button(dialog, "-", x - 54, y, 32, 31, () => { Step(setting, -step); Draw(); });
        Label(dialog, setting.Value.ToString(), x, y, 72, 31, 21, counts ? Gold : Dim, body);
        Button(dialog, "+", x + 54, y, 32, 31, () => { Step(setting, step); Draw(); });
    }

    // The settings' own ranges clamp these.
    static void Step(ConfigEntry<int> s, int by) => s.Value += by;
    static void Step(ConfigEntry<float> s, float by) => s.Value = MathF.Round(s.Value + by, 2);
    static void Next(ConfigEntry<string> s, string[] all) => s.Value = all[(Array.IndexOf(all, s.Value) + 1) % all.Length];

    static RectTransform Button(RectTransform parent, string text, float x, float y, float w, float h, Action action, Vector2? anchor = null, Color? tint = null, float size = 21)
    {
        var rect = Rect(parent, text, x, y, w, h, anchor ?? Centre);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = tint ?? Slate;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None }; // keys stay with the game
        Action click = () => { try { action(); } catch (Exception e) { Plugin.L.LogWarning($"'{text}' failed: {e}"); } };
        button.onClick.AddListener((UnityAction)click);
        Label(rect, text, 0, 0, w - 8, h - 2, size, tint == Gold ? Backdrop : Ink, body);
        return rect;
    }

    static TextMeshProUGUI Label(RectTransform parent, string text, float x, float y, float w, float h, float size, Color colour, TMP_FontAsset font, bool left = false)
    {
        var label = Rect(parent, text, x, y, w, h, Centre).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = text; label.color = colour; label.fontSize = size;
        label.alignment = left ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        label.raycastTarget = false; label.richText = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
        return label;
    }

    static RectTransform Rect(RectTransform parent, string name, float x, float y, float w, float h, Vector2 anchor)
    {
        var node = new GameObject(name, new Il2CppSystem.Type[] { Il2CppInterop.Runtime.Il2CppType.Of<RectTransform>() });
        var rect = node.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = Centre;
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }
}
