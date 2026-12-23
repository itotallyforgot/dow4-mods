// Right-click on the game's buttons: what each one switches, and whether it glows. A glow means the mod buys
// that by itself. Abilities keep the game's own right-click, which Auto-cast already follows.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Dow4Shared;
using KingArt.BattleLib;
using KingArt.BattleLib.Actors;

namespace AggressiveAutomations;

static class Clicks
{
    internal static bool Ready() => Plugin.On && Status.InBattle();

    // Null: the button is not for this mod, or its job is off.
    internal static Answer Look(Icon icon)
    {
        if (Status.Battle?.BattleView is not { } bv) return null;
        if (icon.Kind == IconKind.Build)
            return icon.Id != Convergence.Structure || Others.Economy != null ? null : Switch(Plugin.Convergences.Value, on =>
            {
                Plugin.Convergences.Value = on;
                Tell(icon, "Convergences", on ? "placed by themselves" : "no longer placed by themselves");
            });
        if (icon.Kind == IconKind.Research)
            return !Plugin.RepeatResearch.Value || Researching.Done.Contains(icon.Id) ? null : Switch(Researching.On(icon.Id), on =>
            {
                Learnt.SwitchResearch(icon.Id, on);
                Tell(icon, "This research", on ? "started by itself" : "no longer started by itself");
            });
        if (!bv.EntitySystemActor.TryGetActor(icon.Entity, out var info) || info.BattleSlotId != bv.LocalPlayerBattleSlotId) return null;
        return bv.UnitSystemActor.IsUnit(icon.Entity, out _) ? Unit(bv, info.Identifier, icon) : Building(bv, icon);
    }

    static Answer Unit(BattleView bv, string unit, Icon icon)
    {
        if (!Plugin.UnitUpgrades.Value || Others.Upgrades != null || !bv.UpgradeSystemActor.TryGetUpgradeOptionsActor(icon.Entity, out var ua)) return null;
        if (UnitBuys.Find(ua, icon.Slot) is not { Slot: { } slot } at) return null;
        string pick = UnitBuys.Pick(unit, at.Name, ua, slot);
        string id = icon.Id ?? pick; // an empty slot with a choice stands for the pick
        return id == null ? null : Switch(pick == id, on =>
        {
            Learnt.SwitchUpgrade(unit, at.Name, id, on);
            if (on) UnitBuys.Allow(bv, unit, at.Name);
            Tell(icon, "This upgrade", on ? "bought for every squad of this type" : "no longer bought for this unit type");
        });
    }

    static Answer Building(BattleView bv, Icon icon)
    {
        if (icon.Id == null || !bv.UpgradeSystemActor.TryGetUpgradeOptionsActor(icon.Entity, out var ua)) return null;
        bool economy = Filter.Economy(icon.Id);
        if (economy ? Others.Economy != null : !Plugin.UnitUpgrades.Value) return null;
        foreach (var slot in ua.UpgradeSlots)
        {
            if (slot.Id != icon.Slot) continue;
            var options = new List<string>();
            bool? anyway = economy ? Filter.Switched(icon.Id) : null;
            foreach (var opt in slot.UpgradeOptions)
            {
                options.Add(opt.Identifier);
                if (opt.Identifier == icon.Id) anyway ??= BuildingBuys.Anyway(bv.LocalPlayerBattleSlotId, slot, opt);
            }
            return Switch(Learnt.Memory.Building(icon.Id) ?? anyway == true, on =>
            {
                Learnt.SwitchBuilding(icon.Id, on, anyway == true, options);
                if (on) { if (economy) Economy.Allow(icon.Id); else BuildingBuys.Allow(icon.Id); }
                Tell(icon, "This upgrade", on ? "bought for every building" : "no longer bought for buildings");
            });
        }
        return null;
    }

    static Answer Switch(bool on, Action<bool> set) => new() { On = on, Flip = () => set(!on) };

    // The button's own name where the game has one ready, in the player's language.
    static void Tell(Icon icon, string otherwise, string what)
    {
        string name = Regex.Replace(icon.Title ?? "", "<[^>]+>", "").Trim();
        Panel.Say($"{(name.Length is 0 or > 40 || !Regex.IsMatch(name, @"^[^_$]+$") ? otherwise : name)}: {what}");
    }
}
