using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;

namespace BeyondTheWalls;

internal sealed class TableMenu : IllustratedMenu
{
    // Rectangles in the shared 1040 x 596 layout. The image occupies (24,76) to (696,524).
    private static readonly Rectangle[] Chairs = {
        new(180,238,84,54), new(310,238,88,54), new(446,238,86,54),
        new(162,338,98,144), new(316,338,100,144), new(476,338,100,144)
    };
    private static readonly Rectangle Boots=new(36,414,124,94), Seal=new(313,294,90,40),
        Soup=new(545,185,70,54), Bread=new(616,194,54,48), First=new(741,382,240,56);
    private readonly Func<string,(string,Texture2D)> portrait;
    private readonly Action<SixChairs> finish;
    private readonly SixChairs table=new();
    private TablePage Page => table.Page;
    private bool bread;

    public TableMenu(Func<string,string> text,Texture2D art,Func<string,(string,Texture2D)> portrait,
        Action<SixChairs> finish) : base(text,art,"place")
    {
        this.portrait=portrait;
        this.finish=finish;
    }

    private void Advance()
    {
        if (Page==TablePage.Done) return;
        Game1.playSound(Page==TablePage.Seal ? "shwip" : "smallSelect");
        if (Page==TablePage.Pack) table.Pack(bread?"bread":"soup");
        else table.Advance();
        if (Page!=TablePage.Done) return;
        finish(table);
        exitThisMenu();
    }

    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        Point p=Local(x,y);
        if (Close.Contains(p)) { exitThisMenu(); return; }
        if (Page==TablePage.Pack)
        {
            if (First.Contains(p) || Soup.Contains(p)) bread=false;
            else if (ActionButton.Contains(p) || Bread.Contains(p)) bread=true;
            else return;
            Advance();
        }
        else if (ActionButton.Contains(p) || Page==TablePage.Boots && Boots.Contains(p)
            || Page==TablePage.Seal && Seal.Contains(p)) Advance();
        else if (Page==TablePage.Seats && table.Lay(Array.FindIndex(Chairs,c=>c.Contains(p))))
            Game1.playSound("smallSelect");
    }

    public override void receiveRightClick(int x,int y,bool playSound=true) => exitThisMenu();
    public override void receiveKeyPress(Keys key)
    {
        if (key is Keys.Enter or Keys.Space) Advance();
        else if (Page==TablePage.Pack && key is Keys.Up or Keys.Down) bread=key==Keys.Down;
        else if (key is Keys.Escape or Keys.E) exitThisMenu();
        else base.receiveKeyPress(key);
    }

    public override void receiveGamePadButton(Buttons button)
    {
        if (button==Buttons.A) Advance();
        else if (button==Buttons.B) exitThisMenu();
        else if (Page==TablePage.Pack && button is Buttons.DPadUp or Buttons.DPadDown) bread=button==Buttons.DPadDown;
    }

    private void Bowl(int x,int y)
    {
        var blue=new Color(56,98,141);
        var shade=new Color(171,204,214);
        Fill(new(x-16,y+6,40,5),Ink*.44f);
        Fill(new(x-10,y+5,20,8),Ink);
        Fill(new(x-14,y-2,28,11),Ink);
        Fill(new(x-18,y-6,36,11),Ink);
        Fill(new(x-20,y-8,40,8),Ink);
        Fill(new(x-16,y-10,32,4),Ink);
        Fill(new(x-8,y+6,16,5),Ivory);
        Fill(new(x-12,y-3,24,10),shade);
        Fill(new(x-16,y-5,32,8),Ivory);
        Fill(new(x-18,y-6,36,4),Ivory);
        Fill(new(x-14,y-8,28,5),shade);
        Fill(new(x-10,y-6,20,3),Ivory);
        Fill(new(x-16,y-1,32,3),blue);
        Fill(new(x-11,y-2,4,6),Color.White);
    }

    protected override void DrawScene(SpriteBatch b)
    {
        void Target(Rectangle r)
        {
            var shadow=r;
            shadow.Offset(2,2);
            Corners(shadow,Ink);
            Corners(r,r.Contains(hover)?Color.White:Gold);
        }
        for (int i=0;i<Chairs.Length;i++)
        {
            Rectangle seat=Chairs[i];
            // Leave the wax seal exposed between the two middle settings.
            if (table.IsSet(i)) Bowl(i switch { 1=>289, 4=>427, _=>seat.Center.X },i<3?301:327);
            else if (Page==TablePage.Seats) Target(seat);
        }
        if (Page==TablePage.Boots) Target(Boots);
        if (Page==TablePage.Seal) Target(Seal);
        if (Page==TablePage.Orders) Fill(Illustration,Color.Black*.32f);
        string part=Page==TablePage.Reply ? table.Parcel+".reply" : Page.ToString().ToLowerInvariant();
        if (Page is TablePage.Welcome or TablePage.Bark or TablePage.Cart or TablePage.Count or TablePage.Reply)
        {
            var (name,face)=portrait(part);
            Panel(new(787,96,148,148),Wood,Brass);
            b.Draw(face,Screen(new(791,100,140,140)),Color.White);
            Label(name,new(736,246,250,32),Pine);
            Paragraph(text(part),284);
        }
        else
        {
            string header=Page switch {
                TablePage.Seats=>$"{table.Count} / 6", TablePage.Orders=>text("stamp"),
                TablePage.Pack=>"6 + 3", _=>text("place")
            };
            Label(header,new(740,100,242,56),Pine,true);
            Fill(new(762,162,198,3),Brass);
            Paragraph(text(part),183);
        }
        if (Page==TablePage.Pack)
        {
            Target(Soup);
            Target(Bread);
            Button(First,"soup",!bread);
            Button(ActionButton,"bread",bread);
            Corners(bread?ActionButton:First,Gold);
        }
        else Button(ActionButton,Page switch {
            TablePage.Seats=>"set", TablePage.Boots=>"inspect", TablePage.Seal=>"open",
            TablePage.Closing=>"finish", _=>"next"
        });
    }
}
