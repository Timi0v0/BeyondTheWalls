using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;

namespace BeyondTheWalls;

internal sealed class SeaMenu : IllustratedMenu
{
    private static readonly Rectangle First=new(741,382,240,56);
    private static readonly Rectangle[] Landmarks={
        new(276,232,57,43), new(326,316,60,43), new(354,373,88,52)
    };
    private static readonly Point[][] Trail={
        new Point[]{new(233,280),new(264,290),new(278,255),new(305,254)},
        new Point[]{new(305,254),new(354,255),new(389,282),new(383,326),new(356,337)},
        new Point[]{new(356,337),new(395,342),new(404,363),new(381,399)}
    };
    private readonly FirstSea visit;
    private readonly Texture2D beach;
    private readonly Func<string,(string,Texture2D)> portrait;
    private readonly Action finish;
    private bool drawOnShore;
    private SeaPage Page => visit.Page;
    protected override Texture2D IllustrationArt => Page<SeaPage.Sight ? base.IllustrationArt : beach;

    public SeaMenu(Func<string,string> text,FirstSea visit,Texture2D map,Texture2D beach,
        Func<string,(string,Texture2D)> portrait,Action finish) : base(text,map,"place")
    {
        this.visit=visit;
        this.beach=beach;
        this.portrait=portrait;
        this.finish=finish;
    }

    private void Advance()
    {
        if (Page==SeaPage.Done) return;
        Game1.playSound(Page==SeaPage.Wind ? "waterSlosh" : Page==SeaPage.Route ? "shwip" : "smallSelect");
        if (Page==SeaPage.Call) visit.Choose(drawOnShore?"draw":"water");
        else visit.Advance();
        if (Page!=SeaPage.Done) return;
        finish();
        exitThisMenu();
    }

    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        Point p=Local(x,y);
        if (Close.Contains(p)) { exitThisMenu(); return; }
        if (Page==SeaPage.Call)
        {
            if (!First.Contains(p) && !ActionButton.Contains(p)) return;
            drawOnShore=ActionButton.Contains(p);
        }
        else if (!ActionButton.Contains(p) && !(Page==SeaPage.Route && Landmarks[visit.Marks].Contains(p))) return;
        Advance();
    }

    public override void receiveRightClick(int x,int y,bool playSound=true) => exitThisMenu();
    public override void receiveKeyPress(Keys key)
    {
        if (key is Keys.Enter or Keys.Space) Advance();
        else if (Page==SeaPage.Call && key is Keys.Up or Keys.Down) drawOnShore=key==Keys.Down;
        else if (key is Keys.Escape or Keys.E) exitThisMenu();
        else base.receiveKeyPress(key);
    }

    public override void receiveGamePadButton(Buttons button)
    {
        if (button==Buttons.A) Advance();
        else if (button==Buttons.B) exitThisMenu();
        else if (Page==SeaPage.Call && button is Buttons.DPadUp or Buttons.DPadDown) drawOnShore=button==Buttons.DPadDown;
    }

    private void DrawTrail()
    {
        for (int i=0;i<visit.Marks;i++)
        {
            var path=Trail[i];
            for (int j=1;j<path.Length;j++)
            {
                var start=path[j-1].ToVector2();
                var end=path[j].ToVector2();
                int count=(int)Math.Ceiling(Vector2.Distance(start,end)/9);
                for (int k=0;k<count;k++)
                {
                    var p=Vector2.Lerp(start,end,(float)k/count).ToPoint();
                    Fill(new(p.X-3,p.Y-3,6,6),Ivory);
                    Fill(new(p.X-2,p.Y-2,4,4),Wood);
                }
            }
            var mark=path[^1];
            Fill(new(mark.X-7,mark.Y-2,14,4),Ink);
            Fill(new(mark.X-2,mark.Y-7,4,14),Ink);
        }
        if (Page!=SeaPage.Route) return;
        var focus=Landmarks[visit.Marks];
        var edge=focus;
        edge.Inflate(2,2);
        Corners(edge,Ink);
        Corners(focus,focus.Contains(hover)?Color.White:Gold);
    }

    private void DrawSocks()
    {
        Panel(new(64,422,552,80),Wood,Paper,4);
        for (int i=0;i<4;i++)
        {
            bool wet=i<3 || visit.Choice=="water";
            int x=109+136*i;
            for (int pair=0;pair<2;pair++)
            {
                int left=x+34*pair;
                Fill(new(left,439,20,32),Ink);
                Fill(new(left-8,459,28,16),Ink);
                Fill(new(left+3,442,14,28),Ivory);
                Fill(new(left-5,462,18,10),Ivory);
                Fill(new(left+3,444,14,5),i switch { 0=>Brass,1=>Rust,2=>Pine,_=>Wood });
                if (!wet) continue;
                Fill(new(left+3,454,14,18),new Color(108,174,193));
                Fill(new(left-5,462,18,10),new Color(108,174,193));
                Fill(new(left+6,479,5,7),new Color(49,112,148));
            }
        }
    }

    protected override void DrawScene(SpriteBatch b)
    {
        if (Page is SeaPage.Route or SeaPage.Wind) DrawTrail();
        if (Page==SeaPage.Sketch) DrawSocks();
        string part=Page switch {
            SeaPage.Map=>visit.MapAuthor=="farmer"?"farmer":"armin",
            SeaPage.Route=>visit.Marks switch { 0=>"first",1=>"second",_=>"shore" },
            SeaPage.Answer=>visit.Choice+".reply",
            _=>Page.ToString().ToLowerInvariant()
        };
        if (Page is SeaPage.Return or SeaPage.Sight or SeaPage.Call or SeaPage.Answer or SeaPage.Promise)
        {
            var (name,face)=portrait(part);
            Panel(new(787,96,148,148),Wood,Brass);
            b.Draw(face,Screen(new(791,100,140,140)),Color.White);
            Label(name,new(736,246,250,32),Pine);
            Paragraph(text(part),279);
        }
        else
        {
            string header=Page==SeaPage.Route?$"{visit.Marks} / 3":text("place");
            Label(header,new(740,100,242,56),Pine,true);
            Fill(new(762,162,198,3),Brass);
            string line=text(part);
            if (Page==SeaPage.Sketch) line+="\n\n"+text(visit.Choice=="water"?"wet":"dry");
            Paragraph(line,183);
        }
        if (Page==SeaPage.Call)
        {
            Button(First,"water",!drawOnShore);
            Button(ActionButton,"draw",drawOnShore);
            Corners(drawOnShore?ActionButton:First,Gold);
        }
        else Button(ActionButton,Page switch { SeaPage.Route=>"trace",SeaPage.Promise=>"finish",_=>"next" });
    }
}
