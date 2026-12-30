using System.Buffers.Binary;
using System.Text.Json;
using BeyondTheWalls;

internal static class AtlasChecks
{
    public static void Run(Action<bool,string> check)
    {
        const string root="content/Base/";
        var labels=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(root+"i18n/default.json"))!;
        bool Translated(string key) => !string.IsNullOrWhiteSpace(labels.GetValueOrDefault("atlas."+key));
        WallAtlas Read() => JsonSerializer.Deserialize<WallAtlas>(File.ReadAllText(root+"atlas.json"))!;
        var atlas=Read();
        atlas.Validate(Translated);
        var image=File.ReadAllBytes(root+"assets/WallAtlas.png");
        check(BinaryPrimitives.ReadInt32BigEndian(image.AsSpan(16))==WallAtlas.Width &&
              BinaryPrimitives.ReadInt32BigEndian(image.AsSpan(20))==WallAtlas.Height,"atlas anchor dimensions");
        check(atlas.Places.Length>=14 && atlas.Regions.Length==5,"three walls, wilderness and valley");
        check(labels.ContainsKey("journal.atlas") && new[]{"title","legend","controls","prev","start","here","open",
            "planned","sent","reply","clear","unknown","repair","sealed","back","note"}.All(Translated),"atlas menu text");
        var nav=new AtlasSelection(atlas,"valley");
        foreach (var place in atlas.Places)
        {
            nav.Select(place);
            check(nav.Path.First().Id=="camp" && nav.Path.Last()==place && nav.Path.Distinct().Count()==nav.Path.Length,
                "path to "+place.Id);
            check(nav.Path.Select(p=>p.Region).Distinct().SequenceEqual(atlas.Regions.Take(Array.IndexOf(atlas.Regions,place.Region)+1)),
                "wall order to "+place.Id);
            nav.Move(0,1);
            nav.Move(0,-1);
            check(nav.Selected==place,"place navigation "+place.Id);
        }
        nav.Select(atlas.Places.Single(p=>p.Id=="camp"));
        nav.Move(-1,0);
        check(nav.Selected.Id=="capital" && nav.Path.Select(p=>p.Id).SequenceEqual(
            new[]{"camp","tunnel","birch","shiganshina","trost","capital"}),"capital via all gates");
        nav.Move(1,0);
        check(nav.Selected.Id=="camp","region wrap");
        var birch=atlas.Places.Single(p=>p.Id=="birch");
        check(WallAtlas.Story(birch,null)=="story.birch" && WallAtlas.Story(birch,new Delivery())=="story.birch","no spoilers");
        check(WallAtlas.Story(birch,new Delivery { Departed=1 })=="sent" &&
            WallAtlas.Story(birch,new Delivery { Departed=1,Returned=2 })=="reply","trip and letter");
        var farm=new Progress { CampEstablished=true };
        check(WallAtlas.Passage(farm)=="unknown","old farm");
        farm.Crossing=CrossingState.Open;
        check(WallAtlas.Passage(farm)=="clear" && farm.Repair(1) && WallAtlas.Passage(farm)=="repair","closure");
        farm.BeginWorldDay(3);
        check(WallAtlas.Passage(farm)=="clear","reopening");
        farm.SealCrossing(4);
        check(WallAtlas.Passage(farm)=="sealed","permanent closure");
        bool Invalid(Action<WallAtlas> mutate,string missing="")
        {
            var copy=Read();
            mutate(copy);
            try { copy.Validate(k=>k!=missing && Translated(k)); }
            catch (InvalidDataException) { return true; }
            return false;
        }
        check(Invalid(a=>a.Places[0].From="valley"),"origin cannot loop");
        check(Invalid(a=>a.Places.Single(p=>p.Id=="tunnel").From="mill"),"reject circular route");
        check(Invalid(a=>a.Places.Single(p=>p.Id=="capital").From="birch"),"no skipped walls");
        check(Invalid(a=>a.Places[2].From="absent"),"no missing junction");
        check(Invalid(a=>a.Places[3].Id="camp"),"no duplicate identifier");
        check(Invalid(a=>a.Places[3].X=2000),"off map anchor");
        check(Invalid(a=>a.Places[3].Via=new[]{new[]{12}}),"bad waypoint");
        check(Invalid(a=>a.Regions[2]="rose"),"invalid wall order");
        check(Invalid(a=>{},"place.mill"),"landmark needs translation");
    }
}
