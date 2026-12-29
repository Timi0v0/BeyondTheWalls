using Microsoft.Xna.Framework;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Pathfinding;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private const string EggDay="Data/Festivals/spring13";

    // Additional actors join the public gathering only. The egg hunt keeps its original cast.
    private void AddFestivalGuests(IDictionary<string,string> data)
    {
        if (!PlayingSolo || state==null || calendar==null) return;
        Point[] places={new(23,58),new(24,58),new(37,63),new(38,63),new(43,64),new(44,64)};
        var cast=people.Values.Where(p=>p.Actor!=null && (p.Member==null
            ? state.Present(Progress.Courier,Today) && state.Present(ResidentId,Today)
            : calendar.Present(p.Member.Data,Today))).Take(places.Length).ToArray();
        if (cast.Length==0) return;
        foreach (var p in cast) data[p.Name]=p.Profile.Festival;
        const string key="Set-Up_additionalCharacters";
        foreach (var field in data.Keys.Where(k=>k.StartsWith(key+"_y",StringComparison.Ordinal)).Append(key).ToArray())
        {
            data.TryGetValue(field,out var old);
            var extra=cast.Select((p,i)=>$"{p.Name} {places[i].X} {places[i].Y} {(i%2==0?1:3)}");
            data[field]=string.Join("/",new[]{old?.Trim('/')}.Concat(extra).Where(s=>!string.IsNullOrWhiteSpace(s)));
        }
    }

    private static Point? FindWalk(GameLocation location,int index)
    {
        Point anchor=location.Name switch {
            "Town"=>new(38,55), "Forest"=>new(74,19), "Beach"=>new(35,13), _=>new(26,28)
        };
        bool Open(Point p) => location.isTileOnMap(p.ToVector2())
            && !location.IsTileBlockedBy(p.ToVector2()) && !location.isWaterTile(p.X,p.Y)
            && location.doesTileHaveProperty(p.X,p.Y,"Action","Buildings")==null
            && location.doesTileHaveProperty(p.X,p.Y,"TouchAction","Back")==null;
        for (int i=0;i<13;i++)
        {
            int y=anchor.Y+(i+index*2)%13-6;
            for (int j=0;j<11;j++)
            {
                int x=anchor.X+(j+index*3)%11-5;
                if (Open(new(x,y)) && Open(new(x+1,y)) && Open(new(x+2,y))) return new Point(x,y);
            }
        }
        return null;
    }

    private bool VisitValley(Villager p,bool available)
    {
        var actor=p.Actor!;
        var guest=p.Member?.Data;
        string? name=p.Profile.WalkAt(Game1.Date.SeasonIndex,Game1.timeOfDay,guest,available,Sunny(),Festival(Today),
            state!.Next(jobs)==null && calendar!.On(Today)==null);
        if (name!=null && Game1.getLocationFromName(name) is GameLocation dest)
        {
            if (p.WalkStart==null && FindWalk(dest,p.Home.X) is Point start)
            {
                p.WalkStart=start;
                actor.IsInvisible=false;
                Game1.warpCharacter(actor,dest,start.ToVector2());
                if (guest==null) visitor=null;
                else p.Member!.Actor=null;
            }
            if (p.WalkStart is Point origin)
            {
                Point goal=Game1.timeOfDay%100<30?new Point(origin.X+2,origin.Y):origin;
                if (actor.controller==null && actor.TilePoint!=goal && !dest.IsTileBlockedBy(goal.ToVector2()))
                    actor.controller=new PathFindController(actor,dest,goal,2);
                return true;
            }
        }
        if (p.WalkStart!=null)
        {
            actor.controller=null;
            actor.Halt();
            Game1.warpCharacter(actor,Camp,p.Home);
            actor.faceDirection(2);
            p.WalkStart=null;
        }
        return false;
    }

    private bool TryVisitTalk(ButtonPressedEventArgs e)
    {
        var facing=Game1.player.TilePoint+(Game1.player.FacingDirection switch {
            0=>new Point(0,-1), 1=>new Point(1,0), 2=>new Point(0,1), _=>new Point(-1,0)
        });
        foreach (var person in people.Values)
        {
            if (person.WalkStart==null || person.Actor is not NPC npc || npc.currentLocation!=Game1.currentLocation
                || !Near(npc.TilePoint,1) || (e.Cursor.Tile.ToPoint()!=npc.TilePoint && facing!=npc.TilePoint
                    && Game1.player.GetGrabTile().ToPoint()!=npc.TilePoint)) continue;
            Helper.Input.Suppress(e.Button);
            SocialAction(npc,()=>Game1.DrawDialogue(new Dialogue(npc,null,person.Profile.Chat)));
            return true;
        }
        return false;
    }
}
