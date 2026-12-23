// The strip with the running totals or the button, and the report they open. Labels are made once per page and only their
// text changes, so a live report costs little.
using System;
using System.Collections.Generic;
using System.Linq;
using AggressiveAutomations;
using Dow4Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BattleBreakdown;

static partial class Panel
{
    static readonly Color Gold = new(.94f, .79f, .42f), Ink = new(.92f, .91f, .87f), Slate = new(.16f, .19f, .23f);
    static readonly Color Dim = new(.62f, .62f, .60f), Backdrop = new(.035f, .045f, .058f, .96f), Stripe = new(1f, 1f, 1f, .035f);
    static readonly Vector2 Centre = new(.5f, .5f), Top = new(.5f, 1f);
    const float Width = 1400, Height = 800, RowHeight = 32;
    const int Lines = 16;
    static readonly (View View, string Name)[] Tabs =
        { (View.Players, "Players"), (View.Units, "Units"), (View.Abilities, "Abilities"), (View.Enemies, "Enemies"), (View.Waves, "Waves"), (View.Compare, "Compare"), (View.Earlier, "Earlier") };

    static GameObject root;
    static RectTransform strip, dialog;
    static TextMeshProUGUI stripText, summary, pageText, note, hint;
    static TextMeshProUGUI[,] cells;
    static GameObject[] stripes;
    static Image stripBack;
    static DockButton button;
    static long dock;
    static string fitted; // what the strip was last sized for
    static Fit fit;
    static readonly Look look = new();
    static TMP_FontAsset body, heading;
    static bool failed, open, read; // read: the finished report has been looked at, so the strip can go
    static float next, sayUntil;
    static string say;
    static View view;
    static int? player;
    static int page;
    static Chord chord;
    static UnityEngine.InputSystem.Key key;

    internal static void ReadKey()
    {
        key = UnityEngine.InputSystem.Key.None; chord = null;
        string text = Plugin.OpenKey.Value;
        if (string.IsNullOrWhiteSpace(text) || text.Trim().Equals("None", StringComparison.OrdinalIgnoreCase)) return;
        chord = Chord.Read(text);
        if (chord == null || !Enum.TryParse(chord.Key, true, out key) || key == UnityEngine.InputSystem.Key.None)
        {
            chord = null;
            Plugin.L.LogWarning($"Report key '{text}' not understood; it is off until it is fixed.");
        }
    }

    internal static void Poll()
    {
        var kb = Keys.Current;
        if (chord == null || kb == null || !kb[key].wasPressedThisFrame || !chord.Held(kb.ctrlKey.isPressed, kb.shiftKey.isPressed, kb.altKey.isPressed)) return;
        if (open) Close();
        else if (Shown != null || LoadList()) Open();
        else { say = "No report yet"; sayUntil = Time.unscaledTime + 2.5f; next = 0; }
    }

    // A new battle: the old report is gone from the screen, its file stays.
    // The report to compare with stays, to race against it.
    internal static void Fresh() { read = false; opened = null; player = null; page = 0; if (open) Close(); next = 0; }

    internal static void Soon() => next = 0;

    internal static void Update()
    {
        if (failed || !DockBoard.Moved(ref dock) && Time.unscaledTime < next) return;
        next = Time.unscaledTime + 1f;
        try
        {
            Collector.CheckLeft();
            var r = Collector.Now;
            bool told = Time.unscaledTime < sayUntil;
            string mode = Plugin.InBattle.Value;
            bool ready = r is { Done: true, Empty: false } && !read && !open;
            bool due = r != null && (open || Collector.Live || ready); // open: to see what the size buttons do
            bool stripOn = told || due && mode == DockChoice.Strip, small = due && mode == DockChoice.Button;
            if (open && DockBoard.Replaced(DockBoard.Breakdown)) Close();
            if (root == null) { if (!stripOn && !small && !open) return; Create(); }
            if (root.activeSelf != (stripOn || small || open)) root.SetActive(stripOn || small || open);
            if (strip.gameObject.activeSelf != stripOn) strip.gameObject.SetActive(stripOn);
            if (stripOn)
            {
                if (told) ShowStrip(new[] { say }, new[] { say }, Dim);
                else if (r.Done && !open) ShowStrip(new[] { "Report ready", "click to open" }, null, Gold);
                else { bool live = Plugin.Live.Value && Collector.Live; ShowStrip(r.Parts(live), Report.Widest(r.LastStand, live), Gold); }
            }
            long now = Environment.TickCount64;
            DockBoard.Put(DockBoard.Breakdown, stripOn ? DockBoard.Strip : small ? DockBoard.Button : DockBoard.Nothing, fit.Height, now);
            strip.anchoredPosition = new Vector2(0, -DockBoard.StripTop(DockBoard.Breakdown, now) - fit.Height / 2);
            button.Show(small, DockBoard.ButtonAt(DockBoard.Breakdown, now), Gold, small ? ready ? "Battle Breakdown: report ready" : "Battle Breakdown: " + string.Join("   ", r.Parts(Plugin.Live.Value && Collector.Live)) : "", ready);
            Place(now);
            if (open) { if (Time.unscaledTime >= noted) notice = null; if (restyle) Draw(); Fill(); }
        }
        catch (Exception e)
        {
            failed = true;
            Plugin.L.LogWarning($"report screen off for this session: {e}");
            if (root != null) root.SetActive(false);
        }
    }

    static void Create()
    {
        root = new GameObject("Battle Breakdown UI") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(root);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 81;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        root.AddComponent<GraphicRaycaster>();
        body = FindFont("Saira-Regular SDF");
        heading = FindFont("Grenze-SemiBold SDF") ?? body;
        bool arrows = body != null && body.HasCharacter('\u25B2', true, true) && body.HasCharacter('\u25BC', true, true);
        if (!arrows) Report.NoArrows();
        if (body != null) Player.Drawable = c => body.HasCharacter(c, true, false);
        if (Plugin.Verbose.Value) Plugin.L.LogInfo($"the game's font has {(arrows ? "" : "no ")}arrows for the strip");
        Action click = () => { if (open) Close(); else { opened = null; if (Collector.Now != null) Open(); } };
        strip = Button(root.GetComponent<RectTransform>(), "Battle Breakdown", 0, -20, 460, 32, click, Top, size: 18);
        button = new DockButton(root.GetComponent<RectTransform>(), "BB", heading, body, click);
        stripText = strip.GetComponentInChildren<TextMeshProUGUI>();
        stripText.overflowMode = TextOverflowModes.Overflow;
        stripBack = strip.GetComponent<Image>();
        fitted = null;
    }

    // widest: the longest text each part can get, so the font stays the same while the numbers grow.
    static void ShowStrip(string[] parts, string[] widest, Color colour)
    {
        widest ??= parts;
        int w = Plugin.StripWidth.Value, h = Plugin.StripHeight.Value, seen = Plugin.StripOpacity.Value;
        string now = $"{w}/{h}/{string.Join("|", widest)}";
        if (now != fitted)
        {
            stripText.fontSize = 100;
            var widths = widest.Select(t => Math.Max(.5f, stripText.GetPreferredValues(t).x / 100)).ToArray();
            float line = Math.Clamp(stripText.GetPreferredValues("0\n0").y / 200, 1, 2);
            fit = StripFit.Of(w, h, widths, line);
            fitted = now;
            stripText.fontSize = fit.Font;
            strip.sizeDelta = new Vector2(fit.Width, fit.Height);
            stripText.rectTransform.sizeDelta = new Vector2(fit.Width, fit.Height);
            if (Plugin.Verbose.Value) Plugin.L.LogInfo($"strip {w} x {h}: drawn {fit.Width:0} x {fit.Height:0}, {fit.Lines} line(s), font {fit.Font:0.0}, line height {line:0.00}");
        }
        stripText.text = StripFit.Join(parts, fit.Lines);
        colour.a = StripFit.TextAlpha(seen);
        stripText.color = colour;
        var back = Slate; back.a = seen / 100f;
        stripBack.color = back;
    }

    static TMP_FontAsset FindFont(string name)
    {
        foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) if (font != null && font.name == name) return font;
        return null;
    }

    static void Open()
    {
        if (root == null) Create();
        root.SetActive(true);
        open = true; DockBoard.Opened(DockBoard.Breakdown); Go(view);
    }

    // In the middle of the screen, or lower when the strips need the room.
    static void Place(long now)
    {
        if (dialog != null) dialog.anchoredPosition = new Vector2(0, -34 - Math.Max(0, DockBoard.BelowStrips(now) - (540 + 34 - Height / 2)));
    }

    static string notice; static float noted; // a short message in place of the note at the bottom
    static void Say(string text) { notice = text; noted = Time.unscaledTime + 4; if (note != null) note.text = text; }

    static void Go(View to)
    {
        if (Shown == null) to = View.Earlier;
        else if (to == View.Waves && !Shown.LastStand || to == View.Compare && other == null) to = View.Players;
        if (view != to) { look.Column = -1; look.Flip = false; }
        view = to; page = 0;
        if (look.Group == Group.Unit && view != View.Abilities) look.Group = Group.Off;
        if (view == View.Earlier) LoadList();
        Draw();
    }

    static void Close()
    {
        open = false; next = 0; notice = null;
        if (Collector.Now is { Done: true }) read = true;
        Drop();
    }

    static void Drop()
    {
        if (dialog == null) return;
        dialog.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(dialog.gameObject);
        dialog = null; cells = null; stripes = null; rowButtons = null; slots = null; plots = null; series = null; readout = null; summary = pageText = note = hint = null;
    }

    static Table Current()
    {
        look.Live = Collector.Live && Shown == Collector.Now;
        return view switch
        {
            View.Earlier => Store.Table(saved, Collector.Live ? Collector.Now.Key : null),
            View.Compare => Compare.Of(Shown, NameOf, Title(Shown), other, OtherName, Title(other), mine),
            _ => Shown.Table(view, view == View.Players && !Report.IsGroup(player) ? null : player, NameOf, KindOf, look),
        };
    }

    static void Draw()
    {
        Drop(); restyle = false;
        var r = Shown;
        dialog = Rect(root.GetComponent<RectTransform>(), "Report", 0, -34, Width, Height, Centre);
        Place(Environment.TickCount64);
        dialog.gameObject.AddComponent<Image>().color = Backdrop;
        float y = Height / 2 - 38;
        Label(dialog, "Battle Breakdown", -Width / 2 + 190, y, 340, 50, 36, Gold, heading, left: true);
        summary = Label(dialog, "", 30, y, 640, 40, 20, Ink, body);
        summary.enableAutoSizing = true; summary.fontSizeMin = 14; summary.fontSizeMax = 20;
        Button(dialog, "Copy", Width / 2 - 178, y, 90, 38, () => 
        {
            GUIUtility.systemCopyBuffer = view == View.Earlier || r == null ? Report.Plain(Current()) : r.Text(Current());
            Say("This table is on the clipboard.");
        });
        Button(dialog, "Close", Width / 2 - 70, y, 100, 38, Close);

        y -= 56;
        float x = -Width / 2 + 78;
        foreach (var (v, name) in Tabs)
        {
            if (v != View.Earlier && r == null || v == View.Waves && !r.LastStand || v == View.Compare && other == null) continue;
            var to = v;
            Button(dialog, name, x, y, 116, 38, () => Go(to), tint: v == view ? Gold : Slate);
            x += 122;
        }
        // Whose numbers. Players: both sides, only the players or only the computer. The rest: the team, one player, or the computer.
        var ours = r?.Players.Values.Where(p => p.Ours).OrderBy(p => p.Slot).ToList() ?? new();
        var choices = new List<int?> { null };
        if (view == View.Players) choices.Add(Report.Humans);
        else if (ours.Count > 1) choices.AddRange(ours.Select(p => (int?)p.Slot));
        if (view != View.Enemies && r != null && r.Side(Report.Ai).Any(p => !p.Idle)) choices.Add(Report.Ai);
        int? now = view == View.Players && !Report.IsGroup(player) ? null : player;
        if (view is View.Players or View.Units or View.Abilities or View.Enemies or View.Waves && choices.Count > 1 && r != null)
            Button(dialog, Whose(r, now), Width / 2 - 154, y, 268, 38, () =>
            {
                bool had = r.HasOwners(player);
                player = choices[(choices.IndexOf(now) + 1) % choices.Count];
                if (view is View.Units or View.Abilities) look.Moved(had, r.HasOwners(player));
                page = 0; Draw();
            });

        y -= 44;
        if (view is View.Units or View.Abilities or View.Enemies) Filters(y);
        else if (view == View.Earlier) EarlierBar(y);
        else if (view == View.Compare) CompareBar(y);
        else
        {
            if (!ChartOn) hint = Label(dialog, "", -Width / 2 + 570, y, 1100, 32, 17, Dim, body, left: true);
            if (view == View.Waves) Button(dialog, chart ? "Show table" : "Show chart", Width / 2 - 80, y, 120, 32, () => { chart = !chart; Draw(); }, size: 17);
        }

        Bottom();
        if (ChartOn) { DrawChart(y); Fill(); return; }
        y -= 42;
        var shown = Current();
        var heads = shown.Heads;
        bool owners = shown.Owners;
        bool sorts = view is not (View.Compare or View.Earlier);
        float first = view == View.Compare ? 500 : view == View.Waves ? shown.Groups.Count > 0 ? 380 : 160 : heads.Length > 8 ? owners ? 290 : 400 : 430, right = view == View.Earlier ? 200 : 0, owner = !owners ? 0 : heads.Length > 8 ? 230 : 300;
        stripes = new GameObject[Lines];
        cells = new TextMeshProUGUI[Lines, heads.Length];
        int names = owners ? 2 : 1; // the columns of text, left aligned
        int numbers = heads.Length - names;
        float rest = (Width - 60 - first - owner - right) / numbers;
        // The DPS column, always the last, also holds its switch button. On Units the unit names give it the room.
        float dps = sorts && shown.Rate >= 0 ? Math.Max(rest, 108) : rest;
        first -= dps - rest;
        for (int c = 0; c < heads.Length; c++)
        {
            bool end = c == heads.Length - 1;
            float w = c == 0 ? first : c < names ? owner : end ? dps : rest;
            float cx = -Width / 2 + 30 + (c == 0 ? first / 2 : c < names ? first + owner / 2 : first + owner + rest * (c - names) + w / 2);
            int column = c;
            bool by = look.Column == c;
            // A heading that switches what its column shows: the heading sorts, the small button at its end switches.
            string chip = !sorts ? null : c == shown.Rate ? Look.Label(look.RateFor(r.LastStand)) : c == shown.Name ? look.Codes ? "code" : "game" : null;
            float cw = chip == null ? 0 : c == 0 ? 64 : Math.Min(58, (w - 6) * .55f), hw = w - 6 - (chip == null ? 0 : cw + 2), hx = cx - (w - 6 - hw) / 2;
            if (!sorts) Label(dialog, heads[c], cx, y, w - 6, RowHeight, 17, Gold, body, left: c < names);
            else Button(dialog, heads[c], hx, y, hw, RowHeight - 2, () => { look.Click(column); page = 0; Draw(); },
                tint: by ? Slate : new Color(1, 1, 1, .01f), size: heads.Length > 11 ? 15 : 17, ink: Gold, left: c < names);
            if (chip != null) Button(dialog, chip, cx + (w - 6 - cw) / 2, y, cw, RowHeight - 6, c == shown.Rate ? SwapRate : SwapNames, tint: Chip, size: 14, ink: Gold);
            for (int i = 0; i < Lines; i++)
            {
                if (c == 0 && i % 2 == 0)
                {
                    stripes[i] = Rect(dialog, "stripe", 0, y - RowHeight * (i + 1), Width - 40, RowHeight, Centre).gameObject;
                    stripes[i].AddComponent<Image>().color = Stripe;
                }
                cells[i, c] = Label(dialog, "", cx, y - RowHeight * (i + 1), w - 6, RowHeight, 19, Ink, body, left: c < names);
                if (c == shown.Name) { cells[i, c].enableAutoSizing = true; cells[i, c].fontSizeMin = 12; cells[i, c].fontSizeMax = 19; } // long names and codes shrink
            }
        }
        if (view == View.Earlier) RowButtons(y);
        Fill();
    }

    static readonly Color Chip = new(.24f, .28f, .34f);

    // The DPS heading: since the first hit, this wave, the last minute. Only the first while nothing runs.
    static void SwapRate()
    {
        var r = Shown;
        if (!look.Live) { Say(r.LastStand ? "Wave and 60 s are only there while the battle runs." : "60 s is only there while the battle runs."); return; }
        look.Rate = Look.Next(look.RateFor(r.LastStand), r.LastStand);
        Plugin.DpsColumn.Value = look.Rate.ToString(); page = 0; Draw();
    }

    static void SwapNames() { look.Codes = !look.Codes; Plugin.Codes.Value = look.Codes; Draw(); }

    internal static void ReadLook()
    {
        look.Rate = Enum.TryParse(Plugin.DpsColumn.Value, true, out Rate rate) ? rate : Rate.Match;
        look.Codes = Plugin.Codes.Value;
        Restyle();
    }

    static string Whose(Report r, int? slot) => slot switch
    {
        null => view == View.Players ? "Players and AI" : "Everyone",
        Report.Humans => "Players only",
        Report.Ai => r.LastStand ? "AI only (the waves)" : "AI only",
        { } s when r.Players.TryGetValue(s, out var who) => who.Shown,
        _ => "Everyone",
    };

    static void Bottom()
    {
        StripButtons(-Height / 2 + 68);
        float foot = -Height / 2 + 28;
        note = Label(dialog, "", -Width / 2 + 410, foot, 770, 34, 17, Dim, body, left: true);
        if (ChartOn) return;
        Button(dialog, "<", Width / 2 - 250, foot, 44, 36, () => { page--; Fill(); });
        pageText = Label(dialog, "", Width / 2 - 160, foot, 120, 36, 19, Ink, body);
        Button(dialog, ">", Width / 2 - 70, foot, 44, 36, () => { page++; Fill(); });
    }

    // Type, weight and grouping. For abilities they mean the enemy that was killed.
    static void Filters(float y)
    {
        float x = -Width / 2 + 20;
        foreach (Broad type in Enum.GetValues(typeof(Broad)))
        {
            var to = type;
            Button(dialog, type == Broad.All ? "All types" : type.ToString(), x + 52, y, 104, 32, () => { look.Type = to; page = 0; Draw(); }, tint: look.Type == type ? Gold : Slate, size: 17);
            x += 110;
        }
        x += 14;
        foreach (Weight weight in Enum.GetValues(typeof(Weight)))
        {
            var to = weight;
            Button(dialog, weight == Weight.Any ? "Any" : weight.ToString(), x + 38, y, 76, 32, () => { look.Weight = to; page = 0; Draw(); }, tint: look.Weight == weight ? Gold : Slate, size: 17);
            x += 82;
        }
        string by = look.Group switch { Group.Off => "Groups: off", Group.Unit => "By unit used", _ => "By " + look.Group.ToString().ToLowerInvariant() };
        Button(dialog, by, Width / 2 - 80, y, 120, 32, () => { look.Group = Kinds.Next(look.Group, view); page = 0; Draw(); }, tint: look.Group == Group.Off ? Slate : Gold, size: 17);
    }

    static void StripButtons(float y)
    {
        string mode = Plugin.InBattle.Value;
        Button(dialog, "Show: " + mode.ToLowerInvariant(), -Width / 2 + 80, y, 120, 32, () => { Plugin.InBattle.Value = DockChoice.Next(mode); Draw(); }, tint: mode == DockChoice.Hidden ? Slate : Gold, size: 17);
        if (mode != DockChoice.Strip)
        {
            string key = string.IsNullOrWhiteSpace(Plugin.OpenKey.Value) ? "" : $" {Plugin.OpenKey.Value} also opens this report.";
            Label(dialog, (mode == DockChoice.Button ? "A small BB button, beside the game's menu button." : "Nothing on the screen during a battle.") + key, -Width / 2 + 540, y, 780, 32, 17, Dim, body, left: true);
            return;
        }
        int w = Plugin.StripWidth.Value, h = Plugin.StripHeight.Value;
        Button(dialog, "Shape: " + StripFit.Shape(w, h).ToLowerInvariant(), -Width / 2 + 230, y, 160, 32, () =>
        {
            var s = StripFit.NextShape(Plugin.StripWidth.Value, Plugin.StripHeight.Value);
            Plugin.StripWidth.Value = s.Width; Plugin.StripHeight.Value = s.Height; Draw();
        }, size: 17);
        Step("Width", -Width / 2 + 450, y, Plugin.StripWidth, 20, StripFit.MinWidth, StripFit.MaxWidth, "");
        Step("Height", -Width / 2 + 705, y, Plugin.StripHeight, 4, StripFit.MinHeight, StripFit.MaxHeight, "");
        Step("Opacity", -Width / 2 + 965, y, Plugin.StripOpacity, 10, 0, 100, "%");
        bool live = Plugin.Live.Value;
        Button(dialog, live ? "Dps: on" : "Dps: off", Width / 2 - 80, y, 120, 32, () => { Plugin.Live.Value = !live; Draw(); }, tint: live ? Gold : Slate, size: 17);
    }

    static void Step(string name, float x, float y, BepInEx.Configuration.ConfigEntry<int> entry, int step, int min, int max, string unit)
    {
        void Change(int by) { entry.Value = Math.Clamp(entry.Value + by, min, max); Draw(); }
        Label(dialog, name, x - 80, y, 74, 32, 17, Ink, body);
        Button(dialog, "-", x - 22, y, 34, 32, () => Change(-step));
        Label(dialog, entry.Value + unit, x + 28, y, 60, 32, 17, Ink, body);
        Button(dialog, "+", x + 78, y, 34, 32, () => Change(step));
    }

    static void Fill()
    {
        if (dialog == null) return;
        var r = Shown;
        summary.text = r == null ? "" : (r == opened ? r.When + "   " : "") + $"{r.Headline()}{(r.LastStand ? $"   score {Report.N(r.Score)}" : "")}{(r.Done ? "   " + r.Result : "")}";
        if (ChartOn)
        {
            FillChart();
            note.text = notice ?? (other != null && !OtherFits ? "The other report has no such player to compare with."
                : stacked ? "Each bar is the team's total for that wave, split by player." : "Bars are per wave, not added up.");
            return;
        }
        if (cells == null) return;
        if (hint != null) hint.text = view == View.Players && r.Pace(NameOf) is { Length: > 0 } pace ? pace : "Click a heading to sort by it. Kills/min counts from the first kill or hit.";
        var table = Current();
        if (table.Heads.Length != cells.GetLength(1)) { Draw(); return; } // an ally joined: one column more
        var rows = table.Rows;
        int pages = Math.Max(1, (rows.Count + Lines - 1) / Lines);
        page = Math.Clamp(page, 0, pages - 1);
        pageText.text = $"{page + 1} of {pages}";
        for (int i = 0; i < Lines; i++)
        {
            int at = page * Lines + i;
            if (stripes[i] != null && stripes[i].activeSelf != at < rows.Count) stripes[i].SetActive(at < rows.Count);
            var colour = RowColour(table, at);
            if (rowButtons != null) foreach (int b in new[] { i, Lines + i }) if (rowButtons[b].activeSelf != at < rows.Count) rowButtons[b].SetActive(at < rows.Count);
            for (int c = 0; c < cells.GetLength(1); c++) { cells[i, c].text = at < rows.Count ? rows[at][c] : ""; cells[i, c].color = colour; }
        }
        bool filtered = view is View.Units or View.Abilities or View.Enemies && (look.Type != Broad.All || look.Weight != Weight.Any);
        note.text = notice ?? (view == View.Earlier ? "Gold is the report on the screen, blue the one it is compared with."
            : filtered && rows.Count == 0 ? "Nothing in this filter yet."
            : view == View.Abilities ? "Types and weights are those of the enemy killed. The game gives no damage by ability."
            : filtered && look.Weight != Weight.Any ? "Only infantry and vehicles have a weight."
            : view is View.Players or View.Units ? look.RateFor(r.LastStand) switch
            {
                Rate.Wave => "DPS: this wave so far.", Rate.Minute => "DPS: the last 60 seconds.", _ => "DPS: since the first hit.",
            } + " The small button in a heading switches what it shows."
            : "Kills are single enemies. Squads are whole squads wiped out.");
    }

    static RectTransform Button(RectTransform parent, string text, float x, float y, float w, float h, Action action, Vector2? anchor = null, Color? tint = null, float size = 20, Color? ink = null, bool left = false)
    {
        var rect = Rect(parent, text, x, y, w, h, anchor ?? Centre);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = tint ?? Slate;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None }; // keys stay with the game
        Action click = () => { try { action(); } catch (Exception e) { Plugin.L.LogWarning($"'{text}' failed: {e}"); } };
        button.onClick.AddListener((UnityAction)click);
        Label(rect, text, 0, 0, left ? w : w - 8, h - 2, size, ink ?? (tint == Gold ? Backdrop : Ink), body, left);
        return rect;
    }

    static TextMeshProUGUI Label(RectTransform parent, string text, float x, float y, float w, float h, float size, Color colour, TMP_FontAsset font, bool left = false)
    {
        var label = Rect(parent, "text", x, y, w, h, Centre).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = text; label.color = colour; label.fontSize = size;
        label.alignment = left ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        label.raycastTarget = false; label.richText = false;
        label.enableWordWrapping = false;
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

public class Frame : MonoBehaviour
{
    public Frame(IntPtr ptr) : base(ptr) { }
    bool logged;

    void Update()
    {
        try { Panel.Poll(); Panel.Update(); Panel.Hover(); }
        catch (Exception e) { if (!logged) { logged = true; Plugin.L.LogWarning($"key or screen failed (logged once): {e}"); } }
    }
}
