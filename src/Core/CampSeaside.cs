using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private readonly Dictionary<Gathering,(Texture2D Map,Texture2D Beach)> seaArt=new();
    private bool seaPrompted;
    private NPC? seaVisitor;

    private void LoadSeaside()
    {
        foreach (var (scene,owner) in sceneOwners.Where(pair=>pair.Key.HasSea))
        {
            try
            {
                if (scene.SeaGuests.Any(id=>!companions.ContainsKey(id)))
                    throw new InvalidDataException("Missing seaside companion.");
                Texture2D Art(string name)
                {
                    var art=owner.ModContent.Load<Texture2D>($"assets/{name}.png");
                    if (art.Width*2!=art.Height*3) throw new InvalidDataException("Expected 3:2 seaside art.");
                    return art;
                }
                seaArt.Add(scene,(Art("SeaMap"),Art("FirstSea")));
            }
            catch (Exception ex)
            {
                Monitor.Log($"Skipped seaside invitation for {scene.Id}: {ex.Message}",LogLevel.Warn);
            }
        }
    }

    private static bool Sunny()
    {
        var farm=Game1.getFarm();
        return !farm.IsRainingHere() && !farm.IsSnowingHere() && !farm.IsGreenRainingHere()
            && !farm.IsLightningHere() && !farm.IsDebrisWeatherHere();
    }

    private string SeaText(Gathering scene,string part) => FireText(scene,"sea."+part);
    private SeaStatus SeaState(Gathering scene) =>
        scene.SeaState(calendar!,ResidentId,Today,Game1.timeOfDay,Festival(Today),Sunny());
    private Gathering? HomeSea() => PlayingSolo && !Game1.eventUp && Game1.currentLocation.Name is "Farm" or "FarmHouse"
        ? seaArt.Keys.FirstOrDefault(scene=>SeaState(scene)==SeaStatus.Ready) : null;

    private string SeaHint()
    {
        foreach (var scene in seaArt.Keys)
        {
            var status=SeaState(scene);
            if (status is SeaStatus.Locked or SeaStatus.Complete) continue;
            return SeaText(scene,status switch {
                SeaStatus.Tomorrow=>"tomorrow", SeaStatus.Weather=>"weather", SeaStatus.Busy=>"busy",
                SeaStatus.Away=>"away", _=>state!.Memories[scene.Id].Sea==null?"hours":"rebook"
            });
        }
        return "";
    }

    private void GreetAtDoor()
    {
        if (seaPrompted || HomeSea() is not Gathering scene || state!.Memories[scene.Id].Sea!=null) return;
        InviteSea(scene);
    }

    private void RemoveSeaVisitor()
    {
        if (seaVisitor==null) return;
        seaVisitor.currentLocation?.characters.Remove(seaVisitor);
        seaVisitor=null;
    }

    private NPC SeaSpeaker(string part)
    {
        var sprite=new AnimatedSprite(ResidentPack.ModContent.GetInternalAssetName("assets/visitor.png").BaseName,
            0,schedule.FrameWidth,schedule.FrameHeight);
        return new NPC(sprite,Vector2.Zero,2,NpcName) {
            AllowDynamicAppearance=false, Portrait=ResidentTexture(PortraitFile(schedule.Expression("sea."+part))),
            displayName=ResidentName, farmerPassesThrough=true, currentLocation=Game1.currentLocation
        };
    }

    private void InviteSea(Gathering scene)
    {
        string Text(string key) => SeaText(scene,key);
        bool again=state!.Memories[scene.Id].Sea?.Deferred!=null;
        seaPrompted=true;
        NPC? speaker=again ? null : SeaSpeaker("invite");
        // Farm layouts vary. Keep the named invitation even without a free doorstep.
        if (speaker!=null && Game1.currentLocation is Farm farm)
        {
            var door=farm.GetMainFarmHouseEntry();
            foreach (var offset in new Point[] { new(1,1),new(-1,1),new(1,2),new(-1,2),
                new(0,2),new(2,2),new(-2,2),new(1,3),new(-1,3) })
            {
                var tile=new Vector2(door.X+offset.X,door.Y+offset.Y);
                if (tile.ToPoint()==Game1.player.TilePoint ||
                    farm.IsTileBlockedBy(tile,collisionMask:CollisionMask.All & ~CollisionMask.Flooring)) continue;
                speaker.Position=tile*64;
                FaceFarmer(speaker);
                farm.characters.Add(speaker);
                seaVisitor=speaker;
                break;
            }
        }
        string prompt=again?Game1.player.Name+"　"+Text("ask"):ResidentName+"　"+Text("invite");
        Game1.currentLocation.createQuestionDialogue(prompt,new[] {
            new Response("Go",Text(again?"again":"accept")), new Response("Later",Text(again?"stay":"later")),
            new Response("Progress",Text("progress"))
        },(_,answer)=>pending=()=> {
            if (answer=="Progress") { ShowProgress(); return; }
            if (HomeSea()!=scene) return;
            if (answer=="Later" && !again && scene.DeferSea(calendar!,ResidentId,Today,Game1.timeOfDay,Festival(Today),Sunny()))
                Game1.DrawDialogue(new Dialogue(SeaSpeaker("wait"),null,Text("wait")));
            if (answer!="Go") return;
            (string,Texture2D) Portrait(string part)
            {
                if (part is "call" or "water.reply" or "draw.reply")
                {
                    var guest=companions[scene.SeaGuests[part=="water.reply"?0:1]];
                    return (guest.Text("name"),guest.Face($"guest.{guest.Data.Id}.trusted"));
                }
                return (ResidentName,ResidentTexture(PortraitFile(schedule.Expression("sea."+part))));
            }
            var art=seaArt[scene];
            var author=state!.Episodes[ResidentId+"/"+scene.RequiresEpisode].Choice;
            var visit=new FirstSea(again,author);
            Game1.activeClickableMenu=new SeaMenu(Text,visit,art.Map,art.Beach,Portrait,()=>{
                if (HomeSea()==scene)
                    scene.FinishSea(visit,calendar!,ResidentId,Today,Game1.timeOfDay,Festival(Today),Sunny());
            });
        },speaker);
    }
}
