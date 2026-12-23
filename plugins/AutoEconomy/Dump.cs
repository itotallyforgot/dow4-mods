// Writes every structure's upgrade slots and options from the loaded game data, for all factions, so
// the filter can be checked against the whole table without playing each faction. Runs once per
// launch on the first battle pass. Output: BepInEx/AutoEconomy-upgrades.tsv
using System;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using KingArt.BattleLib.Data;

namespace AutoEconomy;

static class Dump
{
    static bool done;

    internal static void Once()
    {
        if (done || !Plugin.DumpUpgradeTable.Value) return;
        done = true;
        try
        {
            var sb = new StringBuilder("structure\tslot_tag\tslot_type\tpreinstalled\toption\tfaction\tcost\ttime\twanted\n");
            int structures = 0, rows = 0;
            foreach (var kv in StructureSimulationData.DataByName)
            {
                var structure = kv.Value;
                if (structure?.SystemData == null) continue;
                structures++;
                foreach (var sys in structure.SystemData)
                {
                    var slots = sys?.TryCast<UpgradeSlotsSimulationData>();
                    if (slots?.UpgradeSlots == null) continue;
                    foreach (var slot in slots.UpgradeSlots)
                    {
                        if (slot?.AvailableUpgradeOptions == null) continue;
                        foreach (var opt in slot.AvailableUpgradeOptions)
                        {
                            string id = opt?.UpgradeDataIdentifier ?? "";
                            string faction = "", cost = "", time = "";
                            if (UpgradeSimulationData.TryGetEntry(id, out var up) && up != null)
                            {
                                faction = up.Faction.ToString();
                                cost = up.UpgradeCost == null ? "" : string.Join(" + ", up.UpgradeCost.Select(c => $"{c.Amount:0} {c.TypeOfResource}"));
                                time = up.UpgradeTime.ToString("0.#");
                            }
                            sb.Append(kv.Key).Append('\t').Append(slot.SlotTag).Append('\t').Append(slot.SlotType).Append('\t')
                              .Append(slot.PreInstalledUpgradeIdentifier).Append('\t').Append(id).Append('\t').Append(faction).Append('\t')
                              .Append(cost).Append('\t').Append(time).Append('\t').Append(Filter.Wanted(id)).Append('\n');
                            rows++;
                        }
                    }
                }
            }
            var path = Path.Combine(Paths.BepInExRootPath, "AutoEconomy-upgrades.tsv");
            File.WriteAllText(path, sb.ToString());
            Plugin.L.LogInfo($"dump: {rows} upgrade options on {structures} structures -> {path}");
        }
        catch (Exception e) { Plugin.L.LogError($"dump failed: {e}"); }
    }
}
