using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;

namespace BeyondTheWalls;

internal sealed class JournalMenu : FramedMenu
{
    private readonly Objective[] tasks;
    private readonly GuideSelection selection;
    private readonly Func<Objective,string> place;
    private readonly Action changed,overview;
    private readonly Action<JournalMenu>? atlas;
    private static readonly Rectangle Atlas=new(426,20,188,42);
    private readonly bool atCamp;
    private Objective? active;
    private bool main;
    private Objective[] rows=Array.Empty<Objective>();
    private int index;
    private const int PageSize=4;
    private int First => index/PageSize*PageSize;
    private static readonly Rectangle Main=new(26,78,173,50),Side=new(203,78,173,50),
        Back=new(28,470,70,48),Next=new(304,470,70,48),Pin=new(746,452,240,54),Summary=new(420,452,196,54);
    private static Rectangle Row(int pos) => new(26,137+82*(pos%PageSize),350,76);

    public JournalMenu(Func<string,string> text,Func<Objective,string> place,Objective[] tasks,Objective? active,
        GuideSelection selection,Action changed,Action overview,bool atCamp,Action<JournalMenu>? atlas) : base(text,"legend")
    {
        this.atlas=atlas;
        this.place=place;
        this.tasks=tasks;
        this.active=active;
        this.selection=selection;
        this.changed=changed;
        this.overview=overview;
        this.atCamp=atCamp;
        Switch(active?.Main ?? true);
    }

    private void Switch(bool story)
    {
        main=story;
        rows=tasks.Where(t=>t.Main==story).ToArray();
        index=Math.Max(0,Array.FindIndex(rows,t=>t==active));
    }

    private void Choose(int value)
    {
        index=Math.Clamp(value,0,Math.Max(rows.Length-1,0));
        Game1.playSound("shwip");
    }

    private void Track()
    {
        if (rows.Length==0) return;
        selection.Toggle(rows[index].Id);
        active=selection.Resolve(tasks);
        changed();
        Game1.playSound("smallSelect");
    }

    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        Point p=Local(x,y);
        if (Close.Contains(p)) exitThisMenu();
        else if (Atlas.Contains(p)) atlas?.Invoke(this);
        else if (Main.Contains(p) || Side.Contains(p)) Switch(Main.Contains(p));
        else if (Summary.Contains(p)) { exitThisMenu(); overview(); }
        else if (Pin.Contains(p)) Track();
        else if (Back.Contains(p) && First>0) Choose(First-PageSize);
        else if (Next.Contains(p) && First+PageSize<rows.Length) Choose(First+PageSize);
        else for (int i=First;i<Math.Min(First+PageSize,rows.Length);i++)
            if (Row(i).Contains(p)) { Choose(i); break; }
    }
    public override void receiveRightClick(int x,int y,bool playSound=true) => exitThisMenu();
    public override void receiveScrollWheelAction(int direction) => Choose(index-Math.Sign(direction));
    public override void receiveKeyPress(Keys key)
    {
        switch (key)
        {
            case Keys.Escape: case Keys.E: case Keys.F8: exitThisMenu(); break;
            case Keys.Left: case Keys.Right: case Keys.Tab: Switch(!main); break;
            case Keys.Up: Choose(index-1); break;
            case Keys.Down: Choose(index+1); break;
            case Keys.Enter: case Keys.Space: Track(); break;
            case Keys.R: exitThisMenu(); overview(); break;
            case Keys.G: atlas?.Invoke(this); break;
            default: base.receiveKeyPress(key); break;
        }
    }
    public override void receiveGamePadButton(Buttons button)
    {
        switch (button)
        {
            case Buttons.DPadLeft: case Buttons.DPadRight: Switch(!main); break;
            case Buttons.DPadUp: Choose(index-1); break;
            case Buttons.DPadDown: Choose(index+1); break;
            case Buttons.A: Track(); break;
            case Buttons.B: exitThisMenu(); break;
            case Buttons.Y: exitThisMenu(); overview(); break;
            case Buttons.X: atlas?.Invoke(this); break;
            default: base.receiveGamePadButton(button); break;
        }
    }

    private void Lines(string value,int top,int height,Color color)
    {
        string[] lines=Game1.parseText(value.Replace('^',' '),Game1.smallFont,544).Split('\n');
        int step=Math.Min(31,height/lines.Length);
        for (int i=0;i<lines.Length;i++)
            Label(lines[i],new(426,top+i*step,553,step),color,false,false);
    }

    private void Tab(Rectangle r,bool story)
    {
        Panel(r,Ink,main==story?Pine:r.Contains(hover)?Rust:Wood);
        Label(text(story?"main":"side")+"  "+tasks.Count(t=>t.Main==story),r,main==story?Ivory:Gold);
        if (main==story) Fill(new(r.X+6,r.Bottom-6,r.Width-12,3),Gold);
    }

    protected override void DrawBody(SpriteBatch b)
    {
        Tab(Main,true);
        if (atlas!=null)
        {
            Panel(Atlas,Ink,Atlas.Contains(hover)?Gold:Brass);
            Label(text("atlas")+"  G",Atlas,Ink);
        }
        Tab(Side,false);
        for (int i=First;i<Math.Min(First+PageSize,rows.Length);i++)
        {
            var r=Row(i);
            var task=rows[i];
            Panel(r,Ink,i==index?Pine:r.Contains(hover)?Ivory:Paper);
            Fill(new(r.X+4,r.Y+5,6,r.Height-10),task==active?Gold:i==index?Leaf:Brass);
            Label(task.Title,new(r.X+21,r.Y+6,306,33),i==index?Ivory:Ink,false,false);
            Label(task.Chapter,new(r.X+21,r.Y+40,175,27),i==index?Gold:Wood,false,false);
            Label(text(task==active?"active":task.Ready?"ready":"wait"),new(r.Right-119,r.Y+40,104,27),i==index?Paper:Pine);
        }
        if (First>0) { Panel(Back,Ink,Brass); Label("<",Back,Ink,true); }
        if (First+PageSize<rows.Length) { Panel(Next,Ink,Brass); Label(">",Next,Ink,true); }
        if (rows.Length!=0) Label($"{index+1} / {rows.Length}",new(104,470,194,48),Paper);
        Panel(new(390,74,628,454),Ink,Brass,4);
        Panel(new(398,82,612,438),Rust,Paper,2);
        Corners(new(404,88,600,426),Brass);
        Button(Summary,"overview");
        if (rows.Length==0)
        {
            Label(text(main?"cleared":"empty"),new(424,231,552,50),Wood,true);
            return;
        }
        var item=rows[index];
        Label(item.Title,new(424,98,422,45),Ink,true,false);
        Panel(new(858,100,122,39),Ink,item.Ready?Pine:Rust);
        Label(text(item.Ready?"ready":"wait"),new(858,100,122,39),Ivory);
        Fill(new(424,151,556,3),Brass);
        Label(place(item),new(425,163,211,34),Rust,false,false);
        Label(item.Hours,new(638,163,341,34),Wood);
        Label(item.Action,new(425,208,553,38),Pine,true,false);
        if (item.Materials.Length!=0) Lines(item.Materials,251,52,Rust);
        Lines(item.Detail,307,70,Ink);
        if (item.InCamp && (!atCamp || item.Target!=Destination.Pass))
            Lines(text(!atCamp?"path":item.Target==Destination.Board?"boardHint":"inside"),378,66,Wood);
        Button(Pin,selection.Pinned==item.Id?"auto":"pin",item==active);
    }
}
