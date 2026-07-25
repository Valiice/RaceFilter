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

    private delegate nint LoadCharacterSoundDelegate(
        VfxContainer* self, int soundNumber, int unk2, nint gameObject, ulong autoRelease,
        int weaponDataIndex, int unk6, ulong unk7);

    private delegate void PlayFootstepDelegate(GameObject* gameObject, int id, int unk);

    private readonly Configuration config;
    private readonly Hook<LoadCharacterSoundDelegate>? loadCharacterSoundHook;
    private readonly Hook<PlayFootstepDelegate>? playFootstepHook;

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
    }

    public void Dispose()
    {
        this.loadCharacterSoundHook?.Dispose();
        this.playFootstepHook?.Dispose();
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
