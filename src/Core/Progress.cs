namespace BeyondTheWalls;

public sealed class Supply
{
    public string Id { get; set; } = "";
    public string ItemId { get; set; } = "";
    public int Quantity { get; set; }
    public string Letter => "Timi0v0.BTW.Reply." + Id;

    public static void Validate(IEnumerable<Supply> requests)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var request in requests)
            if (string.IsNullOrWhiteSpace(request.Id) || !ids.Add(request.Id)
                || !request.ItemId.StartsWith("(O)", StringComparison.Ordinal) || request.Quantity < 1)
                throw new InvalidDataException($"Invalid supply request: {request.Id}");
        if (ids.Count == 0)
            throw new InvalidDataException("At least one request is required.");
    }
}

public enum Stage { Available, Accepted, Sent, Complete }

public sealed class Progress
{
    public const int CurrentVersion = 1;
    public int Version { get; set; } = CurrentVersion;
    public bool CampEstablished { get; set; }
    public Dictionary<string, Stage> Requests { get; set; } = new();
    public bool CanWrite() => Version == CurrentVersion;
    public Stage Status(Supply job) => Requests.GetValueOrDefault(job.Id);
    public Supply? Next(IEnumerable<Supply> jobs) => jobs.FirstOrDefault(job => Status(job) != Stage.Complete);

    public void Meet()
    {
        if (CanWrite()) CampEstablished = true;
    }

    public void Accept(Supply job)
    {
        if (CanWrite() && CampEstablished && Status(job) == Stage.Available)
            Requests[job.Id] = Stage.Accepted;
    }

    // Build a complete removal plan first. Only the confirmation callback may apply it.
    public bool Deliver(Supply job, IEnumerable<Stock> stock, Action<int, int> remove, Action<string> post)
    {
        if (!CanWrite() || Status(job) != Stage.Accepted) return false;
        var plan = new List<(int Slot, int Amount)>();
        var left = job.Quantity;
        foreach (var item in stock.Where(i => i.Id == job.ItemId && i.Count > 0).OrderBy(i => i.Quality))
        {
            int amount = Math.Min(left, item.Count);
            plan.Add((item.Slot, amount));
            left -= amount;
            if (left == 0) break;
        }
        if (left != 0) return false;

        foreach (var part in plan) remove(part.Slot, part.Amount);
        Requests[job.Id] = Stage.Sent;
        post(job.Letter);
        return true;
    }

    public void Reconcile(Supply job, bool arrived)
    {
        if (CanWrite() && arrived && Status(job) == Stage.Sent)
            Requests[job.Id] = Stage.Complete;
    }
}

public readonly record struct Stock(int Slot, string Id, int Count, int Quality);
