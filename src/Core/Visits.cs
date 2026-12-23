namespace BeyondTheWalls;

public sealed class Guest
{
    public string Id { get; set; } = "";
    public string Sprite { get; set; } = "";
    public int Start { get; set; }
    public int End { get; set; }
    public bool Present(int time) => Start <= time && time < End;

    public static void Validate(IEnumerable<Guest> guests)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static bool IsTime(int value) => value % 10 == 0 && value % 100 < 60;
        foreach (var guest in guests)
            if (string.IsNullOrWhiteSpace(guest.Id) || !ids.Add(guest.Id)
                || string.IsNullOrWhiteSpace(guest.Sprite) || guest.Start < 600 || guest.End > 2600
                || guest.Start >= guest.End || !IsTime(guest.Start) || !IsTime(guest.End))
                throw new InvalidDataException($"Invalid visitor: {guest.Id}");
    }
}

// A single guest slot, independent of the resident courier. Reserve whole days
// so an earlier booking never moves just because a later one was cancelled.
public sealed class VisitCalendar
{
    private readonly Progress state;
    private readonly Guest[] guests;
    private readonly Func<int, bool> festival;

    public VisitCalendar(Progress state, Guest[] guests, Func<int, bool> festival)
    {
        this.state = state;
        this.guests = guests;
        this.festival = festival;
    }

    public int? Date(Guest guest) => state.Visits.TryGetValue(guest.Id, out int day) ? day : null;
    public Guest? On(int day) => guests.FirstOrDefault(g => Date(g) == day);

    public int? NextFree(int today)
    {
        // Stop even if a custom calendar marks every day as a festival.
        for (int day = today + 1; day <= today + 112; day++)
            if (On(day) == null && !festival(day)) return day;
        return null;
    }

    public bool Book(Guest guest, int today)
    {
        if (!state.CanWrite() || !state.CampEstablished || !guests.Contains(guest)
            || Date(guest) >= today || NextFree(today) is not int day) return false;
        state.Visits[guest.Id] = day;
        return true;
    }

    public bool Cancel(Guest guest, int today) =>
        state.CanWrite() && Date(guest) > today && state.Visits.Remove(guest.Id);

    internal void Finish(Guest guest, int today)
    {
        if (state.CanWrite() && On(today) == guest) state.Visits.Remove(guest.Id);
    }

    public void BeginDay(int today)
    {
        if (!state.CanWrite()) return;
        foreach (var key in state.Visits.Keys.Where(id => id.StartsWith("addon.", StringComparison.Ordinal)
            && !guests.Any(g => g.Id == id)).ToArray())
            state.Visits.Remove(key);
        foreach (var guest in guests)
            if (Date(guest) < today) state.Visits.Remove(guest.Id);
        // Recheck on load in case a festival was added after booking.
        if (On(today) is Guest booked && festival(today))
        {
            state.Visits.Remove(booked.Id);
            if (NextFree(today) is int next) state.Visits[booked.Id] = next;
        }
    }
}
