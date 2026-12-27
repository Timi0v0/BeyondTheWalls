using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private readonly Dictionary<Gathering,Texture2D> tableArt=new();

    private void LoadTables()
    {
        foreach (var scene in shelfArt.Keys.Where(s=>s.HasTable))
        {
            try
            {
                var image=sceneOwners[scene].ModContent.Load<Texture2D>("assets/SixChairs.png");
                if (image.Width*2!=image.Height*3) throw new InvalidDataException("Expected 3:2 table art.");
                tableArt.Add(scene,image);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Skipped table for {scene.Id}: {ex.Message}",LogLevel.Warn);
            }
        }
    }

    private GatheringStatus TableStatus(Gathering scene) =>
        scene.TableStatus(calendar!,ResidentId,Today,Game1.timeOfDay,Festival(Today));

    private string TableText(Gathering scene,string key) => FireText(scene,"table."+key);

    private void TableLetters()
    {
        foreach (var scene in tableArt.Keys)
        {
            if (TableStatus(scene)==GatheringStatus.Locked) continue;
            var memory=state!.Memories[scene.Id];
            if (memory.ShelfDay>=Today || memory.Parcel?.Day>=Today) continue;
            string id=scene.TableMail(memory.Parcel!=null);
            if (!state.LetterArchive.ContainsKey(id))
                SendArchivedLetter(id,TableText(scene,memory.Parcel==null?"letter":memory.Parcel.Choice+".mail"));
        }
    }

    private string TableHint()
    {
        foreach (var scene in tableArt.Keys)
        {
            var status=TableStatus(scene);
            if (status is GatheringStatus.Locked or GatheringStatus.Complete) continue;
            return TableText(scene,status switch {
                GatheringStatus.Busy=>"busy", GatheringStatus.Away=>"away",
                _=>state!.Memories[scene.Id].ShelfDay==Today?"tomorrow":"hours"
            });
        }
        return "";
    }

    private Gathering? SaloonTable() =>
        PlayingSolo && Game1.currentLocation?.Name=="Saloon" && !Game1.eventUp
            ? tableArt.Keys.FirstOrDefault(s=>TableStatus(s)==GatheringStatus.Ready) : null;

    private void OfferTable(Gathering scene)
    {
        string Text(string key) => TableText(scene,key);
        Game1.currentLocation.createQuestionDialogue(Text("invite"),new[] {
            new Response("Table",Text("start")), new Response("Progress",Text("progress")),
            new Response("Later",Text("later"))
        },(_,answer)=>pending=()=> {
            if (answer=="Progress") { ShowProgress(); return; }
            if (answer!="Table" || SaloonTable()!=scene) return;
            (string,Texture2D) Portrait(string part)
            {
                string key=scene.Key("table."+part);
                if (part is "welcome" or "count")
                    return (ResidentName,ResidentTexture(PortraitFile(schedule.Expression(key))));
                var member=companions[scene.Guests[part is "bark" or "soup.reply" ? 0 : 1]];
                return (member.Text("name"),member.Face(key));
            }
            Game1.activeClickableMenu=new TableMenu(Text,tableArt[scene],Portrait,table=>{
                if (SaloonTable()==scene)
                    scene.FinishTable(table,calendar!,ResidentId,Today,Game1.timeOfDay,Festival(Today));
            });
        });
    }
}
