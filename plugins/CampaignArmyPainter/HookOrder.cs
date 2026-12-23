using System.Reflection;
using HarmonyLib;

namespace CampaignArmyPainter;

// Where our two postfixes sit among other mods' postfixes on the same method. The checks project runs
// this file against the real Harmony.
static class HookOrder
{
    // The aggressive hook needs its own Harmony owner. Conquest Colours runs "after" Campaign Colours' id,
    // and Harmony puts that above priority: under the same id, the aggressive hook ran before Conquest
    // Colours and lost to it.
    internal static void Install(string id, MethodBase target, MethodInfo prefix, MethodInfo normal, MethodInfo aggressive)
    {
        new Harmony(id).Patch(target, prefix: prefix == null ? null : new HarmonyMethod(prefix),
            postfix: new HarmonyMethod(normal) { priority = 10000 });
        new Harmony(id + ".final").Patch(target, postfix: new HarmonyMethod(aggressive) { priority = -1000 });
    }
}
