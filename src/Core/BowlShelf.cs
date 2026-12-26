namespace BeyondTheWalls;

// Only the resolved clue persists. Leaving the cupboard early restarts the inspection.
public enum ShelfPage { Arrival, Eren, Farmer, Count, Copper, Slip, Question, Tap, Armin, Echo, Done }

public sealed class BowlShelf
{
    public ShelfPage Page { get; private set; }
    public bool Middle { get; private set; }
    public bool Lower { get; private set; }
    public int Taps { get; private set; }
    public int Count => (Middle ? 6 : 0) + (Lower ? 6 : 0) + (Page > ShelfPage.Copper ? 1 : 0);

    public static readonly string[] Parts = {
        "title","invite","start","progress","later","reminder","hours","tomorrow","away","busy","farm","farmer","pot",
        "eren","cup","count","six","copper","slip","loan","return","stamp","question","tap","sound",
        "armin","echo","next","row","lift","knock","finish","note","controls"
    };

    public bool CountRow(bool lower)
    {
        if (Page!=ShelfPage.Count || (lower ? Lower : Middle)) return false;
        if (lower) Lower=true;
        else Middle=true;
        if (Middle && Lower) Page=ShelfPage.Copper;
        return true;
    }

    public void Advance()
    {
        if (Page==ShelfPage.Done) return;
        if (Page==ShelfPage.Count) { CountRow(Middle); return; }
        if (Page==ShelfPage.Tap && ++Taps<3) return;
        Page++;
    }
}

public sealed partial class Gathering
{
    public bool HasShelf { get; set; }

    public GatheringStatus ShelfStatus(VisitCalendar visits,string host,int day,int time,bool festival)
    {
        var farm = visits.Farm;
        if (!HasShelf || DinnerAt==0 || !farm.CanWrite() || !farm.Memories.TryGetValue(Id,out var encounter)
            || encounter.Dinner?.Day is not int served || !encounter.Participants.Contains(host)
            || Guests.Any(id=>!encounter.Participants.Contains("guest."+id))) return GatheringStatus.Locked;
        if (encounter.ShelfDay!=null) return GatheringStatus.Complete;
        if (day<=served || time is < 600 or >= 1400) return GatheringStatus.Closed;
        if (festival || visits.On(day)!=null) return GatheringStatus.Busy;
        if (!farm.Present(Progress.Courier,day) || !farm.Present(host,day)
            || Guests.Any(id=>!farm.Present(id,day))) return GatheringStatus.Away;
        return GatheringStatus.Ready;
    }

    public bool FinishShelf(BowlShelf shelf,VisitCalendar visits,string host,int day,int time,bool festival)
    {
        if (shelf.Page!=ShelfPage.Done || ShelfStatus(visits,host,day,time,festival)!=GatheringStatus.Ready) return false;
        visits.Farm.Memories[Id].ShelfDay=day;
        return true;
    }
}
