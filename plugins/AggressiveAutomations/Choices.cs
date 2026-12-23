// Which upgrade is bought without the player having picked it, and what a right-click changes. No Unity,
// BepInEx or game types, so the checks project can run it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace AggressiveAutomations;

static class Choices
{
    // The squad-size upgrade a slot gets by itself. Never when the slot offers a choice: that is the player's.
    internal static string Size(Memory memory, string unit, IReadOnlyCollection<string> options, Func<string, bool> grows)
        => options.Count == 1 && options.First() is { } only && grows(only) && !memory.Skipped(unit, only) ? only : null;

    // Right-click on a unit's upgrade. Off also says no to the squad-size rule, or that would buy it again.
    internal static bool SwitchUnit(Memory memory, string unit, string slot, string option, bool on, bool grows)
    {
        if (on) return memory.SetUpgrade(unit, slot, option);
        bool changed = memory.Upgrade(unit, slot) == option && memory.ForgetUpgrade(unit, slot);
        return grows && memory.Skip(unit, option) || changed;
    }

    // Right-click on a building's upgrade. What the settings already say is not written down, so that changing
    // them later still counts. One option on takes the others in its slot off.
    internal static bool SwitchBuilding(Memory memory, string option, bool on, bool anyway, IEnumerable<string> alternatives)
    {
        bool changed = memory.SetBuilding(option, on == anyway ? null : on);
        if (on) foreach (var other in alternatives) if (other != option && memory.Building(other) == true) changed |= memory.SetBuilding(other, null);
        return changed;
    }
}
