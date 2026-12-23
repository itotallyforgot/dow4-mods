// Shared DoW4 MCM layout for our plugins, compiled into each one (linked source, no shared DLL).
// MCM groups settings by the ConfigurationManagerAttributes tag's Category (falling back to the cfg
// section), sorts categories by CategoryOrder descending (else alphabetically) and settings within a
// category by Order descending (else by name). Category order needs MCM's optional presentation
// offer; everything else is plain tags, so without MCM the plugin and its cfg are unchanged.
// Convention: features first (high order), configuration below, Debug last and collapsed.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace Dow4Shared
{
    // MCM reads these public fields by name, the same convention as BepInEx ConfigurationManager.
    internal sealed class ConfigurationManagerAttributes
    {
        public string Category;
        public string DispName;
        public int? Order;
        public bool IsAdvanced;
    }

    internal static class McmLayout
    {
        const string HostId = "com.cowboyjohn21.dow4.modmanager";
        internal const int DebugOrder = 0;

        // Description for Config.Bind: category, position in it (higher is nearer the top), label.
        internal static ConfigDescription Desc(string description, string category, int order, string label,
            AcceptableValueBase range = null, bool advanced = false)
            => new ConfigDescription(description, range, new ConfigurationManagerAttributes
            { Category = category, Order = order, DispName = label, IsAdvanced = advanced });

        // Registers each category's position with MCM once the chainloader has loaded every plugin.
        internal static void ConnectWhenLoaded(BasePlugin plugin, IReadOnlyDictionary<string, int> categoryOrder, ManualLogSource log)
            => IL2CPPChainloader.Instance.Finished += () => Connect(plugin, categoryOrder, log);

        // Also called directly by plugins that bind settings later.
        internal static void Connect(BasePlugin plugin, IReadOnlyDictionary<string, int> categoryOrder, ManualLogSource log)
        {
            try
            {
                var plugins = IL2CPPChainloader.Instance?.Plugins;
                if (plugins == null || !plugins.TryGetValue(HostId, out var info) || info?.Instance == null) return;
                var register = info.Instance.GetType().GetMethod("GetMcmPresentationRegistration", new[] { typeof(int), typeof(int) })
                    ?.Invoke(info.Instance, new object[] { 1, 1 }) as Func<object, ConfigEntryBase, IReadOnlyDictionary<string, object>, bool>;
                if (register == null) { log.LogInfo("DoW4 MCM has no presentation offer; settings keep alphabetical order."); return; }
                int n = 0;
                foreach (var entry in plugin.Config.Values)
                {
                    string cat = entry.Description?.Tags?.OfType<ConfigurationManagerAttributes>().LastOrDefault()?.Category
                                 ?? entry.Definition.Section;
                    if (categoryOrder.TryGetValue(cat, out int order)
                        && register(plugin, entry, new Dictionary<string, object> { { "CategoryOrder", order } }))
                        n++;
                }
                log.LogInfo($"DoW4 MCM found: {n} setting(s) ordered.");
            }
            catch (Exception e)
            {
                log.LogWarning($"DoW4 MCM layout skipped ({e.GetType().Name}: {e.Message}). Settings still work from the cfg file.");
            }
        }
    }
}
