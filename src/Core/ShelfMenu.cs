using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace BeyondTheWalls;

internal sealed class ShelfMenu : IClickableMenu
{
    private const int W=1040,H=596;
    private static readonly Rectangle Cabinet=new(24,76,672,448), Close=new(974,20,44,42),
        ActionButton=new(741,446,240,56), Copper=new(204,122,312,126),
        Middle=new(56,274,608,94), Lower=new(56,392,608,94);
    private static readonly Color Ink=new(59,29,23), Wood=new(111,51,29), Rust=new(172,81,36),
        Brass=new(229,149,64), Gold=new(255,208,106), Paper=new(255,230,173),
        Ivory=new(255,245,208), Pine=new(42,90,69), Leaf=new(79,133,89);

    private readonly Func<string,string> text;
    private readonly Texture2D art, guestFace, greeting, hostFace;
    private readonly string identity,guest,host;
    private readonly Action<BowlShelf> finish;
    private readonly BowlShelf shelf=new();
    private ShelfPage Page => shelf.Page;
    private Point hover=new(-1,-1);
    private float zoom;
    private int pulse;

    public ShelfMenu(Func<string,string> text,Texture2D art,string identity,string guest,Texture2D guestFace,
        string host,Texture2D greeting,Texture2D hostFace,Action<BowlShelf> finish) : base(0,0,W,H)
    {
        this.text=text;
        this.art=art;
        this.identity=identity;
        this.guest=guest;
        this.guestFace=guestFace;
        this.host=host;
        this.greeting=greeting;
        this.hostFace=hostFace;
        this.finish=finish;
        Layout();
    }

    private void Layout()
    {
        zoom=Math.Clamp(Math.Min((Game1.uiViewport.Width-12f)/W,(Game1.uiViewport.Height-12f)/H),0.1f,1f);
        width=(int)(W*zoom);
        height=(int)(H*zoom);
        xPositionOnScreen=(Game1.uiViewport.Width-width)/2;
        yPositionOnScreen=(Game1.uiViewport.Height-height)/2;
    }

    private Rectangle Screen(Rectangle r) => new(xPositionOnScreen+(int)(r.X*zoom),yPositionOnScreen+(int)(r.Y*zoom),
        (int)Math.Ceiling(r.Width*zoom),(int)Math.Ceiling(r.Height*zoom));
    private Point Local(int x,int y) => new((int)((x-xPositionOnScreen)/zoom),(int)((y-yPositionOnScreen)/zoom));
    public override void gameWindowSizeChanged(Rectangle oldBounds,Rectangle newBounds) => Layout();
    public override void performHoverAction(int x,int y) => hover=Local(x,y);
    public override void update(GameTime time)
    {
        base.update(time);
        pulse=Math.Max(0,pulse-(int)time.ElapsedGameTime.TotalMilliseconds);
    }

    private void Advance()
    {
        if (Page==ShelfPage.Done || pulse>0) return;
        if (Page==ShelfPage.Tap)
        {
            pulse=shelf.Taps==2 ? 750 : 180;
            Game1.playSound(shelf.Taps==2 ? "bigSelect" : "smallSelect");
        }
        else if (Page==ShelfPage.Armin) Game1.playSound("thunder");
        else Game1.playSound(Page==ShelfPage.Copper ? "shwip" : "smallSelect");
        shelf.Advance();
        if (Page!=ShelfPage.Done) return;
        finish(shelf);
        exitThisMenu();
    }

    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        var p=Local(x,y);
        if (Close.Contains(p)) { exitThisMenu(); return; }
        if (ActionButton.Contains(p)) { Advance(); return; }
        if (Page==ShelfPage.Count && (Middle.Contains(p) || Lower.Contains(p)))
        {
            if (shelf.CountRow(Lower.Contains(p))) Game1.playSound("smallSelect");
            return;
        }
        if (Page is ShelfPage.Copper or ShelfPage.Tap && Copper.Contains(p)) Advance();
    }

    public override void receiveRightClick(int x,int y,bool playSound=true) => exitThisMenu();
    public override void receiveKeyPress(Keys key)
    {
        if (key is Keys.Enter or Keys.Space) Advance();
        else if (key is Keys.Escape or Keys.E) exitThisMenu();
        else base.receiveKeyPress(key);
    }

    public override void receiveGamePadButton(Buttons button)
    {
        if (button==Buttons.A) Advance();
        if (button==Buttons.B) exitThisMenu();
    }

    public override void draw(SpriteBatch b)
    {
        void Fill(Rectangle r,Color c) => b.Draw(Game1.staminaRect,Screen(r),c);
        void Panel(Rectangle r,Color edge,Color face,int pad=3)
        {
            Fill(r,edge);
            r.Inflate(-pad,-pad);
            Fill(r,face);
        }
        void Label(string value,Rectangle r,Color color,bool large=false,bool center=true)
        {
            var font=large ? Game1.dialogueFont : Game1.smallFont;
            var size=font.MeasureString(value);
            float scale=Math.Min(1f,Math.Min(r.Width/size.X,r.Height/size.Y))*zoom;
            var box=Screen(r);
            float x=center ? box.Center.X-size.X*scale/2 : box.X;
            b.DrawString(font,value,new Vector2(MathF.Round(x),MathF.Round(box.Center.Y-size.Y*scale/2)),
                color,0,Vector2.Zero,scale,SpriteEffects.None,1);
        }
        void Paragraph(string value,int y)
        {
            foreach (var paragraph in value.Split('\n'))
            {
                if (paragraph.Length==0) { y+=13; continue; }
                string line="";
                foreach (char ch in paragraph)
                {
                    if (Game1.smallFont.MeasureString(line+ch).X>238 && !"。，！？”…".Contains(ch))
                    {
                        Label(line,new(738,y,250,32),Ink,false,false);
                        y+=34;
                        line="";
                    }
                    line+=ch;
                }
                Label(line,new(738,y,250,32),Ink,false,false);
                y+=34;
            }
        }
        void Corners(Rectangle r,Color c)
        {
            foreach (int x in new[]{r.Left,r.Right-4})
                foreach (int y in new[]{r.Top,r.Bottom-4})
                {
                    Fill(new(x==r.Left?x:x-16,y,20,4),c);
                    Fill(new(x,y==r.Top?y:y-16,4,20),c);
                }
        }
        b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height),Color.Black*.66f);
        Panel(new(0,0,W,H),Ink,Wood,5);
        Panel(new(9,9,W-18,H-18),Brass,Wood);
        Fill(new(16,16,W-32,50),Ink);
        for (int x=34;x<970;x+=52) Fill(new(x,20,28,2),Wood);
        Label(text("title"),new(36,19,380,42),Ivory,true,false);
        Label(text("farm"),new(748,20,204,42),Gold);
        Panel(Close,Ink,Close.Contains(hover)?Gold:Brass);
        Label("×",Close,Ink,true);
        Panel(new(20,72,680,456),Ink,Brass,2);
        b.Draw(art,Screen(Cabinet),Color.White);
        if (Page==ShelfPage.Echo) Fill(Cabinet,Color.Black*.78f);
        if (Page is ShelfPage.Count or ShelfPage.Copper)
        {
            void Row(Rectangle row,bool counted)
            {
                if (!counted) Corners(row,row.Contains(hover)?Ivory:Gold);
                else
                {
                    Fill(row,Ink*.38f);
                    Panel(new(row.Center.X-36,row.Center.Y-21,72,42),Gold,Pine);
                    Label("6",new(row.Center.X-36,row.Center.Y-21,72,42),Ivory,true);
                }
            }
            Row(Middle,shelf.Middle);
            Row(Lower,shelf.Lower);
            if (Page==ShelfPage.Copper) Corners(Copper,Copper.Contains(hover)?Ivory:Gold);
        }
        if (Page is ShelfPage.Tap or ShelfPage.Armin)
        {
            for (int i=0;i<3;i++)
            {
                int x=296+64*i, y=164;
                if (pulse>0 && shelf.Taps==i+1) Corners(new(x-23,y-23,46,46),Ivory);
                Fill(new(x-10,y-5,20,13),Ink);
                Fill(new(x-6,y-9,12,20),Ink);
                Fill(new(x-6,y+8,12,3),Gold);
                if (shelf.Taps>i)
                {
                    Fill(new(x-6,y-3,12,7),Gold);
                    Fill(new(x-3,y-6,6,13),Ivory);
                }
                else if (i==shelf.Taps)
                {
                    Fill(new(x-9,y-29,18,4),Ivory);
                    Fill(new(x-6,y-25,12,4),Ivory);
                    Fill(new(x-3,y-21,6,4),Ivory);
                }
            }
        }

        Panel(new(708,72,308,456),Ink,Brass,4);
        Panel(new(716,80,292,440),Rust,Paper);
        Corners(new(722,86,280,428),Brass);
        if (Page==ShelfPage.Slip)
        {
            Label(text("slip"),new(730,107,264,56),Ink,true);
            Fill(new(740,170,242,3),Rust);
            Paragraph(text("loan"),192);
            Paragraph(text("return"),276);
            Label(text("stamp"),new(742,368,165,40),Rust);
            // The carved radish stamp is the identifying mark on the loan slip.
            string[] seal={"..#...#....","...##.#.##.","....####...","..#######..",".##.######.",".#########.","..#######..","...#####...","...###.....","..##.......","..#........"};
            Panel(new(910,354,60,60),Rust,Paper,3);
            for(int y=0;y<seal.Length;y++)
                for(int x=0;x<seal[y].Length;x++)
                    if(seal[y][x]=='#') Fill(new(918+4*x,362+4*y,4,4),Rust);
        }
        else
        {
            bool portrait=Page is ShelfPage.Eren or ShelfPage.Armin or ShelfPage.Arrival;
            int y=110;
            if (portrait)
            {
                Panel(new(787,96,148,148),Wood,Brass);
                var face=Page switch { ShelfPage.Eren=>guestFace, ShelfPage.Arrival=>greeting, _=>hostFace };
                b.Draw(face,Screen(new(791,100,140,140)),Color.White);
                Label(Page==ShelfPage.Eren?guest:host,new(736,246,250,32),Pine);
                y=284;
            }
            else
            {
                string header=Page switch {
                    ShelfPage.Count or ShelfPage.Copper => $"{shelf.Count} / 12",
                    ShelfPage.Tap => $"{shelf.Taps} / 3",
                    ShelfPage.Echo => text("sound"),
                    _ => Game1.player.Name
                };
                Label(header,new(740,110,242,56),Pine,true);
                Fill(new(762,176,198,3),Brass);
                y=202;
            }
            string key=Page switch {
                ShelfPage.Arrival=>identity, ShelfPage.Eren=>"eren", ShelfPage.Farmer=>"cup",
                ShelfPage.Count=>shelf.Count==0?"count":"six", ShelfPage.Copper=>"copper",
                ShelfPage.Question=>"question", ShelfPage.Tap=>"tap", ShelfPage.Armin=>"armin", _=>"echo"
            };
            Paragraph(text(key),y);
        }
        string button=Page switch {
            ShelfPage.Count=>"row", ShelfPage.Copper=>"lift", ShelfPage.Tap=>"knock", ShelfPage.Echo=>"finish", _=>"next"
        };
        Panel(ActionButton,Ink,ActionButton.Contains(hover)?Leaf:Pine);
        Label(text(button),ActionButton,Ivory);
        Fill(new(24,538,W-48,38),Ink);
        Label(text("controls"),new(35,538,W-70,38),Paper);
        drawMouse(b);
    }
}
