using System.Text.Json;
using BeyondTheWalls;

internal static class GatheringChecks
{
    public static void Run(Action<bool,string> check)
    {
        T Read<T>(string name) => JsonSerializer.Deserialize<T>(File.ReadAllText("content/Base/"+name+".json"))!;
        var guests = Read<Guest[]>("guests");
        var jobs = Read<Supply[]>("requests");
        var scripts = Read<Gathering[]>("gatherings");
        var text = Read<Dictionary<string,string>>("i18n/default");
        Gathering.Validate(scripts,guests,jobs,text.ContainsKey);
        var scene = scripts.Single(s => s.Id == "last-bowl");
        bool Reject(Action test)
        {
            try { test(); return false; } catch (InvalidDataException) { return true; }
        }
        check(Reject(() => Gathering.Validate(new[]{scene,scene},guests,jobs,text.ContainsKey)),"duplicate scene");
        check(Reject(() => Gathering.Validate(scripts,guests,jobs,k => k!=scene.Key("line.1"))),"missing line");
        check(Reject(() => Gathering.Validate(scripts,guests.Take(1).ToArray(),jobs,text.ContainsKey)),"missing visitor");
        var invalid = Read<Gathering[]>("gatherings");
        invalid[0].Guests[1] = invalid[0].Guests[0];
        check(Reject(() => Gathering.Validate(invalid,guests,jobs,text.ContainsKey)),"duplicate actor");
        invalid = Read<Gathering[]>("gatherings");
        invalid[0].Choices = new() { ["Later"] = "host" };
        check(Reject(() => Gathering.Validate(invalid,guests,jobs,_=>true)),"cancel cannot be used as an answer");
        const string host = "test.resident";
        var farm = new Progress();
        var calendar = new VisitCalendar(farm,guests,_=>false);
        GatheringStatus At(int time, int day=5,bool festival=false) =>
            scene.Status(calendar,guests,host,day,time,festival);
        bool Commit(string option) => scene.Complete(calendar,guests,host,5,1100,false,option,"绘图员");
        check(At(1100)==GatheringStatus.Locked && !Commit("map"),"unfamiliar host");
        farm.MeetResident(host,1);
        farm.Requests[scene.Requires]=Stage.Sent;
        check(At(1100)==GatheringStatus.Locked,"wait for reply");
        farm.Requests[scene.Requires]=Stage.Complete;
        check(At(950)==GatheringStatus.Closed && At(1000)==GatheringStatus.Ready
            && At(1650)==GatheringStatus.Ready && At(1700)==GatheringStatus.Closed,"common visiting hours");
        check(At(1100,festival:true)==GatheringStatus.Busy,"festival");
        farm.Visits[guests[0].Id]=5;
        check(At(1100)==GatheringStatus.Busy && !Commit("rope") && calendar.On(5)==guests[0],"respect booking");
        farm.Visits.Clear();
        foreach (string absent in new[]{Progress.Courier,Progress.Repairer,"cook"})
        {
            farm.Travel(absent,6);
            check(At(1100)==GatheringStatus.Away && !Commit("lid") && At(1100,6)==GatheringStatus.Ready,"wait for "+absent);
            farm.AwayUntil.Clear();
        }
        check(!Commit("Later") && farm.Memories.Count==0 && farm.FirstMeetings.Count==1,"postpone untouched");
        var prior=JsonSerializer.Serialize(farm);
        foreach(var (choice,actor) in new[]{("map",host),("rope","guest.roadworker"),("lid","guest.cook")})
        {
            farm=JsonSerializer.Deserialize<Progress>(prior)!;
            calendar=new VisitCalendar(farm,guests,_=>false);
            check(Commit(choice) && !Commit("map") && At(1100)==GatheringStatus.Complete,"once per event "+choice);
            var copy=JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
            SaveMigration.Upgrade(copy,()=>throw new Exception("unexpected backup"));
            var memory=copy.Memories[scene.Id];
            check(memory.Choice==choice && memory.Day==5 && copy.Trust(actor)==1
                && memory.Participants.Sum(copy.Trust)==1 && copy.Trust(Progress.Courier)==0,"personal trust "+choice);
            check(copy.FirstMeetings[host]==1 && copy.FirstMeetings["guest.cook"]==5 &&
                !copy.Memories.ContainsKey("first-sea"),"independent first meetings");
            var other=Read<Gathering[]>("gatherings")[0];
            other.Id="first-sea";
            check(other.Complete(calendar,guests,host,6,1100,false,choice,"伙伴") && farm.Trust(actor)==2
                && copy.Trust(actor)==1,"independent events and farms");
            memory.Trusted="stranger";
            check(Reject(()=>SaveMigration.Upgrade(copy,()=>{})),"corrupt memory");
        }
        farm=JsonSerializer.Deserialize<Progress>(prior)!;
        calendar=new VisitCalendar(farm,guests,_=>false);
        farm.Version++;
        check(!Commit("map") && farm.Memories.Count==0,"unknown save version");
    }
}
