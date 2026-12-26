using System.Text.Json;
using BeyondTheWalls;

internal static class ShelfChecks
{
    public static void Run(Action<bool,string> check)
    {
        T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path+".json"))!;
        var pack = Read<CompanionPack>("content/Reunion/companions");
        var scene = pack.Scenes.Single();
        var host = pack.Host!;
        var episode = Read<ResidentEpisode>("content/Armin/episode");
        var speech = Read<Dictionary<string,string>>("content/Reunion/i18n/default");
        var jobs = Read<Supply[]>("content/Base/requests");
        bool ValidScript(string missing)
        {
            try
            {
                Gathering.Validate(pack.Scenes,pack.Members,jobs,k=>k!=missing && speech.ContainsKey(k));
                return true;
            }
            catch (InvalidDataException) { return false; }
        }
        check(scene.HasShelf && ValidScript("") && !ValidScript(scene.Key("shelf.loan")),"shelf text checked");
        using (var image = File.OpenRead("content/Reunion/assets/Cupboard.png"))
        {
            Span<byte> header = stackalloc byte[24];
            image.ReadExactly(header);
            check(header[1..4].SequenceEqual("PNG"u8)
                && System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header[16..])==1536
                && System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header[20..])==1024,"cupboard artwork");
        }
        var farm = new Progress();
        var visits = new VisitCalendar(farm,pack.Members,_=>false);
        GatheringStatus At(int day,int time=600,bool festival=false) =>
            scene.ShelfStatus(visits,host,day,time,festival);
        bool Record(BowlShelf shelf) => scene.FinishShelf(shelf,visits,host,5,800,false);
        farm.MeetResident(host,0);
        episode.Finish(farm,host,1,"armin");
        scene.Complete(visits,pack.Members,host,2,1600,false,"map","阿尔敏");
        scene.OrderBread(farm);
        scene.PickUpBread(farm);
        check(At(4)==GatheringStatus.Locked,"food alone not sufficient");
        scene.FinishDinner(farm,3,"pot");
        var old = JsonSerializer.Serialize(farm).Replace("\"ShelfDay\":null,","");
        farm = JsonSerializer.Deserialize<Progress>(old)!;
        visits = new VisitCalendar(farm,pack.Members,_=>false);
        check(!SaveMigration.Upgrade(farm,()=>throw new Exception()) && At(3)==GatheringStatus.Closed
            && At(4)==GatheringStatus.Ready && At(4,1350)==GatheringStatus.Ready
            && At(4,1400)==GatheringStatus.Closed,"older dinner unlocks from following morning");
        check(At(4,900,true)==GatheringStatus.Busy && At(10,900)==GatheringStatus.Ready,"no deadline");
        farm.Visits[scene.Guests[1]]=4;
        check(At(4)==GatheringStatus.Busy,"avoid booked day");
        farm.Visits.Clear();
        foreach (string id in scene.Guests.Append(host).Append(Progress.Courier))
        {
            farm.Travel(id,5);
            check(At(4)==GatheringStatus.Away && At(5)==GatheringStatus.Ready,"wait for "+id);
        }
        check(scene.ShelfStatus(visits,"another",5,700,false)==GatheringStatus.Locked,"original host required");
        var shelf = new BowlShelf();
        check(!shelf.CountRow(true) && !Record(shelf),"no early count");
        for (int i=0;i<3;i++) shelf.Advance();
        check(shelf.Page==ShelfPage.Count && shelf.CountRow(true) && !shelf.CountRow(true)
            && shelf.Count==6,"no repeated row");
        shelf.Advance();
        check(shelf.Page==ShelfPage.Copper && shelf.Count==12,"both rows in either order");
        shelf.Advance();
        check(shelf.Page==ShelfPage.Slip && shelf.Count==13 && !Record(shelf),"receipt is not final");
        shelf.Advance();
        shelf.Advance();
        for(int n=1;n<=3;n++)
        {
            shelf.Advance();
            check(shelf.Taps==n && shelf.Page==(n==3?ShelfPage.Armin:ShelfPage.Tap),"tap "+n);
        }
        shelf.Advance();
        check(shelf.Page==ShelfPage.Echo && !Record(shelf),"read final line before credit");
        shelf.Advance();
        farm.Version++;
        check(!Record(shelf),"future farm protected");
        farm.Version--;
        check(Record(shelf) && !Record(shelf) && At(6)==GatheringStatus.Complete,"one clue");
        var restored=JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
        var memory=restored.Memories[scene.Id];
        check(memory.Valid() && memory.ShelfDay==5 && memory.Dinner?.Introduction=="pot"
            && restored.Trust(host)==1 && restored.Memories.Count==1 && restored.Episodes.Count==1,
            "preserve identity, meeting and trust");
        memory.ShelfDay=3;
        check(!memory.Valid(),"reject same-day clue");
        memory.Dinner=null;
        check(!memory.Valid(),"reject clue without dinner");
    }
}
