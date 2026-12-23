// Display names in the player's language and the game's own class of each unit, from the same entries its
// tooltips use. Weapons have no name there, so those get a readable form of their code.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using KingArt.Data;
using KingArt.GameCore;
using KingArt.ListWrapper;
using KingArt.Localization.Internal;
using KingArt.Localization.Public;

namespace BattleBreakdown;

static class Names
{
    static readonly Dictionary<string, string> cache = new();
    static readonly Dictionary<string, Kind> kinds = new();
    static readonly Dictionary<string, string> squadOf = new(); // a model's code to its squad's; null when several differ
    static readonly Dictionary<string, Kind> rough = new();     // from the entity itself, for codes without data
    static readonly Dictionary<string, string> seenTags = new(); // for the log
    static readonly HashSet<string> failed = new(), fromCode = new();

    internal static string Of(string id)
    {
        if (squadOf.TryGetValue(id, out var squad) && squad != null) id = squad;
        if (cache.TryGetValue(id, out var name)) return name;
        name = Look(id);
        if (Pretty.Placeholder(id) && name == Look(Pretty.Squig)) name = null;
        if (name == null) fromCode.Add(id);
        return cache[id] = name ?? Pretty.Name(id);
    }

    internal static Kind KindOf(string id)
    {
        if (squadOf.TryGetValue(id, out var squad) && squad != null) id = squad;
        if (kinds.TryGetValue(id, out var kind)) return kind;
        kind = Try("class", id, () => Unit(id) is { SimulationData: { } unit } ? Class(id, unit) : Kind.None);
        if (kind == Kind.None) rough.TryGetValue(id, out kind);
        return kinds[id] = kind;
    }

    static Kind Class(string id, KingArt.BattleLib.Data.UnitSimulationData unit)
    {
        var all = new List<string>();
        var tags = unit._typedTags;
        for (int i = 0, n = tags?.Count ?? 0; i < n; i++) if (Kinds.Tag(tags[i]?.classRef) is { Length: > 0 } tag) all.Add(tag);
        var kind = unit.IsHeroUnit ? Kind.Hero : Kinds.From(all);
        if (kind == Kind.None) kind = Kinds.From((int)unit.DetermineDamageModelTag());
        seenTags[id] = $"{Of(id)} = {kind}, armour {unit._armor} ({string.Join(" ", all.Where(t => t.StartsWith("Type_", StringComparison.Ordinal)).Select(t => t[5..]))})";
        return kind;
    }

    // A model can be hit or die when the game no longer says which squad it was in. Its code still tells,
    // unless squads with different names use the same model.
    internal static void Learn(string model, string squad)
    {
        if (string.IsNullOrEmpty(model) || string.IsNullOrEmpty(squad) || model == squad) return;
        if (!squadOf.TryGetValue(model, out var known)) { squadOf[model] = squad; return; }
        if (known != null && known != squad && Of(known) != Of(squad)) squadOf[model] = null;
    }

    internal static void Rough(string id, Kind kind) { if (!string.IsNullOrEmpty(id)) rough[id] = kind; }

    internal static string Summary() => $"{cache.Count - fromCode.Count} names from the game, {fromCode.Count} made from codes"
        + (fromCode.Count == 0 ? "" : ": " + string.Join(", ", fromCode.Take(40))) + $"; {kinds.Values.Count(k => k == Kind.None)} of {kinds.Count} without a class";
    internal static string Classes() => "classes: " + string.Join("; ", seenTags.Values.Distinct().OrderBy(s => s, StringComparer.Ordinal).Take(150));

    static UnitData Unit(string id) => UnitData.TryGetData(id, out var data) ? data : null;

    static string Look(string id) =>
        Try("unit", id, () => Unit(id) is { } unit ? Shown(unit.UnitySystemData) ?? (unit.BaseUnitIdentifier is { Length: > 0 } b && b != id ? Shown(Unit(b)?.UnitySystemData) : null) : null)
        ?? Try("building", id, () => StructureData.TryGetData(id, out var data) ? Shown(data?.UnitySystemData) : null)
        ?? Try("ability", id, () => AbstractAbilityData.TryGetData(id, out var data) && data != null
            ? Translate(data.ToolTipLocaKeyNameOverride) ?? Translate(data.ToolTipLocaKeyName) : null);

    static string Shown(SystemDataList all)
    {
        for (int i = 0, n = all?.Count ?? 0; i < n; i++)
            if (all[i]?.TryCast<UIEntityData>() is { } ui) return Translate(ui.LocaKeyNameOverride) ?? Translate(ui.LocaKeyName);
        return null;
    }

    static T Try<T>(string what, string id, Func<T> look)
    {
        try { return look(); }
        catch (Exception e)
        {
            if (failed.Add(what)) Plugin.L.LogInfo($"{what} data of {id} unreadable (logged once): {e.GetType().Name}: {(e.InnerException ?? e).Message}");
            return default;
        }
    }

    internal static string Translate(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        var text = ServiceLocator.GetService<ILocalizationService>()?.TryCast<LocalizationService>()?._textManager;
        if (text == null || !text.HasKey(key, true)) return null;
        var s = Plain(text.LocalizeString(key, "", true));
        return s.Length == 0 ? null : s;
    }

    internal static string Plain(string s) => Regex.Replace(s ?? "", "<[^>]+>", "").Trim();
}
