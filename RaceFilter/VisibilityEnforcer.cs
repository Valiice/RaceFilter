using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using RaceFilter.Core;
using ObjectKind = Dalamud.Game.ClientState.Objects.Enums.ObjectKind;

namespace RaceFilter;

public sealed unsafe class VisibilityEnforcer : IDisposable
{
    private const VisibilityFlags Invisible = VisibilityFlags.Model | VisibilityFlags.Nameplate;

    private readonly Configuration config;
    private readonly RaceCache cache;
    private readonly HashSet<uint> hiddenEntityIds = [];
    private readonly HashSet<uint> seenThisFrame = [];
    private bool showAllRequested;

    public VisibilityEnforcer(Configuration config, RaceCache cache)
    {
        this.config = config;
        this.cache = cache;
        Services.Framework.Update += this.OnUpdate;
    }

    /// <summary>Un-hide everyone on the next frame, then re-evaluate. Call after config changes.</summary>
    public void RequestShowAll() => this.showAllRequested = true;

    public void Dispose()
    {
        Services.Framework.Update -= this.OnUpdate;
        this.ShowAll();
    }

    private void OnUpdate(IFramework framework)
    {
        var localPlayer = CharacterEvaluator.LocalPlayer();
        if (localPlayer == null)
        {
            return;
        }

        if (this.showAllRequested)
        {
            this.showAllRequested = false;
            this.ShowAll();
        }

        // The pause check must sit ABOVE the nameplate guard: cutscenes hide the NamePlate
        // addon, and the cutscene/duty pause has to be able to un-hide players regardless.
        if (!this.config.Enabled || DutyGate.IsPaused())
        {
            if (this.hiddenEntityIds.Count > 0)
            {
                this.ShowAll();
            }

            return;
        }

        // Guard set ported from VisibilityPlugin's FrameworkHandler.Update().
        // GetAddonByName returns the AtkUnitBasePtr wrapper on this Dalamud version, not a raw
        // pointer/nint, so the null and visibility checks go through its properties instead of
        // casting to AtkUnitBase* (CS0030: no conversion from AtkUnitBasePtr to AtkUnitBase*).
        var namePlateWidget = Services.GameGui.GetAddonByName("NamePlate");
        if (namePlateWidget.IsNull ||
            (!namePlateWidget.IsVisible && !Services.Condition[ConditionFlag.Performing]))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        this.seenThisFrame.Clear();

        for (var i = 1; i != 200; ++i)
        {
            var gameObject = GameObjectManager.Instance()->Objects.IndexSorted[i].Value;
            if (gameObject == null || gameObject == (GameObject*)localPlayer || !gameObject->IsCharacter()) continue;
            if ((ObjectKind)gameObject->ObjectKind != ObjectKind.Pc) continue;

            var character = (Character*)gameObject;
            var (race, gender) = CharacterEvaluator.RaceGender(character);
            var entityId = gameObject->EntityId;
            this.seenThisFrame.Add(entityId);

            if (race != 0)
            {
                this.cache.Record(gameObject->NameString, character->HomeWorld, race, gender, now);
            }

            var effects = RuleEngine.Evaluate(
                race, gender, CharacterEvaluator.GetMembership(character, localPlayer), this.config.Rules);

            if (effects.HasFlag(EffectFlags.HideModel))
            {
                gameObject->RenderFlags |= Invisible;
                this.hiddenEntityIds.Add(entityId);
            }
            else if (this.hiddenEntityIds.Remove(entityId))
            {
                gameObject->RenderFlags &= ~Invisible;
            }
        }

        // Forget despawned objects so stale ids never match recycled entity ids.
        this.hiddenEntityIds.IntersectWith(this.seenThisFrame);
    }

    private void ShowAll()
    {
        for (var i = 1; i != 200; ++i)
        {
            var gameObject = GameObjectManager.Instance()->Objects.IndexSorted[i].Value;
            if (gameObject == null) continue;
            if (this.hiddenEntityIds.Contains(gameObject->EntityId))
            {
                gameObject->RenderFlags &= ~Invisible;
            }
        }

        this.hiddenEntityIds.Clear();
    }
}
