namespace BeyondTheWalls;

// The job (courier) keeps its appointments and journeys when the occupant changes.
public sealed class ResidentSchedule
{
    public int MorningX { get; set; } = 18;
    public int AfternoonX { get; set; } = 22;
    public int ShelterX { get; set; } = 14;
    public bool ExtraActions { get; set; }
    public bool HighResolution { get; set; }
    public int FrameWidth => HighResolution ? 80 : 16;
    public int FrameHeight => HighResolution ? 128 : 32;
    public int PortraitCount { get; set; } = 1;
    public Dictionary<string,int> Expressions { get; set; } = new();
    public string[] Chatter { get; set; } = Array.Empty<string>();

    public void Validate(int spriteWidth, int spriteHeight, int portraitWidth, int portraitHeight)
    {
        int height = FrameHeight * (ExtraActions ? 8 : 4);
        if (spriteWidth != FrameWidth * 4 || spriteHeight != height || portraitWidth != 64 || portraitHeight != 64)
            throw new InvalidDataException($"Expected a {FrameWidth * 4}x{height} sprite sheet and 64x64 portraits.");
        if (PortraitCount is < 1 or > 64 || Expressions == null
            || Expressions.Any(e => string.IsNullOrWhiteSpace(e.Key) || e.Value < 0 || e.Value >= PortraitCount)
            || Chatter == null || Chatter.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Invalid expressions or conversation keys.");
        if (new[] { MorningX,AfternoonX,ShelterX }.Any(x => x is < 14 or > 22))
            throw new InvalidDataException("Resident position outside the camp walkway (14–22).");
    }

    public int Position(int time, bool rain, int? appointment) =>
        appointment ?? (rain || time >= 1800 ? ShelterX : time < 1200 ? MorningX : AfternoonX);

    public int Expression(string key) => Expressions.GetValueOrDefault(key);

    public string Greeting(bool rain, int time, int index) =>
        rain ? "rain" : time >= 1800 ? "evening" : Chatter.Length == 0 ? "again" : Chatter[index % Chatter.Length];
}

// Four frames per row. Gesture time pauses while the player is in a menu.
public enum ResidentGesture { Rest, Wave, Letter }

public sealed class ResidentMotion
{
    private int tick;
    private ResidentGesture gesture;

    public void Begin(ResidentGesture next)
    {
        gesture = next;
        tick = 0;
    }

    public int Advance()
    {
        if (gesture != ResidentGesture.Rest)
        {
            int offset = gesture == ResidentGesture.Wave ? 20 : 28;
            int frame = tick / 10;
            if (++tick >= 80) Begin(ResidentGesture.Rest);
            return offset + (frame < 4 ? frame : 7-frame);
        }
        int t = tick;
        tick = (tick + 1) % 480;
        // Unfold the map, look down for a moment, then fold it away.
        if (t is >= 246 and < 390)
            return t switch { < 258 => 25, < 270 => 26, < 362 => 27, < 378 => 26, _ => 25 };
        return (t % 145) switch { < 55 => 16, < 110 => 17, < 134 => 16, < 139 => 18, _ => 19 };
    }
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
