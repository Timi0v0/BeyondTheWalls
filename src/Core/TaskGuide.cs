namespace BeyondTheWalls;

internal enum Destination { None, Resident, Fire, Board, Guest, Home, Mail, Saloon, Town, Pass, Tunnel, Birch }

internal record Objective(string Id, bool Main, string Chapter, string Title, Destination Target,
    string Action, string Hours, string Detail, string Materials="", bool Ready=true)
{
    public bool InCamp => Target is Destination.Resident or Destination.Fire or Destination.Board or Destination.Guest or Destination.Pass;
}

// Only the chosen id lives between snapshots. Never write to the farm from the guide.
internal sealed class GuideSelection
{
    public string? Pinned { get; private set; }
    public void Toggle(string id) => Pinned = Pinned==id ? null : id;

    public Objective? Resolve(IReadOnlyList<Objective> tasks)
    {
        if (Pinned!=null)
        {
            var exact=tasks.FirstOrDefault(t=>t.Id==Pinned);
            if (exact!=null) return exact;
            Pinned=null;
        }
        return tasks.FirstOrDefault(t=>t.Main) ?? tasks.FirstOrDefault(t=>t.Ready) ?? tasks.FirstOrDefault();
    }
}

internal sealed class TaskGuide
{
    private readonly VisitCalendar visits;
    private readonly int day,time;
    private readonly bool festival,testMode;
    private readonly string host;
    private readonly Func<string,string> t;
    private Progress Farm => visits.Farm;
    private bool HostHere => Farm.Present(Progress.Courier,day) && Farm.Present(host,day);

    public TaskGuide(VisitCalendar visits,int day,int time,bool festival,string host,Func<string,string> text,bool testMode=false)
    {
        this.visits=visits;
        this.day=day;
        this.time=time;
        this.festival=festival;
        this.testMode=testMode;
        this.host=host;
        t=text;
    }

    internal static string Window(int start,int end)
    {
        static string Clock(int value) => $"{value/100:00}:{value%100:00}";
        int last=end%100==0 ? end-50 : end-10;
        return Clock(start)+"–"+Clock(last);
    }

    internal static string DeliveryHours(Gathering scene,Guest[] cast)
    {
        var pair=scene.Couriers(cast);
        return Window(pair.Max(g=>g.Start),pair.Min(g=>g.End));
    }

    public Objective BreadRun(Gathering scene,Guest[] cast,Func<string,string> text,int count,
        string bread,Func<int,string> date)
    {
        var run=Farm.Memories[scene.Id].Delivery;
        string id=scene.Id+"/delivery", title=text("title"), chapter=t("stage2");
        if (run==null) return new(id,true,chapter,title,Destination.Board,text("notice"),"",text("plan"));
        if (run.Departed is int sent)
            return new(id,true,chapter,title,Destination.Mail,text("tomorrow"),date(sent+1),text("road"),Ready:false);
        if (run is { WantsBake:true, Baked:null })
            return new(id,true,chapter,title,Destination.Saloon,text("visit"),"",text("kitchen"));
        bool baked=run.Baked!=null, enough=baked || testMode || count>=Delivery.Quantity;
        bool ready=enough && scene.CanSend(Farm,host,cast,day,time,festival);
        return new(id,true,chapter,title,Destination.Board,text(enough?"meet":"go"),DeliveryHours(scene,cast),
            text(!enough?"plan":!ready?"away":"confirm"),baked?text("batch"):testMode?t("test.free"):$"{bread} {count}/{Delivery.Quantity}",ready);
    }

    public Objective? Intro(bool rescue,ResidentEpisode? episode,bool busy,bool dismissed)
    {
        if (!Farm.HasMet(host))
            return new("intro",true,t("stage1"),t(rescue?"start":"meet"),Destination.Resident,
                t(HostHere?"talk":"away"),t("any"),t(rescue?"opening":"talk"),Ready:HostHere);
        if (episode==null || Farm.Episodes.ContainsKey(episode.RecordKey(host))) return null;
        string action=!HostHere?t("away"):busy?t("appointment"):dismissed?t("reenter"):t("mapTalk");
        return new("map",true,t("stage1"),t("map"),Destination.Resident,action,Window(1200,1800),
            t("mapDetail"),Ready:episode.Available(Farm,host,day) && !busy && !dismissed && time is >=1200 and <1800);
    }

    public Objective? Job(Supply job,string title,string name,int count)
    {
        var stage=Farm.Status(job);
        if (stage==Stage.Complete || !Farm.HasMet(host)) return null;
        string id="job/"+job.Id;
        if (stage==Stage.Sent)
            return new(id,false,t("supply"),title,Destination.Mail,t("read"),"",t("board.wait"),Ready:false);
        bool accept=stage==Stage.Available;
        bool enough=testMode || count>=job.Quantity;
        string action=accept?"accept":!enough?"collect":HostHere?"give":"away";
        return new(id,false,t("supply"),title,accept?Destination.Board:Destination.Resident,t(action),t("any"),
            t("jobHint"),testMode?t("test.free"):$"{name}  {count} / {job.Quantity}",accept || enough && HostHere);
    }

    private string Reason(GatheringStatus status,string action,bool tomorrow=false) => status switch {
        GatheringStatus.Busy=>t("fire.busy"), GatheringStatus.Away=>t("fire.away"),
        _ when tomorrow=>t("tomorrow"), _=>t(action)
    };

    // A scene can lead to several follow-ups. Availability belongs to the original event rules.
    public Objective? Scene(Gathering scene,Guest[] cast,Func<string,string> text,
        bool shelf,bool table,bool sea,bool sunny,int vegetables)
    {
        string id=scene.Id;
        var status=scene.Status(visits,cast,host,day,time,festival);
        if (status==GatheringStatus.Locked) return null;
        bool main=scene.RequiresEpisode!=null;
        string chapter=t(!main?"story":scene.RequiresTable==null?"stage1":"stage2");
        string Hours(int min)
        {
            var group=cast.Where(g=>scene.Guests.Contains(g.Id)).ToArray();
            return Window(Math.Max(min,group.Max(g=>g.Start)),group.Min(g=>g.End));
        }
        if (status!=GatheringStatus.Complete)
            return new(id,main,chapter,text("title"),Destination.Fire,
                Reason(status,"sit",scene.WaitingOvernight(Farm,day)),Hours(0),t("fireDetail"),t("week"),status==GatheringStatus.Ready);
        var memory=Farm.Memories[id];
        status=scene.DinnerStatus(visits,cast,host,day,time,festival);
        if (status is not (GatheringStatus.Complete or GatheringStatus.Locked))
        {
            var meal=memory.Dinner;
            if (meal?.Food=="ordered")
                return new(id+"/meal",true,chapter,text("dinner.title"),Destination.Saloon,t("pickup"),"",t("pickupHint"));
            bool cooked=meal?.Prepared==true;
            return new(id+"/meal",true,chapter,text("dinner.title"),Destination.Fire,
                Reason(status,cooked?"serve":"sit"),Hours(scene.DinnerAt),cooked?t("fireDetail"):t("cookHint"),
                cooked?t("cooking"):testMode?t("test.free"):$"{t("cook")}  {vegetables} / 3",status==GatheringStatus.Ready);
        }
        if (shelf)
        {
            status=scene.ShelfStatus(visits,host,day,time,festival);
            if (status is not (GatheringStatus.Complete or GatheringStatus.Locked))
                return new(id+"/shelf",true,chapter,text("shelf.title"),Destination.Home,
                    Reason(status,"shelf",memory.Dinner?.Day==day),Window(600,1400),text("shelf.hours"),t("week"),status==GatheringStatus.Ready);
        }
        if (table)
        {
            status=scene.TableStatus(visits,host,day,time,festival);
            if (status is not (GatheringStatus.Complete or GatheringStatus.Locked))
                return new(id+"/table",true,t("stage2"),text("table.title"),Destination.Saloon,
                    Reason(status,"table",memory.ShelfDay==day),Window(1200,1800),text("table.hours"),t("week"),status==GatheringStatus.Ready);
        }
        if (!sea) return null;
        var trip=scene.SeaState(visits,host,day,time,festival,sunny);
        if (trip is SeaStatus.Complete or SeaStatus.Locked) return null;
        bool again=memory.Sea?.Deferred!=null;
        string hint=trip switch {
            SeaStatus.Away=>"away", SeaStatus.Busy=>"fire.busy", SeaStatus.Tomorrow=>"tomorrow",
            SeaStatus.Weather=>"sun", _=>again?"seaLater":"seaGo"
        };
        return new(id+"/sea",false,t("optional"),t("sea"),Destination.Home,t(hint),Window(600,1600),
            text(again?"sea.rebook":"sea.hours"),t("week"),trip==SeaStatus.Ready);
    }
}
