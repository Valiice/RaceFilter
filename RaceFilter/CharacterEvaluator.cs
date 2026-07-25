using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using RaceFilter.Core;

namespace RaceFilter;

/// <summary>
/// Bridges game state to the pure RuleEngine: the single home for reading the local
/// player, customize data, and membership flags. All enforcement paths (visibility,
/// chat, audio) go through here so the reads exist exactly once.
/// </summary>
public static unsafe class CharacterEvaluator
{
    public static Character* LocalPlayer()
    {
        var gameObject = GameObjectManager.Instance()->Objects.IndexSorted[0].Value;
        return gameObject == null || gameObject->EntityId == 0xE0000000 ? null : (Character*)gameObject;
    }

    public static bool HasLocalPlayer() => LocalPlayer() != null;

    public static string? LocalPlayerName()
    {
        var localPlayer = LocalPlayer();
        return localPlayer == null ? null : localPlayer->GameObject.NameString;
    }

    public static (byte Race, byte Gender) RaceGender(Character* character) =>
        (character->DrawData.CustomizeData.Data[0], character->DrawData.CustomizeData.Data[1]);

    public static Membership GetMembership(Character* character, Character* localPlayer)
    {
        var membership = Membership.None;
        if (character->IsFriend) membership |= Membership.Friend;
        if (character->IsPartyMember) membership |= Membership.Party;
        if (character->IsAllianceMember) membership |= Membership.Alliance;

        // FC tags are only comparable between players of the same home world: a visitor
        // from another server can carry an identical tag for an unrelated company.
        if (localPlayer != null &&
            localPlayer->FreeCompanyTag[0] != 0 &&
            localPlayer->CurrentWorld == localPlayer->HomeWorld &&
            character->HomeWorld == localPlayer->HomeWorld &&
            character->FreeCompanyTag.SequenceEqual(localPlayer->FreeCompanyTag))
        {
            membership |= Membership.FreeCompany;
        }

        return membership;
    }

    /// <summary>Full evaluation for a character in the object table (used by audio hooks).
    /// Deliberately NOT gated on DutyGate: audio muting stays active inside duties —
    /// only model hiding and chat filtering pause there (they'd interfere with content).</summary>
    public static EffectFlags EvaluateNearby(Character* character, Configuration config)
    {
        if (!config.Enabled)
        {
            return EffectFlags.None;
        }

        var localPlayer = LocalPlayer();
        if (localPlayer == null || character == localPlayer)
        {
            return EffectFlags.None;
        }

        var (race, gender) = RaceGender(character);
        return RuleEngine.Evaluate(race, gender, GetMembership(character, localPlayer), config.Rules);
    }
}
