using System.Text.Json;
using BeyondTheWalls;

internal static class ResidentChecks
{
    public static void Run(Action<bool,string> check)
    {
        const string fixture = "tests/fixtures/resident/";
        var schedule = JsonSerializer.Deserialize<ResidentSchedule>(File.ReadAllText(fixture+"resident.json"))!;
        var speech = JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(fixture+"i18n/default.json"))!;
        check(new[] { "name","intro","story","again","rain","evening" }.All(k => !string.IsNullOrWhiteSpace(speech[k])),
            "fixture has first and repeat lines");
        schedule.Validate(64,128,64,64);
        check(schedule.Position(1150,false,null)==17 && schedule.Position(1200,false,null)==21,
            "resident changes position at noon");
        check(schedule.Position(600,true,null)==14 && schedule.Position(1800,false,null)==14,
            "shelter in rain or evening");
        check(schedule.Position(900,true,25)==25 && schedule.Position(1300,false,11)==11,
            "appointment takes priority in both layouts");
        static bool Reject(Action validate)
        {
            try { validate(); return false; }
            catch (InvalidDataException) { return true; }
        }
        check(Reject(() => schedule.Validate(64,32,64,64)), "partial walk sheet rejected");
        check(Reject(() => schedule.Validate(64,128,128,64)), "wrong portrait size rejected");
        check(Reject(() => new ResidentSchedule { MorningX = 13 }.Validate(64,128,64,64)), "blocked position rejected");

        const string id = "local.btw.residentcheck";
        var farm = JsonSerializer.Deserialize<Progress>("""{"Version":2,"CampEstablished":true,"Requests":{"first-harvest":3}}""")!;
        check(farm.HasMet(Progress.Courier) && !farm.HasMet(id), "existing camp is not a personal meeting");
        farm.MeetResident(id,20);
        farm.MeetResident(id,21);
        farm = JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
        check(farm.FirstMeetings[id]==20 && farm.HasMet(id) && !farm.HasMet("second"), "persist only first day by ID");
        check(farm.Requests["first-harvest"]==Stage.Complete, "meeting leaves job intact");
        farm.Travel(Progress.Courier,23);
        check(!farm.Present(Progress.Courier,22) && farm.HasMet(id), "travel preserves personal history");
        var other = new Progress();
        check(!other.HasMet(id),"farm isolation");
        other.MeetResident(id,0);
        check(other.CampEstablished && other.FirstMeetings[id]==0,"day zero is a valid meeting");
        other.Version++;
        other.MeetResident("second",3);
        check(!other.HasMet("second"),"future record ignores meeting");
        check(Reject(() => SaveMigration.Upgrade(new Progress { FirstMeetings = new() { [id]=-1 } },() => {})),
            "invalid meeting date rejected");
    }
}
