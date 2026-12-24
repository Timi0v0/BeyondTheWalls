namespace BeyondTheWalls;

// One courier errand per optional content pack. Narrative and IDs belong to the pack.
public sealed class StoryDefinition
{
    public string Route { get; set; } = "";
    public string? OutsideRoute { get; set; }
    public bool CanGoOutside(Progress farm) => OutsideRoute != null && farm.Crossing == CrossingState.Open;
    public IEnumerable<string> Letters() => OutsideRoute == null ? new[] { "report", "personal", "followup" }
        : new[] { "report", "personal", "followup", "ledger", "evacuated" };
    public int Nights { get; set; }
    public Cargo[] Supplies { get; set; } = Array.Empty<Cargo>();
    public Guest Appointment { get; set; } = new();
    public string LetterChoice { get; set; } = "";
    public string BasketChoice { get; set; } = "";
    public Cargo Gift { get; set; } = new("",0);

    public void Validate(string owner)
    {
        if (string.IsNullOrWhiteSpace(Route) || Nights is < 1 or > 112
            || OutsideRoute != null && (string.IsNullOrWhiteSpace(OutsideRoute) || OutsideRoute == Route)
            || Supplies is not { Length: > 0 } || Supplies.Any(c => c?.Valid() != true)
            || Supplies.DistinctBy(c => c.ItemId).Count() != Supplies.Length
            || Gift?.Valid() != true || string.IsNullOrWhiteSpace(LetterChoice)
            || string.IsNullOrWhiteSpace(BasketChoice) || LetterChoice == BasketChoice
            || Appointment == null || string.IsNullOrWhiteSpace(Appointment.Id))
            throw new InvalidDataException("Invalid story definition.");
        Appointment.Id = "addon." + owner + "." + Appointment.Id;
        Appointment.Sprite = "visitor";
        Appointment.Actor = Progress.Courier;
        Guest.Validate(new[] { Appointment });
    }
}

public enum StoryStage { Available = 0, Preparing = 1, Away = 2, AwaitingReply = 3, Complete = 4 }

public sealed class StoryProgress
{
    public const int CurrentVersion = 2;
    public int Version { get; set; } = CurrentVersion;
    public StoryStage Stage { get; set; }
    public Expedition? Trip { get; set; }
    public bool UsedCrossing { get; set; }
    public string? Reply { get; set; }
    public int? Decided { get; set; }
    public bool FollowupSent { get; set; }
    public int? GiftYear { get; set; }

    public bool Accept(StoryDefinition story, VisitCalendar calendar, int day)
    {
        if (Version != CurrentVersion || Stage != StoryStage.Available || !calendar.Book(story.Appointment,day)) return false;
        Stage = StoryStage.Preparing;
        return true;
    }

    public void Resume(StoryDefinition story, VisitCalendar calendar, int day)
    {
        if (Version == CurrentVersion && Stage == StoryStage.Preparing && calendar.Date(story.Appointment) == null)
            calendar.Book(story.Appointment, day);
    }

    public bool Depart(StoryDefinition story, VisitCalendar calendar, int day, int time,
        IEnumerable<Stock> stock, Action<int,int> remove, bool outside = false)
    {
        var farm = calendar.Farm;
        if (!farm.CanWrite() || Version != CurrentVersion || Stage != StoryStage.Preparing || calendar.On(day) != story.Appointment
            || !calendar.Present(story.Appointment,day) || outside && !story.CanGoOutside(farm)
            || !story.Appointment.Present(time)) return false;
        Trip = Expedition.Start(outside ? story.OutsideRoute! : story.Route,story.Supplies,day,story.Nights,stock,remove);
        if (Trip == null) return false;
        UsedCrossing = outside;
        Stage = StoryStage.Away;
        calendar.Finish(story.Appointment,day);
        farm.Travel(Progress.Courier,Trip.Due);
        calendar.BeginDay(day);
        return true;
    }

    // TotalDays is zero-based, with 112 days per year and 28 per season.
    public void Advance(StoryDefinition story, Progress farm, int day, Action<string> deliver)
    {
        if (Version != CurrentVersion || !farm.CanWrite()) return;
        if (Stage == StoryStage.Away && Trip is { } trip && day >= trip.Due)
        {
            bool diverted = UsedCrossing && farm.ClosureDays.Any(d => d >= trip.Departed && d < trip.Due);
            string report = !UsedCrossing ? "report" : diverted ? "evacuated" : "ledger";
            if (!trip.Return(day,report,deliver)) return;
            deliver("personal");
            Stage = StoryStage.AwaitingReply;
        }
        if (Stage == StoryStage.Complete && Reply == story.LetterChoice && !FollowupSent
            && day/112 > Decided/112)
        {
            deliver("followup");
            FollowupSent = true;
        }
    }

    public bool Decide(StoryDefinition story, string choice, int day, bool read)
    {
        if (Version != CurrentVersion || Stage != StoryStage.AwaitingReply || !read
            || choice != story.LetterChoice && choice != story.BasketChoice) return false;
        Reply = choice;
        Decided = day;
        Stage = StoryStage.Complete;
        return true;
    }

    public bool HasBasket(StoryDefinition story, int day) => Version == CurrentVersion && Stage == StoryStage.Complete
        && Reply == story.BasketChoice && day % 112 < 28 && day >= Decided;

    public bool Collect(StoryDefinition story, int day, Func<Cargo,bool> give)
    {
        if (!HasBasket(story,day) || GiftYear >= day/112 || !give(story.Gift)) return false;
        GiftYear = day/112;
        return true;
    }
}
