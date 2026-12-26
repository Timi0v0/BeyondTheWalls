using System.Text.Json;
using BeyondTheWalls;

internal static class DinnerChecks
{
    public static void Run(Action<bool,string> check)
    {
        T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path+".json"))!;
        var pack = Read<CompanionPack>("content/Reunion/companions");
        var host = pack.Host!;
        var scene = pack.Scenes.Single();
        var episode = Read<ResidentEpisode>("content/Armin/episode");
        var farm = new Progress();
        var calendar = new VisitCalendar(farm,pack.Members,_=>false);
        GatheringStatus At(int time,bool festival=false) =>
            scene.DinnerStatus(calendar,pack.Members,host,4,time,festival);
        SharedDinner? Meal() => farm.Memories[scene.Id].Dinner;
        void Reopen(string data)
        {
            farm = JsonSerializer.Deserialize<Progress>(data)!;
            SaveMigration.Upgrade(farm,()=>throw new Exception("unexpected migration"));
            calendar = new VisitCalendar(farm,pack.Members,_=>false);
        }

        farm.MeetResident(host,0);
        episode.Finish(farm,host,1,"armin");
        check(At(1800)==GatheringStatus.Locked && !scene.OrderBread(farm),"reunion comes first");
        check(scene.Complete(calendar,pack.Members,host,3,1600,false,"egg","三笠"),"dinner fixture");
        var old = JsonSerializer.Serialize(farm).Replace("\"Dinner\":null,","");
        Reopen(old);
        check(Meal()==null && At(1650)==GatheringStatus.Closed && At(1700)==GatheringStatus.Ready
            && At(1950)==GatheringStatus.Ready && At(2000)==GatheringStatus.Closed,"old save and dinner hours");
        check(At(1700,true)==GatheringStatus.Busy,"festival");
        farm.Visits[scene.Guests[1]]=4;
        check(At(1700)==GatheringStatus.Busy,"appointment");
        farm.Visits.Clear();
        farm.Travel(scene.Guests[0],5);
        check(At(1700)==GatheringStatus.Away,"missing participant");
        farm.AwayUntil.Clear();

        var stock = new[] { new Stock(2,"(O)192",2,0), new Stock(1,"(O)24",9,2), new Stock(0,"(O)24",2,0) };
        var plan = Gathering.Vegetables(stock);
        var removed = new List<(int,int)>();
        void Remove(int slot,int count) => removed.Add((slot,count));
        check(plan.SequenceEqual(new[]{stock[2],stock[0] with { Count=1 }}),"mixed produce, stars protected");
        check(Gathering.Vegetables(stock.Take(2)).Length==0 && !scene.Cook(farm,plan,stock.Skip(1),Remove)
            && !scene.Cook(farm,Array.Empty<Stock>(),stock,Remove) && removed.Count==0,"recheck before spending");
        check(!scene.PickUpBread(farm) && scene.OrderBread(farm) && !scene.OrderBread(farm)
            && !scene.FinishDinner(farm,4,"pot"),"order must be collected");
        var ordered = JsonSerializer.Serialize(farm);
        Reopen(ordered);
        check(scene.Cook(farm,plan,stock,Remove) && removed.SequenceEqual(new[]{(0,2),(2,1)})
            && !scene.PickUpBread(farm),"change plans before pickup");
        Reopen(JsonSerializer.Serialize(farm));
        check(Meal()?.Food=="vegetables" && !scene.Cook(farm,plan,stock,Remove)
            && !scene.FinishDinner(farm,4,"later") && removed.Count==2,"resume dinner without charging twice");
        check(scene.FinishDinner(farm,4,"farmer") && !scene.FinishDinner(farm,5,"pot")
            && At(1800)==GatheringStatus.Complete,"one introduction");
        Reopen(ordered);
        check(scene.PickUpBread(farm) && !scene.PickUpBread(farm) && !scene.Cook(farm,plan,stock,Remove)
            && removed.Count==2 && scene.FinishDinner(farm,4,"pot"),"bread without cost");
        Reopen(JsonSerializer.Serialize(farm));
        check(Meal() is { Day:4, Food:"bread", Introduction:"pot" } && farm.Trust("guest."+scene.Guests[0])==1
            && farm.Memories.Count==1 && farm.Episodes.Count==1,"identity separate from trust and meeting");
        Meal()!.Day=1;
        check(!farm.Memories[scene.Id].Valid(),"dinner before meeting invalid");
        Reopen(old);
        farm.Version++;
        check(!scene.OrderBread(farm) && !scene.Cook(farm,plan,stock,Remove) && At(1700)==GatheringStatus.Locked,
            "future saves protected");
        Reopen(old);

        var others = Enumerable.Range(1,3).Select(i=>new Guest { Id="test.crew."+i, Sprite="Actor"+i,
            Start=1400, End=2100, UnlockScene="test.crew.six" }).ToArray();
        var cast = pack.Members.Concat(others).ToArray();
        var ids = cast.Select(g=>g.Id).ToArray();
        var six = new Gathering { Id="test.crew.six", RequiresEpisode=episode.Id, Guests=ids,
            Lines=ids.Append(Gathering.Host).ToArray(), Choices=new() { ["welcome"]=ids.Last() } };
        var team = new CompanionPack { Members=others, Scenes=new[]{six} };
        team.Validate("test.crew",pack.Members,pack.Scenes,Array.Empty<Supply>(),_=>true);
        farm.Travel(ids.Last(),5);
        check(!six.Complete(calendar,cast,host,4,1700,false,"welcome","test")
            && others.All(g=>!g.Unlocked(farm)),"six wait for absent guest");
        check(six.Complete(calendar,cast,host,5,1700,false,"welcome","test"),"six meet");
        Reopen(JsonSerializer.Serialize(farm));
        check(farm.Memories[six.Id].Participants.Length==6 && others.All(g=>g.Unlocked(farm))
            && farm.FirstMeetings["guest."+ids.First()]==3 && farm.Trust("guest."+ids.Last())==1,"six reload independently");
    }
}
