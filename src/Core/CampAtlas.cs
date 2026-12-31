using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private WallAtlas? atlas;
    private Texture2D atlasArt=null!;

    private void LoadAtlas()
    {
        try
        {
            var data=pack.ReadJsonFile<WallAtlas>("atlas.json") ?? throw new InvalidDataException("Missing atlas.json");
            data.Validate(k=>pack.Translation.Get("atlas."+k).HasValue());
            var art=Texture("WallAtlas");
            if (art.Width!=WallAtlas.Width || art.Height!=WallAtlas.Height)
                throw new InvalidDataException("Expected 1536 x 1024 atlas art.");
            atlasArt=art;
            atlas=data;
        }
        catch (Exception ex)
        {
            Monitor.Log($"World atlas unavailable: {ex.Message}",LogLevel.Warn);
        }
    }

    private void OpenAtlas(JournalMenu journal)
    {
        if (!PlayingSolo || state==null || atlas==null) return;
        string here=Frontier.Find(Game1.currentLocation.Name)?.Id ?? (Game1.currentLocation.Name==Camp?"camp":"valley");
        var delivery=state.Memories.Values.Select(m=>m.Delivery).FirstOrDefault(d=>d?.Departed!=null);
        Game1.activeClickableMenu=new AtlasMenu(key=>T("atlas."+key),atlas,atlasArt,here,
            WallAtlas.Passage(state),delivery,journal,id=>Frontier.Status(state,TrailReady,id));
        Game1.playSound("bigSelect");
    }
}
