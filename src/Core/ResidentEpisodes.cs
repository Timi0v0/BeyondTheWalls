namespace BeyondTheWalls;

// Each scene belongs to a content pack. Its stable id is independent of first meetings and group events.
public sealed class ResidentEpisode
{
    public string Id { get; set; } = "";
    public string[] Opening { get; set; } = Array.Empty<string>();
    public Dictionary<string,string[]> Branches { get; set; } = new();
    public string[] Ending { get; set; } = Array.Empty<string>();
    public string? RecallAt { get; set; }
    public bool ShowMap { get; set; }

    public string Key(string part) => $"episode.{Id}.{part}";
    public string RecordKey(string owner) => owner + "/" + Id;

    public void Validate(ResidentSchedule schedule, Func<string,bool> translated)
    {
        if (string.IsNullOrWhiteSpace(Id) || Id.Contains('/') || Opening is not { Length: > 0 }
            || Ending is not { Length: > 0 } || ShowMap && !schedule.ExtraActions
            || RecallAt != null && !schedule.Chatter.Contains(RecallAt)
            || Branches is not { Count: >= 2 and <= 3 }
            || Branches.Any(b => string.IsNullOrWhiteSpace(b.Key) || b.Key == "Later" || b.Value is not { Length: > 0 }))
            throw new InvalidDataException("Invalid resident episode.");
        var keys = new[] { "hint","invite","start","regular","question" }
            .Concat(Opening).Concat(Ending).Concat(Branches.Values.SelectMany(lines => lines))
            .Concat(Branches.Keys.Select(choice => choice + ".option"));
        if (RecallAt != null) keys = keys.Concat(Branches.Keys.Select(choice => choice + ".recall"));
        foreach (var part in keys)
            if (string.IsNullOrWhiteSpace(part) || !translated(Key(part)))
                throw new InvalidDataException("Missing episode text: "+Key(part));
    }

    public bool Available(Progress farm, string owner, int day) =>
        farm.CanWrite() && farm.HasMet(owner) && farm.Present(Progress.Courier,day)
        && farm.Present(owner,day) && !farm.Episodes.ContainsKey(RecordKey(owner));

    public bool Finish(Progress farm, string owner, int day, string choice) =>
        Available(farm,owner,day) && Branches.ContainsKey(choice)
        && farm.Episodes.TryAdd(RecordKey(owner),new EpisodeRecord { Day = day, Choice = choice });

    public string Recall(Progress farm, string owner, string line) =>
        line == RecallAt && farm.Episodes.TryGetValue(RecordKey(owner),out var entry)
            && Branches.ContainsKey(entry.Choice) ? Key(entry.Choice+".recall") : line;
}

public sealed class EpisodeRecord
{
    public int Day { get; set; } = -1;
    public string Choice { get; set; } = "";
}

public sealed partial class Progress
{
    public Dictionary<string,EpisodeRecord> Episodes { get; set; } = new();
}
