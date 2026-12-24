namespace BeyondTheWalls;

// The job (courier) keeps its appointments and journeys when the occupant changes.
public sealed class ResidentSchedule
{
    public int MorningX { get; set; } = 18;
    public int AfternoonX { get; set; } = 22;
    public int ShelterX { get; set; } = 14;

    public void Validate(int spriteWidth, int spriteHeight, int portraitWidth, int portraitHeight)
    {
        if (spriteWidth != 64 || spriteHeight != 128 || portraitWidth != 64 || portraitHeight != 64)
            throw new InvalidDataException("Expected a 64x128 walking sheet and a 64x64 portrait.");
        if (new[] { MorningX,AfternoonX,ShelterX }.Any(x => x is < 14 or > 22))
            throw new InvalidDataException("Resident position outside the camp walkway (14–22).");
    }

    public int Position(int time, bool rain, int? appointment) =>
        appointment ?? (rain || time >= 1800 ? ShelterX : time < 1200 ? MorningX : AfternoonX);
}

public sealed partial class Progress
{
    // An absent entry is distinct from a meeting on day zero.
    public Dictionary<string,int> FirstMeetings { get; set; } = new();

    public bool HasMet(string id) => id == Courier ? CampEstablished : FirstMeetings.ContainsKey(id);

    public void MeetResident(string id, int today)
    {
        if (!CanWrite() || HasMet(id)) return;
        FirstMeetings.TryAdd(id,today);
        Meet();
    }
}
