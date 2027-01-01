using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Mods;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private Farmer? lifted;
    private int oldJump;

    // Project only the sprite. Never leave a jump in the simulation or move the
    // collision box, camera, or shadow vertically to fake altitude.
    private void LiftFarmer(object? sender,RenderingStepEventArgs e)
    {
        if (e.Step!=RenderSteps.World_Sorted || flight==null || flight.Position.Z<=0 ||
            !Context.IsWorldReady || Game1.currentLocation.Name!=TrainingFlight.Location) return;
        lifted=Game1.player;
        oldJump=lifted.yJumpOffset;
        // Farmer.draw adds this again after getLocalPosition. Two half offsets = 4 px per unit.
        lifted.yJumpOffset=oldJump-(int)MathF.Round(flight.Position.Z*2);
    }

    private void RestoreLift()
    {
        if (lifted==null) return;
        lifted.yJumpOffset=oldJump;
        lifted=null;
    }

    private void RestoreFarmer(object? sender,RenderedStepEventArgs e)
    {
        if (e.Step==RenderSteps.World_Sorted) RestoreLift();
    }

    private void DrawTrainingGate(SpriteBatch b)
    {
        var corner=Game1.GlobalToLocal(Game1.viewport,new Vector2(4*64,12*64));
        if (trainingTower!=null)
            b.Draw(trainingTower,corner-new Vector2(16,216),null,Color.White,0,Vector2.Zero,3,SpriteEffects.None,1f);
        if (trainingSign!=null)
            b.Draw(trainingSign,corner+new Vector2(-14,134),null,Color.White,0,Vector2.Zero,4,SpriteEffects.FlipHorizontally,1f);
        if (Game1.player.TilePoint.X<=15 && Context.IsPlayerFree)
            DrawLabel(b,corner+new Vector2(52,54),T("flight.gate"));
    }

    private void DrawFlight(SpriteBatch b)
    {
        var f=flight!;
        Vector2 Local(float x,float y) => Game1.GlobalToLocal(Game1.viewport,new Vector2(x*4,y*4));
        void Line(Vector2 a,Vector2 end,int width,Color color)
        {
            var delta=end-a;
            b.Draw(Game1.staminaRect,a,null,color,MathF.Atan2(delta.Y,delta.X),new Vector2(0,.5f),
                new Vector2(delta.Length(),width),SpriteEffects.None,1f);
        }
        void Brackets(Vector2 pos,int w,int h,Color color)
        {
            for (int i=-1;i<=1;i+=2)
                for (int j=-1;j<=1;j+=2)
                {
                    var start=pos+new Vector2(w*i,h*j);
                    Line(start,start-new Vector2(i*13,0),5,color);
                    Line(start,start-new Vector2(0,j*12),5,color);
                }
        }
        var pointer=Helper.Input.GetCursorPosition().AbsolutePixels;
        int aim=TrainingFlight.Aim(pointer.X/4,pointer.Y/4);
        var feet=Local(f.Position.X,f.Position.Y-f.Position.Z);
        var aqua=new Color(100,255,229);
        for (int i=0;i<TrainingFlight.Decks.Length*2;i++)
        {
            var a=TrainingFlight.Ring(i);
            var pos=Local(a.X,a.Y-a.Z);
            bool hooked=f.Left==i || f.Right==i;
            if (hooked || aim==i || i/2==f.Stage)
                Brackets(pos,38,38,hooked?aqua:aim==i?Color.White:Color.Gold);
            if (!hooked) continue;
            var handle=feet+new Vector2(f.Left==i?-22:22,-24);
            Line(handle,pos,6,GuideInk);
            Line(handle,pos,3,f.Left==i?aqua:GuidePaper);
            Stripe(b,new((int)handle.X-7,(int)handle.Y-13,15,30),GuideInk);
            Stripe(b,new((int)handle.X-4,(int)handle.Y-10,9,24),Color.LightSteelBlue);
            Stripe(b,new((int)handle.X-5,(int)handle.Y-6,11,6),GuidePine);
            Stripe(b,new((int)handle.X-3,(int)handle.Y+3,3,9),Color.White);
            if (f.Burning)
                for (int k=0;k<8;k++)
                {
                    float t=(k+Game1.ticks%4/4f)/8f;
                    var dot=handle+new Vector2((f.Left==i?-28:28)*t,14+46*t);
                    Stripe(b,new((int)dot.X-4,(int)dot.Y,9,10),Color.AliceBlue*(1-t));
                }
        }
        for (int i=0;i<f.Stage;i++)
        {
            var d=TrainingFlight.Decks[i];
            var pos=Local(d.X,d.Y-d.Height);
            var elbow=pos+new Vector2(-4,11);
            Line(pos+new Vector2(-14,0),elbow,10,GuideInk);
            Line(elbow,pos+new Vector2(16,-12),10,GuideInk);
            Line(pos+new Vector2(-14,0),elbow,5,aqua);
            Line(elbow,pos+new Vector2(16,-12),5,aqua);
        }
        if (!f.Complete)
        {
            var d=TrainingFlight.Decks[f.Stage];
            Brackets(Local(d.X,d.Y-d.Height),97,36,Color.Gold);
        }
        if (f.Active && !f.OnDeck)
        {
            var land=Local(f.Landing.X,f.Landing.Y-f.Landing.Z);
            for (int i=0;i<14;i++)
            {
                float angle=i*MathF.Tau/14+Game1.ticks*.015f;
                int x=(int)(land.X+36*MathF.Cos(angle)),y=(int)(land.Y+18*MathF.Sin(angle));
                Stripe(b,new(x-4,y-4,9,9),GuideInk);
                Stripe(b,new(x-2,y-2,5,5),f.ReleaseNow?aqua:GuidePaper);
            }
        }
    }

    // Leave room for either position of the auto-moving inventory toolbar.
    private static int PanelOffset => Math.Max(0,Game1.uiViewport.Height-276);
    private static int PanelWidth => Math.Min(460,Game1.uiViewport.Width-24);
    private static Rectangle Radar => new(24,PanelOffset+60,144,90);
    private static Point Plot(float x,float y) => new(Radar.X+(int)(x*.3f),Radar.Y+6+(int)(y*.3f));
    private static Rectangle DemoButton => new(178,PanelOffset+119,(PanelWidth-172)/2,31);
    private static Rectangle ResetButton => new(DemoButton.Right+4,DemoButton.Y,DemoButton.Width,31);

    private bool TrainingPanelClick(ButtonPressedEventArgs e)
    {
        if (!Game1.displayHUD || e.Button is not (SButton.MouseLeft or SButton.MouseRight)) return false;
        var pos=e.Cursor.GetScaledScreenPixels().ToPoint();
        if (!new Rectangle(12,PanelOffset+12,PanelWidth,150).Contains(pos)) return false;
        if (e.Button==SButton.MouseLeft && DemoButton.Contains(pos)) return TrainingButton(SButton.F6,default);
        if (e.Button==SButton.MouseLeft && ResetButton.Contains(pos)) return TrainingButton(SButton.R,default);
        if (Radar.Contains(pos))
            for (int i=0;i<TrainingFlight.Decks.Length*2;i++)
            {
                var a=TrainingFlight.Ring(i);
                var delta=Plot(a.X,a.Y-a.Z)-pos;
                if (delta.X*delta.X+delta.Y*delta.Y<=100)
                    return TrainingButton(e.Button,new Vector2(a.X,a.Y-a.Z)*4);
            }
        return true;
    }

    private void DrawTrainingHud(object? sender,RenderedHudEventArgs e)
    {
        if (flight is not TrainingFlight f || !Context.IsPlayerFree || !Game1.displayHUD || Game1.fadeToBlack ||
            Game1.game1.takingMapScreenshot) return;
        var b=e.SpriteBatch;
        string Label(string key) => T("flight."+key);
        string title=Label(f.Stage switch { 0=>"north",1=>"east",2=>"west",_=>"done" });
        string action=f.ReleaseNow?"release":f.Linked?"pull":f.Active&&!f.OnDeck?"drop":
            Game1.player.TilePoint.Y>=15?"exit":f.Complete?"free":"link";
        int w=PanelWidth,y=PanelOffset;
        Stripe(b,new(12,y+12,w,150),GuideInk);
        Stripe(b,new(15,y+15,w-6,144),GuideGold);
        Stripe(b,new(18,y+18,w-12,34),GuidePine);
        Stripe(b,new(18,y+52,w-12,104),GuidePaper);
        string mode=Label(practice==null?"name":"demo");
        TextLine(b,$"{mode}   {f.Stage}/3   {title}",new(28,y+20,w-125,30),Color.White);
        TextLine(b,Label("south"),new(w-92,y+20,90,30),GuideGold);
        TextLine(b,Label(action),new(178,y+55,w-178,30),f.ReleaseNow?new Color(160,46,25):GuideInk);
        int meter=Math.Max(0,w-382);
        TextLine(b,$"{Label("gas")} {f.Gas:F0}%",new(178,y+86,90,27),GuidePine);
        for (int i=0;i<10;i++)
        {
            int x=272+i*meter/10,bar=meter/10-2;
            if (bar<3) break;
            Stripe(b,new(x,y+93,bar,13),GuideInk);
            int fill=(int)MathF.Round(Math.Clamp(f.Gas/10-i,0,1)*(bar-2));
            if (fill>0) Stripe(b,new(x+1,y+94,fill,11),f.Gas>20?Color.Turquoise:Color.OrangeRed);
        }
        TextLine(b,$"{Label("height")} {f.Position.Z/16:F1}",new(w-100,y+86,98,27),GuidePine);
        var pointer=Helper.Input.GetCursorPosition().GetScaledScreenPixels().ToPoint();
        void Button(Rectangle rect,string key)
        {
            Stripe(b,rect,rect.Contains(pointer)?GuideInk:GuidePine);
            TextLine(b,Label(key),new(rect.X+8,rect.Y+2,rect.Width-16,27),Color.White);
        }
        Button(DemoButton,practice==null?"watch":"stop");
        Button(ResetButton,"restart");
        Stripe(b,Radar,GuidePine);
        for (int i=0;i<TrainingFlight.Decks.Length;i++)
        {
            var d=TrainingFlight.Decks[i];
            var pad=Plot(d.X,d.Y-d.Height);
            var color=i<f.Stage?Color.Turquoise:i==f.Stage?GuideGold:Color.DarkSeaGreen;
            Stripe(b,new(pad.X-9,pad.Y-2,18,5),color);
            for (int j=2*i;j<2*i+2;j++)
            {
                var a=TrainingFlight.Ring(j);
                var pt=Plot(a.X,a.Y-a.Z);
                var box=new Rectangle(pt.X-6,pt.Y-6,13,13);
                Stripe(b,box,box.Contains(pointer)?Color.White:GuideInk);
                Stripe(b,new(pt.X-4,pt.Y-4,9,9),f.Left==j || f.Right==j?Color.Turquoise:color);
            }
        }
        var player=Plot(f.Position.X,f.Position.Y-f.Position.Z);
        Stripe(b,new(player.X-4,player.Y-4,9,9),GuideInk);
        Stripe(b,new(player.X-2,player.Y-2,5,5),Color.White);
    }
}
