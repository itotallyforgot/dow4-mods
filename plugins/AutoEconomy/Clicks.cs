// Right-click on an income upgrade or on the Convergence button: switches automatic buying of it on or off for
// all the player's buildings. The choice is kept in the settings that already decide what is bought.
using Dow4Shared;
using KingArt.GameLib;

namespace AutoEconomy;

static class Clicks
{
    internal static Game Battle; // the Game while the single-player gate is open, else null

    // Aggressive Automations switches Plugin.On off while both are installed, so it alone answers then.
    internal static bool Ready()
    {
        if (!Plugin.On || Battle == null) return false;
        if (KingArt.BattleLib.Battle.Instance != null && Battle.IsBattleRunning && Battle.BattleView is { GameFinished: false }) return true;
        Battle = null;
        return false;
    }

    internal static Answer Look(Icon icon)
    {
        if (icon.Kind == IconKind.Build)
            return icon.Id != Convergence.Structure ? null : new Answer
            {
                On = Plugin.BuildConvergences.Value,
                Flip = () => { Plugin.BuildConvergences.Value = !Plugin.BuildConvergences.Value; Plugin.L.LogInfo($"right-click: Convergences {(Plugin.BuildConvergences.Value ? "on" : "off")}"); },
            };
        if (icon.Kind != IconKind.Upgrade || !Filter.Known(icon.Id) || Battle?.BattleView is not { } bv) return null;
        if (!bv.EntitySystemActor.TryGetActor(icon.Entity, out var info) || info.BattleSlotId != bv.LocalPlayerBattleSlotId) return null;
        bool on = Filter.Wanted(icon.Id);
        return new Answer { On = on, Flip = () => { Filter.Switch(icon.Id, !on); Plugin.L.LogInfo($"right-click: {icon.Id} {(on ? "off" : "on")}"); } };
    }
}
