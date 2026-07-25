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

        return result;
    }

    private static bool IsExempt(FilterRule rule, Membership membership) =>
        (rule.ExemptFriends && membership.HasFlag(Membership.Friend)) ||
        (rule.ExemptParty && membership.HasFlag(Membership.Party)) ||
        (rule.ExemptAlliance && membership.HasFlag(Membership.Alliance)) ||
        (rule.ExemptFreeCompany && membership.HasFlag(Membership.FreeCompany));
}
