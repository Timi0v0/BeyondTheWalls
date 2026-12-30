namespace BeyondTheWalls;

public enum GatheringStatus { Locked, Away, Busy, Closed, Ready, Complete }

// The host is a role in the script. Save the person who actually attended.
public sealed partial class Gathering
{
    public const string Host = "host";
    public const string Narration = "note";
    public static readonly int[] GuestPositions = { 16,20,14,22,12 };
    public string Id { get; set; } = "";
    public string Requires { get; set; } = "";
    public string? RequiresEpisode { get; set; }
    public string? AfterScene { get; set; }
    public int? ParcelLine { get; set; }
    public bool PostsNotice { get; set; }
    public string[] Guests { get; set; } = Array.Empty<string>();
    public string[] Lines { get; set; } = Array.Empty<string>();
    public Dictionary<string,string> Choices { get; set; } = new();
    public string Key(string part) => $"fire.{Id}.{part}";

    public bool WaitingOvernight(Progress farm,int day) => AfterScene!=null
        && farm.Memories.TryGetValue(AfterScene,out var prior) && day<=prior.Day;

    public string LinePart(Progress farm,int index)
    {
        string part=$"line.{index}";
        if (ParcelLine==index && RequiresTable!=null && farm.Memories.GetValueOrDefault(RequiresTable)?.Parcel is EpisodeRecord parcel)
            return part+"."+parcel.Choice;
        return part;
    }

    public static void Validate(Gathering[] scripts, Guest[] guests, Supply[] jobs, Func<string,bool> translated)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var script in scripts)
        {
            if (string.IsNullOrWhiteSpace(script.Id) || !ids.Add(script.Id)
                || (script.RequiresEpisode == null ? !jobs.Any(j => j.Id == script.Requires)
                    : string.IsNullOrWhiteSpace(script.RequiresEpisode) || script.RequiresEpisode.Contains('/') || script.Requires != "")
                || script.Guests is not { Length: >= 2 } || script.Guests.Length > GuestPositions.Length
                || script.Guests.Distinct().Count() != script.Guests.Length
                || script.Guests.Any(id => id is Host or Narration || !guests.Any(g => g.Id == id)))
                throw new InvalidDataException("Invalid gathering or cast: " + script.Id);
            var cast = script.Guests.Append(Host).ToHashSet();
            var actors = guests.Where(g => script.Guests.Contains(g.Id)).ToArray();
            if (actors.Max(g => g.Start) >= actors.Min(g => g.End)
                || actors.Select(g => g.Actor ?? g.Id).Append(Progress.Courier).Distinct().Count() != script.Guests.Length+1
                || script.Lines == null || !cast.SetEquals(script.Lines.Where(role => role != Narration))
                || script.Choices is not { Count: >= 1 and <= 3 }
                || script.Choices.Any(c => string.IsNullOrWhiteSpace(c.Key)
                    || c.Key.Equals("Later",StringComparison.OrdinalIgnoreCase) || !cast.Contains(c.Value)))
                throw new InvalidDataException("Invalid gathering dialogue or hours: " + script.Id);
            if (script.AfterScene!=null && (script.AfterScene==script.Id || !ids.Any(id=>id==script.AfterScene)))
                throw new InvalidDataException("Prerequisite must be an earlier scene in this pack.");
            if (script.ParcelLine is int line && (script.RequiresTable==null || line<0 || line>=script.Lines.Length))
                throw new InvalidDataException("Invalid parcel response.");
            var keys = new[] { "title","invite","question" }.Concat(script.Lines.Select((_,i) => $"line.{i}"))
                .Concat(script.Choices.Keys.SelectMany(c => new[] { c+".option", c+".reply", c+".memory" }));
            if (script.AfterScene!=null) keys=keys.Append("tomorrow");
            if (script.ParcelLine is int index) keys=keys.Concat(new[] { $"line.{index}.soup",$"line.{index}.bread" });
            if (script.PostsNotice) keys=keys.Concat(script.Choices.Keys.SelectMany(c=>
                new[] { c+".board",c+".detail",c+".hint" }));
            if (script.SeaGuests==null || script.HasSea && (script.RequiresEpisode==null || script.SeaGuests.Length!=2
                || script.SeaGuests.Distinct().Count()!=2 || script.SeaGuests.Except(script.Guests).Any()))
                throw new InvalidDataException("Invalid seaside companions.");
            if (script.HasSea) keys=keys.Concat(FirstSea.Parts.Select(p=>"sea."+p));
            if (script.DeliveryCast==null || script.DeliveryCast.Length!=0 && (!script.HasDelivery
                || !script.PostsNotice || script.DeliveryCast.Distinct().Count()!=3
                || script.DeliveryCast.Except(script.Guests).Any()))
                throw new InvalidDataException("Invalid delivery crew.");
            if (script.HasDelivery) keys=keys.Concat(Delivery.Parts.Select(p=>"delivery."+p));
            if (script.HasShelf)
            {
                if (script.DinnerAt==0) throw new InvalidDataException("Shelf requires a dinner.");
                keys = keys.Concat(BowlShelf.Parts.Select(p=>"shelf."+p));
            }
            if (script.HasTable)
            {
                if (!script.HasShelf) throw new InvalidDataException("Six chairs requires a cupboard scene.");
                keys = keys.Concat(SixChairs.Parts.Select(p=>"table."+p));
            }
            if (script.DinnerAt != 0)
            {
                if (script.Guests.Length != 2 || script.DinnerAt < actors.Max(g=>g.Start)
                    || script.DinnerAt >= actors.Min(g=>g.End) || script.DinnerAt%10 != 0 || script.DinnerAt%100 >= 60)
                    throw new InvalidDataException("Invalid dinner time or cast.");
                keys = keys.Concat(SharedDinner.Parts.Select(p=>"dinner."+p));
            }
            foreach (var key in keys.Select(script.Key))
                if (!translated(key)) throw new InvalidDataException("Missing text: " + key);
        }
    }

    public GatheringStatus Status(VisitCalendar calendar, Guest[] guests, string host, int day, int time, bool festival)
    {
        var farm = calendar.Farm;
        if (farm.Memories.ContainsKey(Id)) return GatheringStatus.Complete;
        if (!farm.CanWrite() || !farm.CampEstablished || !farm.HasMet(host)
            || AfterScene!=null && !farm.Memories.ContainsKey(AfterScene)
            || RequiresTable!=null && farm.Memories.GetValueOrDefault(RequiresTable)?.Parcel==null
            || (RequiresEpisode != null ? !farm.Episodes.ContainsKey(host+"/"+RequiresEpisode)
                : farm.Requests.GetValueOrDefault(Requires) != Stage.Complete)
            || guests.Any(g => Guests.Contains(g.Id) && g.UnlockScene != Id && !g.Unlocked(farm)))
            return GatheringStatus.Locked;
        if (WaitingOvernight(farm,day)) return GatheringStatus.Closed;
        return Availability(calendar,guests,host,day,time,festival);
    }

    private GatheringStatus Availability(VisitCalendar calendar,Guest[] guests,string host,int day,int time,bool festival)
    {
        var farm = calendar.Farm;
        if (!farm.CanWrite()) return GatheringStatus.Locked;
        if (!farm.Present(Progress.Courier,day) || !farm.Present(host,day)
            || guests.Any(g => Guests.Contains(g.Id) && !calendar.Present(g,day))) return GatheringStatus.Away;
        if (festival || calendar.On(day) != null) return GatheringStatus.Busy;
        return guests.Any(g => Guests.Contains(g.Id) && !g.Present(time)) ? GatheringStatus.Closed : GatheringStatus.Ready;
    }

    public bool Complete(VisitCalendar calendar, Guest[] guests, string host, int day, int time, bool festival, string choice, string name)
    {
        if (!Choices.TryGetValue(choice,out var role)
            || Status(calendar,guests,host,day,time,festival) != GatheringStatus.Ready) return false;
        var farm = calendar.Farm;
        string Person(string key) => key == Host ? host : "guest." + key;
        var cast = Guests.Append(Host).Select(Person).ToArray();
        var memory = new SharedMemory { Day = day, Choice = choice, Participants = cast, Trusted = Person(role), Name = name };
        if (!memory.Valid() || !farm.Memories.TryAdd(Id,memory)) return false;
        foreach (string actor in cast) farm.MeetResident(actor,day);
        return true;
    }
}

public sealed class SharedMemory
{
    public SeaVisit? Sea { get; set; }
    public Delivery? Delivery { get; set; }
    public EpisodeRecord? Parcel { get; set; }
    public int? ShelfDay { get; set; }
    public SharedDinner? Dinner { get; set; }
    public int Day { get; set; } = -1;
    public string Choice { get; set; } = "";
    public string[] Participants { get; set; } = Array.Empty<string>();
    public string Trusted { get; set; } = "";
    public string Name { get; set; } = "";

    public bool Valid() => Day >= 0 && !string.IsNullOrWhiteSpace(Choice) && !string.IsNullOrWhiteSpace(Name)
        && Participants is { Length: >= 3 } && Participants.Length <= Gathering.GuestPositions.Length+1
        && Participants.Distinct().Count() == Participants.Length && (Dinner == null || Dinner.Valid(Day))
        && (ShelfDay == null || ShelfDay > Dinner?.Day)
        && (Parcel == null || Parcel.Day > ShelfDay && Parcel.Choice is "soup" or "bread")
        && (Sea == null || Sea.Valid(Day))
        && (Delivery == null || Delivery.Valid(Day))
        && !Participants.Any(string.IsNullOrWhiteSpace) && Participants.Contains(Trusted);
}

public sealed partial class Progress
{
    public Dictionary<string,SharedMemory> Memories { get; set; } = new();
    // Derive trust from completed choices so replaying or loading can't grant points twice.
    public int Trust(string id) => Memories.Values.Count(m => m.Trusted == id);
}
