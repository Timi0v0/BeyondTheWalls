namespace BeyondTheWalls;

// Discarded with the menu until both packets are tied.
internal sealed class BreadTray
{
    private readonly bool[] shaped=new bool[Delivery.Quantity];
    public bool this[int index] => shaped[index];
    public int Count { get; private set; }
    public bool Baked { get; private set; }
    public bool Packed { get; private set; }

    public bool Advance(int slot=-1)
    {
        if (Packed || slot< -1 || slot>=shaped.Length) return false;
        if (slot==-1) slot=Array.IndexOf(shaped,false);
        if (slot>=0)
        {
            if (shaped[slot]) return false;
            shaped[slot]=true;
            Count++;
        }
        else if (!Baked) Baked=true;
        else Packed=true;
        return true;
    }
}

// Only the final handoff consumes stock. The saloon batch never enters the player's bag.
public sealed class Delivery
{
    public const string Bread="(O)216";
    public const int Quantity=6;
    public static readonly string[] Parts={
        "title","post","accept","later","sasha","connie","jean","prepare",
        "own","short","help","kitchen","invite","start","confirm","give",
        "wait","sent","mail","note","notice","plan","read","go",
        "ready","visit","meet","away","tomorrow","road","batch","cost",
        "place","controls","station","passer","shape","oven","wrap","knead",
        "bake","pack","packed"
    };

    public int Accepted { get; set; }
    public bool WantsBake { get; set; }
    public int? Baked { get; set; }
    public int? Departed { get; set; }
    public int? Returned { get; set; }
    public string? Letter { get; set; }

    public bool Valid(int keyDay) => Accepted>=keyDay && (Baked==null || WantsBake && Baked>=Accepted)
        && (Departed==null ? Returned==null && Letter==null :
            Departed>=(Baked??Accepted) && (Returned==null ? !string.IsNullOrWhiteSpace(Letter)
                : Returned>Departed && Letter==null));

    public static string MailId(string id) => "BeyondTheWalls.Delivery."+id;

    public static void SendDue(Progress farm,int day,Action<string,string> send)
    {
        if (!farm.CanWrite()) return;
        foreach (var (id,memory) in farm.Memories)
        {
            if (memory.Delivery is not { Departed:int sent, Returned:null, Letter:string text } trip || sent>=day) continue;
            send(MailId(id),text);
            trip.Returned=day;
            trip.Letter=null;
        }
    }
}

public sealed partial class Gathering
{
    // In order: leader, second traveller, witness.
    public string[] DeliveryCast { get; set; }=Array.Empty<string>();
    public bool HasDelivery => DeliveryCast.Length==3;

    public bool OffersDelivery(Progress farm,string host,int day) =>
        HasDelivery && farm.CanWrite() && farm.Memories.TryGetValue(Id,out var m) && m.Day<=day
        && Choices.ContainsKey(m.Choice) && m.Participants.Contains(host)
        && DeliveryCast.All(id=>m.Participants.Contains("guest."+id)) && m.Delivery?.Returned==null;

    public bool AcceptDelivery(Progress farm,string host,int day)
    {
        if (!OffersDelivery(farm,host,day) || farm.Memories[Id].Delivery!=null) return false;
        farm.Memories[Id].Delivery=new Delivery { Accepted=day };
        return true;
    }

    public bool PrepareBread(Progress farm,string host,int day,bool finish)
    {
        if (!OffersDelivery(farm,host,day) ||
            farm.Memories[Id].Delivery is not { Baked:null, Departed:null } run || run.Accepted>day) return false;
        if (!finish) run.WantsBake=true;
        else if (run.WantsBake) run.Baked=day;
        else return false;
        return true;
    }

    public Guest[] Couriers(Guest[] cast) => DeliveryCast.Take(2).Select(id=>cast.Single(g=>g.Id==id)).ToArray();

    public bool CanSend(Progress farm,string host,Guest[] cast,int day,int time,bool festival) =>
        !festival && OffersDelivery(farm,host,day)
        && farm.Memories[Id].Delivery is { Departed:null } run && (run.Baked??run.Accepted)<=day
        && Couriers(cast).All(g=>g.Present(time) && farm.Present(g.Actor??g.Id,day));

    public bool SendBread(Progress farm,string host,Guest[] cast,int day,int time,bool festival,
        IEnumerable<Stock> stock,Action<int,int> remove,string letter)
    {
        if (string.IsNullOrWhiteSpace(letter) || !CanSend(farm,host,cast,day,time,festival)) return false;
        var run=farm.Memories[Id].Delivery!;
        if (run.Baked==null && !Progress.Spend(new[]{new Cargo(Delivery.Bread,Delivery.Quantity)},stock,remove)) return false;
        run.Departed=day;
        run.Letter=letter;
        foreach (var g in Couriers(cast)) farm.Travel(g.Actor??g.Id,day+1);
        return true;
    }
}
