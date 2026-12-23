// Pure pick logic for Conquest Colours: no Unity, BepInEx, game or Planetary Conquest types, so the
// console checks (ConquestColours.Checks) compile it too. Forces are Planetary Conquest Army enum values
// as ints; scheme identifiers are Army Painter identifier strings.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace ConquestColours
{
    internal enum PaintMode { Default, Scheme, Random, RandomCustom, Selection, YourPaint }

    // One force's choice, in the text form 0.1.x stored in the cfg (still read when upgrading, and still the
    // key of random picks; since 0.2.0 the cfg holds the names in Choices): "Default", "Selection" (your Army Painter selection for the
    // faction), "YourPaint" (Planetary Conquest's Your paint row for the faction), "Random", "RandomCustom"
    // or "Scheme:<identifier>". A bare identifier (no keyword) also reads as a scheme, for hand-edited files.
    internal readonly struct ForceSetting
    {
        internal const string SchemePrefix = "Scheme:";
        internal readonly PaintMode Mode;
        internal readonly string SchemeId;

        internal ForceSetting(PaintMode mode, string schemeId)
        {
            Mode = mode;
            SchemeId = mode == PaintMode.Scheme ? schemeId : null;
        }

        internal static ForceSetting Default => new(PaintMode.Default, null);
        internal static ForceSetting Of(string schemeId) => new(PaintMode.Scheme, schemeId);

        internal static ForceSetting Parse(string raw)
        {
            string s = raw?.Trim();
            if (string.IsNullOrEmpty(s) || s.Equals("Default", StringComparison.OrdinalIgnoreCase)) return Default;
            if (s.Equals("Random", StringComparison.OrdinalIgnoreCase)) return new(PaintMode.Random, null);
            if (s.Equals("RandomCustom", StringComparison.OrdinalIgnoreCase)) return new(PaintMode.RandomCustom, null);
            if (s.Equals("Selection", StringComparison.OrdinalIgnoreCase)) return new(PaintMode.Selection, null);
            if (s.Equals("YourPaint", StringComparison.OrdinalIgnoreCase)) return new(PaintMode.YourPaint, null);
            if (s.StartsWith(SchemePrefix, StringComparison.OrdinalIgnoreCase))
            {
                string id = s.Substring(SchemePrefix.Length).Trim();
                return id.Length == 0 ? Default : Of(id);
            }
            return Of(s);
        }

        public override string ToString() => Mode switch
        {
            PaintMode.Random => "Random",
            PaintMode.RandomCustom => "RandomCustom",
            PaintMode.Selection => "Selection",
            PaintMode.YourPaint => "YourPaint",
            PaintMode.Scheme => SchemePrefix + SchemeId,
            _ => "Default",
        };
    }

    // What the game reports about one saved scheme. Which game flag matches the Army Painter's
    // "Advanced" label is unverified, so a scheme counts as custom/Advanced if any of the three holds.
    internal sealed class SchemeInfo
    {
        internal readonly string Id, Title;
        internal readonly bool BuiltIn, AdvancedType, EditedAdvanced;

        internal SchemeInfo(string id, string title, bool builtIn, bool advancedType, bool editedAdvanced)
        {
            Id = id; Title = title; BuiltIn = builtIn; AdvancedType = advancedType; EditedAdvanced = editedAdvanced;
        }

        internal bool Custom => !BuiltIn || AdvancedType || EditedAdvanced;
    }

    internal static class Picks
    {
        internal const string AlliesKey = "Allies";
        internal const int NoForce = 0;   // slot left alone
        internal const int AllySlot = -1; // AI ally on the player's team
        internal const int YouSlot = -2;  // your own army (never classified)

        // Planetary Conquest's Rules.Base: second armies are base + 10 (SpaceMarines2 = 11).
        internal static int FactionOf(int army) => army < 11 ? army : army - 10;

        // Identifies one battle for the player's random paint: a new land or turn means a new pick.
        internal static string BattleKey(string land, int turn) => string.IsNullOrEmpty(land) ? null : land + "@" + turn;

        // Candidate identifiers for a random mode: distinct, non-empty, sorted ordinally so the pick does
        // not depend on the game's list order.
        internal static List<string> Pool(IReadOnlyList<SchemeInfo> all, PaintMode mode)
        {
            var ids = new List<string>();
            if (all == null || (mode != PaintMode.Random && mode != PaintMode.RandomCustom)) return ids;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in all)
            {
                if (s == null || string.IsNullOrEmpty(s.Id)) continue;
                if (mode == PaintMode.RandomCustom && !s.Custom) continue;
                if (seen.Add(s.Id)) ids.Add(s.Id);
            }
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        // Drops the player's own schemes when at least one other candidate remains.
        internal static List<string> WithoutOwn(List<string> pool, ICollection<string> own)
        {
            if (pool == null || pool.Count == 0 || own == null || own.Count == 0) return pool ?? new List<string>();
            var rest = pool.FindAll(id => !own.Contains(id));
            return rest.Count > 0 ? rest : pool;
        }

        // FNV-1a 64 over UTF-8: stable across runtimes, unlike string.GetHashCode.
        internal static ulong Fnv(string s)
        {
            ulong h = 14695981039346656037UL;
            foreach (byte b in Encoding.UTF8.GetBytes(s ?? ""))
            {
                h ^= b;
                h *= 1099511628211UL;
            }
            return h;
        }

        // Deterministic pick from the campaign id, campaign seed, force key and reroll count. After a
        // reroll the previous pick is skipped when another candidate exists.
        internal static string Pick(IReadOnlyList<string> candidates, string saveId, int seed, string key, int reroll, string avoid)
        {
            if (candidates == null || candidates.Count == 0) return null;
            int count = candidates.Count;
            int i = (int)(Fnv($"{saveId}|{seed}|{key}|{reroll}") % (ulong)count);
            if (count > 1 && avoid != null && candidates[i] == avoid) i = (i + 1) % count;
            return candidates[i];
        }

        // The scheme identifier a force should wear, or null for "keep Planetary Conquest's default".
        // all: every saved scheme of the force's faction. own: the player's own schemes for that faction
        // (only passed for mirror forces). Random picks are locked per campaign in the store.
        internal static string Resolve(ForceSetting setting, IReadOnlyList<SchemeInfo> all, ICollection<string> own,
            PickStore store, string saveId, int seed, string forceKey)
        {
            switch (setting.Mode)
            {
                case PaintMode.Scheme:
                    if (all != null)
                        foreach (var s in all)
                            if (s != null && s.Id == setting.SchemeId) return s.Id;
                    return null;
                case PaintMode.Random:
                case PaintMode.RandomCustom:
                    if (string.IsNullOrEmpty(saveId) || store == null) return null;
                    var candidates = WithoutOwn(Pool(all, setting.Mode), own);
                    if (candidates.Count == 0) return null;
                    string key = forceKey + "|" + setting;
                    string locked = store.Get(saveId, key);
                    if (locked != null && candidates.Contains(locked)) return locked;
                    string pick = Pick(candidates, saveId, seed, key, store.RerollOf(saveId), store.Previous(saveId, key));
                    store.Set(saveId, key, pick);
                    return pick;
                default:
                    return null;
            }
        }

        // The live modes, resolved on every lookup and never stored: Selection is your Army Painter
        // selection for the faction; YourPaint is Planetary Conquest's Your paint row for the faction, or the
        // selection when that row is empty ("The game's choice") or holds a scheme no longer listed.
        // null means Default (keep Planetary Conquest's colours).
        internal static string Live(PaintMode mode, string yourPaint, string selection, IReadOnlyList<SchemeInfo> all)
        {
            if (mode != PaintMode.Selection && mode != PaintMode.YourPaint) return null;
            if (mode == PaintMode.YourPaint && Listed(all, yourPaint)) return yourPaint;
            return Listed(all, selection) ? selection : null;
        }

        static bool Listed(IReadOnlyList<SchemeInfo> all, string id)
        {
            if (all == null || string.IsNullOrEmpty(id)) return false;
            foreach (var s in all) if (s != null && s.Id == id) return true;
            return false;
        }

        // Which conquest force a battle slot plays. Team decides ally versus enemy (mirror matches put the
        // player's faction on both sides); faction only separates the third party from the enemy, which
        // Planetary Conquest guarantees differ. Returns NoForce, AllySlot or the force's Army value.
        internal static int ClassifySlot(bool isLocal, bool isAi, int team, int localTeam, int faction, int enemy, int third)
        {
            if (isLocal || !isAi) return NoForce;
            if (team == localTeam) return AllySlot;
            if (third != NoForce && FactionOf(third) != FactionOf(enemy) && faction == FactionOf(third)) return third;
            return enemy > NoForce ? enemy : NoForce;
        }
    }

    // Resolved random picks per campaign, keyed by Planetary Conquest's save id. Our own JSON file,
    // because Planetary Conquest drops unknown fields from its saves and undo swaps campaign objects.
    internal sealed class PickStore
    {
        sealed class Save
        {
            internal int Reroll;
            internal readonly SortedDictionary<string, string> Picks = new(StringComparer.Ordinal);
            internal readonly SortedDictionary<string, string> Previous = new(StringComparer.Ordinal);
        }

        readonly SortedDictionary<string, Save> saves = new(StringComparer.Ordinal);
        internal bool Dirty;

        Save Find(string saveId) => saveId != null && saves.TryGetValue(saveId, out var s) ? s : null;

        Save Make(string saveId)
        {
            if (!saves.TryGetValue(saveId, out var s)) saves[saveId] = s = new Save();
            return s;
        }

        internal int RerollOf(string saveId) => Find(saveId)?.Reroll ?? 0;
        internal string Get(string saveId, string key) => Find(saveId) is Save s && s.Picks.TryGetValue(key, out var v) ? v : null;
        internal string Previous(string saveId, string key) => Find(saveId) is Save s && s.Previous.TryGetValue(key, out var v) ? v : null;

        internal void Set(string saveId, string key, string schemeId)
        {
            if (string.IsNullOrEmpty(saveId) || key == null || schemeId == null) return;
            Make(saveId).Picks[key] = schemeId;
            Dirty = true;
        }

        // Forgets this campaign's picks (remembered as Previous so the next pick differs) and bumps its count.
        internal void Reroll(string saveId)
        {
            if (string.IsNullOrEmpty(saveId)) return;
            var s = Make(saveId);
            s.Previous.Clear();
            foreach (var kv in s.Picks) s.Previous[kv.Key] = kv.Value;
            s.Picks.Clear();
            s.Reroll++;
            Dirty = true;
        }

        internal string Serialize()
        {
            using var ms = new MemoryStream();
            using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
            {
                w.WriteStartObject();
                w.WriteNumber("version", 1);
                w.WriteStartObject("saves");
                foreach (var kv in saves)
                {
                    w.WriteStartObject(kv.Key);
                    w.WriteNumber("reroll", kv.Value.Reroll);
                    WriteMap(w, "picks", kv.Value.Picks);
                    WriteMap(w, "previous", kv.Value.Previous);
                    w.WriteEndObject();
                }
                w.WriteEndObject();
                w.WriteEndObject();
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }

        static void WriteMap(Utf8JsonWriter w, string name, SortedDictionary<string, string> map)
        {
            w.WriteStartObject(name);
            foreach (var kv in map) w.WriteString(kv.Key, kv.Value);
            w.WriteEndObject();
        }

        // Tolerant: malformed text gives an empty store and an error message; entries of the wrong type
        // are skipped. Empty text is a fresh store, not an error.
        internal static PickStore Deserialize(string json, out string error)
        {
            error = null;
            var store = new PickStore();
            if (string.IsNullOrWhiteSpace(json)) return store;
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Object
                    || !doc.RootElement.TryGetProperty("saves", out var savesEl)
                    || savesEl.ValueKind != JsonValueKind.Object) return store;
                foreach (var save in savesEl.EnumerateObject())
                {
                    if (save.Value.ValueKind != JsonValueKind.Object || save.Name.Length == 0) continue;
                    var s = store.Make(save.Name);
                    if (save.Value.TryGetProperty("reroll", out var r) && r.ValueKind == JsonValueKind.Number && r.TryGetInt32(out int count))
                        s.Reroll = Math.Max(0, count);
                    ReadMap(save.Value, "picks", s.Picks);
                    ReadMap(save.Value, "previous", s.Previous);
                }
            }
            catch (JsonException e)
            {
                error = e.Message;
                return new PickStore();
            }
            return store;
        }

        static void ReadMap(JsonElement parent, string name, SortedDictionary<string, string> into)
        {
            if (!parent.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Object) return;
            foreach (var p in el.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(p.Value.GetString()))
                    into[p.Name] = p.Value.GetString();
        }
    }
}
