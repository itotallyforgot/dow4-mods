using System;
using System.Collections.Generic;
using Assets.Code.ArmyPainter;
using Assets.Code.ArmyPainter.Serialization;
using Dow4Shared;
using HarmonyLib;
using KingArt.Application;
using KingArt.BattleLib;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Config.OperatorConfigs;
using KingArt.BattleLib.Factions;

namespace CampaignArmyPainter;

[HarmonyPatch(typeof(LoadingManager), nameof(LoadingManager.SetLastPlayedGame))]
static class Match
{
    internal static BattleSlotId LoadingSlot = BattleSlotId.Invalid;
    internal static string Scenario;
    static IntPtr setupPtr;
    static BattleSlotId local;
    static Dictionary<int, RuleKey> roles;

    static void Prefix(LoadingManager __instance, BattleSlotId battleSlotId)
    {
        LoadingSlot = battleSlotId;
        Scenario = __instance.CurrentScenarioIdentifier;
        setupPtr = IntPtr.Zero;
        roles = null;
        Plugin.Reported.Reset();
        PainterPanel.SetInPainter(false); // never over a match, even if the painter skipped its Cleanup
        if (Settings.RandomEachBattle.Value)
        {
            string scope = Schemes.Scope(Scenario);
            Schemes.Reroll(scope);
            Plugin.L.LogInfo($"New random schemes for this battle ({scope}).");
        }
    }

    internal static Dictionary<int, RuleKey> Roles(BattleSetup setup, BattleSlotId localSlot)
    {
        if (roles != null && setupPtr == setup.Pointer && localSlot == local) return roles;
        var members = new List<BattleMember>();
        var slots = setup.GetPlayableSlots();
        if (slots == null) return new();
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            if (slot == null || slot.BattleSlotId == BattleSlotId.Invalid || (int)slot.ChosenFaction <= 0) continue;
            if (slot.BattleSlotId != localSlot && IsHuman(setup, slot.BattleSlotId)) continue;
            members.Add(new BattleMember((int)slot.BattleSlotId, (int)slot.ChosenTeam, (int)slot.ChosenFaction));
        }
        var result = Rules.Assign(members, (int)localSlot);
        if (result.Count > 0)
        {
            setupPtr = setup.Pointer;
            local = localSlot;
            roles = result;
            Plugin.Reported.Info(Plugin.L, $"roles:{setupPtr}", $"Battle roles ({Settings.Mode.Value}): {string.Join(", ", result)}");
        }
        return result;
    }

    static bool IsHuman(BattleSetup setup, BattleSlotId id) =>
        setup.OperatorsConfig != null && setup.OperatorsConfig.TryGetOperator(id, out var op)
        && op?.TryCast<HumanOperatorConfig>() != null;

    internal static bool IsWave(BattleSetup setup, BattleSlotId id, string scenario)
    {
        if (!Settings.LastStand.Value || setup.OperatorsConfig == null
            || scenario?.StartsWith("TheLastStand_", StringComparison.Ordinal) != true
            || !setup.TryGetBattleSlotByID(id, out var slot) || slot == null
            || slot.TryCast<BattleSetup.LastStandSlot>() != null || IsHuman(setup, id)) return false;
        var playable = setup.GetPlayableSlots();
        if (playable == null) return false;
        for (int i = 0; i < playable.Count; i++)
            if (playable[i]?.BattleSlotId == id) return false;
        return true;
    }
}

static class Resolver
{
    [ThreadStatic] static bool resolving;
    [ThreadStatic] static int innerLookups;

    internal static void BeforeTry(out int __state) => __state = innerLookups;

    internal static void NormalGet(ArmyPainterSchemeService __instance, BattleSetup __0, BattleSlotId __1, string __2,
        ref ArmyPainterSchemeData __result)
    {
        if (Settings.Mode.Value != ApplicationMode.Normal) return;
        unchecked { innerLookups++; }
        __result = Choose(__instance, __0, __1, __2, __result) ?? __result;
    }

    internal static void AggressiveGet(ArmyPainterSchemeService __instance, BattleSetup __0, BattleSlotId __1,
        string __2, ref ArmyPainterSchemeData __result)
    {
        if (Settings.Mode.Value == ApplicationMode.Aggressive)
            __result = Choose(__instance, __0, __1, __2, __result) ?? __result;
    }

    internal static void NormalTry(ArmyPainterSchemeService __instance, BattleSlotId __0, string __1,
        ref ArmyPainterSchemeData __2, ref bool __result, int __state)
    {
        // A nested lookup already used the normal hook. Keep the result, including any later postfix.
        if (Settings.Mode.Value == ApplicationMode.Normal && __state == innerLookups)
            ApplyTry(__instance, __0, __1, ref __2, ref __result);
    }

    internal static void AggressiveTry(ArmyPainterSchemeService __instance, BattleSlotId __0, string __1,
        ref ArmyPainterSchemeData __2, ref bool __result)
    {
        if (Settings.Mode.Value == ApplicationMode.Aggressive)
            ApplyTry(__instance, __0, __1, ref __2, ref __result);
    }

    static void ApplyTry(ArmyPainterSchemeService svc, BattleSlotId slot, string archetype,
        ref ArmyPainterSchemeData result, ref bool found)
    {
        var chosen = Choose(svc, null, slot, archetype, result);
        if (chosen == null) return;
        result = chosen;
        found = true;
    }

    static ArmyPainterSchemeData Choose(ArmyPainterSchemeService svc, BattleSetup setup, BattleSlotId id,
        string archetype, ArmyPainterSchemeData incoming)
    {
        if (!Settings.Enabled.Value || resolving || id == BattleSlotId.Invalid || string.IsNullOrEmpty(archetype)) return null;
        resolving = true;
        try
        {
            var loader = svc._loadingManager;
            if (loader == null || Plugin.Campaign?.IsInOnlineCampaign == true) return null;
            setup ??= loader.TryCast<LoadingManager>()?._currentBattleSetup ?? Battle.Instance?._battleSetup;
            if (setup == null) return null;
            string scenario = loader.CurrentScenarioIdentifier;
            if (!svc.TryGetArchetypeFaction(archetype, out var archetypeFaction))
            {
                if (incoming == null) return null;
                archetypeFaction = incoming._Faction_k__BackingField;
            }
            int unitFaction = (int)archetypeFaction;
            RuleKey key;
            BattleSlotId local = BattleSlotId.Invalid;
            bool lastStand = scenario?.StartsWith("TheLastStand_", StringComparison.Ordinal) == true;
            if (unitFaction <= 0) return null;
            if (lastStand)
            {
                if (!Match.IsWave(setup, id, scenario)) return null;
                key = new RuleKey(Role.Enemy, unitFaction, 1);
            }
            else
            {
                if (SinglePlayer.WhyNot(svc._game, loader, simAfterBattleStarts: true) is { } why)
                {
                    Plugin.Reported.Info(Plugin.L, "not-ours:" + why, $"Not single player ({why}); leaving these colours alone.");
                    return null;
                }
                // While loading, the game can still name the slot of the previous match.
                if (Battle.Instance == null && loader.IsLoading && scenario == Match.Scenario) local = Match.LoadingSlot;
                if (local == BattleSlotId.Invalid) local = svc._game.LocalPlayerBattleSlotId;
                if (local == BattleSlotId.Invalid || !Match.Roles(setup, local).TryGetValue((int)id, out key)) return null;
            }

            var ranked = key;
            if (!lastStand)
                key = Rules.WithForce(key, Forces.Of(scenario, (int)id, key.Faction), k => Settings.Row(k).Value);
            string scope = Schemes.Scope(scenario);
            int playerFaction = local != BattleSlotId.Invalid && setup.TryGetBattleSlotByID(local, out var localSlot)
                && localSlot != null ? (int)localSlot.ChosenFaction : 0;
            string own = key.Role != Role.YourArmy && playerFaction == key.Faction
                ? Schemes.Resolve(svc, new RuleKey(Role.YourArmy, playerFaction, 1), scope, null).Id : null;
            var rule = Schemes.Resolve(svc, key, scope, own);
            if (rule.Id == null) return null;
            var selected = Schemes.ById(svc, rule.Id, key.Faction);
            if (selected == null)
            {
                if (Plugin.Reported.Fresh($"missing:{key.Faction}:{rule.Id}", Plugin.L))
                    Plugin.L.LogInfo($"Scheme {rule.Id} is unavailable for faction {key.Faction}; keeping the incoming scheme.");
                return null;
            }
            if (key.Faction != unitFaction && !HasData(selected, archetype))
            {
                var fallback = Schemes.Resolve(svc, ranked with { Faction = unitFaction }, scope, null);
                selected = Schemes.ById(svc, fallback.Id, unitFaction);
            }
            if (selected == null) return null;
            string identifier = selected._Identifier_k__BackingField;
            Plugin.Reported.Info(Plugin.L, $"paint:{id}:{archetype}:{identifier}",
                $"{Settings.Mode.Value}: slot {id}, {Describe(key)}, unit {archetype} uses {identifier}; incoming {incoming?._Identifier_k__BackingField}.");
            return selected;
        }
        catch (Exception e)
        {
            if (Plugin.Reported.Fresh("resolver:" + e.Message, Plugin.L))
                Plugin.L.LogWarning($"Colour lookup failed; keeping the incoming scheme: {e}");
            return null;
        }
        finally { resolving = false; }
    }

    static string Describe(RuleKey key) => key.Role == Role.Story
        ? "story force " + Forces.Names(key.Faction)[key.Rank - 1] : $"{key.Role} {Rules.RankName(key.Rank)}";

    static bool HasData(ArmyPainterSchemeData scheme, string archetype) =>
        scheme?._ArchetypeDataDictionary_k__BackingField?.ContainsKey(archetype) == true;
}
