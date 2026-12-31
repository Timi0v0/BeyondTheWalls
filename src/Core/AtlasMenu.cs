using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;

namespace BeyondTheWalls;

internal sealed class AtlasMenu : FramedMenu
{
    private readonly WallAtlas atlas;
    private readonly AtlasSelection selection;
    private readonly Texture2D art;
    private readonly JournalMenu journal;
    private readonly string here,passage;
    private readonly Delivery? delivery;
    private readonly Func<string,string> status;
    private static readonly Rectangle Map=new(29,129,594,396), Return=new(859,466,136,44);
    private static Rectangle Tab(int i) => new(24+i*199,74,195,46);
    private static Rectangle Row(int i) => new(655+i%2*174,185+i/2*42,170,38);

    public AtlasMenu(Func<string,string> text,WallAtlas atlas,Texture2D art,string here,
        string passage,Delivery? delivery,JournalMenu journal,Func<string,string> status) : base(text,"legend")
    {
        this.status=status;
        this.atlas=atlas;
        this.art=art;
        this.here=here;
        this.passage=passage;
        this.delivery=delivery;
        this.journal=journal;
        selection=new AtlasSelection(atlas,here);
    }

    private static Point Anchor(int x,int y) =>
        new(Map.X+x*Map.Width/WallAtlas.Width,Map.Y+y*Map.Height/WallAtlas.Height);
    private static Point Anchor(AtlasPlace p) => Anchor(p.X,p.Y);
    private AtlasPlace? Hit(Point pos) => atlas.Places.FirstOrDefault(p=>
        Math.Abs(Anchor(p).X-pos.X)<=12 && Math.Abs(Anchor(p).Y-pos.Y)<=12);
    private string NameOf(AtlasPlace p) => text("place."+p.Id);

    private void Back()
    {
        journal.Layout();
        Game1.activeClickableMenu=journal;
        Game1.playSound("smallSelect");
    }

    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        var pos=Local(x,y);
        if (Close.Contains(pos) || Return.Contains(pos)) { Back(); return; }
        var pick=Hit(pos);
        for (int i=0;i<atlas.Regions.Length;i++)
            if (Tab(i).Contains(pos)) pick=atlas.Places.First(p=>p.Region==atlas.Regions[i]);
        int first=Array.IndexOf(selection.Group,selection.Selected)/4*4;
        for (int i=first;i<Math.Min(first+4,selection.Group.Length);i++)
            if (Row(i-first).Contains(pos)) pick=selection.Group[i];
        if (pick==null) return;
        selection.Select(pick);
        Game1.playSound("smallSelect");
    }
    private void Move(int x,int y) { selection.Move(x,y); Game1.playSound("shwip"); }
    public override void receiveRightClick(int x,int y,bool playSound=true) => Back();
    public override void receiveScrollWheelAction(int direction) => Move(0,-Math.Sign(direction));
    public override void receiveKeyPress(Keys key)
    {
        switch (key)
        {
            case Keys.Left: Move(-1,0); break;
            case Keys.Right: case Keys.Tab: Move(1,0); break;
            case Keys.Up: Move(0,-1); break;
            case Keys.Down: Move(0,1); break;
            case Keys.F8: case Keys.G: case Keys.E: case Keys.Escape: Back(); break;
            default: base.receiveKeyPress(key); break;
        }
    }
    public override void receiveGamePadButton(Buttons button)
    {
        switch (button)
        {
            case Buttons.DPadLeft: Move(-1,0); break;
            case Buttons.DPadRight: Move(1,0); break;
            case Buttons.DPadUp: Move(0,-1); break;
            case Buttons.DPadDown: Move(0,1); break;
            case Buttons.B: case Buttons.X: Back(); break;
            default: base.receiveGamePadButton(button); break;
        }
    }

    private void Trail(Point a,Point z)
    {
        int steps=Math.Max(1,(int)(Vector2.Distance(a.ToVector2(),z.ToVector2())/9));
        for (int i=1;i<=steps;i++)
        {
            int x=a.X+(z.X-a.X)*i/steps,y=a.Y+(z.Y-a.Y)*i/steps;
            Panel(new(x-2,y-2,5,5),Ink,Gold,1);
        }
    }

    private void Marker(AtlasPlace p,bool highlight)
    {
        var q=Anchor(p);
        bool active=p==selection.Selected;
        Color tint=p.Id==here?new Color(106,241,190):p.Region==selection.Selected.Region?Ivory:Gold;
        int size=active?8:6;
        for (int i=-size;i<=size;i++)
        {
            int r=size-Math.Abs(i);
            Fill(new(q.X-r,q.Y+i,r*2+1,1),Ink);
            if (r>=2) Fill(new(q.X-r+2,q.Y+i,2*r-3,1),active?Gold:tint);
        }
        if (highlight && !active) Corners(new(q.X-12,q.Y-12,25,25),Ivory);
        if (!active) return;
        // The pennant points to the selected stop while leaving its building visible.
        Fill(new(q.X-2,q.Y-28,5,23),Ink);
        Fill(new(q.X,q.Y-27,2,20),Ivory);
        Fill(new(q.X+2,q.Y-26,17,13),Ink);
        Fill(new(q.X+2,q.Y-24,15,9),new Color(207,55,30));
        Fill(new(q.X+2,q.Y-24,12,2),new Color(255,141,65));
        Fill(new(q.X-2,q.Y-2,5,5),Rust);
    }

    private void DrawMap(SpriteBatch b)
    {
        Panel(new(24,124,604,406),Ink,Brass);
        b.Draw(art,Screen(Map),Color.White);
        var tip=Anchor(selection.Path[0]);
        foreach (var p in selection.Path.Skip(1))
        {
            foreach (var v in p.Via)
            {
                var next=Anchor(v[0],v[1]);
                Trail(tip,next);
                tip=next;
            }
            Trail(tip,Anchor(p));
            tip=Anchor(p);
        }
        var over=Hit(hover);
        foreach (var p in atlas.Places) Marker(p,p==over);
        if (over==null || over==selection.Selected) return;
        var a=Anchor(over);
        int w=Math.Clamp((int)Game1.smallFont.MeasureString(NameOf(over)).X+24,88,200);
        int top=a.Y<Map.Y+54?a.Y+16:a.Y-51;
        var label=new Rectangle(Math.Clamp(a.X-w/2,Map.X,Map.Right-w),top,w,35);
        Panel(label,Brass,Ink,2);
        Label(NameOf(over),label,Ivory);
    }

    protected override void DrawBody(SpriteBatch b)
    {
        var current=selection.Selected;
        Label(text(passage),new(427,22,180,36),Gold);
        for (int i=0;i<atlas.Regions.Length;i++)
        {
            var tab=Tab(i);
            bool active=current.Region==atlas.Regions[i];
            Panel(tab,Ink,active?Pine:tab.Contains(hover)?Gold:Paper);
            Label(text("region."+atlas.Regions[i]),tab,active?Ivory:Ink);
        }
        DrawMap(b);
        Panel(new(636,124,380,406),Ink,Brass);
        Panel(new(643,131,366,392),Wood,Paper);
        Label(text("status."+current.Region),new(660,139,167,39),Wood,true,false);
        string access=current.Id is "camp" or "valley"?"open":
            Frontier.Sites.Any(s=>s.Id==current.Id)?status(current.Id):"planned";
        bool live=access is "open" or "available" or "visited";
        var badge=new Rectangle(862,141,134,36);
        Panel(badge,Ink,live?Pine:Rust,2);
        Label(text(here==current.Id?"here":access),badge,Ivory);
        int first=Array.IndexOf(selection.Group,current)/4*4;
        for (int i=first;i<Math.Min(first+4,selection.Group.Length);i++)
        {
            var p=selection.Group[i];
            var r=Row(i-first);
            Panel(r,Wood,p==current?Pine:r.Contains(hover)?Gold:Ivory,2);
            Label(NameOf(p),r,current==p?Ivory:Ink);
        }
        Fill(new(657,275,338,3),Brass);
        Label(NameOf(current),new(658,282,336,42),Ink,true,false);
        var lines=Game1.parseText(text(WallAtlas.Story(current,delivery)),Game1.smallFont,330).Split('\n');
        for (int i=0;i<lines.Length;i++)
        {
            int step=Math.Min(31,100/lines.Length);
            Label(lines[i],new(658,330+i*step,336,step),Wood,false,false);
        }
        if (access!="open") Label(text(access=="planned"?"note":"hint."+access),new(658,427,336,30),live?Pine:Rust,false,false);
        Label(selection.Path.Length<2?text("start"):text("prev")+" "+NameOf(selection.Path[^2]),
            new(658,469,190,36),Pine,false,false);
        Button(Return,"back");
    }
}
