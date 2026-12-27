using System.Text.Json;
using BeyondTheWalls;

internal static class SeaChecks
{
    public static void Run(Action<bool,string> check)
    {
        T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path+".json"))!;
        const string root="content/Scouts/";
        var crew=Read<CompanionPack>(root+"companions");
        var text=Read<Dictionary<string,string>>(root+"i18n/default");
        var earlier=Read<CompanionPack>("content/Reunion/companions");
        var scene=crew.Scenes.Single(s=>s.HasSea);
        var host=crew.Host!;
        var visitors=Read<Guest[]>("content/Base/guests");
        var cast=earlier.Members.Concat(crew.Members).ToArray();
        var jobs=Read<Supply[]>("content/Base/requests");
        check(scene.SeaGuests.SequenceEqual(earlier.Members.Select(g=>g.Id)),"sea cast matches the map companions");
        bool Valid(string missing="")
        {
            try { Gathering.Validate(crew.Scenes,cast,jobs,k=>k!=missing && !string.IsNullOrWhiteSpace(text.GetValueOrDefault(k))); }
            catch (InvalidDataException) { return false; }
            return true;
        }
        check(Valid() && !Valid(scene.Key("sea.return")) && !Valid(scene.Key("sea.draw.reply")),"complete invitation and alternate branch");
        var source=scene.SeaGuests;
        scene.SeaGuests=new[]{source[0],source[0]};
        check(!Valid(),"no duplicate seaside companion");
        scene.SeaGuests=source;
        foreach (var name in new[] { "SeaMap","FirstSea" })
        {
            var bytes=File.ReadAllBytes(root+"assets/"+name+".png");
            int Size(int start)=>System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(start));
            check(Size(16)*2==Size(20)*3,"3:2 seaside illustration");
        }
        foreach (string choice in new[]{"water","draw"})
        foreach (bool defer in new[]{false,true})
        {
            var farm=new Progress();
            var visits=new VisitCalendar(farm,visitors,_=>false);
            SeaStatus At(int day,int time=600,bool festival=false,bool sunny=true) =>
                scene.SeaState(visits,host,day,time,festival,sunny);
            string author=choice=="water"?"armin":"farmer";
            farm.MeetResident(host,0);
            Read<ResidentEpisode>("content/Armin/episode").Finish(farm,host,1,author);
            check(At(2)==SeaStatus.Locked,"wait for key decision");
            var memory=new SharedMemory {
                Day=3, Choice="kitchen", Participants=scene.Guests.Select(g=>"guest."+g).Append(host).ToArray(),
                Name="萨莎", Trusted="guest."+scene.Choices["kitchen"]
            };
            farm.Memories.Add(scene.Id,memory);
            string json=JsonSerializer.Serialize(farm).Replace("\"Sea\":null,","");
            farm=JsonSerializer.Deserialize<Progress>(json)!;
            visits=new VisitCalendar(farm,visitors,_=>false);
            check(!SaveMigration.Upgrade(farm,()=>throw new Exception()) && At(3)==SeaStatus.Tomorrow
                && At(4)==SeaStatus.Ready && At(4,1550)==SeaStatus.Ready && At(4,1600)==SeaStatus.Closed,
                "earlier v2 farm eligible next day");
            check(At(4,900,false,false)==SeaStatus.Weather && At(4,900,true)==SeaStatus.Busy
                && !scene.DeferSea(visits,host,4,900,false,false),"no invitation in weather or festival");
            farm.Visits[visitors[0].Id]=5;
            farm.Travel(source[1],5);
            farm.Travel(crew.Members[0].Id,200);
            check(At(4)==SeaStatus.Away && At(5)==SeaStatus.Busy && At(6)==SeaStatus.Ready,"only participating actors needed");
            if (defer)
            {
                check(scene.DeferSea(visits,host,6,800,false,true) && At(6)==SeaStatus.Tomorrow
                    && !scene.DeferSea(visits,host,7,800,false,true),"rebook from following day");
                farm=JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
                visits=new VisitCalendar(farm,visitors,_=>false);
                check(farm.Memories[scene.Id].Sea?.Deferred==6 && At(540)==SeaStatus.Ready,"deferral survives seasons");
            }
            var outing=new FirstSea(defer,author);
            bool Finish(bool sunny=true)=>scene.FinishSea(outing,visits,host,540,920,false,sunny);
            if (defer)
            {
                check(outing.Page==SeaPage.Return,"rebooking line");
                outing.Advance();
            }
            check(outing.Page==SeaPage.Map && outing.MapAuthor==author && !outing.Choose(choice),"first chapter recalled");
            outing.Advance();
            check(!outing.Trace(1) && outing.Trace(0) && !outing.Trace(0) && outing.Marks==1,"trace in order");
            outing.Advance(); outing.Advance();
            check(outing.Page==SeaPage.Wind && outing.Marks==3 && !outing.Trace(3),"two bridges and shore");
            for (int i=0;i<4;i++) outing.Advance();
            check(outing.Page==SeaPage.Call && !outing.Choose("Later") && outing.Choose(choice)
                && !outing.Choose(choice),"one answer");
            outing.Advance(); outing.Advance();
            check(outing.Page==SeaPage.Promise && !Finish() && farm.Memories[scene.Id].Sea?.Trip==null,"no early credit");
            outing.Advance();
            farm.Version++;
            check(!Finish(),"future save protected");
            farm.Version--;
            check(!Finish(false) && Finish() && !Finish() && At(541)==SeaStatus.Complete,"conditions rechecked, one trip");
            var copy=JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
            var saved=copy.Memories[scene.Id];
            check(!SaveMigration.Upgrade(copy,()=>throw new Exception()) && saved.Sea?.Trip?.Choice==choice
                && saved.Choice=="kitchen" && copy.Trust(memory.Trusted)==1 && copy.Episodes.Count==1,"trip distinct from key and trust");
            saved.Sea!.Trip!.Day=3;
            check(!saved.Valid(),"reject wrong chronology");
            saved.Sea.Trip.Day=540;
            saved.Sea.Trip.Choice="invalid";
            check(!saved.Valid(),"reject invalid decision");
        }
    }
}
