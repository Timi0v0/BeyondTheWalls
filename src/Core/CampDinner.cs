using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private GatheringStatus DinnerStatus(Gathering scene) =>
        scene.DinnerStatus(calendar!,fireCast,ResidentId,Today,Game1.timeOfDay,Festival(Today));

    private IEnumerable<string> DinnerHints()
    {
        foreach (var scene in gatherings.Where(g=>g.DinnerAt!=0))
        {
            var status = DinnerStatus(scene);
            if (status is GatheringStatus.Locked or GatheringStatus.Complete) continue;
            var food = state!.Memories[scene.Id].Dinner?.Food;
            string hint = status switch {
                _ when food=="ordered" => FireText(scene,"dinner.orderHint"),
                GatheringStatus.Away => T("fire.away"),
                GatheringStatus.Busy => T("fire.busy"),
                _ => FireText(scene,"dinner."+(food switch {
                    "bread"=>"breadHint", "vegetables"=>"readyHint", _=>"hours"
                }))
            };
            yield return "《"+FireText(scene,"dinner.title")+"》"+hint;
        }
    }

    private void PickUpDinner()
    {
        if (!PlayingSolo || Game1.currentLocation.Name!="Saloon" || Game1.eventUp) return;
        foreach (var scene in gatherings)
            if (scene.PickUpBread(state!))
            {
                Game1.drawObjectDialogue(FireText(scene,"dinner.pickup"));
                return;
            }
        if (SaloonTable() is Gathering table) OfferTable(table);
        else if (Bakery() is Gathering kitchen) OfferBake(kitchen);
    }

    private TaskSupplies DinnerStock() => new(TestMode,Inventory().Where(item =>
        Game1.player.Items[item.Slot] is StardewValley.Object vegetable
        && vegetable.Category==StardewValley.Object.VegetableCategory && vegetable.Edibility>0
        && !vegetable.questItem.Value),RemoveStock,new Cargo("(O)24",3));

    private void BeginDinner(Gathering scene)
    {
        bool Ready() => PlayingSolo && visitor!=null && guestNpc==null && Game1.currentLocation.Name==Camp
            && DinnerStatus(scene)==GatheringStatus.Ready;
        if (!Ready()) return;
        SeatGathering(scene);
        var encounter = state!.Memories[scene.Id];
        string Text(string key) => FireText(scene,"dinner."+key);
        void Line(string role,string key,Action next)
        {
            SpeakAtFire(scene,role,"dinner."+key);
            pending = next;
        }
        void Leave() => ClearGathering();
        void Choose(string prompt,string[] keys,Action<string> answer)
        {
            var options = keys.Select(k=>new Response(k,Text(k))).ToArray();
            Game1.currentLocation.createQuestionDialogue(prompt,options,(_,key) => pending = () => {
                if (Ready() && keys.Contains(key)) answer(key);
                else Leave();
            });
        }
        void Introduce()
        {
            Line(Gathering.Narration,"stakes",() =>
                Choose(Text("introduce"),new[]{"farmer","pot","later"},key => {
                    if (key=="later") { Leave(); return; }
                    Line(Gathering.Host,key+".reply",() =>
                        Line(Gathering.Narration,encounter.Choice=="egg" ? "shared" : "ending",() => {
                            if (Ready()) scene.FinishDinner(state!,Today,key);
                            Leave();
                        }));
                }));
        }
        void Serve()
        {
            if (encounter.Dinner?.Food=="bread") Line(scene.Guests[1],"bread",Introduce);
            else Line(scene.Guests[1],"sample",()=>Line(Gathering.Narration,"teach",Introduce));
        }
        void Prepare(string choice)
        {
            if (choice=="later") { Line(scene.Guests[0],"laterReply",Leave); return; }
            if (choice=="order")
            {
                scene.OrderBread(state!);
                Line(Gathering.Narration,"ordered",Leave);
                return;
            }
            var vegetables=DinnerStock();
            var plan = Gathering.Vegetables(vegetables.Items);
            if (plan.Length==0) { Line(Gathering.Narration,"missing",Leave); return; }
            string list = TestMode?T("test.dinner"):string.Join("、",plan.Select(i=>Game1.player.Items[i.Slot].DisplayName+" × "+i.Count));
            Choose(Text("confirm")+list,new[]{"give","later"},key => {
                if (key!="give") { Leave(); return; }
                if (scene.Cook(state!,plan,vegetables.Items,vegetables.Remove)) Serve();
                else Line(Gathering.Narration,"missing",Leave);
            });
        }
        if (encounter.Dinner?.Prepared==true) Serve();
        else Line(Gathering.Host,"opening",() => Choose(Text("choose"),new[]{"vegetables","order","later"},Prepare));
    }
}
