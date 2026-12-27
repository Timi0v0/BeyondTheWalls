using System.Text.Json;
using BeyondTheWalls;

internal static class TableChecks
{
    public static void Run(Action<bool,string> check)
    {
        T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path+".json"))!;
        var pack=Read<CompanionPack>("content/Reunion/companions");
        var scene=pack.Scenes.Single();
        string host=pack.Host!;
        var jobs=Read<Supply[]>("content/Base/requests");
        var lines=Read<Dictionary<string,string>>("content/Reunion/i18n/default");
        check(scene.HasTable && scene.TableMail(false)!=scene.TableMail(true),"separate invitation and receipt");
        check(File.Exists("content/Reunion/assets/SixChairs.png") &&
            SixChairs.Parts.All(k=>!string.IsNullOrWhiteSpace(lines.GetValueOrDefault(scene.Key("table."+k)))),"table assets");
        bool Rejected()
        {
            try { Gathering.Validate(pack.Scenes,pack.Members,jobs,k=>k!=scene.Key("table.bread.mail")); }
            catch (InvalidDataException) { return true; }
            return false;
        }
        check(Rejected(),"both receipts required");
        foreach (string food in new[] { "soup","bread" })
        {
            var farm=new Progress();
            var visits=new VisitCalendar(farm,pack.Members,_=>false);
            GatheringStatus At(int day,int time=1200,bool festival=false) => scene.TableStatus(visits,host,day,time,festival);
            farm.MeetResident(host,0);
            Read<ResidentEpisode>("content/Armin/episode").Finish(farm,host,1,"armin");
            scene.Complete(visits,pack.Members,host,2,1600,false,"map","阿尔敏");
            scene.OrderBread(farm);
            scene.PickUpBread(farm);
            scene.FinishDinner(farm,3,"pot");
            check(At(5)==GatheringStatus.Locked,"cupboard clue required");
            farm.Memories[scene.Id].ShelfDay=4;
            var old=JsonSerializer.Serialize(farm).Replace("\"Parcel\":null,","");
            farm=JsonSerializer.Deserialize<Progress>(old)!;
            visits=new VisitCalendar(farm,pack.Members,_=>false);
            check(!SaveMigration.Upgrade(farm,()=>throw new Exception()) && At(4)==GatheringStatus.Closed
                && At(5,1150)==GatheringStatus.Closed && At(5)==GatheringStatus.Ready && At(5,1750)==GatheringStatus.Ready
                && At(5,1800)==GatheringStatus.Closed,"old shelf farm gets next afternoon");
            check(At(5,1200,true)==GatheringStatus.Busy && At(450)==GatheringStatus.Ready,"no expiry");
            farm.Visits[scene.Guests[0]]=5;
            check(At(5)==GatheringStatus.Busy,"appointment");
            farm.Travel(scene.Guests[1],7);
            check(At(6)==GatheringStatus.Away && At(7)==GatheringStatus.Ready,"wait for traveller");

            var next=new Gathering { Id="later",RequiresEpisode="folded-map",RequiresTable=scene.Id,Guests=scene.Guests };
            GatheringStatus Next()=>next.Status(visits,pack.Members,host,9,1600,false);
            check(Next()==GatheringStatus.Locked,"arrival waits for parcel");
            var table=new SixChairs();
            bool Record()=>scene.FinishTable(table,visits,host,7,1300,false);
            check(!table.Lay(0) && !table.Pack(food),"actions cannot skip scene");
            table.Advance();
            check(!table.Lay(-1) && !table.Lay(6) && table.Lay(4) && !table.Lay(4) && table.Count==1,"seats count once");
            for (int i=0;i<5;i++) table.Advance();
            check(table.Count==6 && table.Page==TablePage.Boots,"six places");
            for (int i=0;i<6;i++) table.Advance();
            table.Advance();
            check(table.Page==TablePage.Pack && !table.Pack("Later") && table.Pack(food) && !table.Pack(food),"one parcel");
            table.Advance();
            check(!Record() && farm.Memories[scene.Id].Parcel==null,"no credit until confirmed");
            table.Advance();
            farm.Version++;
            check(!Record(),"future saves stay read-only");
            farm.Version--;
            check(Record() && !Record() && At(8)==GatheringStatus.Complete && Next()==GatheringStatus.Ready,"finish once");
            var restored=JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
            var memory=restored.Memories[scene.Id];
            check(memory.Valid() && memory.Parcel?.Choice==food && memory.Dinner?.Food=="bread"
                && memory.ShelfDay==4 && restored.Trust(host)==1 && restored.FirstMeetings.Count==3,"persist only original trio");
            memory.Parcel!.Day=4;
            check(!memory.Valid(),"reject same-day record");
            memory.Parcel.Day=7;
            memory.Parcel.Choice="other";
            check(!memory.Valid(),"reject unknown parcel");
        }
    }
}
