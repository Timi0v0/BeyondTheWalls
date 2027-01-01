using System.Buffers.Binary;
using System.Text.Json;
using System.Xml.Linq;
using BeyondTheWalls;

internal static class FrontierChecks
{
    public static void Run(Action<bool,string> check)
    {
        const string root="content/Base/";
        var labels=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(root+"i18n/default.json"))!;
        var atlas=JsonSerializer.Deserialize<WallAtlas>(File.ReadAllText(root+"atlas.json"))!;
        foreach (var site in Frontier.Sites)
        {
            var doc=XDocument.Load(root+site.Map);
            Frontier.Validate(site,doc);
            var bytes=File.ReadAllBytes(root+site.Image);
            check(BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16))==1536 &&
                BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20))==1024,"trail tile alignment");
            check(atlas.Places.Any(p=>p.Id==site.Id && p.Region=="wild"),"atlas trail site");
            check(doc.Descendants("property").Any(p=>(string?)p.Attribute("name")=="Outdoors")==(site==Frontier.Birch),
                "tunnel sheltered and birch outdoor");
            check(doc.Descendants("property").Any(p=>(string?)p.Attribute("name")=="Light"),"local lights");
            foreach (var c in site.Clues) check(labels.ContainsKey("frontier.clue."+c.Key),"clue "+c.Key);
            var layer=doc.Descendants("layer").Single(l=>(string?)l.Attribute("name")=="Buildings").Element("data")!;
            var cells=layer.Value.Split(',').Select(int.Parse).ToArray();
            if (site==Frontier.Birch)
                for (int x=0;x<48;x++) check((cells[48*17+x]==0)==(x is >=22 and <=25),"only the bridge crosses water");
            for (int y=site==Frontier.Birch?10:5;y<=30;y++)
                check(cells[y*48+24]==0,"clear central path "+site.Id+" "+y);
            cells[site.Entry.Y*48+site.Entry.X]=1;
            layer.Value=string.Join(",",cells);
            bool rejected=false;
            try { Frontier.Validate(site,doc); }
            catch (InvalidDataException) { rejected=true; }
            check(rejected,"blocked entry disables map");
        }
        foreach (var g in Frontier.Gates)
        {
            check(Frontier.Gates.Any(r=>r.To==g.From && r.From==g.To && g.Outward!=r.Outward),"reverse path");
            check(!Frontier.Gates.Any(r=>r.From==g.To && r.On(g.Landing.X,g.Landing.Y)),"no map bounce");
        }
        var farm=JsonSerializer.Deserialize<Progress>("{}")!;
        check(Frontier.Entrance("Mountain",farm,false)==Frontier.Stairs &&
            Frontier.Entrance(Frontier.Camp,farm,true)==null,"camp always accessible, tunnel initially closed");
        var camp=XDocument.Load(root+"assets/camp.tmx").Root!;
        var walls=camp.Elements("layer").Single(e=>(string?)e.Attribute("name")=="Buildings")
            .Element("data")!.Value.Split(',').Select(int.Parse).ToArray();
        bool Solid(int x,int y) => walls[y*(int)camp.Attribute("width")!+x]!=0;
        foreach (var p in Frontier.Mouth.Approach())
            check(Solid(p.X,p.Y) && !Solid(p.X,7) && !Solid(p.X,8) && !Solid(p.X,9),"closed cliff with clear approach");
        check(Frontier.Stairs.Approach().Count()==6 && Frontier.Stairs.Approach().All(p=>p.Y<29)
            && !Frontier.Stairs.On(25,29),"keep the east-west Mountain road clear");
        foreach (var art in new[]{"MountainSteps","TunnelMouth"})
            check(File.Exists(root+"assets/"+art+".png"),"entrance sprite "+art);
        check(labels["journal.path"].Contains("石阶") && labels["frontier.step.camp"].Contains("洞口")
            && !labels["frontier.step.camp"].Contains("互动"),"walk-in directions");
        check(!SaveMigration.Upgrade(farm,()=>throw new Exception()) && farm.TrailVisits.Count==0 &&
            farm.TrailInspections.Count==0 && !Frontier.Unlocked(farm),"old saves default locked");
        var trip=new Delivery { Accepted=3,Departed=4,Letter="Pending" };
        farm.Memories.Add("key",new SharedMemory { Name="让",Trusted="guest.a", Choice="ledger",Day=2,
            Participants=new[]{"a","guest.a","guest.b"},Delivery=trip });
        check(!Frontier.CanEnter(farm) && !Frontier.Visit(farm,Frontier.Tunnel,4),"outbound is not returned");
        Delivery.SendDue(farm,5,(k,v)=>farm.LetterArchive[k]=v);
        check(Frontier.Entrance(Frontier.Camp,farm,true)==Frontier.Mouth &&
            Frontier.Entrance(Frontier.Camp,farm,false)==null,"opening needs both the return and the maps");
        check(Frontier.CanEnter(farm) && Frontier.Status(farm,true,"tunnel")=="available","reply grants access");
        check(Frontier.Visit(farm,Frontier.Tunnel,5) && !Frontier.Visit(farm,Frontier.Tunnel,6)
            && !farm.TrailVisits.ContainsKey("birch"),"partial trip and retry");
        farm.TrailInspections.Add("tunnel/cart");
        farm=JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(farm))!;
        check(!SaveMigration.Upgrade(farm,()=>throw new Exception()) && farm.TrailVisits["tunnel"]==5
            && farm.TrailInspections.Contains("tunnel/cart") && Frontier.Status(farm,true,"tunnel")=="visited","persist discovery");
        farm.Crossing=CrossingState.Open;
        farm.CampEstablished=true;
        check(farm.Repair(6) && !Frontier.CanEnter(farm) && Frontier.Status(farm,true,"birch")=="closed","repair blocks outbound");
        farm.BeginWorldDay(8);
        check(Frontier.Visit(farm,Frontier.Birch,8) && Frontier.Status(farm,false,"birch")=="missing","reopened and missing assets");
        farm.SealCrossing(9);
        check(Frontier.Entrance(Frontier.Camp,farm,true)==null &&
            Frontier.Entrance("Mountain",farm,true)==Frontier.Stairs,"sealing only closes north exit");
        check(!Frontier.CanEnter(farm) && farm.TrailVisits.Count==2,"seal preserves records");
        farm.TrailVisits["bad"]=-1;
        bool bad=false;
        try { SaveMigration.Upgrade(farm,()=>throw new Exception()); }
        catch (InvalidDataException) { bad=true; }
        check(bad,"reject corrupt discovery day");
    }
}
