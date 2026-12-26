namespace BeyondTheWalls;

// Kept with the original encounter so disabling a pack never loses a paid meal.
public sealed class SharedDinner
{
    public string Food { get; set; } = "";
    public string? Introduction { get; set; }
    public int? Day { get; set; }
    public bool Prepared => Food is "vegetables" or "bread";

    public bool Valid(int met) => (Prepared || Food=="ordered")
        && (Introduction == null ? Day == null : Prepared && Introduction is "farmer" or "pot" && Day >= met);

    public static readonly string[] Parts = {
        "title","hours","orderHint","breadHint","readyHint","invite","opening","choose","vegetables","order",
        "later","laterReply","confirm","give","missing","ordered","pickup","bread","sample","teach","stakes",
        "introduce","farmer","pot","farmer.reply","pot.reply","ending","shared","farmer.note","pot.note"
    };
}

public sealed partial class Gathering
{
    public int DinnerAt { get; set; }

    public GatheringStatus DinnerStatus(VisitCalendar visits,Guest[] guests,string host,int day,int time,bool festival)
    {
        if (DinnerAt==0 || !visits.Farm.Memories.TryGetValue(Id,out var encounter)
            || !encounter.Participants.Contains(host)) return GatheringStatus.Locked;
        if (encounter.Dinner?.Day != null) return GatheringStatus.Complete;
        var status = Availability(visits,guests,host,day,time,festival);
        return status==GatheringStatus.Ready && time<DinnerAt ? GatheringStatus.Closed : status;
    }

    public bool OrderBread(Progress farm)
    {
        if (!farm.CanWrite() || DinnerAt==0 || !farm.Memories.TryGetValue(Id,out var encounter)
            || encounter.Dinner != null) return false;
        encounter.Dinner = new SharedDinner { Food="ordered" };
        return true;
    }

    public bool PickUpBread(Progress farm)
    {
        if (!farm.CanWrite() || DinnerAt==0 || !farm.Memories.TryGetValue(Id,out var encounter)
            || encounter.Dinner is not { Food: "ordered" } order) return false;
        order.Food="bread";
        return true;
    }

    public static Stock[] Vegetables(IEnumerable<Stock> edible)
    {
        var plan = new List<Stock>();
        int left = 3;
        foreach (var item in edible.Where(i=>i.Quality==0 && i.Count>0).OrderBy(i=>i.Slot))
        {
            int take = Math.Min(item.Count,left);
            plan.Add(item with { Count=take });
            left -= take;
            if (left==0) return plan.ToArray();
        }
        return Array.Empty<Stock>();
    }

    public bool Cook(Progress farm,Stock[] confirmed,IEnumerable<Stock> current,Action<int,int> remove)
    {
        if (!farm.CanWrite() || DinnerAt==0 || !farm.Memories.TryGetValue(Id,out var encounter)
            || encounter.Dinner?.Prepared==true || confirmed.Length==0
            || !Vegetables(current).SequenceEqual(confirmed)) return false;
        foreach (var item in confirmed) remove(item.Slot,item.Count);
        encounter.Dinner = new SharedDinner { Food="vegetables" };
        return true;
    }

    public bool FinishDinner(Progress farm,int day,string identity)
    {
        if (!farm.CanWrite() || DinnerAt==0 || identity is not ("pot" or "farmer")
            || !farm.Memories.TryGetValue(Id,out var encounter) || day<encounter.Day
            || encounter.Dinner is not { Prepared:true, Day:null } meal) return false;
        meal.Day=day;
        meal.Introduction=identity;
        return true;
    }
}
