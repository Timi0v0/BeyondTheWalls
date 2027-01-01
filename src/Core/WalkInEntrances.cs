using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using xTile.Tiles;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private GameLocation? entranceLocation;
    private readonly List<Warp> entranceWarps=new();
    private readonly List<(int X,int Y,Tile Before,Tile After)> entranceTiles=new();

    // Only touch the six cliff cells inside the approach. Keep their graphics and
    // make private tile copies so other instances of the same tile stay solid.
    private void OpenEntrance(GameLocation location)
    {
        var gate=Frontier.Entrance(location.Name,state!,TrailReady);
        if (gate==null || Game1.getLocationFromName(gate.To)==null) return;
        var layer=location.Map.GetLayer("Buildings");
        if (layer==null || gate.X+gate.Radius>=layer.LayerWidth || gate.Y+1>=layer.LayerHeight) return;
        var approach=gate.Approach().ToArray();
        if (approach.Any(p=>layer.Tiles[p.X,p.Y] is not StaticTile
            || location.doesTileHaveProperty(p.X,p.Y,"Action","Buildings")!=null
            || location.doesTileHaveProperty(p.X,p.Y,"TouchAction","Back")!=null
            || location.warps.Any(w=>w.X==p.X && w.Y==p.Y)))
        {
            Monitor.LogOnce($"Another map occupies the entrance in {location.Name}.",LogLevel.Warn);
            return;
        }
        entranceLocation=location;
        foreach (var (x,y) in approach)
        {
            var old=layer.Tiles[x,y];
            var tile=new StaticTile(layer,old.TileSheet,old.BlendMode,old.TileIndex);
            foreach (var property in old.Properties) tile.Properties[property.Key]=property.Value;
            tile.Properties["Passable"]="T";
            entranceTiles.Add((x,y,old,tile));
            layer.Tiles[x,y]=tile;
            if (y!=gate.Y) continue;
            var warp=new Warp(x,y,gate.To,gate.Landing.X,gate.Landing.Y,false);
            entranceWarps.Add(warp);
            location.warps.Add(warp);
        }
    }

    private void ClearEntrance()
    {
        if (entranceLocation==null) return;
        foreach (var warp in entranceWarps) entranceLocation.warps.Remove(warp);
        foreach (var (x,y,before,after) in entranceTiles)
        {
            var layer=after.Layer;
            if (layer.Tiles[x,y]==after) layer.Tiles[x,y]=before;
        }
        entranceTiles.Clear();
        entranceWarps.Clear();
        entranceLocation=null;
    }

    private void DrawEntrance(SpriteBatch b,GameLocation location)
    {
        if (location!=entranceLocation) return;
        bool mountain=location.Name==Frontier.Mountain;
        var gate=mountain?Frontier.Stairs:Frontier.Mouth;
        int width=mountain?384:448;
        var bottom=Game1.GlobalToLocal(Game1.viewport,new Vector2(gate.X*64+32,(gate.Y+2)*64+6));
        var bounds=new Rectangle((int)bottom.X-width/2,(int)bottom.Y-width*2/3,width,width*2/3);
        b.Draw(mountain?stepsArt:mouthArt,bounds,null,Color.White,0,Vector2.Zero,SpriteEffects.None,.001f);
    }
}
