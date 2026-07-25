using Dalamud.Game.Chat;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using RaceFilter.Core;

namespace RaceFilter;

public sealed class ChatFilter : IDisposable
{
    private readonly Configuration config;
    private readonly RaceCache cache;

    public ChatFilter(Configuration config, RaceCache cache)
    {
        this.config = config;
        this.cache = cache;
        Services.ChatGui.ChatMessage += this.OnChatMessage;
    }

    public void Dispose()
    {
        Services.ChatGui.ChatMessage -= this.OnChatMessage;
    }

    private void OnChatMessage(IHandleableChatMessage message)
    {
        if (!this.config.Enabled || message.IsHandled || DutyGate.IsPaused())
        {
            return;
        }

        if (!CharacterEvaluator.HasLocalPlayer())
        {
            return; // zone-in/login frames: no membership context, so exemptions can't be honored — fail open
        }

        // Sender extraction as in VisibilityPlugin's ChatHandler: emotes carry the
        // sender inside the message body instead of the sender field.
        var senderPayload = message.Sender.Payloads.FirstOrDefault(x => x is PlayerPayload) as PlayerPayload;
        var isEmoteType = message.LogKind is XivChatType.CustomEmote or XivChatType.StandardEmote;
        if (isEmoteType)
        {
            // When the local player authored the emote ("You hug Lala Bad.") the sender renders
            // as plain text and the body's first payload is the TARGET, not the sender — those
            // lines must never be filtered.
            var ownName = CharacterEvaluator.LocalPlayerName();
            if (senderPayload is null && ownName is not null && message.Sender.TextValue.Contains(ownName))
            {
                return;
            }

            senderPayload = message.Message.Payloads.FirstOrDefault(x => x is PlayerPayload) as PlayerPayload ?? senderPayload;
        }

        if (senderPayload is null)
        {
            return; // own messages / system lines always pass through
        }

        var name = senderPayload.PlayerName;
        var worldId = senderPayload.World.RowId;

        byte race;
        byte gender;
        Membership membership;

        var nearby = this.FindNearby(name, worldId);
        if (nearby is not null)
        {
            (race, gender) = NearbyRaceGender(nearby);
            membership = NearbyMembership(nearby);
        }
        else
        {
            if (!this.cache.TryGet(name, worldId, out race, out gender))
            {
                return; // never seen them: no race data, pass through
            }

            membership = RemoteMembership(name, worldId, message.LogKind);
        }

        var effects = RuleEngine.Evaluate(race, gender, membership, this.config.Rules);
        if (effects.HasFlag(EffectFlags.HideChat))
        {
            message.PreventOriginal();
        }
    }

    private unsafe IPlayerCharacter? FindNearby(string name, uint worldId)
    {
        var localPlayer = (nint)CharacterEvaluator.LocalPlayer();
        return Services.ObjectTable.OfType<IPlayerCharacter>()
            .FirstOrDefault(pc => pc.Address != localPlayer && pc.HomeWorld.RowId == worldId && pc.Name.TextValue == name);
    }

    private static unsafe (byte Race, byte Gender) NearbyRaceGender(IPlayerCharacter pc) =>
        CharacterEvaluator.RaceGender((FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)pc.Address);

    private static unsafe Membership NearbyMembership(IPlayerCharacter pc)
    {
        var localPlayer = CharacterEvaluator.LocalPlayer();
        return localPlayer == null
            ? Membership.None
            : CharacterEvaluator.GetMembership(
                (FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)pc.Address, localPlayer);
    }

    // For senders not in the object table: friendship via the friend-list info proxy;
    // party/alliance inferred from the channel the message arrived on.
    private static unsafe Membership RemoteMembership(string name, uint worldId, XivChatType chatType)
    {
        var membership = Membership.None;

        var friendList = InfoProxyFriendList.Instance();
        if (friendList != null)
        {
            foreach (ref readonly var friend in ((InfoProxyCommonList*)friendList)->CharDataSpan)
            {
                if (friend.HomeWorld == worldId && friend.NameString == name)
                {
                    membership |= Membership.Friend;
                    break;
                }
            }
        }

        if (chatType is XivChatType.Party or XivChatType.CrossParty)
        {
            membership |= Membership.Party;
        }

        if (chatType is XivChatType.Alliance)
        {
            membership |= Membership.Alliance;
        }

        if (chatType is XivChatType.FreeCompany)
        {
            membership |= Membership.FreeCompany;
        }

        foreach (var member in Services.PartyList)
        {
            if (member.Name.TextValue == name && member.World.RowId == worldId)
            {
                membership |= Membership.Party;
                break;
            }
        }

        return membership;
    }
}
