using System.Text.Json;
using BeyondTheWalls;

internal static class DeliveryChecks
{
    public static void Run(Action<bool,string> check)
    {
        T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText("content/"+path+".json"))!;
        var crew=Read<CompanionPack>("Scouts/companions");
        var earlier=Read<CompanionPack>("Reunion/companions");
        var cast=earlier.Members.Concat(crew.Members).ToArray();
        var jobs=Read<Supply[]>("Base/requests");
        var text=Read<Dictionary<string,string>>("Scouts/i18n/default");
        var scene=crew.Scenes.Single(s=>s.HasDelivery);
        var host=crew.Host!;
        string D(string part) => text[scene.Key("delivery."+part)];
        bool Valid(string missing="")
        {
            try { Gathering.Validate(crew.Scenes,cast,jobs,k=>k!=missing && !string.IsNullOrWhiteSpace(text.GetValueOrDefault(k))); }
            catch (InvalidDataException) { return false; }
            return true;
        }
        var ids=scene.DeliveryCast;
        check(Valid() && !Valid(scene.Key("delivery.mail")) && !Valid(scene.Key("delivery.pack")),"delivery text validated");
        check(ids.Select(id=>id.Split('.').Last()).SequenceEqual(new[]{"jean","sasha","connie"}),"delivery roles");
        scene.DeliveryCast=new[]{ids[0],ids[1],ids[0]};
        check(!Valid(),"duplicate role rejected");
        scene.DeliveryCast=ids;

        var tray=new BreadTray();
        check(!tray.Advance(6) && tray.Advance(4) && !tray.Advance(4) && tray.Count==1,"single portion per slot");
        check(tray.Advance() && tray[0] && tray.Advance(5) && tray.Advance(3) && tray.Advance() && tray.Advance()
            && tray.Count==6 && !tray.Baked,"mouse and keyboard fill one tray");
        check(!tray.Advance(2) && tray.Advance() && tray.Baked && !tray.Packed,"baking does not pack");
        check(new BreadTray().Count==0 && tray.Advance() && tray.Packed && !tray.Advance(),"retry or pack once");

        foreach (string choice in new[]{"kitchen","ledger"})
        foreach (bool bake in new[]{false,true})
        {
            var farm=new Progress();
            var id=scene.Id;
            SharedMemory Memory() => farm.Memories[id];
            Objective Guide() => new TaskGuide(new VisitCalendar(farm,cast,_=>false),5,1500,false,host,k=>k)
                .BreadRun(scene,cast,D,0,"bread",d=>d.ToString());
            void Reload()
            {
                var json=JsonSerializer.Serialize(farm).Replace("\"Delivery\":null,","");
                farm=JsonSerializer.Deserialize<Progress>(json)!;
                check(!SaveMigration.Upgrade(farm,()=>throw new Exception()),"compatible delivery record");
            }
            check(!scene.AcceptDelivery(farm,host,3),"requires key decision");
            farm.Memories[id]=new SharedMemory { Day=3, Choice=choice, Name="队员",
                Participants=scene.Guests.Select(g=>"guest."+g).Append(host).ToArray(),
                Trusted="guest."+scene.Choices[choice] };
            Reload();
            int trust=farm.Trust(Memory().Trusted);
            var notice=Guide();
            check(notice is { Main:true, Target:Destination.Board, Ready:true } && notice.Action==D("notice"),"guide starts at board");
            check(!scene.OffersDelivery(farm,"unknown",3) && !scene.OffersDelivery(farm,host,2)
                && scene.OffersDelivery(farm,host,3),"original cast, no sea prerequisite");
            check(!scene.PrepareBread(farm,host,3,false) && scene.AcceptDelivery(farm,host,3)
                && !scene.AcceptDelivery(farm,host,3),"accept once before preparation");
            var stock=new List<Stock> { new(0,Delivery.Bread,2,2), new(1,"(O)24",99,0),new(2,Delivery.Bread,3,0) };
            var used=new List<(int,int)>();
            bool Send(int time,bool holiday=false) =>
                scene.SendBread(farm,host,cast,5,time,holiday,stock,(i,n)=>used.Add((i,n)),D("mail"));
            check(!Send(1500) && used.Count==0 && farm.AwayUntil.Count==0,"five loaves plus unrelated stock stays intact");
            check(Guide() is { Hours:"15:00–19:50", Ready:false },"guide uses actual hours");
            check(!scene.PrepareBread(farm,host,3,true) && scene.PrepareBread(farm,host,3,false),"bake invitation required");
            Reload();
            check(Memory().Delivery is { WantsBake:true,Baked:null } && !Send(1500),"closing kitchen does not grant bread");
            check(Guide().Target==Destination.Saloon && Guide().Id==notice.Id,"keep pin through saloon detour");
            if (bake)
            {
                check(scene.PrepareBread(farm,host,4,true) && !scene.PrepareBread(farm,host,4,true),"one reserved batch");
                stock.Clear();
                check(Guide() is { Target:Destination.Board, Ready:true },"reserved batch routes back to camp");
            }
            else stock.Add(new(3,Delivery.Bread,1,0));
            Reload();
            if (choice=="ledger") Memory().Sea=new SeaVisit { Deferred=4 };
            check(!Send(1450) && !Send(2000) && !Send(1500,true) && used.Count==0,"closed hours and festival");
            farm.Travel(ids[1],6);
            check(!Send(1530) && used.Count==0,"absent partner blocks handoff");
            farm.AwayUntil.Clear();
            check(scene.CanSend(farm,host,cast,5,1500,false) && Memory().Delivery!.Departed==null
                && used.Count==0,"preview has no cost");
            check(Send(1950) && !Send(1950) && !scene.PrepareBread(farm,host,5,true),"last time slot, no second send");
            check(Guide() is { Target:Destination.Mail, Hours:"6", Ready:false },"guide points home for reply");
            check(bake?used.Count==0:used.SequenceEqual(new[]{(2,3),(3,1),(0,2)}),"use reserved batch or spend exact six");
            check(!farm.Present(ids[0],5) && !farm.Present(ids[1],5) && farm.Present(ids[2],5)
                && farm.Present(host,5),"only the two carriers leave");
            Reload();
            int letters=0;
            void Archive(string key,string value) { letters++; farm.LetterArchive.Add(key,value); }
            Delivery.SendDue(farm,5,Archive);
            check(letters==0,"no same-day return");
            farm.BeginWorldDay(6);
            Delivery.SendDue(farm,6,Archive);
            Reload();
            Delivery.SendDue(farm,7,Archive);
            check(letters==1 && farm.LetterArchive[Delivery.MailId(id)]==D("mail")
                && Memory().Delivery is { Returned:6, Letter:null } && farm.AwayUntil.Count==0,"mail delivered once without content pack");
            check(!scene.OffersDelivery(farm,host,7) && !scene.AcceptDelivery(farm,host,7)
                && farm.Trust(Memory().Trusted)==trust && Memory().Choice==choice
                && Memory().Sea?.Deferred==(choice=="ledger"?4:(int?)null),"preserve key, trust and sea");
            Memory().Delivery!.Returned=5;
            check(!Memory().Valid(),"reject impossible return");
        }
    }
}
