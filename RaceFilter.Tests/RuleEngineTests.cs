using RaceFilter.Core;
using Xunit;

namespace RaceFilter.Tests;

public class RuleEngineTests
{
    private static FilterRule LalafellHideAll() => new()
    {
        Race = Race.Lalafell,
        HideModel = true,
        HideChat = true,
        MuteAudio = true,
    };

    [Fact]
    public void MatchingRace_AppliesAllRequestedEffects()
    {
        var effects = RuleEngine.Evaluate(3, 0, Membership.None, [LalafellHideAll()]);
        Assert.Equal(EffectFlags.HideModel | EffectFlags.HideChat | EffectFlags.MuteAudio, effects);
    }

    [Fact]
    public void NonMatchingRace_NoEffects()
    {
        var effects = RuleEngine.Evaluate(1, 0, Membership.None, [LalafellHideAll()]);
        Assert.Equal(EffectFlags.None, effects);
    }

    [Fact]
    public void UnknownRaceZero_NeverMatches_EvenAgainstAnyRaceRule()
    {
        var anyRace = new FilterRule { Race = null, HideModel = true };
        var effects = RuleEngine.Evaluate(0, 0, Membership.None, [anyRace]);
        Assert.Equal(EffectFlags.None, effects);
    }

    [Fact]
    public void DisabledRule_Ignored()
    {
        var rule = LalafellHideAll();
        rule.Enabled = false;
        Assert.Equal(EffectFlags.None, RuleEngine.Evaluate(3, 0, Membership.None, [rule]));
    }

    [Fact]
    public void GenderRule_MatchesOnlyThatGender()
    {
        var femaleOnly = new FilterRule { Gender = Gender.Female, HideChat = true };
        Assert.Equal(EffectFlags.HideChat, RuleEngine.Evaluate(2, 1, Membership.None, [femaleOnly]));
        Assert.Equal(EffectFlags.None, RuleEngine.Evaluate(2, 0, Membership.None, [femaleOnly]));
    }

    [Fact]
    public void ExemptFriend_SuppressesAllEffectsOfThatRule()
    {
        var effects = RuleEngine.Evaluate(3, 0, Membership.Friend, [LalafellHideAll()]);
        Assert.Equal(EffectFlags.None, effects);
    }

    [Fact]
    public void ExemptionDisabled_MembershipDoesNotProtect()
    {
        var rule = LalafellHideAll();
        rule.ExemptFriends = false;
        var effects = RuleEngine.Evaluate(3, 0, Membership.Friend, [rule]);
        Assert.Equal(EffectFlags.HideModel | EffectFlags.HideChat | EffectFlags.MuteAudio, effects);
    }

    [Fact]
    public void UnionSemantics_EffectsAccumulateAcrossRules()
    {
        var modelRule = new FilterRule { Race = Race.Lalafell, HideModel = true };
        var chatRule = new FilterRule { Gender = Gender.Female, HideChat = true };
        var effects = RuleEngine.Evaluate(3, 1, Membership.None, [modelRule, chatRule]);
        Assert.Equal(EffectFlags.HideModel | EffectFlags.HideChat, effects);
    }

    [Fact]
    public void ExemptionIsPerRule_OtherRuleStillApplies()
    {
        var exemptingRule = LalafellHideAll(); // exempts friends by default
        var strictRule = new FilterRule
        {
            Race = Race.Lalafell,
            HideModel = true,
            ExemptFriends = false,
        };
        var effects = RuleEngine.Evaluate(3, 0, Membership.Friend, [exemptingRule, strictRule]);
        Assert.Equal(EffectFlags.HideModel, effects);
    }

    [Fact]
    public void ConfigurableExemptionFlags_EachProtects()
    {
        foreach (var m in new[] { Membership.Friend, Membership.FreeCompany })
        {
            Assert.Equal(EffectFlags.None, RuleEngine.Evaluate(3, 0, m, [LalafellHideAll()]));
        }
    }

    [Fact]
    public void PartyAndAlliance_OnlyMuteApplies_NoOptOutExists()
    {
        // Grouped players must stay visible and readable — content depends on
        // click-targeting and callouts. Only MuteAudio may reach them, and no
        // rule setting can override that.
        var strictRule = LalafellHideAll();
        strictRule.ExemptFriends = false;
        strictRule.ExemptFreeCompany = false;

        Assert.Equal(EffectFlags.MuteAudio, RuleEngine.Evaluate(3, 0, Membership.Party, [strictRule]));
        Assert.Equal(EffectFlags.MuteAudio, RuleEngine.Evaluate(3, 0, Membership.Alliance, [strictRule]));
    }

    [Fact]
    public void PartyMemberWhoIsAlsoExemptFriend_FullyUntouched()
    {
        // Friend exemption (on by default) skips the rule entirely, so a party
        // member who is also a friend is not even muted.
        var effects = RuleEngine.Evaluate(3, 0, Membership.Party | Membership.Friend, [LalafellHideAll()]);
        Assert.Equal(EffectFlags.None, effects);
    }
}
