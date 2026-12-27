using System.Buffers.Binary;
using System.Text.Json;
using BeyondTheWalls;

internal static class ScoutsChecks
{
    public static void Run(Action<bool,string> check)
    {
        T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path+".json"))!;
        const string root="content/Scouts/";
        var jobs=Read<Supply[]>("content/Base/requests");
        var original=Read<CompanionPack>("content/Reunion/companions");
        var pack=Read<CompanionPack>(root+"companions");
        var speech=Read<Dictionary<string,string>>(root+"i18n/default");
        string owner=Read<Dictionary<string,JsonElement>>(root+"manifest")["UniqueID"].GetString()!;
        string host=original.Host!;
        var guests=Read<Guest[]>("content/Base/guests").Concat(original.Members).ToArray();
        var existing=Read<Gathering[]>("content/Base/gatherings").Concat(original.Scenes).ToArray();
        var cast=guests.Concat(pack.Members).ToArray();
        bool Valid(string missing="")
        {
            try
            {
                pack.Validate(owner,guests,existing,jobs,k=>k!=missing && !string.IsNullOrWhiteSpace(speech.GetValueOrDefault(k)));
                return true;
            }
            catch (InvalidDataException) { return false; }
        }
        var camp=pack.Scenes[0];
        var key=pack.Scenes[1];
        var table=original.Scenes.Single();
        check(Valid() && pack.Host==host && pack.Members.Length==3 && pack.Scenes.Length==2,"scouts cross-pack references");
        check(!Valid(camp.Key("line.2.soup")) && !Valid(key.Key("ledger.board")),"branch and notice texts required");
        key.AfterScene=key.Id;
        check(!Valid(),"cannot depend on self");
        key.AfterScene=camp.Id;
        camp.ParcelLine=camp.Lines.Length;
        check(!Valid(),"parcel cue must exist");
        camp.ParcelLine=2;
        check(Valid() && key.PostsNotice && camp.Guests.Length==5 && key.Guests.SequenceEqual(camp.Guests),"two six-person gatherings");
        static bool Size(string path,int height)
        {
            var bytes=File.ReadAllBytes(root+"assets/"+path+".png");
            return bytes.AsSpan(1,3).SequenceEqual("PNG"u8) && BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16))==64
                && BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20))==height && bytes[25]==6;
        }
        foreach (var member in pack.Members)
        {
            check(Size(member.Sprite,128) && member.UnlockScene==camp.Id,"direction sheet and arrival");
            check(new[]{"portrait","01","02"}.All(s=>Size(member.Sprite+"-"+s,64)),"three RGBA portraits");
        }

        foreach (var (choice,person) in camp.Choices)
        foreach (var (route,keeper) in key.Choices)
        {
            var farm=new Progress();
            var visits=new VisitCalendar(farm,guests,_=>false);
            GatheringStatus At(Gathering g,int day,int time=1500,bool festival=false) =>
                g.Status(visits,cast,host,day,time,festival);
            bool Finish(Gathering g,int day,string branch) => g.Complete(visits,cast,host,day,1630,false,branch,"伙伴");
            farm.MeetResident(host,0);
            Read<ResidentEpisode>("content/Armin/episode").Finish(farm,host,1,"armin");
            Finish(table,2,"map");
            var first=farm.Memories[table.Id];
            first.Dinner=new SharedDinner { Day=3,Food="bread",Introduction="pot" };
            first.ShelfDay=4;
            check(At(camp,5)==GatheringStatus.Locked && pack.Members.All(m=>!m.Unlocked(farm)),"wait for parcel");
            string meal=route=="ledger"?"bread":"soup";
            first.Parcel=new EpisodeRecord { Day=5,Choice=meal };
            check(camp.LinePart(farm,2)=="line.2."+meal && camp.LinePart(farm,3)=="line.3","correct parcel callback");
            check(At(camp,5,1450)==GatheringStatus.Closed && At(camp,5)==GatheringStatus.Ready
                && At(camp,5,1850)==GatheringStatus.Ready && At(camp,5,1900)==GatheringStatus.Closed,"overlapping visit hours");
            farm.Visits[guests[0].Id]=6;
            farm.Travel(pack.Members[1].Id,6);
            check(At(camp,5)==GatheringStatus.Away && At(camp,6)==GatheringStatus.Busy
                && At(camp,7,1630,true)==GatheringStatus.Busy,"travel, booking, festival");
            check(At(key,7)==GatheringStatus.Locked && !Finish(camp,7,"Later") && farm.FirstMeetings.Count==3,"defer without meeting");
            check(Finish(camp,7,choice) && !Finish(camp,7,choice) && farm.Trust("guest."+person)==1
                && farm.Memories[camp.Id].Participants.Length==6 && pack.Members.All(m=>m.Unlocked(farm)),"meet once and award one trust");
            check(key.WaitingOvernight(farm,7) && !Finish(key,7,route) && At(key,8)==GatheringStatus.Ready,"overnight gate");
            check(!Finish(key,8,"Later") && Finish(key,8,route) && !Finish(key,9,route),"one custodian");
            var copy=JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
            check(!SaveMigration.Upgrade(copy,()=>throw new Exception()) && copy.Memories[key.Id].Choice==route
                && copy.Trust("guest."+keeper)==(person==keeper?2:1) && copy.Trust(host)==1
                && copy.FirstMeetings.Count==6 && copy.FirstMeetings["guest."+person]==7
                && copy.Memories[table.Id].Parcel!.Choice==meal,"preserve first dates, decisions and previous trust");
        }
    }
}
