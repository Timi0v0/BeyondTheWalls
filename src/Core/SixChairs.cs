namespace BeyondTheWalls;

public enum TablePage { Welcome, Seats, Boots, Bark, Cart, Seal, Orders, Count, Pack, Reply, Closing, Done }

// Each visit starts with an empty table. Only the confirmed parcel is saved.
public sealed class SixChairs
{
    public static readonly string[] Parts = {
        "title","place","letter","tomorrow","hours","busy","away","invite","start","progress","later",
        "welcome","seats","boots","bark","cart","seal","orders","stamp","count","pack","soup","bread",
        "soup.reply","bread.reply","closing","next","set","inspect","open","finish","controls",
        "soup.note","bread.note","soup.mail","bread.mail"
    };
    private readonly bool[] places = new bool[6];
    public TablePage Page { get; private set; }
    public string? Parcel { get; private set; }
    public int Count => places.Count(p=>p);
    public bool IsSet(int index) => places[index];

    public bool Lay(int index)
    {
        if (Page!=TablePage.Seats || index<0 || index>=places.Length || places[index]) return false;
        places[index]=true;
        if (Count==places.Length) Page=TablePage.Boots;
        return true;
    }

    public bool Pack(string food)
    {
        if (Page!=TablePage.Pack || food is not ("soup" or "bread")) return false;
        Parcel=food;
        Page=TablePage.Reply;
        return true;
    }

    public void Advance()
    {
        if (Page==TablePage.Seats) Lay(Array.IndexOf(places,false));
        else if (Page is not (TablePage.Pack or TablePage.Done)) Page++;
    }
}

public sealed partial class Gathering
{
    public bool HasTable { get; set; }
    public string? RequiresTable { get; set; }
    public string TableMail(bool reply) => Id+(reply?".ParcelReply":".SixChairs");

    public GatheringStatus TableStatus(VisitCalendar visits,string host,int day,int time,bool festival)
    {
        var farm=visits.Farm;
        if (!HasTable || !HasShelf || !farm.CanWrite() || !farm.Memories.TryGetValue(Id,out var memory)
            || memory.ShelfDay is not int found || !memory.Participants.Contains(host)
            || Guests.Any(id=>!memory.Participants.Contains("guest."+id))) return GatheringStatus.Locked;
        if (memory.Parcel!=null) return GatheringStatus.Complete;
        if (day<=found) return GatheringStatus.Closed;
        if (festival || visits.On(day)!=null) return GatheringStatus.Busy;
        if (!farm.Present(Progress.Courier,day) || !farm.Present(host,day)
            || Guests.Any(id=>!farm.Present(id,day))) return GatheringStatus.Away;
        return time is >=1200 and <1800 ? GatheringStatus.Ready : GatheringStatus.Closed;
    }

    public bool FinishTable(SixChairs table,VisitCalendar visits,string host,int day,int time,bool festival)
    {
        if (table.Page!=TablePage.Done || table.Parcel==null ||
            TableStatus(visits,host,day,time,festival)!=GatheringStatus.Ready) return false;
        visits.Farm.Memories[Id].Parcel=new EpisodeRecord { Day=day,Choice=table.Parcel };
        return true;
    }
}
