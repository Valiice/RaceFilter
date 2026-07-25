using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using RaceFilter.Core;

namespace RaceFilter.Windows;

public class ConfigWindow : Window
{
    private static readonly string[] RaceNames =
        ["Any", "Hyur", "Elezen", "Lalafell", "Miqo'te", "Roegadyn", "Au Ra", "Hrothgar", "Viera"];

    private static readonly string[] GenderNames = ["Any", "Male", "Female"];

    private readonly Configuration config;
    private readonly RaceCache cache;
    private readonly Action onConfigChanged;

    public ConfigWindow(Configuration config, RaceCache cache, Action onConfigChanged)
        : base("RaceFilter###RaceFilterConfig")
    {
        this.config = config;
        this.cache = cache;
        this.onConfigChanged = onConfigChanged;
        this.SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new System.Numerics.Vector2(760, 220),
        };
    }

    public override void Draw()
    {
        var changed = false;

        var enabled = this.config.Enabled;
        if (ImGui.Checkbox("Enabled", ref enabled))
        {
            this.config.Enabled = enabled;
            changed = true;
        }

        if (DutyGate.IsPaused())
        {
            ImGui.SameLine();
            ImGui.TextDisabled("(paused — in duty)");
        }

        ImGui.Separator();

        if (ImGui.BeginTable("##rules", 12, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.RowBg))
        {
            ImGui.TableSetupColumn("On");
            ImGui.TableSetupColumn("Race", ImGuiTableColumnFlags.WidthFixed, 110);
            ImGui.TableSetupColumn("Gender", ImGuiTableColumnFlags.WidthFixed, 90);
            ImGui.TableSetupColumn("Hide");
            ImGui.TableSetupColumn("Chat");
            ImGui.TableSetupColumn("Mute");
            ImGui.TableSetupColumn("Friends");
            ImGui.TableSetupColumn("Party");
            ImGui.TableSetupColumn("Alliance");
            ImGui.TableSetupColumn("FC");
            ImGui.TableSetupColumn("");
            ImGui.TableSetupColumn("");
            ImGui.TableHeadersRow();

            var removeIndex = -1;
            for (var i = 0; i < this.config.Rules.Count; i++)
            {
                var rule = this.config.Rules[i];
                ImGui.TableNextRow();
                ImGui.PushID(i);

                ImGui.TableNextColumn();
                changed |= Check("##on", () => rule.Enabled, v => rule.Enabled = v);

                ImGui.TableNextColumn();
                ImGui.SetNextItemWidth(-1);
                var raceIndex = rule.Race is null ? 0 : (int)rule.Race;
                if (ImGui.Combo("##race", ref raceIndex, RaceNames, RaceNames.Length))
                {
                    rule.Race = raceIndex == 0 ? null : (Race)raceIndex;
                    changed = true;
                }

                ImGui.TableNextColumn();
                ImGui.SetNextItemWidth(-1);
                var genderIndex = rule.Gender is null ? 0 : (int)rule.Gender + 1;
                if (ImGui.Combo("##gender", ref genderIndex, GenderNames, GenderNames.Length))
                {
                    rule.Gender = genderIndex == 0 ? null : (Gender)(genderIndex - 1);
                    changed = true;
                }

                ImGui.TableNextColumn();
                changed |= Check("##hide", () => rule.HideModel, v => rule.HideModel = v);
                ImGui.TableNextColumn();
                changed |= Check("##chat", () => rule.HideChat, v => rule.HideChat = v);
                ImGui.TableNextColumn();
                changed |= Check("##mute", () => rule.MuteAudio, v => rule.MuteAudio = v);
                ImGui.TableNextColumn();
                changed |= Check("##exfriends", () => rule.ExemptFriends, v => rule.ExemptFriends = v);
                ImGui.TableNextColumn();
                changed |= Check("##exparty", () => rule.ExemptParty, v => rule.ExemptParty = v);
                ImGui.TableNextColumn();
                changed |= Check("##exalliance", () => rule.ExemptAlliance, v => rule.ExemptAlliance = v);
                ImGui.TableNextColumn();
                changed |= Check("##exfc", () => rule.ExemptFreeCompany, v => rule.ExemptFreeCompany = v);

                ImGui.TableNextColumn();
                if (ImGui.SmallButton("Delete"))
                {
                    removeIndex = i;
                }

                ImGui.TableNextColumn();
                ImGui.PopID();
            }

            ImGui.EndTable();

            if (removeIndex >= 0)
            {
                this.config.Rules.RemoveAt(removeIndex);
                changed = true;
            }
        }

        if (ImGui.Button("Add rule"))
        {
            this.config.Rules.Add(new FilterRule { HideModel = true });
            changed = true;
        }

        ImGui.Separator();
        ImGui.TextDisabled($"Race cache: {this.cache.Count} players");
        ImGui.SameLine();
        if (ImGui.SmallButton("Clear cache"))
        {
            this.cache.Clear();
            changed = true;
        }

        if (changed)
        {
            this.onConfigChanged();
        }
    }

    private static bool Check(string label, Func<bool> get, Action<bool> set)
    {
        var value = get();
        if (ImGui.Checkbox(label, ref value))
        {
            set(value);
            return true;
        }

        return false;
    }
}
