// The topics a faction's buildings offer, with the names the game shows for them. Most research in the game's
// data is left over and offered by no building, so the buildings are asked and not the research.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using KingArt.BattleLib.Config;
using KingArt.Data;
using KingArt.GameCore;
using KingArt.Localization.Internal;
using KingArt.Localization.Public;

namespace AggressiveAutomations;

static class ResearchCatalog
{
    internal sealed class Row { public string Topic, Name, Building; public bool On, Listed; }

    static readonly Dictionary<Faction, Dictionary<string, string>> offers = new(); // faction -> topic -> building
    static readonly Dictionary<string, bool> free = new(StringComparer.Ordinal);
    static readonly Dictionary<string, string> names = new(StringComparer.Ordinal);

    // Everything for the faction the player has in this battle.
    internal static List<Row> Rows()
    {
        var offered = Offered(Mine());
        var rows = ResearchPlan.Rows(Learnt.Memory.ResearchList, offered.Keys.Concat(Researching.OnOffer), t => Own(t, offered), Researching.Free)
            .Select(r => new Row { Topic = r.Topic, On = r.On, Listed = r.Listed, Name = Name(r.Topic), Building = offered.TryGetValue(r.Topic, out var b) ? b : "" }).ToList();
        // Steps of the same thing can share a name: then the number in the code tells them apart.
        foreach (var same in rows.GroupBy(r => (r.Name, r.Building)).Where(g => g.Count() > 1))
            foreach (var r in same) r.Name += Regex.Match(r.Topic, @"\d+$") is { Success: true } n ? $" {n.Value}" : $" ({r.Topic})";
        return rows;
    }

    // Whether a topic on the list belongs to the player's faction, so that moves pass only topics of that one.
    internal static bool Own(string topic) => Own(topic, Offered(Mine()));

    static bool Own(string topic, Dictionary<string, string> offered)
        => offered.ContainsKey(topic) || Researching.OnOffer.Contains(topic) || Data(topic) is { SimulationData: { } d } && d.Faction == Mine();

    internal static string Name(string topic)
    {
        if (names.TryGetValue(topic, out var name)) return name;
        var data = Data(topic);
        name = Read("name", () => Translate(data?.LocaKeyName)) ?? Read("name", () => data?.DisplayName);
        return names[topic] = string.IsNullOrWhiteSpace(name) ? topic : name.Trim();
    }

    // Costs time only. Waaagh is a level to reach and not spent. The debug topic does nothing.
    internal static bool Free(string topic)
    {
        if (free.TryGetValue(topic, out bool known)) return known;
        if (Data(topic)?.SimulationData is not { } data) return false;
        return free[topic] = !topic.Contains("_debug_") && Read("cost", () => (bool?)Bank.Free(Bank.Cost(data.Cost))) == true;
    }

    // The topic that has to be done first, or null.
    internal static string Needs(string topic) => Read("condition", () => Data(topic)?.SimulationData?.DependsOnResearch) is { Length: > 0 } first ? first : null;

    static ResearchData Data(string topic) => Read("data", () => ResearchData.TryGetData(topic, out var d) ? d : null);

    static Faction Mine() => Read("faction", () => Status.Battle?.BattleView is { } bv ? bv.BattleParticipantSystemActor.GetFaction(bv.LocalPlayerBattleSlotId) : default);

    static Dictionary<string, string> Offered(Faction faction)
    {
        if (offers.TryGetValue(faction, out var known)) return known;
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        Read<object>("buildings", () =>
        {
            var all = new List<(string Id, StructureData Data)>();
            foreach (var kv in StructureData.DataByName) if (kv.Value != null && kv.Value.Faction == faction) all.Add((kv.Key, kv.Value));
            // By code: headquarters, then the production buildings, and the first stage of each before its upgrades.
            foreach (var (id, data) in all.OrderBy(s => s.Id, StringComparer.Ordinal))
            {
                var parts = data.UnitySystemData;
                string building = null;
                for (int i = 0, n = parts?.Count ?? 0; i < n; i++)
                {
                    string topic = parts[i]?.TryCast<ResearchOptionData>()?.Research?.Identifier;
                    if (string.IsNullOrEmpty(topic) || found.ContainsKey(topic)) continue;
                    found[topic] = building ??= BuildingName(parts) ?? "";
                }
            }
            return null;
        });
        if (found.Count == 0) return found; // asked again next time
        Plugin.L.LogInfo($"research list for {faction}: {found.Count} topics in {found.Values.Distinct().Count()} buildings");
        return offers[faction] = found;
    }

    static string BuildingName(KingArt.ListWrapper.SystemDataList parts)
    {
        for (int i = 0; i < parts.Count; i++)
            if (parts[i]?.TryCast<UIEntityData>() is { } ui) return Translate(ui.LocaKeyNameOverride) ?? Translate(ui.LocaKeyName);
        return null;
    }

    static string Translate(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        var text = ServiceLocator.GetService<ILocalizationService>()?.TryCast<LocalizationService>()?._textManager;
        if (text == null || !text.HasKey(key, true)) return null;
        var s = Regex.Replace(text.LocalizeString(key, "", true) ?? "", "<[^>]+>", "").Trim();
        return s.Length == 0 ? null : s;
    }

    static T Read<T>(string what, Func<T> look)
    {
        try { return look(); }
        catch (Exception e) { Diag.Once("research-" + what, $"research {what} unreadable: {e.GetType().Name}: {(e.InnerException ?? e).Message}"); return default; }
    }
}
