// Which unit upgrades only add models to a squad, read from what the upgrade does in the game's own data.
using System;
using System.Collections.Generic;
using KingArt.Data;

namespace AggressiveAutomations;

static class Sizes
{
    static readonly Dictionary<string, bool> known = new(StringComparer.Ordinal);

    internal static bool Grows(string option)
    {
        if (string.IsNullOrEmpty(option)) return false;
        if (known.TryGetValue(option, out bool grows)) return grows;
        try { grows = Read(option); }
        catch (Exception e) { Diag.Once("sizes", $"squad-size upgrades unreadable, {option} is left to you: {e.GetType().Name}: {e.Message}"); }
        return known[option] = grows;
    }

    // Adds at least one model and swaps or removes none.
    static bool Read(string option)
    {
        if (!UpgradeData.TryGetData(option, out var data) || data?.UpgradeEffects is not { } effects) return false;
        bool adds = false;
        for (int i = 0; i < effects.Count; i++)
        {
            var effect = effects[i];
            if (effect == null) continue;
            if (effect.TryCast<ReplaceModelInUnitActionConfigData>() != null || effect.TryCast<ReplaceModelsInUnitActionConfigData>() != null
                || effect.TryCast<ConvertUnitActionConfigData>() != null || effect.TryCast<RemoveSubUnitsActionConfigData>() != null) return false;
            adds |= effect.TryCast<AddModelToUnitActionConfigData>() is { SimulationData: { Amount: > 0 } }
                || effect.TryCast<AddDefaultModelToUnitActionConfigData>() is { SimulationData: { Amount: > 0 } };
        }
        return adds;
    }
}
