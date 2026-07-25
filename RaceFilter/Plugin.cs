using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using RaceFilter.Core;
using RaceFilter.Windows;

namespace RaceFilter;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/racefilter";

    private readonly Configuration config;
    private readonly RaceCache cache;
    private readonly VisibilityEnforcer enforcer;
    private readonly ChatFilter chatFilter;
    private readonly AudioMuter audioMuter;
    private readonly WindowSystem windowSystem = new("RaceFilter");
    private readonly ConfigWindow configWindow;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Services>();

        this.config = Configuration.Load(pluginInterface);
        this.cache = new RaceCache(seed: this.config.CachedRaces);
        this.enforcer = new VisibilityEnforcer(this.config, this.cache);
        this.chatFilter = new ChatFilter(this.config, this.cache);
        this.audioMuter = new AudioMuter(this.config);

        this.configWindow = new ConfigWindow(this.config, this.cache, this.OnConfigChanged);
        this.windowSystem.AddWindow(this.configWindow);
        pluginInterface.UiBuilder.Draw += this.windowSystem.Draw;
        pluginInterface.UiBuilder.OpenConfigUi += this.OpenConfig;
        pluginInterface.UiBuilder.OpenMainUi += this.OpenConfig;

        Services.CommandManager.AddHandler(CommandName, new CommandInfo(this.OnCommand)
        {
            HelpMessage = "Open RaceFilter config. \"/racefilter toggle\" flips the master switch.",
        });
    }

    public void Dispose()
    {
        this.audioMuter.Dispose();
        this.chatFilter.Dispose();
        this.enforcer.Dispose();
        Services.CommandManager.RemoveHandler(CommandName);
        Services.PluginInterface.UiBuilder.Draw -= this.windowSystem.Draw;
        Services.PluginInterface.UiBuilder.OpenConfigUi -= this.OpenConfig;
        Services.PluginInterface.UiBuilder.OpenMainUi -= this.OpenConfig;
        this.windowSystem.RemoveAllWindows();

        this.config.CachedRaces = this.cache.Export();
        this.config.Save();
    }

    private void OnCommand(string command, string args)
    {
        if (args.Trim().Equals("toggle", StringComparison.OrdinalIgnoreCase))
        {
            this.config.Enabled = !this.config.Enabled;
            this.OnConfigChanged();
            Services.ChatGui.Print($"RaceFilter {(this.config.Enabled ? "enabled" : "disabled")}.");
            return;
        }

        this.OpenConfig();
    }

    private void OpenConfig() => this.configWindow.IsOpen = true;

    private void OnConfigChanged()
    {
        this.config.Save();
        this.enforcer.RequestShowAll();
    }
}
