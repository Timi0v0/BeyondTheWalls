using System.Text.Json;
using BeyondTheWalls;

internal static class ReunionChecks
{
    public static void Run(Action<bool,string> check)
    {
        const string root = "content/Reunion/";
        T Read<T>(string file) => JsonSerializer.Deserialize<T>(File.ReadAllText(file+".json"))!;
        var jobs = Read<Supply[]>("content/Base/requests");
        var guests = Read<Guest[]>("content/Base/guests");
        var events = Read<Gathering[]>("content/Base/gatherings");
        var lines = Read<Dictionary<string,string>>(root+"i18n/default");
        var data = Read<CompanionPack>(root+"companions");
        string Pack(string path) => Read<Dictionary<string,JsonElement>>(path+"/manifest")["UniqueID"].GetString()!;
        string host = Pack("content/Armin").ToLowerInvariant();
        void Validate() => data.Validate(Pack("content/Reunion"),guests,events,jobs,
            key => lines.TryGetValue(key,out var value) && !string.IsNullOrWhiteSpace(value));
        bool Invalid()
        {
            try { Validate(); return false; } catch (InvalidDataException) { return true; }
        }
        Validate();
        var scene = data.Scenes.Single();
        var episode = Read<ResidentEpisode>("content/Armin/episode");
        var cast = guests.Concat(data.Members).ToArray();
        check(data.Host==host && scene.RequiresEpisode==episode.Id && data.Members.Length==2,
            "reunion linked to host and map");
        var mikasa = data.Members[0];
        var eren = data.Members[1];
        mikasa.UnlockScene="missing";
        check(Invalid(),"prevent hidden member with missing event");
        mikasa.UnlockScene=scene.Id;
        mikasa.Expressions[scene.Key("line.1")]=64;
        check(Invalid(),"invalid companion portrait");
        mikasa.Expressions[scene.Key("line.1")]=2;
        scene.Requires=jobs[0].Id;
        check(Invalid(),"ambiguous unlock requirements");
        scene.Requires="";
        static (int,int) Size(string file)
        {
            using var input = File.OpenRead(root+"assets/"+file+".png");
            Span<byte> header = stackalloc byte[24];
            input.ReadExactly(header);
            if (!header[1..4].SequenceEqual("PNG"u8)) throw new InvalidDataException(file);
            return (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header[16..]),
                System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header[20..]));
        }
        foreach (var member in data.Members)
        {
            check(Size(member.Sprite)==(64,128),"walk sheet "+member.Sprite);
            check(member.Expressions.Values.ToHashSet().SetEquals(new[]{1,2})
                && new[]{"portrait","01","02"}.All(s=>Size(member.Sprite+"-"+s)==(64,64)),
                "three expressions "+member.Sprite);
            var rows=File.ReadAllLines("Design/角色美术/北山重逢-R02/"+member.Sprite+".txt");
            check(rows.Length==128 && rows.All(r=>r.Split(' ').Length==4 && r.Split(' ').All(s=>s.Length==16)),
                "16 frames "+member.Sprite);
        }
        foreach (var (choice,target) in new[]{("egg","guest."+mikasa.Id),("watch","guest."+eren.Id),("map",host)})
        {
            var farm = new Progress();
            farm.MeetResident(host,1);
            var calendar = new VisitCalendar(farm,guests,_=>false);
            GatheringStatus At(int time,bool festival=false) => scene.Status(calendar,cast,host,4,time,festival);
            bool Join(string reply) => scene.Complete(calendar,cast,host,4,1600,false,reply,"test");
            check(At(1600)==GatheringStatus.Locked && !Join(choice),"map needed before "+choice);
            check(episode.Finish(farm,host,3,choice=="map"?"farmer":"armin")
                && At(1450)==GatheringStatus.Closed && At(1500)==GatheringStatus.Ready
                && At(1950)==GatheringStatus.Ready && At(2000)==GatheringStatus.Closed,"shared hours");
            check(At(1600,true)==GatheringStatus.Busy,"festival");
            farm.Travel(eren.Id,5);
            check(!Join(choice) && At(1600)==GatheringStatus.Away,"missing scout");
            farm.AwayUntil.Clear();
            farm.Visits[guests[0].Id]=4;
            check(!Join(choice) && At(1600)==GatheringStatus.Busy,"booking");
            farm.Visits.Clear();
            check(!Join("Later") && data.Members.All(g=>!g.Unlocked(farm)) && farm.FirstMeetings.Count==1,
                "no residents on postpone");
            check(Join(choice) && !Join(choice),"one reunion only");
            var restored = JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
            check(data.Members.All(g=>g.Unlocked(restored) && restored.FirstMeetings["guest."+g.Id]==4)
                && restored.FirstMeetings[host]==1 && restored.Episodes.Count==1,"keep earlier meeting dates");
            check(restored.Trust(target)==1 && restored.Memories.Count==1
                && !restored.Memories.ContainsKey("first-sea") && restored.Requests.Count==0,
                "one trust, no beach or supply credit");
        }
    }
}
