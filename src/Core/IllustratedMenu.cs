using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace BeyondTheWalls;

internal abstract class FramedMenu : IClickableMenu
{
    protected const int W=1040,H=596;
    protected static readonly Rectangle Illustration=new(24,76,672,448), Close=new(974,20,44,42),
        ActionButton=new(741,446,240,56);
    protected static readonly Color Ink=new(59,29,23), Wood=new(111,51,29), Rust=new(172,81,36),
        Brass=new(229,149,64), Gold=new(255,208,106), Paper=new(255,230,173),
        Ivory=new(255,245,208), Pine=new(42,90,69), Leaf=new(79,133,89);

    protected readonly Func<string,string> text;
    private readonly string location;
    private float zoom;
    protected Point hover=new(-1,-1);
    private SpriteBatch b=null!;

    protected FramedMenu(Func<string,string> text,string location) : base(0,0,W,H)
    {
        this.text=text;
        this.location=location;
        Layout();
    }

    internal void Layout()
    {
        zoom=Math.Clamp(Math.Min((Game1.uiViewport.Width-12f)/W,(Game1.uiViewport.Height-12f)/H),0.1f,1f);
        width=(int)(W*zoom);
        height=(int)(H*zoom);
        xPositionOnScreen=(Game1.uiViewport.Width-width)/2;
        yPositionOnScreen=(Game1.uiViewport.Height-height)/2;
    }

    protected Rectangle Screen(Rectangle r) => new(xPositionOnScreen+(int)(r.X*zoom),yPositionOnScreen+(int)(r.Y*zoom),
        (int)Math.Ceiling(r.Width*zoom),(int)Math.Ceiling(r.Height*zoom));
    protected Point Local(int x,int y) => new((int)((x-xPositionOnScreen)/zoom),(int)((y-yPositionOnScreen)/zoom));
    public override void gameWindowSizeChanged(Rectangle oldBounds,Rectangle newBounds) => Layout();
    public override void performHoverAction(int x,int y) => hover=Local(x,y);

    protected void Fill(Rectangle r,Color c) => b.Draw(Game1.staminaRect,Screen(r),c);
    protected void Panel(Rectangle r,Color edge,Color face,int pad=3)
    {
        Fill(r,edge);
        r.Inflate(-pad,-pad);
        Fill(r,face);
    }
    protected void Label(string value,Rectangle r,Color color,bool large=false,bool center=true)
    {
        var font=large ? Game1.dialogueFont : Game1.smallFont;
        var size=font.MeasureString(value);
        float scale=Math.Min(1f,Math.Min(r.Width/size.X,r.Height/size.Y))*zoom;
        var box=Screen(r);
        float x=center ? box.Center.X-size.X*scale/2 : box.X;
        b.DrawString(font,value,new Vector2(MathF.Round(x),MathF.Round(box.Center.Y-size.Y*scale/2)),
            color,0,Vector2.Zero,scale,SpriteEffects.None,1);
    }
    protected void Paragraph(string value,int y)
    {
        foreach (var paragraph in value.Split('\n'))
        {
            if (paragraph.Length==0) { y+=13; continue; }
            string line="";
            foreach (char ch in paragraph)
            {
                if (Game1.smallFont.MeasureString(line+ch).X>238 && !"。，、！？”…".Contains(ch))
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
    protected void Corners(Rectangle r,Color c)
    {
        foreach (int x in new[]{r.Left,r.Right-4})
            foreach (int y in new[]{r.Top,r.Bottom-4})
            {
                Fill(new(x==r.Left?x:x-16,y,20,4),c);
                Fill(new(x,y==r.Top?y:y-16,4,20),c);
            }
    }

    protected void Button(Rectangle rect,string key,bool selected=false)
    {
        Panel(rect,Ink,selected || rect.Contains(hover)?Leaf:Pine);
        Label(text(key),rect,Ivory);
    }

    protected abstract void DrawBody(SpriteBatch b);

    public override void draw(SpriteBatch b)
    {
        this.b=b;
        b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height),Color.Black*.66f);
        Panel(new(0,0,W,H),Ink,Wood,5);
        Panel(new(9,9,W-18,H-18),Brass,Wood);
        Fill(new(16,16,W-32,50),Ink);
        for (int x=34;x<970;x+=52) Fill(new(x,20,28,2),Wood);
        Label(text("title"),new(36,19,380,42),Ivory,true,false);
        Label(text(location),new(748,20,204,42),Gold);
        Panel(Close,Ink,Close.Contains(hover)?Gold:Brass);
        Label("×",Close,Ink,true);
        DrawBody(b);
        Fill(new(24,538,W-48,38),Ink);
        Label(text("controls"),new(35,538,W-70,38),Paper);
        drawMouse(b);
    }
}


internal abstract class IllustratedMenu : FramedMenu
{
    private readonly Texture2D art;
    protected virtual Texture2D IllustrationArt => art;
    protected IllustratedMenu(Func<string,string> text,Texture2D art,string location) : base(text,location)
        => this.art=art;

    protected abstract void DrawScene(SpriteBatch b);
    protected override void DrawBody(SpriteBatch b)
    {
        Panel(new(20,72,680,456),Ink,Brass,2);
        b.Draw(IllustrationArt,Screen(Illustration),Color.White);
        Panel(new(708,72,308,456),Ink,Brass,4);
        Panel(new(716,80,292,440),Rust,Paper);
        Corners(new(722,86,280,428),Brass);
        DrawScene(b);
    }
}
