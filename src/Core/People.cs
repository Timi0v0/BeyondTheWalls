namespace BeyondTheWalls;

internal sealed class Person
{
    public string Id { get; set; }="";
    public string Role { get; set; }="";
    public bool Female { get; set; }
    public int Season { get; set; }
    public int Day { get; set; }
    public string Love { get; set; }="";
    public string Like { get; set; }="";
    public string Thanks { get; set; }="";
    public string Chat { get; set; }="";
    public string[] Heart { get; set; }=Array.Empty<string>();
    public string Festival { get; set; }="";
    public string[] Walk { get; set; }=Array.Empty<string>();
    public string Name => "Timi0v0_BTW_"+Id;
    public string Identity(string host) => Role==host ? host : "guest."+Role;

    public void Validate()
    {
        bool Bad(string s)=>string.IsNullOrWhiteSpace(s)||s.Contains('/');
        if (Bad(Id) || !Id.All(c=>c is >='A' and <='Z' or >='a' and <='z') || Bad(Role) || Season is <0 or >3 || Day is <1 or >28 ||
            Bad(Thanks) || Bad(Chat) || Bad(Festival) || Heart is not { Length:2 } || Heart.Any(Bad)
            || Bad(Love) || Bad(Like) || Walk is not { Length:4 }
            || Walk.Any(s=>s is not ("Mountain" or "Town" or "Forest" or "Beach")))
            throw new InvalidDataException("Invalid profile "+Id);
        var ids=(Love+" "+Like).Split(' ');
        if (ids.Distinct().Count()!=ids.Length || ids.Any(s=>!int.TryParse(s,out int n)||n<=0))
            throw new InvalidDataException("Invalid gift list "+Id);
    }

    public bool Known(Progress farm,string host,Guest? guest) => farm.HasMet(host)
        && farm.HasMet(Identity(host)) && (Role==host || guest!=null && guest.Id==Role && guest.Unlocked(farm));

    public string GiftData(string like,string dislike,string hate,string neutral) =>
        string.Join("/",Thanks,Love,like,Like,dislike,"",hate,"",neutral,"","");

    public string? WalkAt(int season,int time,Guest? guest,bool available,bool clear,bool holiday,bool hostFree)
    {
        if (!available || !clear || holiday) return null;
        bool free=guest==null ? hostFree && time is >=2000 and <2130 : time>=900 && time<Math.Min(guest.Start,1200);
        return free ? Walk[season] : null;
    }
}
