using System;
using System.Collections.Generic;
using System.Linq;
using ConquestColours;

namespace CampaignArmyPainter;

internal enum Role { YourArmy, Ally, Enemy, Story }
internal enum ApplicationMode { Normal, Aggressive }
internal readonly record struct BattleMember(int Slot, int Team, int Faction);
internal readonly record struct RuleKey(Role Role, int Faction, int Rank);

internal static class Rules
{
    internal const string Stock = "Stock";
    internal const string Primary = "Use primary";
    internal const string FromRole = "Use ally or enemy choice";
    internal const string Selection = "Army Painter selection";
    internal const string RandomAll = "Random from all";
    internal const string RandomMine = "Random from mine";

    internal static int MaxRank(Role role) => role switch { Role.YourArmy => 1, Role.Ally => 2, _ => 3 };
    internal static string RankName(int rank) => rank switch { 1 => "Primary", 2 => "Secondary", _ => "Tertiary" };

    internal static Dictionary<int, RuleKey> Assign(IEnumerable<BattleMember> members, int localSlot)
    {
        var sorted = members.OrderBy(member => member.Slot).ToArray();
        var result = new Dictionary<int, RuleKey>();
        int localIndex = Array.FindIndex(sorted, member => member.Slot == localSlot);
        if (localIndex < 0) return result;
        var local = sorted[localIndex];
        var counts = new Dictionary<(Role, int), int>();
        foreach (var member in sorted)
        {
            Role role = member.Slot == localSlot ? Role.YourArmy : member.Team == local.Team ? Role.Ally : Role.Enemy;
            var group = (role, member.Faction);
            counts.TryGetValue(group, out int count);
            counts[group] = ++count;
            result[member.Slot] = new RuleKey(role, member.Faction, count);
        }
        return result;
    }

    // Story rows use the force number as their rank. An unset force keeps the ranked key.
    internal static RuleKey WithForce(RuleKey key, int force, Func<RuleKey, string> read)
    {
        if (key.Role == Role.YourArmy || force <= 0) return key;
        var story = new RuleKey(Role.Story, key.Faction, force);
        string choice = read(story)?.Trim();
        return string.IsNullOrEmpty(choice) || choice == FromRole || choice == Primary ? key : story;
    }

    internal static string Default(RuleKey key, bool legacyAllFactions)
    {
        if (key.Role == Role.Story) return FromRole;
        if (key.Rank > 1) return Primary;
        return key.Role == Role.YourArmy || legacyAllFactions ? Selection : Stock;
    }

    internal static (RuleKey Key, string Choice) Effective(RuleKey key, Func<RuleKey, string> read)
    {
        if (key.Role == Role.Story) return (key, read(key)?.Trim());
        if (key.Rank > MaxRank(key.Role)) key = key with { Rank = 1 };
        string choice = read(key)?.Trim();
        if (key.Rank > 1 && (string.IsNullOrEmpty(choice) || choice == Primary))
        {
            key = key with { Rank = 1 };
            choice = read(key)?.Trim();
        }
        return (key, string.IsNullOrEmpty(choice) ? Stock : choice);
    }

    internal static string SchemeId(string choice)
    {
        if (string.IsNullOrEmpty(choice) || !choice.EndsWith("]", StringComparison.Ordinal)) return null;
        int start = choice.LastIndexOf('[');
        return start < 0 || start == choice.Length - 2 ? null : choice.Substring(start + 1, choice.Length - start - 2);
    }

    internal static string Resolve(string choice, string selection, IReadOnlyList<SchemeInfo> pool,
        ICollection<string> avoid, PickStore picks, string scope, RuleKey key)
    {
        if (choice == Selection) return selection;
        if (choice == Stock || choice == Primary || choice == FromRole) return null;
        if (choice == RandomAll || choice == RandomMine)
        {
            var mode = choice == RandomAll ? PaintMode.Random : PaintMode.RandomCustom;
            return Picks.Resolve(new ForceSetting(mode, null), pool, avoid, picks, scope, 0,
                $"{key.Role}:{key.Faction}:{key.Rank}");
        }
        return SchemeId(choice);
    }
}
