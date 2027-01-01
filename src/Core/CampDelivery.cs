using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private Gathering? DeliveryScene() => state==null ? null :
        gatherings.FirstOrDefault(s=>s.OffersDelivery(state,ResidentId,Today));

    private TaskSupplies BreadStock() => new(TestMode,Inventory().Where(i=>i.Id==Delivery.Bread
        && Game1.player.Items[i.Slot] is StardewValley.Object item && !item.questItem.Value),
        RemoveStock,new Cargo(Delivery.Bread,Delivery.Quantity));

    private string DeliveryHours(Gathering scene) => TaskGuide.DeliveryHours(scene,fireCast);

    private bool CanSendNow(Gathering scene) =>
        scene.CanSend(state!,ResidentId,fireCast,Today,Game1.timeOfDay,Festival(Today));

    private BoardRow DeliveryRow(Gathering scene)
    {
        string D(string key) => FireText(scene,"delivery."+key);
        var item=ItemRegistry.GetDataOrErrorItem(Delivery.Bread);
        var memory=state!.Memories[scene.Id];
        var run=memory.Delivery;
        int count=BreadStock().Count(Delivery.Bread);
        bool enough=run?.Baked!=null || count>=Delivery.Quantity, sent=run?.Departed!=null;
        string detail=run?.Baked!=null?D("batch"):$"{item.DisplayName} × {Delivery.Quantity}　·　{StockLabel(count)}";
        string hint=sent?D("tomorrow"):run==null?FireText(scene,memory.Choice+".board"):
            run.WantsBake && run.Baked==null?D("visit"):DeliveryHours(scene)+"　"+D(enough?"meet":"go");
        return new BoardRow(item.GetTexture(),item.GetSourceRect(),D("title"),detail,hint,
            T("board."+(sent?"sent":run==null?"available":enough && CanSendNow(scene)?"ready":"accepted")),
            sent?null:D(run==null?"read":enough?"ready":"go"),sent?null:()=> {
                Game1.exitActiveMenu();
                pending=()=>OpenDelivery(scene);
            });
    }

    private void OpenDelivery(Gathering scene)
    {
        bool Here() => PlayingSolo && Game1.currentLocation.Name==Camp && DeliveryScene()==scene;
        if (!Here()) return;
        string D(string key) => FireText(scene,"delivery."+key);
        void Ask(string prompt,string[] keys,Action<string> next) =>
            Game1.currentLocation.createQuestionDialogue(prompt,keys.Select(k=>new Response(k,D(k))).ToArray(),
                (_,answer)=>pending=()=> { if (Here()) next(answer); });

        void Say(int index,string line,Action? next=null)
        {
            if (!Here()) return;
            var id=scene.DeliveryCast[index];
            var member=companions.GetValueOrDefault(id);
            if (member?.Actor is NPC actor && !actor.IsInvisible)
            {
                actor.Portrait=member.Face(scene.Key("delivery."+line));
                Game1.DrawDialogue(new Dialogue(actor,null,D(line)));
            }
            else Game1.drawObjectDialogue((member?.Text("name")??T($"guest.{id}.name"))+"　"+D(line));
            pending=next;
        }

        void Confirm()
        {
            if (!CanSendNow(scene)) { Game1.drawObjectDialogue(DeliveryHours(scene)+"　"+D("away")); return; }
            bool baked=state!.Memories[scene.Id].Delivery!.Baked!=null;
            Ask(D("confirm")+"　"+(TestMode&&!baked?T("test.confirm"):D(baked?"batch":"cost")),new[]{"give","later"},answer=>{
                if (answer!="give") { Say(0,"wait"); return; }
                if (!CanSendNow(scene)) { Game1.drawObjectDialogue(D("away")); return; }
                var bread=BreadStock();
                if (!scene.SendBread(state!,ResidentId,fireCast,Today,Game1.timeOfDay,Festival(Today),bread.Items,bread.Remove,D("mail")))
                { Say(0,"short"); return; }
                SyncCompanions();
                UpdateBoard(Game1.currentLocation);
                Game1.drawObjectDialogue(D("sent"));
            });
        }

        void Prepare()
        {
            if (!Here()) return;
            var run=state!.Memories[scene.Id].Delivery;
            if (run==null || run.Departed!=null) return;
            if (run.Baked!=null) { Confirm(); return; }
            Ask(D("prepare"),new[]{"own","help","later"},answer=>{
                if (answer=="help" && scene.PrepareBread(state!,ResidentId,Today,false)) Game1.drawObjectDialogue(D("kitchen"));
                if (answer!="own") return;
                if (BreadStock().Count(Delivery.Bread)<Delivery.Quantity) Say(0,"short");
                else Confirm();
            });
        }

        if (state!.Memories[scene.Id].Delivery!=null) { Prepare(); return; }
        Ask(D("post"),new[]{"accept","later"},answer=>{
            if (answer=="accept" && scene.AcceptDelivery(state!,ResidentId,Today))
                Say(1,"sasha",()=>Say(2,"connie",()=>Say(0,"jean",Prepare)));
        });
    }

    private Gathering? Bakery() =>
        PlayingSolo && Game1.currentLocation?.Name=="Saloon" && !Game1.eventUp && DeliveryScene() is Gathering s
        && state!.Memories[s.Id].Delivery is { WantsBake:true, Baked:null, Departed:null } ? s : null;

    private void OfferBake(Gathering scene)
    {
        string D(string key) => FireText(scene,"delivery."+key);
        Game1.currentLocation.createQuestionDialogue(D("invite"),new[]{
            new Response("Start",D("start")),new Response("Later",D("later"))
        },(_,answer)=>pending=()=> {
            if (answer!="Start" || Bakery()!=scene) return;
            Game1.activeClickableMenu=new BakeMenu(D,()=> {
                if (Bakery()==scene && scene.PrepareBread(state!,ResidentId,Today,true))
                    pending=()=>Game1.drawObjectDialogue(D("packed"));
            });
        });
    }
}
