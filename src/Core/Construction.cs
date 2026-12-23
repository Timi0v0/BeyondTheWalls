namespace BeyondTheWalls;

public sealed class KitchenPlan
{
    public string Requires { get; set; } = "";
    public Cargo[] Materials { get; set; } = Array.Empty<Cargo>();
    public int Energy { get; set; }

    public void Validate(IEnumerable<Supply> jobs)
    {
        if (!jobs.Any(j => j.Id == Requires) || Energy is < 1 or > 999
            || Materials is not { Length: > 0 } || Materials.Any(c => c?.Valid() != true)
            || Materials.DistinctBy(c => c.ItemId).Count() != Materials.Length)
            throw new InvalidDataException("Invalid kitchen plan");
    }
}

public sealed partial class Progress
{
    public Dictionary<string,int> KitchenDonations { get; set; } = new();
    public int? KitchenOpens { get; set; }
    public int? LastSoup { get; set; }

    public bool KitchenReady(int day) => KitchenOpens <= day;
    public bool CanBuild(KitchenPlan plan) => CanWrite() && CampEstablished && KitchenOpens == null
        && Requests.GetValueOrDefault(plan.Requires) == Stage.Complete;
    public int Needed(Cargo cost) => Math.Max(0, cost.Quantity - KitchenDonations.GetValueOrDefault(cost.ItemId));

    public bool Donate(KitchenPlan plan, int day, Cargo pledge, IEnumerable<Stock> bag, Action<int,int> remove)
    {
        var cost = plan.Materials.FirstOrDefault(c => c.ItemId == pledge.ItemId);
        if (cost == null || !CanBuild(plan) || pledge.Quantity <= 0 || pledge.Quantity > Needed(cost)
            || !Spend(new[] { pledge },bag,remove)) return false;
        KitchenDonations[cost.ItemId] = cost.Quantity - Needed(cost) + pledge.Quantity;
        if (plan.Materials.All(c => Needed(c) == 0)) KitchenOpens = day + 1;
        return true;
    }

    public float Serve(KitchenPlan plan, int day, float energy, float maximum)
    {
        if (!CanWrite() || !KitchenReady(day) || LastSoup >= day || energy >= maximum) return 0;
        LastSoup = day;
        return Math.Min(maximum-energy,plan.Energy);
    }
}
