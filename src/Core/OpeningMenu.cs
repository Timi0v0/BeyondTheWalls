using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;

namespace BeyondTheWalls;

internal sealed class OpeningMenu : IllustratedMenu
{
    private static readonly Rectangle FirstAnswer=new(741,382,240,56);
    private readonly string host;
    private readonly Func<string,Texture2D> portrait;
    private readonly Action<string>? finish;
    private string page;
    private bool friends;
    private int elapsed;
    private bool Listening => page=="echo" && elapsed<1600;

    public OpeningMenu(Func<string,string> text,Texture2D art,string route,string host,
        Func<string,Texture2D> portrait,Action<string>? finish) : base(text,art,finish==null?"memory":"place")
    {
        this.host=host;
        this.portrait=portrait;
        this.finish=finish;
        page=route;
    }

    public override void update(GameTime time)
    {
        base.update(time);
        if (!Listening) return;
        int before=elapsed;
        elapsed+=Math.Min(100,(int)time.ElapsedGameTime.TotalMilliseconds);
        if (before<330 && elapsed>=330) Game1.playSound("smallSelect");
        if (before<900 && elapsed>=900) Game1.playSound("bigSelect");
    }

    private void Advance()
    {
        if (Listening) return;
        if (page=="warn")
        {
            exitThisMenu();
            finish?.Invoke(friends?"friends":"hat");
            return;
        }
        Game1.playSound(page=="tree" ? "shwip" : "smallSelect");
        page=page switch {
            "notice" or "soup"=>"tree", "tree"=>"name", "name"=>"south", "south"=>"height",
            "height"=>friends?"friends":"hat", "hat" or "friends"=>"echo", "echo"=>"warn",
            _=>throw new InvalidOperationException(page)
        };
    }

    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        Point p=Local(x,y);
        if (Close.Contains(p)) { exitThisMenu(); return; }
        if (page=="height")
        {
            if (!FirstAnswer.Contains(p) && !ActionButton.Contains(p)) return;
            friends=ActionButton.Contains(p);
        }
        else if (!ActionButton.Contains(p)) return;
        Advance();
    }

    public override void receiveRightClick(int x,int y,bool playSound=true) => exitThisMenu();

    public override void receiveKeyPress(Keys key)
    {
        if (key is Keys.Enter or Keys.Space) Advance();
        else if (page=="height" && key is Keys.Up or Keys.Down) friends=key==Keys.Down;
        else if (key is Keys.Escape or Keys.E) exitThisMenu();
        else base.receiveKeyPress(key);
    }

    public override void receiveGamePadButton(Buttons button)
    {
        if (button==Buttons.A) Advance();
        else if (button==Buttons.B) exitThisMenu();
        else if (page=="height" && button is Buttons.DPadUp or Buttons.DPadDown) friends=button==Buttons.DPadDown;
    }

    protected override void DrawScene(SpriteBatch b)
    {
        if (page is "name" or "height" or "friends" or "hat" or "warn")
        {
            Panel(new(787,96,148,148),Wood,Brass);
            b.Draw(portrait(page),Screen(new(791,100,140,140)),Color.White);
            Label(host,new(736,246,250,32),Pine);
            Paragraph(text(page),284);
        }
        else
        {
            string speaker=page switch {
                "south"=>Game1.player.Name, "soup"=>text("messenger"), "echo"=>text("door"), _=>text("place")
            };
            Label(speaker,new(740,110,242,56),Pine,true);
            Fill(new(762,176,198,3),Brass);
            Paragraph(text(page),202);
        }
        if (page=="echo")
        {
            Fill(Illustration,Color.Black*.42f);
            Panel(new(236,441,248,55),Brass,Ink);
            void Beat(int x,int start,int duration,int width)
            {
                Color color=elapsed<start ? Wood : elapsed<start+duration ? Ivory : Brass;
                Fill(new(x,463,width,12),color);
            }
            Beat(266,0,165,29);
            Beat(317,330,165,29);
            Beat(368,900,700,86);
        }
        if (page=="height")
        {
            Button(FirstAnswer,"hat.option",!friends);
            Button(ActionButton,"friends.option",friends);
            Corners(friends?ActionButton:FirstAnswer,Gold);
        }
        else if (!Listening) Button(ActionButton,page switch {
            "tree"=>"bandage", "warn"=>finish==null?"back":"finish", _=>"next"
        });
    }
}
