namespace BeyondTheWalls;

// Use the archived letter as the permanent route marker, even if the resident pack is removed.
internal static class TrailOpening
{
    private const string Prefix = "Timi0v0.BTW.Trail.Rescue.";
    public static string Mail(string route) => Prefix + route;
    public static string Record(string owner) => owner + "/red-flag";
    public static string? Delivered(Progress farm) =>
        farm.LetterArchive.ContainsKey(Mail("soup")) ? "soup" :
        farm.LetterArchive.ContainsKey(Mail("notice")) ? "notice" : null;

    public static string Route(Progress farm) => Delivered(farm) ??
        (farm.Requests.GetValueOrDefault("first-harvest")==Stage.Complete ? "soup" : "notice");

    public static bool Finish(Progress farm,string owner,int day,string choice)
    {
        if (!farm.CanWrite() || farm.HasMet(owner) || day<0 || !farm.Present(Progress.Courier,day)
            || !farm.Present(owner,day) || choice is not ("hat" or "friends" or "skip")) return false;
        if (!farm.Episodes.TryAdd(Record(owner),new EpisodeRecord { Day=day,Choice=choice })) return false;
        farm.MeetResident(owner,day);
        return true;
    }

    public static string Recall(Progress farm,string owner,string key) =>
        key=="chat.01" && farm.Episodes.TryGetValue(Record(owner),out var record)
        && record.Choice is "friends" or "hat" ? "opening."+record.Choice+".recall" : key;

    public static readonly string[] TextKeys = {
        "soup.mail","notice.mail","rumble","hint","invite","start","skip","review","progress",
        "title","place","memory","soup","notice","messenger","tree","bandage","name","south","height",
        "hat.option","friends.option","hat","friends","echo","door","warn","finish","back","next",
        "controls","hat.recall","friends.recall","after"
    };
}
