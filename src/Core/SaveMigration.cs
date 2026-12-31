namespace BeyondTheWalls;

/// <summary>Upgrade only a validated, freshly deserialized record. No inventory or mail side effects.</summary>
public static class SaveMigration
{
    public static void RequireFields(IEnumerable<string> keys, params string[] required)
    {
        var missing = required.Except(keys,StringComparer.OrdinalIgnoreCase).ToArray();
        if (missing.Length != 0)
            throw new InvalidDataException("Missing saved fields: "+string.Join(", ",missing));
    }

    private static bool ValidTrip(Expedition? trip) =>
        trip != null && !string.IsNullOrWhiteSpace(trip.RouteId)
        && trip.Departed >= 0 && trip.Due > trip.Departed
        && trip.Supplies is { Length: > 0 } && trip.Supplies.All(c => c?.Valid() == true)
        && (trip.Settled == null ? trip.Result == null
            : trip.Settled >= trip.Due && !string.IsNullOrWhiteSpace(trip.Result));

    public static bool Upgrade(Progress farm, Action backup)
    {
        if (farm.Version is not (1 or Progress.CurrentVersion))
            throw new InvalidDataException($"Unsupported farm data version {farm.Version}.");
        if (farm.Requests == null || farm.Requests.Any(r => string.IsNullOrWhiteSpace(r.Key) || !Enum.IsDefined(r.Value))
            || farm.FirstMeetings == null || farm.FirstMeetings.Any(m => string.IsNullOrWhiteSpace(m.Key) || m.Value < 0)
            || farm.Episodes == null || farm.Episodes.Any(e => string.IsNullOrWhiteSpace(e.Key) || e.Value == null
                || e.Value.Day < 0 || string.IsNullOrWhiteSpace(e.Value.Choice))
            || farm.Memories == null || farm.Memories.Any(m => string.IsNullOrWhiteSpace(m.Key) || m.Value?.Valid() != true)
            || farm.Visits == null || farm.Visits.Values.Any(d => d < 0)
            || farm.TrailVisits == null || farm.TrailVisits.Any(p=>string.IsNullOrWhiteSpace(p.Key) || p.Value<0)
            || farm.TrailInspections==null || farm.TrailInspections.Any(string.IsNullOrWhiteSpace)
            || farm.Expeditions == null || farm.Expeditions.Any(t => !ValidTrip(t.Value) || t.Key != t.Value.RouteId)
            || farm.Expeditions.Values.Count(t => t.Settled == null) > 1
            || farm.LetterArchive == null || farm.LetterArchive.Values.Any(string.IsNullOrWhiteSpace)
            || farm.KitchenDonations == null || farm.KitchenDonations.Values.Any(q => q < 0)
            || farm.KitchenOpens < 0 || farm.LastSoup < 0 || farm.LastSoup != null && farm.KitchenOpens == null
            || farm.AwayUntil == null || farm.AwayUntil.Values.Any(d => d < 0)
            || farm.ClosureDays == null || farm.ClosureDays.Any(d => d < 0) || !Enum.IsDefined(farm.Crossing)
            || farm.ReopensOn < 0 || farm.ReopensOn != null && farm.Crossing != CrossingState.Sealed)
            throw new InvalidDataException("Invalid camp progress. Original record retained.");
        if (farm.Version == Progress.CurrentVersion) return false;

        // v0.1–v0.3.1 shared format 1. Omitted collections use their empty initializers.
        // Stage IDs retain their meaning, including Sent while the reply is in transit.
        backup();
        farm.Version = Progress.CurrentVersion;
        return true;
    }

    public static bool Upgrade(StoryProgress saved, StoryDefinition story, Action backup)
    {
        if (saved.Version is not (1 or StoryProgress.CurrentVersion))
            throw new InvalidDataException($"Unsupported story data version {saved.Version}.");
        bool complete = saved.Stage == StoryStage.Complete;
        bool departed = saved.Stage is StoryStage.Away or StoryStage.AwaitingReply or StoryStage.Complete;
        bool outside = saved.Trip != null && saved.Trip.RouteId == story.OutsideRoute;
        if (!Enum.IsDefined(saved.Stage) || departed != (saved.Trip != null)
            || saved.Trip is { } trip && (!ValidTrip(trip) || !outside && trip.RouteId != story.Route
                || (trip.Settled == null) != (saved.Stage == StoryStage.Away))
            || saved.UsedCrossing && !outside
            || saved.Version == StoryProgress.CurrentVersion && saved.UsedCrossing != outside
            || complete != (saved.Reply != null) || complete != saved.Decided.HasValue
            || complete && (saved.Decided < saved.Trip!.Settled
                || saved.Reply != story.LetterChoice && saved.Reply != story.BasketChoice)
            || saved.FollowupSent && saved.Reply != story.LetterChoice
            || saved.GiftYear != null && (saved.Reply != story.BasketChoice || saved.GiftYear < saved.Decided / 112))
            throw new InvalidDataException("Invalid or incompatible story state. Original record retained.");
        if (saved.Version == StoryProgress.CurrentVersion) return false;
        backup();
        saved.UsedCrossing = outside;
        saved.Version = StoryProgress.CurrentVersion;
        return true;
    }
}
