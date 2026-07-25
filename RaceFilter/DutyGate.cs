using Dalamud.Game.ClientState.Conditions;

namespace RaceFilter;

public static class DutyGate
{
    public static bool IsPaused() =>
        Services.Condition[ConditionFlag.BoundByDuty] ||
        Services.Condition[ConditionFlag.BetweenAreas] ||
        Services.Condition[ConditionFlag.WatchingCutscene] ||
        Services.Condition[ConditionFlag.DutyRecorderPlayback];
}
