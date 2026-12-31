using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.UI.com.kingart.dow.ui.ViewModels;
using HarmonyLib;
using KingArt.BattleLib.Config;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampaignArmyPainter;

// Prepare runs when the painter opens and Cleanup when it is left. OnUpdate is no guide: Prepare
// registers it and Cleanup does not remove it, so it keeps running in other menus and in battle.
[HarmonyPatch(typeof(ArmyPainterViewModel), nameof(ArmyPainterViewModel.Prepare))]
static class PainterOpened { static void Postfix() => PainterPanel.SetInPainter(true); }

[HarmonyPatch(typeof(ArmyPainterViewModel), nameof(ArmyPainterViewModel.Cleanup))]
static class PainterClosed { static void Prefix() => PainterPanel.SetInPainter(false); }

[HarmonyPatch(typeof(ArmyPainterViewModel), nameof(ArmyPainterViewModel.OnUpdate))]
static class PainterPanel
{
    static readonly Color Gold = new(.94f, .79f, .42f);
    static readonly Color Ink = new(.92f, .91f, .87f);
    static readonly Color Slate = new(.16f, .19f, .23f);
    static readonly Color Backdrop = new(.035f, .045f, .058f, .98f);
    static readonly Vector2 Centre = new(.5f, .5f);
    static readonly Vector2 BottomRight = new(1, 0);
    static GameObject root;
    static RectTransform entry, shade, dialog;
    static TMP_FontAsset body, heading;
    static int activePainterFaction, selectedFaction;
    static bool failed, open, inPainter;
    static Role role;
    static readonly Dictionary<int, List<string>> Options = new();

    static void Postfix(ArmyPainterViewModel __instance)
    {
        if (failed) return;
        try
        {
            if (!inPainter)
            {
                Plugin.Reported.Info(Plugin.L, "painter-updates-after-close", "Army Painter keeps updating after it closes.");
                return;
            }
            if (__instance.InEditMode || __instance.InTransition) { Hide(); return; }
            activePainterFaction = (int)__instance.CurrentFaction;
            if (root == null) Create();
            root.SetActive(true);
            if (open && Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close();
        }
        catch (Exception e) { Fail(e); }
    }

    // Runs inside the game's own window code: never throws.
    internal static void SetInPainter(bool value)
    {
        if (inPainter != value) Plugin.L.LogInfo(value ? "Army Painter opened." : "Army Painter closed.");
        inPainter = value;
        if (value || failed) return;
        try { Hide(); }
        catch (Exception e) { Fail(e); }
    }

    static void Hide()
    {
        if (root == null) return;
        Close();
        root.SetActive(false);
    }

    static void Fail(Exception e)
    {
        if (failed) return;
        failed = true;
        if (root != null) root.SetActive(false);
        Plugin.L.LogWarning($"Army Painter colour panel disabled for this session: {e}");
    }

    static void Create()
    {
        root = new GameObject("Campaign Colours UI");
        root.hideFlags = HideFlags.HideAndDontSave;
        UnityEngine.Object.DontDestroyOnLoad(root);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        root.AddComponent<GraphicRaycaster>();
        var parent = root.GetComponent<RectTransform>();
        body = FindFont("Saira-Regular SDF");
        heading = FindFont("Grenze-SemiBold SDF") ?? body;
        entry = Button(parent, "Colours for every army", -176, 145, 312, 48, Open, BottomRight);
        shade = Rect(parent, "Modal backdrop", 0, 0, 0, 0, Centre);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        shade.sizeDelta = Vector2.zero;
        shade.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .65f);
        shade.gameObject.SetActive(false);
    }

    static TMP_FontAsset FindFont(string name)
    {
        var fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        foreach (var font in fonts)
            if (font != null && font.name == name) return font;
        return null;
    }

    static void Open()
    {
        var svc = Schemes.Service();
        if (svc == null) return;
        Options.Clear();
        foreach (int faction in Enum.GetValues<Faction>().Select(f => (int)f).Where(f => f > 0).Distinct())
        {
            List<ConquestColours.SchemeInfo> schemes;
            try { schemes = Schemes.List(svc, faction, refresh: true); }
            catch (Exception e)
            {
                Plugin.L.LogWarning($"Could not list {FactionName(faction)} schemes: {e.Message}");
                schemes = new();
            }
            Options[faction] = schemes.Select(s => $"{s.Title} [{s.Id}]").Distinct().ToList();
        }
        if (Options.Count == 0) return;
        selectedFaction = Options.ContainsKey(activePainterFaction) ? activePainterFaction : Options.Keys.First();
        role = Role.YourArmy;
        open = true;
        entry.gameObject.SetActive(false);
        shade.gameObject.SetActive(true);
        Draw();
    }

    static void Close()
    {
        if (!open) return;
        open = false;
        if (shade != null) shade.gameObject.SetActive(false);
        if (entry != null) entry.gameObject.SetActive(true);
    }

    static void Draw()
    {
        if (dialog != null)
        {
            dialog.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(dialog.gameObject);
        }
        int height = Math.Max(610, 220 + Math.Min(Options.Count, 8) * 42);
        dialog = Rect(shade, "Colours for every army", 0, 0, 980, height, Centre);
        dialog.gameObject.AddComponent<Image>().color = Backdrop;
        float top = height / 2f;
        Label(dialog, "Colours for every army", -105, top - 50, 710, 60, 43, Gold, heading);
        Button(dialog, "Close", 410, top - 48, 112, 44, Close);
        string mode = Settings.Mode.Value == ApplicationMode.Aggressive ? "Apply aggressively" : "Apply normally";
        Button(dialog, mode, -293, top - 112, 310, 46, () =>
        {
            Settings.Mode.Value = Settings.Mode.Value == ApplicationMode.Normal ? ApplicationMode.Aggressive : ApplicationMode.Normal;
            Draw();
        });
        Label(dialog, Settings.Mode.Value == ApplicationMode.Normal ? "Other mods can replace these colours." :
            "Campaign Colours applies after other Harmony paint hooks.", 163, top - 112, 570, 45, 21, Ink, body);

        Role[] roles = { Role.YourArmy, Role.Ally, Role.Enemy, Role.Story };
        string[] tabs = { "Your army", "Allies", "Enemies", "Story forces" };
        for (int i = 0; i < roles.Length; i++)
        {
            Role tab = roles[i];
            Button(dialog, tabs[i], -348 + i * 232, top - 174, 218, 48, () => { role = tab; Draw(); },
                tint: role == tab ? Gold : Slate);
        }
        float row = top - 239;
        var factions = Options.Keys.OrderBy(n => n).ToList();
        int pageStart = Math.Max(0, factions.IndexOf(selectedFaction)) / 7 * 7;
        foreach (int faction in factions.Skip(pageStart).Take(7))
        {
            int targetFaction = faction;
            Button(dialog, FactionName(faction), -360, row, 218, 38, () => { selectedFaction = targetFaction; Draw(); },
                tint: selectedFaction == faction ? Gold : Slate);
            row -= 42;
        }
        if (pageStart > 0) Button(dialog, "<", -418, row, 90, 38, () => { selectedFaction = factions[pageStart - 1]; Draw(); });
        if (pageStart + 7 < factions.Count) Button(dialog, ">", -302, row, 90, 38,
            () => { selectedFaction = factions[pageStart + 7]; Draw(); });

        var names = role == Role.Story ? Forces.Names(selectedFaction)
            : Enumerable.Range(1, Rules.MaxRank(role)).Select(Rules.RankName).ToArray();
        if (names.Length == 0)
            Label(dialog, "This faction has no named story forces.", 120, top - 250, 600, 44, 23, Ink, body);
        for (int rank = 1; rank <= names.Length; rank++)
        {
            var key = new RuleKey(role, selectedFaction, rank);
            var setting = Settings.Row(key);
            float y = top - 250 - (rank - 1) * 82;
            Label(dialog, names[rank - 1], -168, y, 160, 44, role == Role.Story ? 20 : 23, Ink, body);
            Button(dialog, "<", -62, y, 44, 45, () => Step(key, -1));
            Label(dialog, Display(setting.Value, key), 178, y, 425, 60, 22, Gold, body);
            Button(dialog, ">", 412, y, 44, 45, () => Step(key, 1));
        }
        Button(dialog, Settings.Enabled.Value ? "Colours enabled" : "Colours disabled", -70, -top + 52, 205, 43,
            () => { Settings.Enabled.Value = !Settings.Enabled.Value; Draw(); });
        Button(dialog, Settings.LastStand.Value ? "AI waves enabled" : "AI waves disabled", 156, -top + 52, 205, 43,
            () => { Settings.LastStand.Value = !Settings.LastStand.Value; Draw(); });
        Button(dialog, Settings.RandomEachBattle.Value ? "Random: each battle" : "Random: keep", -296, -top + 52, 205, 43,
            () => { Settings.RandomEachBattle.Value = !Settings.RandomEachBattle.Value; Draw(); });
        Button(dialog, "Reroll recent mode", 382, -top + 52, 205, 43, Schemes.Reroll);
    }

    static string FactionName(int id) => id switch
    {
        1 => "Space Marines", 2 => "Orks", 3 => "Necrons", 4 => "Adeptus Mechanicus",
        5 => "Imperial Guard", _ => ((Faction)id).ToString()
    };

    static string Display(string value, RuleKey key)
    {
        string id = Rules.SchemeId(value);
        if (id == null) return value;
        string current = Options[key.Faction].Find(s => Rules.SchemeId(s) == id);
        return current == null ? value[..value.LastIndexOf('[')].TrimEnd() + " (missing)" : current[..current.LastIndexOf('[')].TrimEnd();
    }

    static void Step(RuleKey key, int direction)
    {
        var values = new List<string>();
        if (key.Role == Role.Story) values.Add(Rules.FromRole);
        else if (key.Rank > 1) values.Add(Rules.Primary);
        values.AddRange(new[] { Rules.Stock, Rules.Selection, Rules.RandomAll, Rules.RandomMine });
        values.AddRange(Options[key.Faction]);
        var setting = Settings.Row(key);
        int index = values.IndexOf(setting.Value);
        if (index < 0 && Rules.SchemeId(setting.Value) is string id)
            index = values.FindIndex(v => Rules.SchemeId(v) == id);
        setting.Value = values[index < 0 ? 0 : (index + direction + values.Count) % values.Count];
        Draw();
    }

    static RectTransform Button(RectTransform parent, string text, float x, float y, float w, float h,
        Action action, Vector2? anchor = null, Color? tint = null)
    {
        var rect = Rect(parent, text, x, y, w, h, anchor ?? Centre);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = tint ?? Slate;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        Action click = () => { try { action(); } catch (Exception e) { Fail(e); } };
        button.onClick.AddListener((UnityAction)click);
        Label(rect, text, 0, 0, w - 6, h - 4, 22, tint == Gold ? Backdrop : Ink, body);
        return rect;
    }

    static void Label(RectTransform parent, string text, float x, float y, float w, float h,
        float size, Color colour, TMP_FontAsset font)
    {
        var rect = Rect(parent, text, x, y, w, h, Centre);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = text;
        label.color = colour;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.richText = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
    }

    static RectTransform Rect(RectTransform parent, string name, float x, float y, float w, float h, Vector2 anchor)
    {
        var node = new GameObject(name, new Il2CppSystem.Type[] { Il2CppInterop.Runtime.Il2CppType.Of<RectTransform>() });
        var rect = node.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = Centre;
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }
}
