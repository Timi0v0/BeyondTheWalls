using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;

namespace BeyondTheWalls;

internal sealed class ShelfMenu : IllustratedMenu
{
    private static readonly Rectangle Copper=new(204,122,312,126),
        Middle=new(56,274,608,94), Lower=new(56,392,608,94);
    private readonly Texture2D guestFace, greeting, hostFace;
    private readonly string identity,guest,host;
    private readonly Action<BowlShelf> finish;
    private readonly BowlShelf shelf=new();
    private ShelfPage Page => shelf.Page;
    private int pulse;

    public ShelfMenu(Func<string,string> text,Texture2D art,string identity,string guest,Texture2D guestFace,
        string host,Texture2D greeting,Texture2D hostFace,Action<BowlShelf> finish) : base(text,art,"farm")
    {
        this.identity=identity;
        this.guest=guest;
        this.guestFace=guestFace;
        this.host=host;
        this.greeting=greeting;
        this.hostFace=hostFace;
        this.finish=finish;
    }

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

    protected override void DrawScene(SpriteBatch b)
    {
        if (Page==ShelfPage.Echo) Fill(Illustration,Color.Black*.78f);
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
        Button(ActionButton,button);
    }
}
