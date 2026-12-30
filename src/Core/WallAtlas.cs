namespace BeyondTheWalls;

// Coordinates are in the original 1536 x 1024 map. From describes a trail, never a warp.
internal sealed class AtlasPlace
{
    public string Id { get; set; }="";
    public string Region { get; set; }="";
    public int X { get; set; }
    public int Y { get; set; }
    public string? From { get; set; }
    public int[][] Via { get; set; }=Array.Empty<int[]>();
}

internal sealed class WallAtlas
{
    public const int Width=1536, Height=1024;
    public string[] Regions { get; set; }=Array.Empty<string>();
    public AtlasPlace[] Places { get; set; }=Array.Empty<AtlasPlace>();

    public void Validate(Func<string,bool> translated)
    {
        static bool Inside(int x,int y) => x>=32 && y>=32 && x<=Width-32 && y<=Height-32;
        if (Regions is not { Length:5 } || !Regions.SequenceEqual(new[]{"valley","wild","maria","rose","sina"})
            || Places==null || Places.Any(p=>p==null || string.IsNullOrWhiteSpace(p.Id) || !Regions.Contains(p.Region))
            || Places.Select(p=>p.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Places.Length)
            throw new InvalidDataException("Invalid atlas regions or duplicate landmark.");
        foreach (string region in Regions)
            if (!Places.Any(p=>p.Region==region) || !translated("region."+region) || !translated("status."+region))
                throw new InvalidDataException("Missing region: "+region);

        foreach (var (id,region) in new[]{("camp","valley"),("valley","valley"),("birch","wild")})
            if (!Places.Any(p=>p.Id==id && p.Region==region))
                throw new InvalidDataException("Missing landmark: "+id);
        foreach (var p in Places)
        {
            if (!Inside(p.X,p.Y) || Places.Any(q=>q!=p && Math.Abs(p.X-q.X)<68 && Math.Abs(p.Y-q.Y)<68)
                || p.Via==null || p.Via.Any(v=>v is not { Length:2 } || !Inside(v[0],v[1]))
                || !translated("place."+p.Id) || !translated("story."+p.Id))
                throw new InvalidDataException("Invalid marker or text: "+p.Id);
            if (p.Id=="camp")
            {
                if (p.From!=null || p.Via.Length!=0) throw new InvalidDataException("Invalid atlas origin.");
                continue;
            }
            var parent=Places.SingleOrDefault(q=>q.Id==p.From);
            if (parent==null || Array.IndexOf(Regions,p.Region)-Array.IndexOf(Regions,parent.Region) is <0 or >1)
                throw new InvalidDataException("Missing route or skipped wall: "+p.Id);
            Route(p);
        }
    }

    public AtlasPlace[] Route(AtlasPlace end)
    {
        var path=new Stack<AtlasPlace>();
        for (var stop=end;;)
        {
            if (path.Count>=Places.Length) throw new InvalidDataException("Circular route: "+end.Id);
            path.Push(stop);
            if (stop.Id=="camp") return path.ToArray();
            stop=Places.SingleOrDefault(q=>q.Id==stop.From) ?? throw new InvalidDataException("Unlinked landmark: "+stop.Id);
        }
    }

    public static string Passage(Progress farm) => farm.Crossing switch {
        CrossingState.Open=>"clear",
        CrossingState.Sealed=>farm.ReopensOn!=null?"repair":"sealed",
        _=>"unknown"
    };

    public static string Story(AtlasPlace stop,Delivery? delivery) => (stop.Id,delivery) switch {
        ("birch",{ Returned:not null })=>"reply",
        ("birch",{ Departed:not null })=>"sent",
        _=>"story."+stop.Id
    };
}

// Selection is menu-local. Previewing future routes does not unlock them.
internal sealed class AtlasSelection
{
    private readonly WallAtlas atlas;
    public AtlasPlace Selected { get; private set; }
    public AtlasPlace[] Group { get; private set; }=Array.Empty<AtlasPlace>();
    public AtlasPlace[] Path { get; private set; }=Array.Empty<AtlasPlace>();

    public AtlasSelection(WallAtlas atlas,string start)
    {
        this.atlas=atlas;
        Selected=atlas.Places.Single(p=>p.Id==start);
        Select(Selected);
    }

    public void Select(AtlasPlace place)
    {
        Selected=place;
        Group=atlas.Places.Where(p=>p.Region==place.Region).ToArray();
        Path=atlas.Route(place);
    }

    public void Move(int region,int place)
    {
        if (region!=0)
        {
            int i=Array.IndexOf(atlas.Regions,Selected.Region);
            string id=atlas.Regions[(i+region+atlas.Regions.Length)%atlas.Regions.Length];
            Select(atlas.Places.First(p=>p.Region==id));
        }
        else Select(Group[(Array.IndexOf(Group,Selected)+place+Group.Length)%Group.Length]);
    }
}
