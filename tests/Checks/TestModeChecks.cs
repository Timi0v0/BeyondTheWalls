using System.Text.Json;
using BeyondTheWalls;

internal static class TestModeChecks
{
    public static void Run(Action<bool,string> check,StoryDefinition story)
    {
        T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText("content/"+path+".json"))!;
        var jobs=Read<Supply[]>("Base/requests");
        var first=jobs[0];
        var config=new ModConfig();
        check(!config.TestMode && !JsonSerializer.Deserialize<ModConfig>("{}")!.TestMode,"material checks on by default");
        config.TestMode=true;
        check(JsonSerializer.Deserialize<ModConfig>(JsonSerializer.Serialize(config))!.TestMode,"test setting persists");
        var real=new List<Stock> { new(3,first.ItemId,1,4) };
        int removed=0;
        TaskSupplies Source(bool free,params Cargo[] costs) => new(free,real,(_,n)=>removed+=n,costs);
        var normal=Source(false,new Cargo(first.ItemId,first.Quantity));
        var supplies=Source(true,new Cargo(first.ItemId,first.Quantity));
        var farm=new Progress();
        var calendar=new VisitCalendar(farm,new[]{story.Appointment},_=>false);
        var guide=new TaskGuide(calendar,1,1200,false,Progress.Courier,k=>k,true);
        int letters=0;
        bool Send(TaskSupplies source) => farm.Deliver(first,source.Items,source.Remove,_=>letters++);
        check(!Send(supplies),"test mode still needs acceptance");
        farm.Meet();
        farm.Accept(first,jobs);
        check(!Send(normal) && removed==0,"normal shortfall");
        check(guide.Job(first,"title","item",0) is { Action:"give", Materials:"test.free", Ready:true },"guide skips collection");
        check(Send(supplies) && !Send(supplies) && letters==1 && removed==0,"deliver once without debiting real stock");
        check(!JsonSerializer.Serialize(farm).Contains("TestMode"),"config stays outside farm save");
        var route=Read<Route[]>("Base/routes")[0];
        var expedition=Source(true,route.Supplies);
        bool Depart() => farm.Depart(route,2,expedition.Items,expedition.Remove);
        check(!Depart(),"test mode waits for letter");
        farm.Reconcile(first,true);
        check(Depart() && !Depart() && farm.ActiveTrip()!.Supplies.SequenceEqual(route.Supplies),"trip retains exact costs and gates");
        var plan=Read<KitchenPlan>("Base/kitchen");
        farm.KitchenDonations[plan.Materials[0].ItemId]=2;
        foreach (var cost in plan.Materials)
        {
            var pledge=cost with { Quantity=farm.Needed(cost) };
            var donation=Source(true,pledge);
            check(farm.Donate(plan,2,pledge,donation.Items,donation.Remove) && farm.Needed(cost)==0,"donate remaining materials");
        }
        check(!farm.KitchenReady(2) && farm.KitchenReady(3),"kitchen still opens tomorrow");
        var saga=new StoryProgress();
        var parcels=Source(true,story.Supplies);
        check(saga.Accept(story,calendar,3) && !saga.Depart(story,calendar,3,1000,parcels.Items,parcels.Remove)
            && saga.Depart(story,calendar,4,1000,parcels.Items,parcels.Remove),"post requires appointment");
        var reunion=Read<CompanionPack>("Reunion/companions");
        var meal=reunion.Scenes.First(s=>s.DinnerAt!=0);
        farm.Memories[meal.Id]=new SharedMemory();
        var vegetables=Source(true,new Cargo("(O)24",3));
        var chosen=Gathering.Vegetables(vegetables.Items);
        check(meal.Cook(farm,chosen,vegetables.Items,vegetables.Remove) &&
            !meal.Cook(farm,chosen,vegetables.Items,vegetables.Remove),"dinner prepared once");
        var scouts=Read<CompanionPack>("Scouts/companions");
        var scene=scouts.Scenes.Single(s=>s.HasDelivery);
        var cast=reunion.Members.Concat(scouts.Members).ToArray();
        var host=scouts.Host!;
        farm.Memories[scene.Id]=new SharedMemory { Day=5, Choice="ledger",
            Participants=scene.Guests.Select(id=>"guest."+id).Append(host).ToArray() };
        var bread=Source(true,new Cargo(Delivery.Bread,Delivery.Quantity));
        bool Dispatch(int time) => scene.SendBread(farm,host,cast,6,time,false,bread.Items,bread.Remove,"letter");
        check(scene.AcceptDelivery(farm,host,5) && !Dispatch(900) && Dispatch(1500) && !Dispatch(1500),"delivery still checks hours and state");
        check(removed==0 && real.Single().Count==1,"all test supplies leave real items intact");
        real.Add(new Stock(4,first.ItemId,first.Quantity,0));
        var nextFarm=new Progress();
        nextFarm.Meet();
        nextFarm.Accept(first,jobs);
        check(nextFarm.Deliver(first,normal.Items,normal.Remove,_=>{}) && removed==first.Quantity,"normal payment restored");
    }
}
