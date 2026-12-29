using System.Text.Json;
using BeyondTheWalls;

internal static class PeopleChecks
{
    public static void Run(Action<bool,string> check)
    {
        T Load<T>(string p) => JsonSerializer.Deserialize<T>(File.ReadAllText("content/"+p+".json"))!;
        var packs=new[]{"Armin","Reunion","Scouts"};
        var profiles=packs.SelectMany(n=>Load<Person[]>(n+"/people")).ToArray();
        var cast=packs.Skip(1).SelectMany(n=>Load<CompanionPack>(n+"/companions").Members).ToArray();
        var host=Load<CompanionPack>("Reunion/companions").Host!;
        check(profiles.Length==6 && profiles.Select(p=>p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==6,"six unique villagers");
        check(profiles.Select(p=>p.Role).Order().SequenceEqual(cast.Select(g=>g.Id).Append(host).Order()),"complete cast");
        foreach (var p in profiles)
        {
            p.Validate();
            var guest=cast.SingleOrDefault(g=>g.Id==p.Role);
            var farm=new Progress();
            check(!p.Known(farm,host,guest),"intro hidden "+p.Id);
            farm.MeetResident(host,1);
            farm.MeetResident(p.Identity(host),2);
            if (guest!=null)
            {
                check(!p.Known(farm,host,guest),"fire unlock required "+p.Id);
                farm.Memories[guest.UnlockScene!]=new SharedMemory { Day=2, Trusted=p.Identity(host) };
            }
            check(p.Known(farm,host,guest),"old meeting restored "+p.Id);
            var tastes=p.GiftData("a","b","c","d").Split('/');
            check(tastes.Length==11 && tastes[1]==p.Love && tastes[3]==p.Like,"native tastes "+p.Id);
            int start=guest==null?2000:900;
            string? Map(int time,bool here=true,bool sunny=true,bool festival=false,bool free=true)=>
                p.WalkAt(0,time,guest,here,sunny,festival,free);
            check(Map(start)==p.Walk[0] && Map(start-10)==null && Map(guest?.Start??2130)==null,"duty before walk "+p.Id);
            check(Map(start,false)==null && Map(start,sunny:false)==null && Map(start,festival:true)==null,"absence and weather "+p.Id);
            if (guest==null) check(Map(start,free:false)==null,"prioritize deliveries over walks");
            for(int season=0;season<4;season++)
                check(p.WalkAt(season,start,guest,true,true,false,true)==p.Walk[season],"season "+p.Id);
        }
        var invalid=profiles[0];
        bool Reject()
        {
            try { invalid.Validate(); return false; }
            catch(InvalidDataException) { return true; }
        }
        invalid.Day=29;
        check(Reject(),"bad birthday");
        invalid.Day=2;
        invalid.Like=invalid.Love;
        check(Reject(),"duplicate gift");
    }
}
