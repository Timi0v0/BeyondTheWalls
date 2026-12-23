namespace BeyondTheWalls;

public enum CrossingState { Unknown, Open, Sealed }

public sealed partial class Progress
{
    public const string Courier = "courier";
    public const string Repairer = "roadworker";
    public CrossingState Crossing { get; set; }
    public int? ReopensOn { get; set; }
    // Optional journeys can be restored long after the original return date.
    public HashSet<int> ClosureDays { get; set; } = new();
    public Dictionary<string,int> AwayUntil { get; set; } = new();

    public bool Present(string actor, int day) => !AwayUntil.TryGetValue(actor,out var due) || day >= due;

    public void Travel(string actor, int due)
    {
        if (CanWrite()) AwayUntil[actor] = Math.Max(AwayUntil.GetValueOrDefault(actor),due);
    }

    public bool CanOpen(IEnumerable<Route> routes) => CanWrite() && CampEstablished
        && Crossing == CrossingState.Unknown && routes.Any(r => r.OpensCrossing
            && Expeditions.GetValueOrDefault(r.Id)?.Settled != null);

    public bool OpenCrossing(IEnumerable<Route> routes)
    {
        if (!CanOpen(routes)) return false;
        Crossing = CrossingState.Open;
        return true;
    }

    public bool Repair(int day)
    {
        if (!CanWrite() || !CampEstablished || Crossing != CrossingState.Open || !Present(Repairer,day)) return false;
        ReopensOn = checked(day+2);
        Crossing = CrossingState.Sealed;
        ClosureDays.Add(day);
        Travel(Repairer,ReopensOn.Value);
        return true;
    }

    // A permanent story decision overrides a temporary repair, even with travellers abroad.
    public void SealCrossing(int day)
    {
        if (!CanWrite()) return;
        if (Crossing != CrossingState.Sealed) ClosureDays.Add(day);
        Crossing = CrossingState.Sealed;
        ReopensOn = null;
    }

    public void BeginWorldDay(int day)
    {
        if (!CanWrite()) return;
        foreach (var key in AwayUntil.Where(pair => pair.Value <= day).Select(pair => pair.Key).ToArray())
            AwayUntil.Remove(key);
        if (Crossing == CrossingState.Sealed && ReopensOn <= day)
        {
            Crossing = CrossingState.Open;
            ReopensOn = null;
        }
    }
}
