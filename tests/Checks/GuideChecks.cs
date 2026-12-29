using System.Text.Json;
using BeyondTheWalls;

internal static class GuideChecks
{
    public static void Run(Action<bool,string> check)
    {
        T Load<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText("content/"+path+".json"))!;
        var earlier=Load<CompanionPack>("Reunion/companions");
        var scouts=Load<CompanionPack>("Scouts/companions");
        var cast=earlier.Members.Concat(scouts.Members).ToArray();
        var host=scouts.Host!;
        var episode=Load<ResidentEpisode>("Armin/episode");
        var visitors=Load<Guest[]>("Base/guests");
        var jobs=Load<Supply[]>("Base/requests");
        var strings=Load<Dictionary<string,string>>("Base/i18n/default");
        var residentText=Load<Dictionary<string,string>>("Reunion/i18n/default")
            .Concat(Load<Dictionary<string,string>>("Scouts/i18n/default")).ToDictionary(p=>p.Key,p=>p.Value);
        var farm=new Progress();
        var visits=new VisitCalendar(farm,visitors,_=>false);
        string Text(string key)
        {
            if (!strings.ContainsKey(key.Contains('.')?key:"journal."+key)) throw new Exception(key);
            return key;
        }
        TaskGuide Guide(int day=2,int time=1500,bool festival=false) => new(visits,day,time,festival,host,Text);
        var knife=earlier.Scenes.Single();
        var fire=scouts.Scenes.Single(s=>s.AfterScene==null);
        var key=scouts.Scenes.Single(s=>s.HasSea);
        Objective? Scene(Gathering g,int day=2,int time=1500,bool festival=false,bool sunny=true,bool art=true)
        {
            string before=JsonSerializer.Serialize(farm);
            var task=Guide(day,time,festival).Scene(g,cast,k=>residentText[g.Key(k)],art,art,art,sunny,2);
            check(before==JsonSerializer.Serialize(farm),"read-only guide "+g.Id);
            return task;
        }
        SharedMemory Remember(Gathering g,int day)
        {
            var entry=new SharedMemory { Day=day,Participants=g.Guests.Select(id=>"guest."+id).Append(host).ToArray() };
            farm.Memories[g.Id]=entry;
            return entry;
        }
        var job=jobs.First();
        Objective? Job(int count)=>Guide().Job(job,"request","turnip",count);
        check(Guide().Intro(true,episode,false,false) is { Id:"intro", Title:"start", Target:Destination.Resident }
            && Job(3)==null,"start with the resident");
        check(Guide().Intro(false,null,false,false)?.Title=="meet","base intro");
        check(Scene(knife)==null && Scene(fire)==null && Scene(key)==null,"no spoilers");
        farm.MeetResident(host,1);
        check(Guide().Intro(false,null,false,false)==null,"no episode in base");
        var map=Guide().Intro(false,episode,false,false)!;
        check(map is { Id:"map", Ready:true, Main:true, Hours:"12:00–17:50" },"map window");
        check(!Guide(2,1800).Intro(false,episode,false,false)!.Ready
            && !Guide().Intro(false,episode,true,false)!.Ready && !Guide().Intro(false,episode,false,true)!.Ready,"map boundaries");
        check(Job(0) is { Target:Destination.Board,Ready:true },"new request");
        farm.Accept(job,jobs);
        check(Job(2) is { Ready:false, Materials:"turnip  2 / 3" }
            && Job(3) is { Ready:true,Target:Destination.Resident },"delivery count");
        var focus=new GuideSelection();
        var supply=Job(3)!;
        Objective[] both={supply,map};
        check(focus.Resolve(both)==map,"auto prefers main");
        focus.Toggle(supply.Id);
        check(focus.Resolve(both)==supply,"pin side");
        farm.Requests[job.Id]=Stage.Sent;
        check(focus.Resolve(new[]{map,Job(0)!})?.Target==Destination.Mail,"tracking follows state");
        farm.Reconcile(job,true);
        check(Job(0)==null && focus.Resolve(new[]{map})==map && focus.Pinned==null,"auto resume");
        focus.Toggle(map.Id);focus.Toggle(map.Id);
        check(focus.Resolve(Array.Empty<Objective>())==null && focus.Pinned==null,"clear focus");
        episode.Finish(farm,host,1,"armin");
        check(Guide().Intro(false,episode,false,false)==null && Scene(knife) is
            { Target:Destination.Fire, Ready:true, Hours:"15:00–19:50" },"reunion");
        check(Scene(knife,2,1440)?.Ready==false && Scene(knife,2,1500,true)?.Action=="fire.busy","reunion bounds and festival");
        farm.Visits[visitors[0].Id]=2;
        check(Scene(knife)?.Ready==false,"booking blocks fire");
        farm.Visits.Clear();
        var memory=Remember(knife,2);
        check(Scene(knife,2,1740) is { Ready:true, Materials:"cook  2 / 3" },"dinner ingredients");
        memory.Dinner=new SharedDinner { Food="ordered" };
        check(Scene(knife)?.Target==Destination.Saloon,"bread pickup");
        memory.Dinner.Food="bread";
        check(Scene(knife,2,1710)?.Target==Destination.Fire,"bring bread back");
        memory.Dinner.Day=2;
        check(Scene(knife)?.Action=="tomorrow" && Scene(knife,3,600) is { Target:Destination.Home, Ready:true }
            && Scene(knife,3,600,art:false)==null,"shelf unavailable without art");
        memory.ShelfDay=3;
        check(Scene(knife,3)?.Action=="tomorrow" && Scene(knife,4) is { Target:Destination.Saloon, Ready:true },"table");
        memory.Parcel=new EpisodeRecord { Choice="soup", Day=4 };
        check(Scene(knife,4)==null && Scene(fire,4)?.Ready==true,"scouts");
        Remember(fire,4);
        check(Scene(key,4)?.Action=="tomorrow" && Scene(key,5)?.Ready==true,"second fire waits");
        var decision=Remember(key,5);
        check(Scene(key,5)?.Action=="tomorrow" && Scene(key,6,sunny:false)?.Action=="sun"
            && Scene(key,6) is { Ready:true,Main:false,Target:Destination.Home },"optional beach");
        decision.Sea=new SeaVisit { Deferred=6 };
        check(Scene(key,6)?.Ready==false && Scene(key,7)?.Action=="seaLater","deferred");
        decision.Sea.Trip=new EpisodeRecord { Day=7, Choice="water" };
        check(Scene(key,8)==null,"completed sea disappears");
    }
}
