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

public enum Stage { Available = 0, Accepted = 1, Sent = 2, Complete = 3 }

public sealed partial class Progress
{
    public const int CurrentVersion = 2;
    public int Version { get; set; } = CurrentVersion;
    public bool CampEstablished { get; set; }
    public Dictionary<string, Stage> Requests { get; set; } = new();
    // Absolute WorldDate.TotalDays. Old v1 farms start with an empty calendar.
    public Dictionary<string, int> Visits { get; set; } = new();
    // Keep already delivered text available in the mailbox even without its content pack.
    public Dictionary<string, string> LetterArchive { get; set; } = new();
    public bool CanWrite() => Version == CurrentVersion;
    public Stage Status(Supply job) => Requests.GetValueOrDefault(job.Id);
    public Supply? Next(IEnumerable<Supply> jobs) => jobs.FirstOrDefault(job => Status(job) != Stage.Complete);

    public bool CanAccept(Supply job, IEnumerable<Supply> jobs) =>
        CanWrite() && CampEstablished && Status(job) == Stage.Available && Next(jobs)?.Id == job.Id;

    public void Meet()
    {
        if (CanWrite()) CampEstablished = true;
    }

    public void Accept(Supply job, IEnumerable<Supply> jobs)
    {
        if (CanAccept(job, jobs))
            Requests[job.Id] = Stage.Accepted;
    }

    // Only apply a complete plan. Expeditions use the same slot and quality order.
    public bool Deliver(Supply job, IEnumerable<Stock> stock, Action<int, int> remove, Action<string> post)
    {
        if (!CanWrite() || Status(job) != Stage.Accepted) return false;
        if (!Spend(new[] { new Cargo(job.ItemId, job.Quantity) }, stock, remove)) return false;
        Requests[job.Id] = Stage.Sent;
        post(job.Letter);
        return true;
    }

    internal static bool Spend(IEnumerable<Cargo> costs, IEnumerable<Stock> stock, Action<int, int> remove)
    {
        var inventory = stock.OrderBy(i => i.Quality).ThenBy(i => i.Slot).ToArray();
        var plan = new List<(int Slot, int Amount)>();
        foreach (var cost in costs.GroupBy(c => c.ItemId))
        {
            int left = cost.Sum(c => c.Quantity);
            foreach (var item in inventory.Where(i => i.Id == cost.Key && i.Count > 0))
            {
                int amount = Math.Min(left, item.Count);
                plan.Add((item.Slot, amount));
                left -= amount;
                if (left == 0) break;
            }
            if (left != 0) return false;
        }
        foreach (var part in plan) remove(part.Slot, part.Amount);
        return true;
    }

    public void Reconcile(Supply job, bool arrived)
    {
        if (CanWrite() && arrived && Status(job) == Stage.Sent)
            Requests[job.Id] = Stage.Complete;
    }
}

public readonly record struct Stock(int Slot, string Id, int Count, int Quality);
