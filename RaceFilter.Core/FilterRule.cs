namespace RaceFilter.Core;

public enum Race : byte
{
    Hyur = 1,
    Elezen = 2,
    Lalafell = 3,
    Miqote = 4,
    Roegadyn = 5,
    AuRa = 6,
    Hrothgar = 7,
    Viera = 8,
}

public enum Gender : byte
{
    Male = 0,
    Female = 1,
}

[Flags]
public enum EffectFlags
{
    None = 0,
    HideModel = 1,
    HideChat = 2,
    MuteAudio = 4,
}

[Flags]
public enum Membership
{
    None = 0,
    Friend = 1,
    Party = 2,
    Alliance = 4,
    FreeCompany = 8,
}

public class FilterRule
{
    public bool Enabled { get; set; } = true;
    public Race? Race { get; set; }
    public Gender? Gender { get; set; }

    public bool HideModel { get; set; }
    public bool HideChat { get; set; }
    public bool MuteAudio { get; set; }

    public bool ExemptFriends { get; set; } = true;
    public bool ExemptParty { get; set; } = true;
    public bool ExemptAlliance { get; set; } = true;
    public bool ExemptFreeCompany { get; set; } = true;
}
