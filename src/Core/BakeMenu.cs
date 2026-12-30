using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;

namespace BeyondTheWalls;

internal sealed class BakeMenu : FramedMenu
{
    private readonly Action packed;
    private readonly BreadTray tray=new();
    private static readonly Rectangle Next=new(710,424,268,66);
    private static Rectangle Slot(int i) => new(54+i%3*206,145+i/3*218,182,136);

    public BakeMenu(Func<string,string> text,Action packed) : base(text,"place") => this.packed=packed;

    private void Advance(int slot=-1)
    {
        if (!tray.Advance(slot)) return;
        if (tray.Packed)
        {
            exitThisMenu();
            packed();
        }
        else Game1.playSound(tray.Baked?"furnace":"coin");
    }

    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        var p=Local(x,y);
        if (Close.Contains(p)) { exitThisMenu(); return; }
        if (Next.Contains(p)) { Advance(); return; }
        for (int i=0;i<Delivery.Quantity;i++)
            if (Slot(i).Contains(p)) { Advance(i); return; }
    }
    public override void receiveRightClick(int x,int y,bool playSound=true) => exitThisMenu();
    public override void receiveKeyPress(Keys key)
    {
        if (key is Keys.Space or Keys.Enter) Advance();
        else if (key is Keys.Escape or Keys.E) exitThisMenu();
        else base.receiveKeyPress(key);
    }
    public override void receiveGamePadButton(Buttons button)
    {
        if (button==Buttons.A) Advance();
        else if (button==Buttons.B) exitThisMenu();
    }

    private void DrawLoaf(int index)
    {
        var box=Slot(index);
        bool formed=tray[index], baked=tray.Baked;
        Panel(box,box.Contains(hover) && !formed?Gold:Wood,formed?Rust:Brass,4);
        int x=box.Center.X, y=box.Center.Y;
        int w=formed?68:44;
        Fill(new(x-w,y+16,w*2,20),Wood);
        Fill(new(x-w+16,y+36,w*2-32,8),Wood);
        // Stepped outline, toasted lower crust and three diagonal scores.
        void Oval(int radius,int h,Color tint)
        {
            Fill(new(x-radius,y-h+16,2*radius,h*2-32),tint);
            Fill(new(x-radius+8,y-h+8,2*radius-16,h*2-16),tint);
            Fill(new(x-radius+20,y-h,2*radius-40,h*2),tint);
        }
        Oval(w,40,Ink);
        Oval(w-5,35,baked?Brass:Paper);
        Fill(new(x-w+22,y+22,w*2-44,10),baked?Rust:Gold);
        Fill(new(x-w+24,y-29,w-16,7),baked?Gold:Ivory);
        if (formed)
        {
            for (int i=-1;i<=1;i++)
                for (int j=0;j<4;j++)
                {
                    int sx=x+32*i+4-j*5, sy=y-24+j*8;
                    Fill(new(sx,sy,12,10),baked?Wood:Brass);
                    Fill(new(sx+7,sy,6,10),baked?Gold:Ivory);
                }
        }
        else
        {
            Fill(new(x-14,y-6,28,8),Brass);
            Fill(new(x-4,y-16,8,28),Brass);
        }
    }

    protected override void DrawBody(SpriteBatch b)
    {
        for (int row=0;row<2;row++)
        {
            int y=82+row*218;
            Panel(new(30,y,640,208),Ink,Wood,5);
            Label(text(row==0?"station":"passer"),new(52,y+10,596,44),Paper,true);
            for (int i=0;i<3;i++) DrawLoaf(row*3+i);
        }
        Panel(new(686,82,322,426),Ink,Paper,5);
        Corners(new(698,94,298,402),Brass);
        Label($"{tray.Count} / {Delivery.Quantity}",new(718,136,250,50),Pine,true);
        for (int i=0;i<Delivery.Quantity;i++) Panel(new(724+i*42,214,30,20),Wood,tray[i]?Leaf:Ivory);
        Label(text(tray.Baked?"wrap":tray.Count==Delivery.Quantity?"oven":"shape"),new(700,276,294,64),Ink);
        Button(Next,tray.Baked?"pack":tray.Count==Delivery.Quantity?"bake":"knead");
    }
}
