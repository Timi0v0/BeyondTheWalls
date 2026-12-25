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

        const string root = "content/Armin/";
        var armin = JsonSerializer.Deserialize<ResidentSchedule>(File.ReadAllText(root+"resident.json"))!;
        var lines = JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(root+"i18n/default.json"))!;
        static (int Width,int Height) Size(string file)
        {
            using var input = File.OpenRead(root+"assets/"+file+".png");
            Span<byte> header = stackalloc byte[24];
            input.ReadExactly(header);
            if (!header[1..4].SequenceEqual("PNG"u8)) throw new InvalidDataException(file);
            return (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header[16..]),
                System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header[20..]));
        }
        var size = Size("visitor");
        check(size==(64,256) && !armin.HighResolution && armin.ExtraActions, "pixel action sheet");
        var pixels = File.ReadAllLines("Design/角色美术/阿尔敏-R01/动作像素.txt").Where(l=>l.Length>0)
            .Select(l=>l.Split(' ')).ToArray();
        check(pixels.Length==256 && pixels.All(line=>line.Length==4 && line.All(s=>s.Length==16)),
            "32 complete frames in pixel source");
        string Frame(int i) => string.Concat(pixels.Skip(i/4*32).Take(32).Select(row=>row[i%4]));
        check(Enumerable.Range(0,32).All(i=>Frame(i).Any(p=>p!='.')) &&
            new[]{0,4,8,12,18,22,27,31}.Select(Frame).Distinct().Count()==8,
            "four distinct directions, blink, wave, map, letter");
        new ResidentSchedule { HighResolution=true, ExtraActions=true }.Validate(320,1024,64,64);
        for (int i=0; i<12; i++)
        {
            var portrait = Size(i == 0 ? "portrait" : $"Faces/{i:D2}");
            armin.Validate(size.Width,size.Height,portrait.Width,portrait.Height);
            check(portrait==(64,64) && lines.ContainsKey(armin.Chatter[i]),"portrait and chat "+i);
        }
        check(armin.Chatter.Select(armin.Expression).Order().SequenceEqual(Enumerable.Range(0,12)),
            "all twelve expressions reachable in conversation");
        check(armin.Greeting(false,900,12)==armin.Chatter[0] && armin.Greeting(false,1800,1)=="evening"
            && armin.Greeting(true,1830,2)=="rain","chatter cycle, weather and time");
        check(armin.Expression("missing")==0 && schedule.Expression("intro")==0,"neutral fallback");
        check(Reject(() => armin.Validate(64,128,64,64)) && Reject(() => armin.Validate(64,256,64,32)),
            "bad atlas or portrait refused");
        armin.Expressions["bad"] = 12;
        check(Reject(() => armin.Validate(64,256,64,64)),"expression index range");

        var motion = new ResidentMotion();
        foreach (var (action,start) in new[]{(ResidentGesture.Wave,20),(ResidentGesture.Letter,28)})
        {
            motion.Begin(action);
            var frames = Enumerable.Range(0,80).Select(i => motion.Advance()).ToArray();
            check(frames.Min()==start && frames.Max()==start+3 && motion.Advance()==16,"gesture returns to idle");
        }
        var idle = Enumerable.Range(0,480).Select(i => motion.Advance()).ToHashSet();
        check(idle.SetEquals(new[]{16,17,18,19,25,26,27}),"idle blink and map cycle");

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
