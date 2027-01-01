using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private GuideSelection selection=new();
    private Objective? tracked;
    private bool folded;
    private bool guideDirty=true;

    private string J(string key) => T(key.Contains('.') ? key : "journal."+key);
    private static string ItemLabel(string id) => ItemRegistry.GetDataOrErrorItem(id).DisplayName;
    private string Place(Objective task) => J(task.Target switch {
        Destination.Resident=>"camp", Destination.Guest=>"guest", Destination.Fire=>"fire",
        Destination.Board=>"board", Destination.Home=>"home", Destination.Mail=>"mail",
        Destination.Pass=>"camp", Destination.Tunnel=>"atlas.place.tunnel", Destination.Birch=>"atlas.place.birch",
        Destination.Saloon=>"saloon", Destination.Town=>"town", _=>"noMap"
    });

    private IEnumerable<Objective> Objectives()
    {
        var farm=state!;
        var guide=new TaskGuide(calendar!,Today,Game1.timeOfDay,Festival(Today),ResidentId,J,TestMode);
        var intro=guide.Intro(AwaitingRescue,episode,AppointmentNow()!=null,episodeDismissed);
        if (intro!=null) yield return intro;
        if (!farm.HasMet(ResidentId)) yield break;
        if (TrailReady && Frontier.Unlocked(farm) && !farm.TrailInspections.Contains("birch/door"))
        {
            string? place=Frontier.Find(Game1.currentLocation.Name)?.Id;
            bool closed=!Frontier.CanEnter(farm);
            string step=closed?"closed":place??"camp";
            yield return new("frontier",true,J("stage2"),FieldText("title"),
                place=="birch"?Destination.Birch:place=="tunnel"?Destination.Tunnel:Destination.Pass,
                FieldText("step."+step),"",FieldText("guide."+step),place==null?"":FieldText("return"),!closed);
        }
        if (DeliveryScene() is Gathering delivery)
            yield return guide.BreadRun(delivery,fireCast,key=>FireText(delivery,"delivery."+key),
                BreadStock().Count(Delivery.Bread),ItemLabel(Delivery.Bread),DateLabel);
        int vegetables=DinnerStock().Items.Where(i=>i.Quality==0).Sum(i=>i.Count);
        bool sunny=seaArt.Count!=0 && Sunny();
        foreach (var s in gatherings.OrderByDescending(g=>g.RequiresEpisode!=null))
        {
            var task=guide.Scene(s,fireCast,part=>FireText(s,part),shelfArt.ContainsKey(s),
                tableArt.ContainsKey(s),seaArt.ContainsKey(s),sunny,vegetables);
            if (task!=null) yield return task;
        }
        var bag=TestMode?new Dictionary<string,int>():Inventory().GroupBy(i=>i.Id).ToDictionary(g=>g.Key,g=>g.Sum(i=>i.Count));
        string Costs(IEnumerable<Cargo> supplies) => TestMode?T("test.free"):string.Join("　",supplies.Select(c=>
            $"{ItemLabel(c.ItemId)} {bag.GetValueOrDefault(c.ItemId)}/{c.Quantity}"));
        if (farm.Next(jobs) is Supply job)
        {
            var name=ItemLabel(job.ItemId);
            var title=pack.Translation.Get(job.Id+".title");
            var task=guide.Job(job,title.HasValue()?title.ToString():name,name,bag.GetValueOrDefault(job.ItemId));
            if (task!=null) yield return task;
        }
        foreach (var story in stories.Where(s=>s.Progress.Stage!=StoryStage.Complete))
        {
            var stage=story.Progress.Stage;
            var appointment=story.Data.Appointment;
            bool read=stage==StoryStage.AwaitingReply && Game1.player.mailReceived.Contains(story.Letter("personal"));
            bool town=farm.Crossing==CrossingState.Sealed || TownDesk;
            var target=stage switch {
                StoryStage.Away or StoryStage.AwaitingReply when !read=>Destination.Mail,
                _ when town=>Destination.Town,
                StoryStage.Preparing=>Destination.Resident, _=>Destination.Board
            };
            string action=stage switch {
                StoryStage.Available=>"order", StoryStage.Preparing=>"visit",
                StoryStage.Away=>"post", _=>"reply"
            };
            string hours=stage switch {
                StoryStage.Preparing=>AppointmentLabel(story),
                StoryStage.Away=>DateLabel(story.Progress.Trip!.Due), _=>""
            };
            string detail=target==Destination.Town?J("townHint"):stage switch {
                StoryStage.Available=>story.Text("intro"), StoryStage.Preparing=>J("talk"),
                StoryStage.Away=>T("story.mail"), _=>T(read?"story.choose":"story.read")
            };
            yield return new(story.Key,false,J("story"),story.Text("title"),target,J(action),hours,detail,
                stage is StoryStage.Available or StoryStage.Preparing?Costs(story.Data.Supplies):"",
                stage switch {
                    StoryStage.Available=>calendar!.NextFree(Today,appointment)!=null,
                    StoryStage.Preparing=>AppointmentNow()==story,
                    StoryStage.AwaitingReply=>true, _=>false
                });
        }
        foreach (var guest in guests)
        {
            if (calendar!.Date(guest) is not int date || date<Today || date==Today && guest.End<=Game1.timeOfDay) continue;
            yield return new("guest/"+guest.Id,false,J("other"),NameOf(guest),Destination.Guest,J("visit"),
                DateLabel(date)+"  "+TaskGuide.Window(guest.Start,guest.End),GuestPlace(date),
                Ready:date==Today && guest.Present(Game1.timeOfDay) && calendar.Present(guest,Today));
        }
        if (farm.CanBuild(kitchen))
            yield return new("build",false,J("other"),T("build.name"),Destination.Board,J("build"),"",
                T("build.rules"),Costs(kitchen.Materials.Where(c=>farm.Needed(c)>0).Select(c=>new Cargo(c.ItemId,farm.Needed(c)))));
        if (farm.ActiveTrip() is Expedition trip)
            yield return new("trip/"+trip.RouteId,false,T("board.trips"),T("trip."+trip.RouteId+".name"),
                Destination.Mail,J("return"),DateLabel(trip.Due),T("trip.mail"),Ready:false);
        else foreach (var route in routes.Where(farm.CanDepart))
        {
            bool enough=TestMode || route.Supplies.All(c=>bag.GetValueOrDefault(c.ItemId)>=c.Quantity);
            yield return new("trip/"+route.Id,false,T("board.trips"),T("trip."+route.Id+".name"),
                Destination.Board,J(enough?"trip":"need"),"",T("trip.rules"),Costs(route.Supplies),enough);
        }
        if (farm.CanOpen(routes))
            yield return new("path",false,J("other"),T("world.path"),Destination.Board,J("pass"),"",T("world.guide"));
    }

    private void ResetGuide()
    {
        selection=new();
        tracked=null;
        folded=false;
        guideDirty=true;
    }

    private void OpenGuide()
    {
        var tasks=Objectives().ToArray();
        tracked=selection.Resolve(tasks);
        Game1.activeClickableMenu=new JournalMenu(J,Place,tasks,tracked,selection,()=> {
            guideDirty=true;
        },ShowProgress,Game1.currentLocation.Name==Camp,atlas==null?null:OpenAtlas);
        Game1.playSound("bigSelect");
    }
}
