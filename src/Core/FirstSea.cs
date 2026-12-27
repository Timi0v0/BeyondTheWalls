namespace BeyondTheWalls;

public enum SeaStatus { Locked, Tomorrow, Busy, Away, Weather, Closed, Ready, Complete }
public enum SeaPage { Return, Map, Route, Wind, Sight, Tide, Call, Answer, Sketch, Promise, Done }

public sealed class SeaVisit
{
    public int? Deferred { get; set; }
    public EpisodeRecord? Trip { get; set; }

    public bool Valid(int after) => (Deferred!=null || Trip!=null) && (Deferred==null || Deferred>after)
        && (Trip==null || Trip.Day>(Deferred??after) && Trip.Choice is "water" or "draw");
}

// The route on the flour sack is local to the menu. Closing it never commits a trip.
public sealed class FirstSea
{
    public static readonly string[] Parts = {
        "title","place","invite","accept","later","progress","wait","ask","again","stay","return",
        "tomorrow","busy","away","weather","hours","rebook","farmer","armin","first","second","shore",
        "wind","sight","tide","call","water","draw","water.reply","draw.reply","sketch","wet","dry",
        "promise","finish","next","trace","controls","water.note","draw.note"
    };

    public SeaPage Page { get; private set; }
    public string MapAuthor { get; }
    public int Marks { get; private set; }
    public string? Choice { get; private set; }

    public FirstSea(bool rebook,string author)
    {
        MapAuthor=author;
        Page=rebook ? SeaPage.Return : SeaPage.Map;
    }

    public bool Trace(int index)
    {
        if (Page!=SeaPage.Route || index!=Marks) return false;
        if (++Marks==3) Page=SeaPage.Wind;
        return true;
    }

    public bool Choose(string answer)
    {
        if (Page!=SeaPage.Call || answer is not ("water" or "draw")) return false;
        Choice=answer;
        Page=SeaPage.Answer;
        return true;
    }

    public void Advance()
    {
        if (Page==SeaPage.Route) Trace(Marks);
        else if (Page is not (SeaPage.Call or SeaPage.Done)) Page++;
    }
}

public sealed partial class Gathering
{
    public string[] SeaGuests { get; set; } = Array.Empty<string>();
    public bool HasSea => SeaGuests.Length!=0;

    public SeaStatus SeaState(VisitCalendar visits,string host,int day,int time,bool festival,bool sunny)
    {
        var farm=visits.Farm;
        if (!HasSea || !farm.CanWrite() || !farm.Memories.TryGetValue(Id,out var memory)
            || !memory.Participants.Contains(host) || SeaGuests.Any(g=>!memory.Participants.Contains("guest."+g))
            || !farm.Episodes.ContainsKey(host+"/"+RequiresEpisode)) return SeaStatus.Locked;
        if (memory.Sea?.Trip!=null) return SeaStatus.Complete;
        if (day<=memory.Day || day<=memory.Sea?.Deferred) return SeaStatus.Tomorrow;
        if (festival || visits.On(day)!=null) return SeaStatus.Busy;
        if (!farm.Present(Progress.Courier,day) || !farm.Present(host,day)
            || SeaGuests.Any(g=>!farm.Present(g,day))) return SeaStatus.Away;
        if (!sunny) return SeaStatus.Weather;
        return time is >=600 and <1600 ? SeaStatus.Ready : SeaStatus.Closed;
    }

    public bool DeferSea(VisitCalendar visits,string host,int day,int time,bool festival,bool sunny)
    {
        if (SeaState(visits,host,day,time,festival,sunny)!=SeaStatus.Ready) return false;
        var memory=visits.Farm.Memories[Id];
        if (memory.Sea!=null) return false;
        memory.Sea=new SeaVisit { Deferred=day };
        return true;
    }

    public bool FinishSea(FirstSea outing,VisitCalendar visits,string host,int day,int time,bool festival,bool sunny)
    {
        if (outing.Page!=SeaPage.Done || outing.Choice==null
            || SeaState(visits,host,day,time,festival,sunny)!=SeaStatus.Ready) return false;
        var memory=visits.Farm.Memories[Id];
        memory.Sea??=new SeaVisit();
        memory.Sea.Trip=new EpisodeRecord { Day=day,Choice=outing.Choice };
        return true;
    }
}
