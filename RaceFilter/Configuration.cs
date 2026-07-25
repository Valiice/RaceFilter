using Dalamud.Configuration;
using Dalamud.Plugin;
using RaceFilter.Core;

namespace RaceFilter;

public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public bool Enabled { get; set; } = true;
    public bool SeededDefaults { get; set; }
    public List<FilterRule> Rules { get; set; } = [];
    public Dictionary<string, RaceCache.Entry> CachedRaces { get; set; } = [];

    public static Configuration Load(IDalamudPluginInterface pluginInterface)
    {
        var config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        if (!config.SeededDefaults)
        {
            config.SeededDefaults = true;
            config.Rules.Add(new FilterRule
            {
                Race = Race.Lalafell,
                HideModel = true,
                HideChat = true,
                MuteAudio = true,
            });
            config.Save();
        }

        return config;
    }

    public void Save() => Services.PluginInterface.SavePluginConfig(this);
}
