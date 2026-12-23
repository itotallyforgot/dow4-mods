// Pure logic for Artificial Colours: no Unity, BepInEx, game or Artificial Conquest types, so the
// console checks (ArtificialColours.Checks) compile it too. Reuses Conquest Colours' Picks.cs (linked)
// for random pools, the stable pick and the per-campaign pick store.
using System;
using System.Collections.Generic;
using System.Text.Json;
using ConquestColours;

namespace ArtificialColours
{
    internal enum Role { None, You, Ally, Enemy }

    internal enum ChoiceKind { Default, Painter, Setting }

    // One parsed dropdown value.
    internal readonly struct Choice
    {
        internal readonly ChoiceKind Kind;
        internal readonly ForceSetting Setting;
        internal Choice(ChoiceKind kind, ForceSetting setting) { Kind = kind; Setting = setting; }
    }

    // What Artificial Conquest's order.json says about the pending battle.
    internal sealed class OrderInfo
    {
        internal string Id, Scenario, Player;
        internal long IssuedAt;
        internal bool Coop;
        internal string Key => Id + "@" + IssuedAt; // Artificial Conquest's own Order.Key
        internal const long MaxAgeMs = 12L * 3600 * 1000; // Artificial Conquest ignores older orders too

        // Usable for colours: has an id, is not a co-op battle, and is not stale.
        internal bool Usable(long nowMs) => !string.IsNullOrEmpty(Id) && !Coop && (IssuedAt <= 0 || nowMs - IssuedAt <= MaxAgeMs);
    }

    internal static class Logic
    {
        internal const string Default = "Default";
        internal const string Painter = "Army Painter selection";
        internal const string Random = "Random";
        internal const string RandomMine = "Random (my schemes)";
        internal const string PresetMark = " (preset)";

        // Game Faction values (KingArt.BattleLib.Config.Faction) with display names and Artificial Conquest's codes.
        internal static readonly (int Id, string Name, string Code)[] Factions =
        {
            (1, "Space Marines", "sm"), (2, "Orks", "ork"), (3, "Necrons", "nec"),
            (4, "Adeptus Mechanicus", "adm"), (5, "Imperial Guard", "ig"),
        };

        internal static string FactionName(int faction)
        {
            foreach (var f in Factions) if (f.Id == faction) return f.Name;
            return null;
        }

        internal static Role Classify(bool isLocal, bool isAi, int team, int localTeam)
        {
            if (isLocal) return Role.You;
            if (!isAi) return Role.None;
            return team == localTeam ? Role.Ally : Role.Enemy;
        }

        internal static string LabelOf(SchemeInfo s) => s.BuiltIn ? s.Title + PresetMark : s.Title;

        // Dropdown values for one role and faction: keywords first, then each scheme by label in the
        // game's order. Duplicate labels get " (2)", " (3)". idOf maps every scheme label to its identifier.
        // extra: more keywords, after Default (Conquest Colours).
        internal static List<string> Labels(Role role, IReadOnlyList<SchemeInfo> schemes, Dictionary<string, string> idOf, params string[] extra)
        {
            idOf.Clear();
            var labels = new List<string> { Default };
            if (role == Role.You) labels.Add(Painter);
            labels.AddRange(extra);
            labels.Add(Random);
            labels.Add(RandomMine);
            var used = new HashSet<string>(labels, StringComparer.Ordinal);
            if (schemes != null)
                foreach (var s in schemes)
                {
                    if (s == null || string.IsNullOrEmpty(s.Id)) continue;
                    string label = LabelOf(s), unique = label;
                    for (int n = 2; used.Contains(unique); n++) unique = $"{label} ({n})";
                    used.Add(unique);
                    labels.Add(unique);
                    idOf[unique] = s.Id;
                }
            return labels;
        }

        // A stored dropdown value as a choice. Unknown labels (renamed or deleted schemes) read as Default.
        internal static Choice Parse(string label, Role role, IReadOnlyDictionary<string, string> idOf)
        {
            switch (label)
            {
                case null: case "": case Default: return new Choice(ChoiceKind.Default, ForceSetting.Default);
                case Painter: return role == Role.You ? new Choice(ChoiceKind.Painter, ForceSetting.Default) : new Choice(ChoiceKind.Default, ForceSetting.Default);
                case Random: return new Choice(ChoiceKind.Setting, new ForceSetting(PaintMode.Random, null));
                case RandomMine: return new Choice(ChoiceKind.Setting, new ForceSetting(PaintMode.RandomCustom, null));
            }
            return idOf != null && idOf.TryGetValue(label, out var id)
                ? new Choice(ChoiceKind.Setting, ForceSetting.Of(id))
                : new Choice(ChoiceKind.Default, ForceSetting.Default);
        }

        // 0.1.0 listed the built-in schemes by identifier ("goffs (preset)"); null when label is not one of those.
        internal static string FromOldLabel(string label, IReadOnlyDictionary<string, string> idOf)
        {
            if (string.IsNullOrEmpty(label)) return null;
            string id = label.EndsWith(PresetMark, StringComparison.Ordinal) ? label.Substring(0, label.Length - PresetMark.Length) : label;
            foreach (var kv in idOf) if (kv.Value == id) return kv.Key;
            return null;
        }

        // Pick-store key for an enemy or ally faction (random picks last the whole campaign).
        internal static string PickKey(Role role, int faction) => $"{role}:{faction}";

        // Your army's random scheme for one battle: a new pick per order, no store needed.
        internal static string EachBattle(IReadOnlyList<SchemeInfo> all, PaintMode mode, string orderKey, int faction)
            => Picks.Pick(Picks.Pool(all, mode), orderKey ?? "", 0, "You:" + faction, 0, null);

        internal static OrderInfo ParseOrder(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using var doc = JsonDocument.Parse(json);
                var r = doc.RootElement;
                if (r.ValueKind != JsonValueKind.Object) return null;
                var o = new OrderInfo
                {
                    Id = Str(r, "orderId"),
                    Scenario = Str(r, "scenario"),
                    Player = Str(r, "playerFaction"),
                    IssuedAt = r.TryGetProperty("issuedAt", out var t) && t.ValueKind == JsonValueKind.Number && t.TryGetInt64(out long v) ? v : 0,
                    Coop = r.TryGetProperty("coop", out var c) && c.ValueKind == JsonValueKind.Object,
                };
                return string.IsNullOrEmpty(o.Id) ? null : o;
            }
            catch (JsonException) { return null; }
        }

        // The campaign id: "cid" of the newest entry (by savedAt) in Artificial Conquest's saves/index.json.
        internal static string ParseCampaignId(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
                string best = null; long bestAt = long.MinValue;
                foreach (var e in doc.RootElement.EnumerateArray())
                {
                    if (e.ValueKind != JsonValueKind.Object) continue;
                    string cid = Str(e, "cid");
                    if (string.IsNullOrEmpty(cid)) continue;
                    long at = e.TryGetProperty("savedAt", out var s) && s.ValueKind == JsonValueKind.Number && s.TryGetInt64(out long v) ? v : 0;
                    if (at > bestAt) { bestAt = at; best = cid; }
                }
                return best;
            }
            catch (JsonException) { return null; }
        }

        static string Str(JsonElement e, string name)
            => e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
    }
}
