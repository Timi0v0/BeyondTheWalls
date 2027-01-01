using System.Xml.Linq;

namespace BeyondTheWalls;

internal record TrailPoint(int X,int Y);
internal record TrailClue(int X,int Y,string Key);
internal record FieldSite(string Id,string File,TrailPoint Entry,TrailPoint Companion,TrailClue[] Clues)
{
    public string Name => "Timi0v0_BTW_"+File;
    public string Map => "assets/"+File+".tmx";
    public string Image => "assets/"+File+".png";
}

// One graph for walking, guide markers and the atlas. A gate's landing is deliberately
// separate from its trigger, so loading a destination can't bounce the farmer back.
internal record TrailGate(string From,int X,int Y,int Radius,string To,TrailPoint Landing,int Facing,bool Outward)
{
    public bool On(int x,int y) => y==Y && Math.Abs(x-X)<=Radius;
    public bool Near(int x,int y) => Math.Abs(x-X)<=Radius+1 && Math.Abs(y-Y)<=1;
    public IEnumerable<TrailPoint> Approach()
    {
        for (int x=X-Radius;x<=X+Radius;x++)
            for (int y=Y;y<=Y+1;y++) yield return new(x,y);
    }
}

internal static class Frontier
{
    public const string Camp="Timi0v0_BTW_Camp";
    public const string Mountain="Mountain";
    public static readonly TrailGate Stairs=new(Mountain,25,27,1,Camp,new(18,18),0,true);
    public static readonly TrailGate Downhill=new(Camp,18,22,1,Mountain,new(25,30),2,false);
    public static readonly FieldSite Tunnel=new("tunnel","Tunnel",new(24,27),new(23,27),new TrailClue[]{
        new(9,11,"tools"),new(8,15,"cart"),new(32,14,"spring")});
    public static readonly FieldSite Birch=new("birch","Birch",new(24,27),new(23,27),new TrailClue[]{
        new(24,9,"door"),new(40,10,"print"),new(8,8,"wagon"),new(11,23,"ashes")});
    public static readonly FieldSite[] Sites={Tunnel,Birch};
    public static readonly TrailGate Mouth=new(Camp,18,5,1,Tunnel.Name,Tunnel.Entry,0,true);
    public static readonly TrailGate[] Gates={
        Stairs, Downhill, Mouth,
        new(Tunnel.Name,24,30,8,Camp,new(18,9),2,false),
        new(Tunnel.Name,24,5,2,Birch.Name,Birch.Entry,0,true),
        new(Birch.Name,24,30,5,Tunnel.Name,new(24,8),2,false)
    };

    public static FieldSite? Find(string name) => Array.Find(Sites,s=>s.Name==name);
    public static bool Unlocked(Progress farm) => farm.CanWrite() && farm.Memories.Values.Any(m=>m.Delivery?.Returned!=null);
    public static bool CanEnter(Progress farm) => Unlocked(farm) && farm.Crossing!=CrossingState.Sealed;
    public static TrailGate? Entrance(string location,Progress farm,bool loaded) => location switch {
        Mountain=>Stairs,
        Camp when loaded && CanEnter(farm)=>Mouth,
        _=>null
    };
    public static string Status(Progress farm,bool loaded,string id)
    {
        if (!loaded) return "missing";
        if (!Unlocked(farm)) return "locked";
        if (!CanEnter(farm)) return "closed";
        return farm.TrailVisits.ContainsKey(id)?"visited":"available";
    }

    public static bool Visit(Progress farm,FieldSite site,int day) =>
        day>=0 && CanEnter(farm) && farm.TrailVisits.TryAdd(site.Id,day);

    // Validate the physical route before exposing the locations to the save loader.
    public static void Validate(FieldSite site,XDocument doc)
    {
        var map=doc.Root!;
        int width=(int)map.Attribute("width")!,height=(int)map.Attribute("height")!;
        if (width!=48 || height!=32 || (int?)map.Attribute("tilewidth")!=16 || (int?)map.Attribute("tileheight")!=16)
            throw new InvalidDataException("Invalid trail dimensions.");
        int[] Layer(string name)
        {
            var layer=map.Elements("layer").Single(e=>(string?)e.Attribute("name")==name);
            var data=layer.Element("data")!.Value.Split(',').Select(int.Parse).ToArray();
            if (data.Length!=width*height) throw new InvalidDataException("Incomplete trail layer.");
            return data;
        }
        var back=Layer("Back");
        var walls=Layer("Buildings");
        bool Open(int x,int y) => x>=0 && y>=0 && x<width && y<height && back[y*width+x]!=0 && walls[y*width+x]==0;
        var reachable=new HashSet<TrailPoint>();
        var queue=new Queue<TrailPoint>();
        queue.Enqueue(site.Entry);
        while (queue.TryDequeue(out var p))
        {
            var (x,y)=p;
            if (!Open(x,y) || !reachable.Add(p)) continue;
            if (x==0 || x==width-1 || y==0 || y==height-1) throw new InvalidDataException("Unbounded trail.");
            queue.Enqueue(new(x+1,y)); queue.Enqueue(new(x-1,y));
            queue.Enqueue(new(x,y+1)); queue.Enqueue(new(x,y-1));
        }
        var gates=Gates.Where(g=>g.From==site.Name).ToArray();
        if (!reachable.Contains(site.Companion) || site.Companion==site.Entry || gates.Any(g=>!reachable.Contains(new(g.X,g.Y)))
            || Gates.Any(g=>g.To==site.Name && (!reachable.Contains(g.Landing) || gates.Any(q=>q.On(g.Landing.X,g.Landing.Y))))
            || site.Clues.Any(c=>!reachable.Any(p=>Math.Abs(c.X-p.X)<=2 && Math.Abs(c.Y-p.Y)<=2)))
            throw new InvalidDataException("Blocked trail or landing.");
    }
}

public sealed partial class Progress
{
    public Dictionary<string,int> TrailVisits { get; set; }=new();
    public HashSet<string> TrailInspections { get; set; }=new();
}
