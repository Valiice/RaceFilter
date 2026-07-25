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

        Tooltip("Master switch. Unchecked: every rule is off and everyone is shown and heard normally.");

        if (DutyGate.IsPaused())
        {
            ImGui.SameLine();
            ImGui.TextDisabled("(in duty — hide & chat paused, mute active)");
        }

        ImGui.Separator();

        if (ImGui.BeginTable("##rules", 10, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.RowBg))
        {
            ImGui.TableSetupColumn("On");
            ImGui.TableSetupColumn("Race", ImGuiTableColumnFlags.WidthFixed, 110);
            ImGui.TableSetupColumn("Gender", ImGuiTableColumnFlags.WidthFixed, 90);
            ImGui.TableSetupColumn("Hide");
            ImGui.TableSetupColumn("Chat");
            ImGui.TableSetupColumn("Mute");
            ImGui.TableSetupColumn("Friends");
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
                changed |= Check(
                    "##on",
                    "Checked: this rule is active.\nUnchecked: this rule is ignored.",
                    () => rule.Enabled,
                    v => rule.Enabled = v);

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
                changed |= Check(
                    "##hide",
                    "Checked: matching players' models and nameplates are HIDDEN.\n"
                    + "Unchecked: models stay visible.\n"
                    + "Party/alliance members and duties are never affected.",
                    () => rule.HideModel,
                    v => rule.HideModel = v);
                ImGui.TableNextColumn();
                changed |= Check(
                    "##chat",
                    "Checked: chat messages from matching players are BLOCKED.\n"
                    + "Unchecked: their chat shows normally.\n"
                    + "Party/alliance members and duties are never affected.",
                    () => rule.HideChat,
                    v => rule.HideChat = v);
                ImGui.TableNextColumn();
                changed |= Check(
                    "##mute",
                    "Checked: voice lines and footsteps from matching players are SILENCED.\n"
                    + "Unchecked: their audio plays normally.\n"
                    + "Works everywhere — including duties and on party/alliance members.",
                    () => rule.MuteAudio,
                    v => rule.MuteAudio = v);
                ImGui.TableNextColumn();
                changed |= Check(
                    "##exfriends",
                    "Checked: friends are EXEMPT — this rule never applies to them\n"
                    + "(shown, heard, chat visible).\n"
                    + "Unchecked: friends are filtered like anyone else.",
                    () => rule.ExemptFriends,
                    v => rule.ExemptFriends = v);
                ImGui.TableNextColumn();
                changed |= Check(
                    "##exfc",
                    "Checked: your Free Company members (same home world) are EXEMPT —\n"
                    + "this rule never applies to them.\n"
                    + "Unchecked: FC members are filtered like anyone else.",
                    () => rule.ExemptFreeCompany,
                    v => rule.ExemptFreeCompany = v);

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

        ImGui.SameLine();
        ImGui.TextDisabled("Party and alliance members always stay visible and their chat shown; only Mute applies to them.");

        ImGui.Separator();
        ImGui.TextDisabled($"Race cache: {this.cache.Count} players");
        ImGui.SameLine();
        if (ImGui.SmallButton("Clear cache"))
        {
            this.cache.Clear();
            changed = true;
        }

        Tooltip("Forget all remembered player races. The cache is what lets chat\nfrom far-away (previously seen) players be filtered; it refills as you\nencounter players.");

        if (changed)
        {
            this.onConfigChanged();
        }
    }

    private static bool Check(string label, string tooltip, Func<bool> get, Action<bool> set)
    {
        var value = get();
        var clicked = ImGui.Checkbox(label, ref value);
        Tooltip(tooltip);
        if (clicked)
        {
            set(value);
            return true;
        }

        return false;
    }

    private static void Tooltip(string text)
    {
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(text);
        }
    }
}
