namespace BeyondTheWalls;

public sealed record Cargo(string ItemId, int Quantity)
{
    public bool Valid() => Quantity is >= 1 and <= 999 && ItemId != null
        && ItemId.StartsWith("(O)", StringComparison.Ordinal) && ItemId.Length > 3 && !ItemId.Any(char.IsWhiteSpace);
}

public sealed class Route
{
    public string Id { get; set; } = "";
    public string Requires { get; set; } = "";
    public int Nights { get; set; }
    public bool OpensCrossing { get; set; }
    public Cargo[] Supplies { get; set; } = Array.Empty<Cargo>();
    public Cargo Reward { get; set; } = new("", 0);
    public string Letter => "Timi0v0.BTW.Survey." + Id;

    public static void Validate(IReadOnlyCollection<Route> routes, IEnumerable<Supply> jobs)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (routes.Count == 0) throw new InvalidDataException("No expedition routes.");
        foreach (var route in routes)
        {
            if (string.IsNullOrWhiteSpace(route.Id) || !ids.Add(route.Id)
                || !jobs.Any(job => job.Id == route.Requires) || route.Nights is < 1 or > 112
                || route.Supplies is not { Length: > 0 }
                || route.Supplies.Append(route.Reward).Any(c => c?.Valid() != true)
                || route.Supplies.Select(c => c.ItemId).Distinct().Count() != route.Supplies.Length)
                throw new InvalidDataException($"Invalid expedition route: {route.Id}");
        }
    }
}

// Immutable trip terms are captured at departure. A null settlement day means away.
public sealed class Expedition
{
    public string RouteId { get; set; } = "";
    public Cargo[] Supplies { get; set; } = Array.Empty<Cargo>();
    public int Departed { get; set; }
    public int Due { get; set; }
    public int? Settled { get; set; }
    public string? Result { get; set; }

    internal static Expedition? Start(string id, Cargo[] costs, int day, int nights,
        IEnumerable<Stock> stock, Action<int,int> remove)
    {
        var trip = new Expedition {
            RouteId = id, Departed = day, Due = checked(day + nights), Supplies = costs.ToArray()
        };
        return Progress.Spend(trip.Supplies, stock, remove) ? trip : null;
    }

    internal bool Return(int day, string report, Action<string> send)
    {
        if (Settled != null || day < Due) return false;
        send(report);
        Result = report;
        Settled = day;
        return true;
    }
}

public sealed partial class Progress
{
    public Dictionary<string, Expedition> Expeditions { get; set; } = new();
    public Expedition? ActiveTrip() => Expeditions.Values.FirstOrDefault(t => t.Settled == null);

    public bool Unlocked(Route route) => CampEstablished
        && Requests.GetValueOrDefault(route.Requires) == Stage.Complete;

    public bool CanDepart(Route route) => CanWrite() && Unlocked(route) && ActiveTrip() == null
        && !Expeditions.ContainsKey(route.Id);

    public bool Depart(Route route, int day, IEnumerable<Stock> inventory, Action<int,int> remove)
    {
        if (!CanDepart(route)) return false;
        var trip = Expedition.Start(route.Id, route.Supplies, day, route.Nights, inventory, remove);
        if (trip == null) return false;
        Expeditions.Add(route.Id, trip);
        return true;
    }

    public bool Settle(int day, IEnumerable<Route> routes, Func<string,bool> delivered, Action<string> post)
    {
        if (!CanWrite() || ActiveTrip() is not Expedition trip || day < trip.Due) return false;
        var route = routes.FirstOrDefault(r => r.Id == trip.RouteId);
        if (route == null) return false;
        return trip.Return(day, route.Letter, id => { if (!delivered(id)) post(id); });
    }
}
