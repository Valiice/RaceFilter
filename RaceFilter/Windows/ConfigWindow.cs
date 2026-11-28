using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using RaceFilter.Core;

namespace RaceFilter.Windows;

public class ConfigWindow : Window
{
    private static readonly string[] RaceNames =
        ["Any", "Hyur", "Elezen", "Lalafell", "Miqo'te", "Roegadyn", "Au Ra", "Hrothgar", "Viera"];

    private static readonly string[] GenderNames = ["Any", "Male", "Female"];

    // Same look as RollCall, Clockwork and Smart Expert Delivery.
    private static readonly Vector4 Background = new(0.08f, 0.09f, 0.12f, 0.95f);
    private static readonly Vector4 Track = new(1f, 1f, 1f, 0.08f);
    private static readonly Vector4 Muted = new(0.56f, 0.59f, 0.66f, 1f);
    private static readonly Vector4 Amber = new(0.98f, 0.69f, 0.28f, 1f);
    private static readonly Vector4 Green = new(0.42f, 0.83f, 0.56f, 1f);

    private readonly Configuration config;
    private readonly RaceCache cache;
    private readonly Action onConfigChanged;
    private float kofiButtonWidth;

    public ConfigWindow(Configuration config, RaceCache cache, Action onConfigChanged)
        : base("RaceFilter###RaceFilterConfig", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar)
    {
        this.config = config;
        this.cache = cache;
        this.onConfigChanged = onConfigChanged;
        this.SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(300, 0), MaximumSize = new Vector2(float.MaxValue) };
    }

    public override void PreDraw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 10 * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(14, 12) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Background);
    }

    public override void PostDraw()
    {
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(3);
    }

    public override void Draw()
    {
        this.DrawHeader();

        var changed = false;
        ImGui.PushStyleColor(ImGuiCol.FrameBg, Track);
        ImGui.PushStyleColor(ImGuiCol.CheckMark, Amber);
        ImGui.PushStyleColor(ImGuiCol.TableHeaderBg, Track);

        var enabled = this.config.Enabled;
        if (ImGui.Checkbox("Enabled", ref enabled))
        {
            this.config.Enabled = enabled;
            changed = true;
        }

        Tooltip("Master switch. Unchecked: every rule is off and everyone is shown and heard normally.");
        ImGui.Dummy(new Vector2(0, 4 * ImGuiHelpers.GlobalScale));

        if (ImGui.BeginTable("##rules", 10, ImGuiTableFlags.SizingFixedFit))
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

                // Both combos hide options that would duplicate another rule's
                // race+gender target: two identical rules are pointless. A race stays
                // listed while ANY of its gender slots (Any/Male/Female) is still free;
                // picking it hops the rule's gender to a free slot if needed.
                ImGui.TableNextColumn();
                ImGui.SetNextItemWidth(-1);
                var raceIndex = rule.Race is null ? 0 : (int)rule.Race;
                if (ImGui.BeginCombo("##race", RaceNames[raceIndex]))
                {
                    for (var r = 0; r < RaceNames.Length; r++)
                    {
                        var candidate = r == 0 ? (Race?)null : (Race)r;
                        if (candidate != rule.Race && !this.TryFirstFreeGender(i, candidate, rule.Gender, out _))
                        {
                            continue;
                        }

                        if (ImGui.Selectable(RaceNames[r], r == raceIndex))
                        {
                            rule.Race = candidate;
                            if (this.TryFirstFreeGender(i, candidate, rule.Gender, out var freeGender))
                            {
                                rule.Gender = freeGender;
                            }

                            changed = true;
                        }
                    }

                    ImGui.EndCombo();
                }

                ImGui.TableNextColumn();
                ImGui.SetNextItemWidth(-1);
                var genderIndex = rule.Gender is null ? 0 : (int)rule.Gender + 1;
                if (ImGui.BeginCombo("##gender", GenderNames[genderIndex]))
                {
                    for (var g = 0; g < GenderNames.Length; g++)
                    {
                        var candidate = g == 0 ? (Gender?)null : (Gender)(g - 1);
                        if (candidate != rule.Gender && this.IsTargetTaken(i, rule.Race, candidate))
                        {
                            continue;
                        }

                        if (ImGui.Selectable(GenderNames[g], g == genderIndex))
                        {
                            rule.Gender = candidate;
                            changed = true;
                        }
                    }

                    ImGui.EndCombo();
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
                    + "Works everywhere, including duties and on party/alliance members.",
                    () => rule.MuteAudio,
                    v => rule.MuteAudio = v);
                ImGui.TableNextColumn();
                changed |= Check(
                    "##exfriends",
                    "Checked: friends are EXEMPT: this rule never applies to them\n"
                    + "(shown, heard, chat visible).\n"
                    + "Unchecked: friends are filtered like anyone else.",
                    () => rule.ExemptFriends,
                    v => rule.ExemptFriends = v);
                ImGui.TableNextColumn();
                changed |= Check(
                    "##exfc",
                    "Checked: your Free Company members (same home world) are EXEMPT:\n"
                    + "this rule never applies to them.\n"
                    + "Unchecked: FC members are filtered like anyone else.",
                    () => rule.ExemptFreeCompany,
                    v => rule.ExemptFreeCompany = v);

                ImGui.TableNextColumn();
                if (HeaderButton(FontAwesomeIcon.Trash.ToIconString(), "Delete this rule"))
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

        var freeTarget = this.FindFreeTarget();
        if (freeTarget is null)
        {
            ImGui.BeginDisabled();
            ImGui.Button("Add rule");
            ImGui.EndDisabled();
            Tooltip("Every race and gender combination already has a rule.");
        }
        else if (ImGui.Button("Add rule"))
        {
            var (race, gender) = freeTarget.Value;
            this.config.Rules.Add(new FilterRule { Race = race, Gender = gender, HideModel = true });
            changed = true;
        }

        ImGui.SameLine();
        ImGui.TextColored(Muted, "Party and alliance members always stay visible and their chat shown; only Mute applies to them.");

        ImGui.Dummy(new Vector2(0, 4 * ImGuiHelpers.GlobalScale));
        ImGui.TextColored(Muted, $"Race cache: {this.cache.Count} players");
        ImGui.SameLine();
        if (ImGui.SmallButton("Clear cache"))
        {
            this.cache.Clear();
            changed = true;
        }

        Tooltip("Forget all remembered player races. The cache is what lets chat\nfrom far-away (previously seen) players be filtered; it refills as you\nencounter players.");
        ImGui.PopStyleColor(3);

        if (changed)
        {
            this.onConfigChanged();
        }
    }

    private void DrawHeader()
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Muted, "RACEFILTER");
        ImGui.SameLine();
        var (color, text, hint) = !this.config.Enabled
            ? (Muted, "off", "Every rule is off. Everyone is shown and heard normally.")
            : DutyGate.IsPaused()
                ? (Amber, "paused in duty", "Hide and Chat are paused in duties. Mute stays active.")
                : (Green, "on", "Rules are active.");
        ImGui.TextColored(color, text);
        Tooltip(hint);

        // No title bar, so the header buttons are ours.
        var style = ImGui.GetStyle();
        var times = FontAwesomeIcon.Times.ToIconString();
        ImGui.PushFont(UiBuilder.IconFont);
        var width = this.kofiButtonWidth + ImGui.CalcTextSize(times).X + (style.FramePadding.X * 2) + style.ItemSpacing.X;
        ImGui.PopFont();
        ImGui.SameLine(ImGui.GetWindowWidth() - style.WindowPadding.X - width);

        // Same red Support button as PlatePeek. Its width is only known after drawing, so it is right-aligned from the second frame on.
        if (ImGuiComponents.IconButtonWithText(
                FontAwesomeIcon.Coffee,
                "Support",
                new Vector4(1.0f, 0.35f, 0.35f, 0.9f),
                new Vector4(1.0f, 0.25f, 0.25f, 1.0f),
                new Vector4(1.0f, 0.35f, 0.35f, 0.75f)))
        {
            Dalamud.Utility.Util.OpenLink("https://ko-fi.com/valiice");
        }

        this.kofiButtonWidth = ImGui.GetItemRectSize().X;

        ImGui.SameLine();
        if (HeaderButton(times, "Hide. /racefilter brings it back."))
        {
            this.IsOpen = false;
        }
    }

    private static bool HeaderButton(string icon, string hint)
    {
        ImGui.PushFont(UiBuilder.IconFont);
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Text, Muted);
        var clicked = ImGui.SmallButton(icon);
        ImGui.PopStyleColor(2);
        ImGui.PopFont();
        Tooltip(hint);
        return clicked;
    }

    /// <summary>True when another rule already targets this exact race+gender pair.</summary>
    private bool IsTargetTaken(int ruleIndex, Race? race, Gender? gender)
    {
        for (var j = 0; j < this.config.Rules.Count; j++)
        {
            if (j == ruleIndex)
            {
                continue;
            }

            var other = this.config.Rules[j];
            if (other.Race == race && other.Gender == gender)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Finds a free gender slot for a race, preferring the rule's current gender.
    /// False when all three slots (Any/Male/Female) are taken by other rules.
    /// </summary>
    private bool TryFirstFreeGender(int ruleIndex, Race? race, Gender? preferred, out Gender? gender)
    {
        if (!this.IsTargetTaken(ruleIndex, race, preferred))
        {
            gender = preferred;
            return true;
        }

        foreach (var candidate in new Gender?[] { null, Core.Gender.Male, Core.Gender.Female })
        {
            if (!this.IsTargetTaken(ruleIndex, race, candidate))
            {
                gender = candidate;
                return true;
            }
        }

        gender = null;
        return false;
    }

    /// <summary>First race+gender pair no rule targets yet, or null when all are taken.</summary>
    private (Race?, Gender?)? FindFreeTarget()
    {
        for (var r = 0; r < RaceNames.Length; r++)
        {
            for (var g = 0; g < GenderNames.Length; g++)
            {
                var race = r == 0 ? (Race?)null : (Race)r;
                var gender = g == 0 ? (Gender?)null : (Gender)(g - 1);
                if (!this.IsTargetTaken(-1, race, gender))
                {
                    return (race, gender);
                }
            }
        }

        return null;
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
