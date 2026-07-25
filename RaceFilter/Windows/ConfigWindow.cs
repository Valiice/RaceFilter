using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace RaceFilter.Windows;

public class ConfigWindow : Window
{
    private readonly Configuration config;
    private readonly Action onConfigChanged;

    public ConfigWindow(Configuration config, Action onConfigChanged)
        : base("RaceFilter###RaceFilterConfig")
    {
        this.config = config;
        this.onConfigChanged = onConfigChanged;
        this.SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new System.Numerics.Vector2(700, 200),
        };
    }

    public override void Draw()
    {
        ImGui.TextUnformatted("RaceFilter configuration (UI arrives in a later task)");
    }
}
