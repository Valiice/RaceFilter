using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using RaceFilter.Core;
using ObjectKind = Dalamud.Game.ClientState.Objects.Enums.ObjectKind;

namespace RaceFilter;

public sealed unsafe class AudioMuter : IDisposable
{
    // Sourced from Penumbra.GameData Signatures.cs (FootStepSound); Penumbra keeps it patch-current.
    private const string FootStepSoundSignature = "E9 ?? ?? ?? ?? 49 8B CE E8 ?? ?? ?? ?? 8B F8";

    // Sourced from Penumbra.GameData Signatures.cs (ApricotListenerSoundPlayCaller): sounds
    // triggered by animations and VFX (ability effects, battle noises). The real function got
    // inlined, so the caller is hooked and the listener is dug out of its locals via the
    // offsets below (Penumbra VolatileOffsets.ApricotListenerSoundPlayCaller; patch-specific,
    // re-check on game updates).
    private const string ApricotListenerSoundPlaySignature = "4C 8B DC 56 48 81 EC ?? ?? ?? ?? F3 0F 10 89";
    private const int ApricotPlayTimeOffset = 0x254;
    private const int ApricotSomeIntermediateOffset = 0x1F8;
    private const int ApricotFlagsOffset = 0x4A8;
    private const int ApricotListenerOffset = 0x270;
    private const int ApricotFlagsBitShift = 13;
    private const int ApricotCasterVFunc = 1;

    private delegate nint LoadCharacterSoundDelegate(
        VfxContainer* self, int soundNumber, int unk2, nint gameObject, ulong autoRelease,
        int weaponDataIndex, int unk6, ulong unk7);

    private delegate void PlayFootstepDelegate(GameObject* gameObject, int id, int unk);

    private delegate nint ApricotListenerSoundPlayDelegate(nint self, nint unused, float timeOffset);

    private readonly Configuration config;
    private readonly Hook<LoadCharacterSoundDelegate>? loadCharacterSoundHook;
    private readonly Hook<PlayFootstepDelegate>? playFootstepHook;
    private readonly Hook<ApricotListenerSoundPlayDelegate>? apricotSoundHook;

    public AudioMuter(Configuration config)
    {
        this.config = config;

        // Each hook degrades independently: a stale signature or failed Enable disables
        // that one mute path (logged) instead of aborting the whole plugin load.
        this.loadCharacterSoundHook = TryInstallHook(
            "LoadCharacterSound",
            () => Services.GameInteropProvider.HookFromAddress<LoadCharacterSoundDelegate>(
                (nint)VfxContainer.MemberFunctionPointers.LoadCharacterSound,
                this.LoadCharacterSoundDetour));

        this.playFootstepHook = TryInstallHook(
            "PlayFootstep",
            () => Services.GameInteropProvider.HookFromSignature<PlayFootstepDelegate>(
                FootStepSoundSignature,
                this.PlayFootstepDetour));

        this.apricotSoundHook = TryInstallHook(
            "ApricotListenerSoundPlay",
            () => Services.GameInteropProvider.HookFromSignature<ApricotListenerSoundPlayDelegate>(
                ApricotListenerSoundPlaySignature,
                this.ApricotSoundDetour));
    }

    public void Dispose()
    {
        this.loadCharacterSoundHook?.Dispose();
        this.playFootstepHook?.Dispose();
        this.apricotSoundHook?.Dispose();
    }

    private static Hook<T>? TryInstallHook<T>(string name, Func<Hook<T>> create) where T : Delegate
    {
        Hook<T>? hook = null;
        try
        {
            hook = create();
            hook.Enable();
            return hook;
        }
        catch (Exception e)
        {
            hook?.Dispose();
            Services.Log.Error(e, $"Failed to install {name} hook; that mute path is disabled until next plugin load");
            return null;
        }
    }

    private nint LoadCharacterSoundDetour(
        VfxContainer* self, int soundNumber, int unk2, nint gameObject, ulong autoRelease,
        int weaponDataIndex, int unk6, ulong unk7)
    {
        try
        {
            var owner = self->OwnerObject;
            if (owner != null && ShouldMute((GameObject*)owner, this.config))
            {
                return 0;
            }
        }
        catch (Exception e)
        {
            Services.Log.Error(e, "LoadCharacterSound detour failed; passing through");
        }

        return this.loadCharacterSoundHook!.OriginalDisposeSafe(
            self, soundNumber, unk2, gameObject, autoRelease, weaponDataIndex, unk6, unk7);
    }

    private void PlayFootstepDetour(GameObject* gameObject, int id, int unk)
    {
        try
        {
            if (gameObject != null && ShouldMute(gameObject, this.config))
            {
                return;
            }
        }
        catch (Exception e)
        {
            Services.Log.Error(e, "PlayFootstep detour failed; passing through");
        }

        this.playFootstepHook!.OriginalDisposeSafe(gameObject, id, unk);
    }

    private nint ApricotSoundDetour(nint self, nint unused, float timeOffset)
    {
        try
        {
            var owner = ResolveApricotCaster(self);
            if (owner != null && ShouldMute(owner, this.config))
            {
                // The function itself bails out early (before playing anything) when its
                // sanity checks fail; returning 0 without calling it mimics that path.
                return 0;
            }
        }
        catch (Exception e)
        {
            Services.Log.Error(e, "ApricotListenerSoundPlay detour failed; passing through");
        }

        return this.apricotSoundHook!.OriginalDisposeSafe(self, unused, timeOffset);
    }

    /// <summary>
    /// Walks the inlined caller's state exactly like Penumbra's ApricotListenerSoundPlayCaller
    /// detour: guard checks first (mirroring the game's own short-circuits), then the caster via
    /// the listener's vfunc, falling back to matching the listener's draw object against the
    /// object table. Null whenever anything is unidentifiable, so unknown sounds always play.
    /// </summary>
    private static GameObject* ResolveApricotCaster(nint self)
    {
        if (self == 0)
        {
            return null;
        }

        if (*(float*)(self + ApricotPlayTimeOffset) < 0)
        {
            return null;
        }

        var intermediate = *(nint*)(self + ApricotSomeIntermediateOffset);
        if (intermediate == 0 || ((*(ushort*)(intermediate + ApricotFlagsOffset) >> ApricotFlagsBitShift) & 1) == 0)
        {
            return null;
        }

        var listener = *(nint*)(intermediate + ApricotListenerOffset);
        if (listener == 0)
        {
            return null;
        }

        var caster = (*(delegate* unmanaged<nint, GameObject*>**)listener)[ApricotCasterVFunc](listener);
        if (caster != null)
        {
            return caster;
        }

        // VfxListenner case: its first member is the draw object; find who owns it. For other
        // listener types this reads garbage, but an object-table pointer comparison against
        // garbage simply finds nothing.
        var drawObject = ((nint*)listener)[1];
        if (drawObject == 0)
        {
            return null;
        }

        for (var i = 0; i != 200; ++i)
        {
            var gameObject = GameObjectManager.Instance()->Objects.IndexSorted[i].Value;
            if (gameObject != null && (nint)gameObject->DrawObject == drawObject)
            {
                return gameObject;
            }
        }

        return null;
    }

    private static bool ShouldMute(GameObject* gameObject, Configuration config)
    {
        if (!gameObject->IsCharacter() || (ObjectKind)gameObject->ObjectKind != ObjectKind.Pc)
        {
            return false;
        }

        return CharacterEvaluator.EvaluateNearby((Character*)gameObject, config)
            .HasFlag(EffectFlags.MuteAudio);
    }
}
