using System.Text.Json;
using BeyondTheWalls;

internal static class CompanionChecks
{
    public static void Run(Action<bool,string> check)
    {
        const string dir = "tests/fixtures/companions/";
        const string owner = "Local.CampPair";
        const string host = "timi0v0.beyondthewalls.armin";
        T Read<T>(string file) => JsonSerializer.Deserialize<T>(File.ReadAllText(file+".json"))!;
        var jobs = Read<Supply[]>("content/Base/requests");
        var visitors = Read<Guest[]>("content/Base/guests");
        var events = Read<Gathering[]>("content/Base/gatherings");
        var text = Read<Dictionary<string,string>>(dir+"i18n/default");
        var pair = Read<CompanionPack>(dir+"companions");
        pair.Validate(owner,visitors,events,jobs,text.ContainsKey);
        var west = pair.Members[0];
        var east = pair.Members[1];
        bool Reject(Action validate)
        {
            try { validate(); return false; }
            catch (InvalidDataException) { return true; }
        }
        check(Reject(()=>pair.Validate(owner,visitors.Concat(pair.Members).ToArray(),events,jobs,text.ContainsKey)),
            "prevent duplicate member IDs");
        check(Reject(()=>pair.Validate("another.pack",visitors,events,jobs,text.ContainsKey)),"check owner");
        check(Reject(()=>pair.Validate(owner,visitors,pair.Scenes,jobs,text.ContainsKey)),"reject conflicting scene IDs");
        check(Reject(()=>pair.Validate(owner,visitors,events,jobs,k=>k!="guest."+east.Id+".trusted")),"require trusted dialogue");
        var farm = new Progress();
        farm.MeetResident(host,0);
        farm.Requests["first-harvest"]=Stage.Complete;
        var visits = new VisitCalendar(farm,visitors,_=>false);
        var cast = visitors.Concat(pair.Members).ToArray();
        var scene = pair.Scenes.Single();
        check(CompanionPack.Greeting(farm,west.Id,true)=="intro","personal introduction before weather");
        farm.MeetResident("guest."+west.Id,1);
        check(CompanionPack.Greeting(farm,west.Id,true)=="rain" && CompanionPack.Greeting(farm,west.Id,false)=="again"
            && CompanionPack.Greeting(farm,east.Id,false)=="intro","independent meetings");
        check(visits.Book(visitors[0],1) && visits.On(2)==visitors[0] && !visits.Book(west,1),"one separate visitor slot");
        check(!scene.Complete(visits,cast,host,1,930,false,"tree","west") &&
            !scene.Complete(visits,cast,host,2,1100,false,"tree","west"),"both guests required and respect calendar");
        check(scene.Complete(visits,cast,host,3,1100,false,"tree","west"),"party event");
        var saved=JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
        SaveMigration.Upgrade(saved,()=>throw new Exception("unexpected migration"));
        check(saved.FirstMeetings["guest."+west.Id]==1 && saved.FirstMeetings["guest."+east.Id]==3 &&
            CompanionPack.Greeting(saved,west.Id,false)=="trusted" && CompanionPack.Greeting(saved,east.Id,false)=="again"
            && saved.Trust(host)==0,"trust and dates persist by actor");
    }
}
