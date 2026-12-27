using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private readonly Dictionary<Gathering,Texture2D> shelfArt = new();
    private bool shelfReminder;

    private void LoadShelves()
    {
        foreach (var (scene,owner) in sceneOwners.Where(p=>p.Key.HasShelf))
        {
            try
            {
                if (scene.Guests.Any(id=>!companions.ContainsKey(id)))
                    throw new InvalidDataException("Missing companion portrait.");
                var image=owner.ModContent.Load<Texture2D>("assets/Cupboard.png");
                if (image.Width*2!=image.Height*3) throw new InvalidDataException("Expected 3:2 shelf art.");
                shelfArt.Add(scene,image);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Skipped cupboard for {scene.Id}: {ex.Message}",LogLevel.Warn);
            }
        }
    }

    private GatheringStatus ShelfStatus(Gathering scene) =>
        scene.ShelfStatus(calendar!,ResidentId,Today,Game1.timeOfDay,Festival(Today));

    private string ShelfText(Gathering scene,string key) => FireText(scene,"shelf."+key);

    private string ShelfHint()
    {
        foreach (var scene in shelfArt.Keys)
        {
            var status=ShelfStatus(scene);
            if (status is GatheringStatus.Locked or GatheringStatus.Complete) continue;
            if (state!.Memories[scene.Id].Dinner?.Day==Today) return ShelfText(scene,"tomorrow");
            if (status==GatheringStatus.Away) return ShelfText(scene,"away");
            if (status==GatheringStatus.Busy) return ShelfText(scene,"busy");
            return ShelfText(scene,"hours");
        }
        return "";
    }

    private Gathering? HomeShelf() =>
        Game1.currentLocation?.Name is "Farm" or "FarmHouse" && PlayingSolo && !Game1.eventUp
            ? shelfArt.Keys.FirstOrDefault(s=>ShelfStatus(s)==GatheringStatus.Ready) : null;

    private void ShowProgress() =>
        Game1.drawObjectDialogue(string.Join("^",new[] { Summary(), SeaHint(), TableHint(), ShelfHint(), EpisodeHint(), VisitSummary(),
            TripSummary(), BuildSummary(), WorldSummary(), FireSummary() }.Where(s=>s.Length>0)));

    private void OfferShelf(Gathering scene)
    {
        string Text(string key) => ShelfText(scene,key);
        Game1.currentLocation.createQuestionDialogue(Text("invite"),new[] {
            new Response("Shelf",Text("start")), new Response("Progress",Text("progress")),
            new Response("Later",Text("later"))
        },(_,key)=>pending=()=> {
            if (key=="Progress") { ShowProgress(); return; }
            if (key!="Shelf" || HomeShelf()!=scene) return;
            var eren=companions[scene.Guests[1]];
            var face=ResidentTexture(PortraitFile(schedule.Expression(scene.Key("shelf.armin"))));
            string identity=state!.Memories[scene.Id].Dinner!.Introduction!;
            var greeting=ResidentTexture(PortraitFile(schedule.Expression(scene.Key("shelf."+identity))));
            Game1.activeClickableMenu=new ShelfMenu(Text,shelfArt[scene],identity,
                eren.Text("name"),eren.Face(scene.Key("shelf.eren")),ResidentName,greeting,face,finished=>{
                    if (HomeShelf()==scene)
                        scene.FinishShelf(finished,calendar!,ResidentId,Today,Game1.timeOfDay,Festival(Today));
                });
        });
    }
}
