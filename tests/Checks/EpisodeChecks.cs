using System.Text.Json;
using BeyondTheWalls;

internal static class EpisodeChecks
{
    public static void Run(Action<bool,string> check)
    {
        const string root = "content/Armin/";
        const string owner = "timi0v0.beyondthewalls.armin";
        var schedule = JsonSerializer.Deserialize<ResidentSchedule>(File.ReadAllText(root+"resident.json"))!;
        var speech = JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(root+"i18n/default.json"))!;
        var script = JsonSerializer.Deserialize<ResidentEpisode>(File.ReadAllText(root+"episode.json"))!;
        bool HasText(string key) => speech.TryGetValue(key,out var line) && !string.IsNullOrWhiteSpace(line);
        static bool Reject(Action validate)
        {
            try { validate(); return false; }
            catch (InvalidDataException) { return true; }
        }

        script.Validate(schedule,HasText);
        check(script.ShowMap && script.Branches.Keys.ToHashSet().SetEquals(new[]{"armin","farmer"}),
            "both map branches available");
        check(Reject(() => script.Validate(schedule,k => k != script.Key("repeat") && HasText(k))),
            "missing branch line rejected");
        check(Reject(() => script.Validate(schedule,k => k != script.Key("armin.recall") && HasText(k))),
            "missing follow-up rejected");
        schedule.ExtraActions = false;
        check(Reject(() => script.Validate(schedule,HasText)),"map requires extra frames");
        schedule.ExtraActions = true;
        script.Branches.Add("Later",new[]{"repeat"});
        check(Reject(() => script.Validate(schedule,_ => true)),"postpone is reserved");
        script.Branches.Remove("Later");

        foreach (var choice in script.Branches.Keys)
        {
            var farm = JsonSerializer.Deserialize<Progress>("""{"Version":2,"CampEstablished":true}""")!;
            check(!SaveMigration.Upgrade(farm,() => throw new Exception()) && farm.Episodes.Count==0,
                "earlier v2 farm has no episodes");
            check(!script.Available(farm,owner,1),"intro required even in established camp");
            farm.MeetResident(owner,1);
            farm.Travel(Progress.Courier,3);
            check(!script.Available(farm,owner,2) && script.Available(farm,owner,3),"wait for courier");
            farm.Travel(owner,4);
            check(!script.Finish(farm,owner,3,choice) && script.Available(farm,owner,4),"wait for resident");
            check(!script.Finish(farm,owner,4,"Later") && farm.Episodes.Count==0
                && script.Recall(farm,owner,"chat.03")=="chat.03","postpone without recall");
            check(script.Finish(farm,owner,4,choice),"complete "+choice);
            farm = JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
            check(!script.Finish(farm,owner,5,"farmer") && farm.Episodes[script.RecordKey(owner)].Day==4
                && farm.FirstMeetings[owner]==1 && farm.Memories.Count==0,"saved once, independent history");
            check(script.Recall(farm,owner,"chat.03")==script.Key(choice+".recall")
                && script.Recall(farm,owner,"rain")=="rain","only replace selected chat");
            farm.MeetResident("other",5);
            check(script.Available(farm,"other",5) && script.Recall(farm,"other","chat.03")=="chat.03",
                "same episode id isolated by resident");
            farm.Version++;
            check(!script.Finish(farm,"other",5,choice),"future save protected");
        }
        var broken = new Progress();
        broken.Episodes.Add(script.RecordKey(owner),new EpisodeRecord { Choice="armin" });
        check(Reject(() => SaveMigration.Upgrade(broken,() => {})),"invalid episode day rejected");
    }
}
