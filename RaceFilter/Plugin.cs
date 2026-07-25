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
    private readonly VisibilityEnforcer? enforcer;
    private readonly ChatFilter? chatFilter;
    private readonly AudioMuter? audioMuter;
    private readonly WindowSystem windowSystem = new("RaceFilter");
    private readonly ConfigWindow? configWindow;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Services>();

        this.config = Configuration.Load(pluginInterface);
        this.cache = new RaceCache(seed: this.config.CachedRaces);

        // The whole wiring sequence is guarded: if any step throws, Dalamud never calls
        // Dispose on a plugin whose ctor failed, so we must tear down what exists ourselves.
        try
        {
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
        catch
        {
            this.ReleaseGameState();
            throw;
        }
    }

    public void Dispose()
    {
        this.ReleaseGameState();

        this.config.CachedRaces = this.cache.Export();
        this.config.Save();
    }

    // Every teardown step is fault-isolated so one failure can never skip the rest
    // (in particular the enforcer's show-all and the cache save that follows).
    private void ReleaseGameState()
    {
        Guard(() => this.audioMuter?.Dispose(), "AudioMuter");
        Guard(() => this.chatFilter?.Dispose(), "ChatFilter");
        Guard(() => this.enforcer?.Dispose(), "VisibilityEnforcer");
        Guard(() => Services.CommandManager.RemoveHandler(CommandName), "command handler");
        Guard(
            () =>
            {
                Services.PluginInterface.UiBuilder.Draw -= this.windowSystem.Draw;
                Services.PluginInterface.UiBuilder.OpenConfigUi -= this.OpenConfig;
                Services.PluginInterface.UiBuilder.OpenMainUi -= this.OpenConfig;
                this.windowSystem.RemoveAllWindows();
            },
            "UI wiring");
    }

    private static void Guard(Action action, string what)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            Services.Log.Error(e, $"RaceFilter teardown: {what} failed");
        }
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

    private void OpenConfig()
    {
        if (this.configWindow is { } window)
        {
            window.IsOpen = true;
        }
    }

    private void OnConfigChanged()
    {
        this.config.Save();
        this.enforcer?.RequestShowAll();
    }
}
