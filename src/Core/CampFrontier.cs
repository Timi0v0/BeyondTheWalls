using System.Xml.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.Mods;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private bool trailInstalled;
    private readonly Dictionary<string,Texture2D> trailArtByLocation=new();
    private bool TrailReady => trailInstalled && trailArtByLocation.Count==Frontier.Sites.Length;
    private string FieldText(string key)=>T("frontier."+key);

    private void PrepareFrontier()
    {
        try
        {
            foreach (var site in Frontier.Sites)
            {
                if (!pack.HasFile(site.Image)) throw new InvalidDataException("Missing "+site.Image);
                Frontier.Validate(site,XDocument.Load(Path.Combine(pack.DirectoryPath,site.Map)));
            }
            trailInstalled=true;
        }
        catch (Exception ex) { Monitor.Log($"Mountain trail disabled: {ex.Message}",LogLevel.Warn); }
    }

    private void LoadTrailArt()
    {
        if (!trailInstalled) return;
        try
        {
            mouthArt=Texture("TunnelMouth");
            foreach (var site in Frontier.Sites)
            {
                var art=Texture(site.File);
                if (art.Width!=1536 || art.Height!=1024) throw new InvalidDataException("Unexpected size: "+site.Image);
                trailArtByLocation[site.Name]=art;
            }
        }
        catch (Exception ex)
        {
            trailArtByLocation.Clear();
            Monitor.Log($"Mountain trail art unavailable: {ex.Message}",LogLevel.Warn);
        }
    }

    private void RegisterTrail(IDictionary<string,LocationData> locations)
    {
        foreach (var site in Frontier.Sites)
            locations[site.Name]=new LocationData {
                DisplayName=T("atlas.place."+site.Id), ExcludeFromNpcPathfinding=true, CanHaveGreenRainSpawns=false,
                CreateOnLoad=new CreateLocationData { MapPath=pack.ModContent.GetInternalAssetName(site.Map).BaseName }
            };
    }

    private bool ArriveOnTrail(GameLocation location)
    {
        if (Frontier.Find(location.Name) is not FieldSite site) return false;
        if (!PlayingSolo || !TrailReady || !Frontier.Unlocked(state!)) { pending=Return; return true; }
        if (Frontier.Visit(state!,site,Today)) Game1.showGlobalMessage(FieldText("arrive."+site.Id));
        guideDirty=true;
        return true;
    }

    private void TakeGate(TrailGate gate)
    {
        if (gate.Outward && !Frontier.CanEnter(state!))
        {
            Game1.drawObjectDialogue(FieldText(Frontier.Unlocked(state!)?"closed":"locked"));
            return;
        }
        var (x,y)=gate.Landing;
        try
        {
            if (!TrailReady || Game1.getLocationFromName(gate.To) is not GameLocation dest ||
                dest.Map.GetLayer("Back").Tiles[x,y]==null || dest.Map.GetLayer("Buildings").Tiles[x,y]!=null ||
                dest.IsTileBlockedBy(new Vector2(x,y))) throw new InvalidDataException("Missing or obstructed destination.");
            Game1.warpFarmer(gate.To,x,y,gate.Facing);
        }
        catch (Exception ex)
        {
            Monitor.LogOnce($"Trail to {gate.To} unavailable: {ex.Message}",LogLevel.Warn);
            Game1.showGlobalMessage(FieldText("missing"));
            if (gate.From!=Camp) Return();
        }
    }

    private bool WalkTrail()
    {
        var loc=Game1.currentLocation;
        if (Frontier.Find(loc.Name)==null || Game1.fadeToBlack) return false;
        var p=Game1.player.TilePoint;
        foreach (var g in Frontier.Gates)
        {
            if (g.From!=loc.Name || !g.On(p.X,p.Y)) continue;
            if (g.Outward && !Frontier.CanEnter(state!)) continue;
            TakeGate(g);
            return true;
        }
        // Occasional local cues only. The valley's weather and music remain under game control.
        if (Game1.ticks%900==0)
        {
            if (loc.Name==Frontier.Tunnel.Name && p.X>=20) loc.localSound("dropItemInWater",new Vector2(36,14));
            if (loc.Name==Frontier.Birch.Name && Math.Abs(p.Y-17)<=5) loc.localSound("waterSlosh",new Vector2(24,17));
        }
        return false;
    }

    private TrailGate? NearbyGate()
    {
        var p=Game1.player.TilePoint;
        string loc=Game1.currentLocation.Name;
        return Array.Find(Frontier.Gates,g=>g.From==loc &&
            (g==Frontier.Stairs || g==Frontier.Mouth
                ? entranceLocation==Game1.currentLocation && Game1.player.FacingDirection==0
                    && Math.Abs(p.X-g.X)<=g.Radius && p.Y>=g.Y && p.Y<=g.Y+2
                : g.Near(p.X,p.Y)));
    }

    private static TrailClue? NearbyClue() => Frontier.Find(Game1.currentLocation.Name)?.Clues
        .FirstOrDefault(c=>Near(new Point(c.X,c.Y),2));

    private bool TrailAction()
    {
        if (NearbyClue() is not TrailClue c) return false;
        var site=Frontier.Find(Game1.currentLocation.Name)!;
        state!.TrailInspections.Add(site.Id+"/"+c.Key);
        guideDirty=true;
        Game1.drawObjectDialogue(FieldText("clue."+c.Key));
        return true;
    }

    private void DrawTrailPrompt(SpriteBatch b)
    {
        if (!Context.IsPlayerFree) return;
        if (NearbyGate() is TrailGate g)
        {
            string label=g==Frontier.Stairs?T("trail"):FieldText(g==Frontier.Downhill?"down":
                g.To==Camp?"back":g.To==Frontier.Birch.Name?"forward":"pass");
            var p=Game1.GlobalToLocal(Game1.viewport,new Vector2(g.X*64+32,g.Y*64-4));
            if (g==Frontier.Stairs || g==Frontier.Mouth) p.Y-=96;
            else if (g==Frontier.Downhill) p.Y-=64;
            DrawLabel(b,p,label);
        }
        else if (NearbyClue() is TrailClue clue)
            DrawLabel(b,Game1.GlobalToLocal(Game1.viewport,new Vector2(clue.X*64+32,clue.Y*64-8)),FieldText("inspect"));
    }

    private void DrawFrontier(object? sender,RenderingStepEventArgs e)
    {
        if (e.Step!=RenderSteps.World_Sorted || !Context.IsWorldReady) return;
        var loc=Game1.currentLocation;
        var b=e.SpriteBatch;
        if (PlayingSolo && !Game1.eventUp) DrawEntrance(b,loc);
        if (!trailArtByLocation.TryGetValue(loc.Name,out var art)) return;
        // One textured plane beneath the sorted actors. TMX owns the walkable cells.
        var origin=Game1.GlobalToLocal(Game1.viewport,Vector2.Zero);
        b.Draw(art,origin,null,Color.White,0,Vector2.Zero,2,SpriteEffects.None,0f);
        bool mine=loc.Name==Frontier.Tunnel.Name;
        float t=Game1.ticks/60f;
        for (int i=0;i<22;i++)
        {
            float x=mine?1130+i*9:50+i*66;
            if (!mine && x>655 && x<870) continue;
            float y=(mine?466:545)+MathF.Sin(i*17.7f)*23;
            float glow=Math.Max(0,MathF.Sin(t*2.5f+i*13.8f));
            var glint=origin+new Vector2(x+MathF.Sin(t+i)*6,y)*2;
            b.Draw(Game1.staminaRect,new Rectangle((int)glint.X,(int)glint.Y,(int)(14*glow)+2,3),
                null,Color.White*(glow*.8f),0,Vector2.Zero,SpriteEffects.None,.001f);
        }
    }
}
