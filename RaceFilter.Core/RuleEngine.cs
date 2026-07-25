namespace RaceFilter.Core;

public static class RuleEngine
{
    public static EffectFlags Evaluate(byte race, byte gender, Membership membership, IReadOnlyList<FilterRule> rules)
    {
        if (race == 0)
        {
            return EffectFlags.None;
        }

        var result = EffectFlags.None;
        foreach (var rule in rules)
        {
            if (!rule.Enabled) continue;
            if (rule.Race is not null && (byte)rule.Race != race) continue;
            if (rule.Gender is not null && (byte)rule.Gender != gender) continue;
            if (IsExempt(rule, membership)) continue;

            if (rule.HideModel) result |= EffectFlags.HideModel;
            if (rule.HideChat) result |= EffectFlags.HideChat;
            if (rule.MuteAudio) result |= EffectFlags.MuteAudio;
        }

        // Party and alliance members must always stay visible and readable — hiding
        // models or chat of grouped players would interfere with content (targeting,
        // callouts). Muting their audio is the only effect allowed to reach them.
        if (membership.HasFlag(Membership.Party) || membership.HasFlag(Membership.Alliance))
        {
            result &= EffectFlags.MuteAudio;
        }

        return result;
    }

    private static bool IsExempt(FilterRule rule, Membership membership) =>
        (rule.ExemptFriends && membership.HasFlag(Membership.Friend)) ||
        (rule.ExemptFreeCompany && membership.HasFlag(Membership.FreeCompany));
}
