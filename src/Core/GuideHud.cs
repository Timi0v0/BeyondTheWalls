using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using StardewValley.WorldMaps;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private bool GuideFree => PlayingSolo && state!=null && calendar!=null && Context.IsPlayerFree
        && pending==null && Game1.displayHUD && !Game1.eventUp && !Game1.game1.takingMapScreenshot;
    private static readonly Color GuideInk=new(60,32,24),GuideGold=new(255,210,114),
        GuidePaper=new(255,234,185),GuidePine=new(38,87,65);

    private void RefreshGuide(object? sender,UpdateTickedEventArgs e)
    {
        if (!GuideFree) return;
        if (!guideDirty && !e.IsMultipleOf(30)) return;
        guideDirty=false;
        tracked=selection.Resolve(Objectives().ToArray());
    }

    private static void Stripe(SpriteBatch b,Rectangle r,Color color) => b.Draw(Game1.staminaRect,r,color);
    private static void TextLine(SpriteBatch b,string value,Rectangle r,Color color)
    {
        if (value.Length==0) return;
        var font=Game1.smallFont;
        var size=font.MeasureString(value);
        float scale=Math.Min(1f,Math.Min(r.Width/size.X,r.Height/size.Y));
        b.DrawString(font,value,new Vector2(r.Left,r.Center.Y-MathF.Round(size.Y*scale/2)),color,
            0,Vector2.Zero,scale,SpriteEffects.None,1);
    }

    // Reserve the right edge for the vanilla journal and energy meter.
    private Rectangle GuideBox()
    {
        int w=Game1.uiViewport.Width,h=Game1.uiViewport.Height;
        bool small=folded || tracked==null;
        int width=small?132:Math.Clamp(w/4,238,306),height=small?40:126;
        return new(Math.Max(0,w-width-66),Math.Max(0,Math.Min(312,h-height-112)),width,height);
    }

    private void DrawGuide(object? sender,RenderedHudEventArgs e)
    {
        if (!GuideFree) return;
        var box=GuideBox();
        var b=e.SpriteBatch;
        int x=box.X,y=box.Y,w=box.Width;
        Stripe(b,box,GuideInk);
        Stripe(b,new(x+3,y+3,w-6,box.Height-6),GuideGold);
        Stripe(b,new(x+5,y+5,w-10,30),GuidePine);
        bool expanded=!folded && tracked!=null;
        TextLine(b,"F8  "+(expanded?tracked!.Title:J("hud")),new(x+12,y+5,w-55,30),Color.White);
        if (tracked==null) return;
        Stripe(b,new(box.Right-36,y+5,31,30),new Color(154,68,36));
        Stripe(b,new(box.Right-29,y+18,17,4),GuidePaper);
        if (!expanded) Stripe(b,new(box.Right-22,y+12,4,16),GuidePaper);
        if (!expanded) return;
        Stripe(b,new(x+5,y+35,w-10,box.Height-40),GuidePaper);
        TextLine(b,tracked.Action,new(x+12,y+38,w-24,26),GuideInk);
        TextLine(b,Place(tracked)+"  "+tracked.Hours,new(x+12,y+65,w-24,26),GuidePine);
        TextLine(b,tracked.Materials.Length>0?tracked.Materials:tracked.InCamp && Game1.currentLocation.Name!=Camp
            ?J("shortPath"):J("access"),new(x+12,y+92,w-24,25),GuideInk);
    }

    private bool GuideClick(ButtonPressedEventArgs e)
    {
        if (e.Button!=SButton.MouseLeft || !GuideFree) return false;
        var p=e.Cursor.GetScaledScreenPixels().ToPoint();
        var box=GuideBox();
        if (!box.Contains(p)) return false;
        Helper.Input.Suppress(e.Button);
        if (tracked!=null && p.X>=box.Right-38 && p.Y<box.Y+38) folded=!folded;
        else OpenGuide();
        return true;
    }

    // Draw the same pennant on the world map and above the actual interaction point.
    private static void Pin(SpriteBatch b,Point tip,bool ready)
    {
        int x=tip.X,y=tip.Y;
        Stripe(b,new(x-3,y-42,6,42),GuideInk);
        Stripe(b,new(x-1,y-40,2,39),GuideGold);
        var cloth=ready?new Color(197,58,38):GuidePine;
        for (int i=0;i<6;i++)
        {
            int n=3*Math.Min(i,5-i);
            Stripe(b,new(x+2,y-40+i*5,29-n,5),GuideInk);
            Stripe(b,new(x+2,y-40+i*5+(i==0?2:0),26-n,i is 0 or 5?3:5),cloth);
        }
        Stripe(b,new(x+9,y-35,4,12),GuidePaper);
        Stripe(b,new(x+9,y-20,4,4),GuidePaper);
    }

    private void DrawTarget(SpriteBatch b)
    {
        if (!GuideFree || tracked==null) return;
        var loc=Game1.currentLocation.Name;
        Vector2? position=loc switch {
            "Mountain" when tracked.InCamp && !Near(Sign,2)=>Sign.ToVector2()*64+new Vector2(32,-67),
            Camp=>tracked.Target switch {
                Destination.Resident when tracked.Ready && visitor!=null=>visitor.Position+new Vector2(28,-98),
                Destination.Guest when tracked.Ready && guestNpc!=null=>guestNpc.Position+new Vector2(30,-90),
                Destination.Board when !AtBoard() || Game1.player.FacingDirection!=0=>new Vector2(board.Center.X*64,board.Top*64-16),
                Destination.Fire when !AtFire()=>new Vector2(18.5f*64,13.5f*64),
                Destination.Pass when !Near(new Point(18,6),2)=>new Vector2(18.5f*64,5*64),
                _=>null
            },
            _ when loc==Frontier.Tunnel.Name && tracked.Target==Destination.Tunnel && tracked.Ready
                && !Near(new Point(24,5),2)=>new Vector2(24*64,4*64),
            _ when loc==Frontier.Birch.Name && tracked.Target==Destination.Birch
                && !Near(new Point(24,9),2)=>new Vector2(24*64,8*64),
            _=>null
        };
        if (position is Vector2 world) Pin(b,Game1.GlobalToLocal(Game1.viewport,world).ToPoint(),tracked.Ready);
    }

    private void DrawGuideMap(object? sender,RenderedActiveMenuEventArgs e)
    {
        if (!PlayingSolo || !Context.IsWorldReady || tracked==null ||
            tracked.Target is Destination.Tunnel or Destination.Birch) return;
        var menu=Game1.activeClickableMenu;
        if (menu is GameMenu book) menu=book.GetCurrentPage();
        if (menu is not MapPage map) return;
        var (name,tile)=tracked.Target switch {
            Destination.Home or Destination.Mail=>("Farm",Game1.getFarm().GetMainFarmHouseEntry()),
            Destination.Saloon=>("Saloon",new Point(10,18)),
            Destination.Town=>("Town",new Point(43,55)),
            _=>("Mountain",Sign)
        };
        var location=Game1.getLocationFromName(name);
        if (location==null || WorldMapManager.GetPositionData(location,tile) is not { } pos
            || pos.Data.Region!=map.mapRegion) return;
        Point tip=map.mapBounds.Location+pos.GetMapPixelPosition().ToPoint();
        Pin(e.SpriteBatch,tip,tracked.Ready);
        var cursor=Helper.Input.GetCursorPosition().GetScaledScreenPixels().ToPoint();
        if (!new Rectangle(tip.X-8,tip.Y-48,44,54).Contains(cursor)) return;
        int x=Math.Clamp(tip.X-142,0,Math.Max(0,Game1.uiViewport.Width-284)),y=tip.Y>116?tip.Y-113:tip.Y+8;
        Stripe(e.SpriteBatch,new(x,y,284,64),GuideInk);
        TextLine(e.SpriteBatch,tracked.Title,new(x+9,y+4,266,28),GuideGold);
        TextLine(e.SpriteBatch,tracked.InCamp?J("shortPath"):tracked.Action,new(x+9,y+32,266,28),GuidePaper);
    }
}
