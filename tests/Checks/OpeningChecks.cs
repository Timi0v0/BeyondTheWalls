using System.Text.Json;
using BeyondTheWalls;

internal static class OpeningChecks
{
    public static void Run(Action<bool,string> check)
    {
        const string owner="timi0v0.beyondthewalls.armin";
        string record=TrailOpening.Record(owner);
        var lines=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText("content/Armin/i18n/default.json"))!;
        check(TrailOpening.TextKeys.All(k=>!string.IsNullOrWhiteSpace(lines.GetValueOrDefault("opening."+k))),
            "both arrival routes and all rescue pages localized");
        var farm=new Progress();
        check(TrailOpening.Route(farm)=="notice" && TrailOpening.Delivered(farm)==null,"new farm gets the town notice");
        farm.Requests["first-harvest"]=Stage.Sent;
        check(TrailOpening.Route(farm)=="notice","unanswered delivery is not a soup letter");
        farm.LetterArchive.Add(TrailOpening.Mail("notice"),"original");
        farm.Requests["first-harvest"]=Stage.Complete;
        check(TrailOpening.Route(farm)=="notice","late soup cannot change an archived route");
        farm.LetterArchive.Clear();
        check(TrailOpening.Route(farm)=="soup","completed soup unlocks the alternate opening");
        farm.Travel(Progress.Courier,4);
        check(!TrailOpening.Finish(farm,owner,3,"hat"),"absent courier cannot finish rescue");
        check(!TrailOpening.Finish(farm,owner,4,"Later") && !farm.HasMet(owner) && !farm.Episodes.Any(),
            "postponing does not establish camp or record a choice");
        farm.MeetResident(owner,4);
        check(!TrailOpening.Finish(farm,owner,5,"hat") && !farm.Episodes.Any() && farm.FirstMeetings[owner]==4,
            "legacy meetings stay intact");
        var future=new Progress { Version=Progress.CurrentVersion+1 };
        check(!TrailOpening.Finish(future,owner,1,"friends") && !future.Episodes.Any(),"unknown farm version stays read-only");
        foreach (string choice in new[] { "hat","friends","skip" })
        {
            farm=new Progress();
            farm.LetterArchive.Add(TrailOpening.Mail("soup"),"original");
            check(TrailOpening.Finish(farm,owner,0,choice) && farm.CampEstablished && farm.FirstMeetings[owner]==0,
                "opening establishes the camp on day zero");
            farm=JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
            check(!SaveMigration.Upgrade(farm,()=>throw new Exception()) && farm.Episodes[record].Choice==choice
                && TrailOpening.Route(farm)=="soup","choice and route survive reload");
            check(!TrailOpening.Finish(farm,owner,1,"friends") && farm.Episodes[record].Choice==choice,
                "replays cannot overwrite the original answer");
            check(TrailOpening.Recall(farm,owner,"chat.01")==(choice=="skip"?"chat.01":"opening."+choice+".recall")
                && TrailOpening.Recall(farm,owner,"chat.03")=="chat.03","recall preserves skip and the map conversation");
        }
    }
}
