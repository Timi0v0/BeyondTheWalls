using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace BeyondTheWalls;

internal record BoardRow(Texture2D Icon, Rectangle Source, string Title, string Detail,
    string Hint, string Status, string? Button = null, Action? Activate = null,
    string? Confirm = null, string? ConfirmButton = null);

internal enum BoardTab { Jobs, Guests, Trips, Construction, Crossing, Stories }
internal record BoardPage(string LeftLabel, string Left, string RightLabel, string Right,
    string Footer, BoardRow[] Rows);

/// <summary>Camp board. All game state and transactions stay with the caller.</summary>
internal sealed class BoardMenu : IClickableMenu
{
    private const int W = 856, H = 586;
    private readonly Func<string, string> text;
    private readonly Func<BoardTab, BoardPage> read;
    private readonly Texture2D marker;
    private readonly string date;
    private BoardPage page;
    private BoardTab tab;
    private readonly BoardTab[] tabs;
    private readonly string title;
    private BoardRow? confirming;
    private bool approve;
    private int selected;
    private int First => selected / 2 * 2;
    private float scale;
    private Point hover = new(-1, -1);
    private static readonly Color Ink = new(75, 38, 34), Bark = new(97, 46, 27),
        Chestnut = new(160, 79, 37), Amber = new(226, 148, 63), Gold = new(255, 205, 106),
        Cream = new(255, 241, 194), Pine = new(36, 96, 74), Sage = new(72, 134, 94);

    public BoardMenu(Func<string,string> text, Func<BoardTab,BoardPage> read, Texture2D marker,
        string date, int current, bool stories, bool town) : base(0, 0, W, H)
    {
        this.text = text;
        this.read = read;
        this.marker = marker;
        this.date = date;
        title = text(town ? "world.townBoard" : "board.title");
        tabs = town ? new[] { BoardTab.Stories, BoardTab.Crossing }
            : Enum.GetValues<BoardTab>().Where(t => stories || t != BoardTab.Stories).ToArray();
        tab = tabs[0];
        page = read(tab);
        selected = town ? 0 : Math.Max(current, 0);
        Layout();
    }

    private void Layout()
    {
        scale = Math.Min(1f, Math.Min((Game1.uiViewport.Width - 12f) / W, (Game1.uiViewport.Height - 12f) / H));
        width = (int)(W * scale);
        height = (int)(H * scale);
        xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
        yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => Layout();
    private Point Local(int x, int y) => new((int)((x-xPositionOnScreen)/scale), (int)((y-yPositionOnScreen)/scale));
    private Rectangle Screen(Rectangle r) => new(xPositionOnScreen+(int)(scale*r.X),
        yPositionOnScreen+(int)(scale*r.Y), (int)Math.Ceiling(scale*r.Width), (int)Math.Ceiling(scale*r.Height));
    private Rectangle Tab(int index) => new(32 + 798/tabs.Length*index, 84, 798/tabs.Length-6, 48);
    private static Rectangle Card(int index) => new(32, 205+index%2*130, 792, 120);
    private static Rectangle ActionBox(int index) => new(664, Card(index).Y+58, 144, 48);
    private static readonly Rectangle Close = new(785, 22, 44, 44),
        Cancel = new(160, 363, 252, 54), Confirm = new(444, 363, 252, 54),
        Previous = new(34, 518, 58, 42), Next = new(764, 518, 58, 42);

    private void Select(int index)
    {
        int next = Math.Clamp(index, 0, Math.Max(0, page.Rows.Length-1));
        if (next != selected) Game1.playSound("shwip");
        selected = next;
    }

    private void Change(BoardTab next)
    {
        if (tab == next) return;
        tab = next;
        page = read(tab);
        selected = 0;
        Game1.playSound("shwip");
    }

    private void Activate()
    {
        if (confirming != null) { Resolve(approve); return; }
        if (selected >= page.Rows.Length || page.Rows[selected].Activate is not Action action) return;
        if (page.Rows[selected].Confirm != null)
        {
            confirming = page.Rows[selected];
            approve = false;
            Game1.playSound("smallSelect");
            return;
        }
        action();
        page = read(tab);
        Game1.playSound("smallSelect");
    }

    private void Resolve(bool yes)
    {
        var row = confirming;
        confirming = null;
        if (yes) row?.Activate?.Invoke();
        page = read(tab);
        Game1.playSound(yes ? "Ship" : "shwip");
    }

    private void Navigate(int delta)
    {
        if (confirming != null) approve = delta > 0;
        else Change(tabs[(Array.IndexOf(tabs,tab) + delta + tabs.Length) % tabs.Length]);
    }

    private void Back()
    {
        if (confirming != null) Resolve(false);
        else exitThisMenu();
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        var point = Local(x,y);
        if (confirming != null)
        {
            if (Cancel.Contains(point) || Close.Contains(point)) Resolve(false);
            else if (Confirm.Contains(point)) Resolve(true);
            return;
        }
        if (Close.Contains(point)) { Back(); return; }
        for (int i = 0; i < tabs.Length; i++)
            if (Tab(i).Contains(point)) { Change(tabs[i]); return; }
        if (Previous.Contains(point) && First > 0) { Select(First-2); return; }
        if (Next.Contains(point) && First+2 < page.Rows.Length) { Select(First+2); return; }
        for (int i = First; i < Math.Min(page.Rows.Length, First+2); i++)
        {
            if (!Card(i).Contains(point)) continue;
            Select(i);
            if (ActionBox(i).Contains(point)) Activate();
            return;
        }
    }

    public override void performHoverAction(int x, int y) => hover = Local(x,y);
    public override void receiveScrollWheelAction(int direction)
    {
        if (confirming == null) Select(selected-Math.Sign(direction));
    }
    public override void receiveRightClick(int x, int y, bool playSound = true) => Back();
    public override void receiveKeyPress(Keys key)
    {
        switch (key)
        {
            case Keys.Up: case Keys.W: receiveScrollWheelAction(1); break;
            case Keys.Down: case Keys.S: receiveScrollWheelAction(-1); break;
            case Keys.Left: case Keys.A: Navigate(-1); break;
            case Keys.Right: case Keys.D: case Keys.Tab: Navigate(1); break;
            case Keys.Enter: case Keys.Space: Activate(); break;
            case Keys.Escape: case Keys.E: Back(); break;
            default: if (confirming == null) base.receiveKeyPress(key); break;
        }
    }
    public override void receiveGamePadButton(Buttons button)
    {
        switch (button)
        {
            case Buttons.DPadUp: receiveScrollWheelAction(1); break;
            case Buttons.DPadDown: receiveScrollWheelAction(-1); break;
            case Buttons.LeftShoulder: case Buttons.DPadLeft: Navigate(-1); break;
            case Buttons.RightShoulder: case Buttons.DPadRight: Navigate(1); break;
            case Buttons.A: Activate(); break;
            case Buttons.B: Back(); break;
        }
    }

    public override void draw(SpriteBatch b)
    {
        void Fill(Rectangle r, Color c) => b.Draw(Game1.staminaRect, Screen(r), c);
        void Panel(Rectangle r, Color edge, Color fill, int border = 3)
        {
            Fill(r,edge);
            r.Inflate(-border,-border);
            Fill(r,fill);
        }
        void Label(string s, Rectangle r, Color color, bool center = false, bool large = false)
        {
            if (s.Length == 0) return;
            var font = large ? Game1.dialogueFont : Game1.smallFont;
            var size = font.MeasureString(s);
            float factor = Math.Min(1f, Math.Min(r.Width / size.X, r.Height / size.Y));
            var box = Screen(r);
            var pos = new Vector2(center ? box.Center.X - size.X*factor*scale/2 : box.X,
                box.Center.Y - size.Y*factor*scale/2);
            b.DrawString(font,s,new Vector2(MathF.Round(pos.X),MathF.Round(pos.Y)),color,0,
                Vector2.Zero,factor*scale,SpriteEffects.None,1);
        }
        void Button(Rectangle r, string label, bool green = false)
        {
            Panel(r,Ink,green ? Pine : Chestnut);
            var face = new Rectangle(r.X+3,r.Y+3,r.Width-6,r.Height-10);
            Fill(face,green ? (r.Contains(hover) ? new Color(84,154,98) : Sage) : (r.Contains(hover) ? Gold : Amber));
            face.Inflate(-6,0);
            Label(label,face,green ? Color.White : Ink,true);
        }

        b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height),Color.Black*.49f);
        Panel(new Rectangle(0,0,W,H),Ink,Chestnut,5);
        Panel(new Rectangle(10,10,W-20,H-20),Amber,Gold,5);
        Panel(new Rectangle(18,18,W-36,H-36),Bark,new Color(248,211,139),4);
        Fill(new Rectangle(22,22,812,52),Bark);
        // Staggered grain on the header plank and brass corner tacks.
        for (int i = 0; i < 16; i++)
        {
            int x = 31+i*47;
            Fill(new Rectangle(x,26+3*(i%2),20+i%4*7,2),Chestnut);
            Fill(new Rectangle(x+6,66+3*(i%3),25,2),Chestnut);
        }
        foreach (int x in new[] { 11, W-19 })
            foreach (int y in new[] { 11, H-19 })
            {
                Panel(new Rectangle(x,y,8,8),Ink,Amber,2);
                Fill(new Rectangle(x+2,y+2,3,2),Cream);
            }
        b.Draw(marker,Screen(new Rectangle(37,24,60,45)),new Rectangle(64,0,64,48),Color.White);
        Label(title,new Rectangle(108,25,360,44),Cream,false,true);
        Label(date,new Rectangle(510,25,254,44),Gold,true);
        Button(Close,"×");
        for (int i = 0; i < tabs.Length; i++)
            Button(Tab(i),text("board."+tabs[i].ToString().ToLowerInvariant()),tab == tabs[i]);
        void Heading(int x, string name, string value)
        {
            Label(name,new Rectangle(x+6,140,56,50),Bark);
            Label(value,new Rectangle(x+68,140,320,50),Pine);
        }
        Heading(32,page.LeftLabel,page.Left);
        Heading(432,page.RightLabel,page.Right);
        for (int i = First; i < Math.Min(First+2,page.Rows.Length); i++)
        {
            var r = Card(i);
            var row = page.Rows[i];
            int y = r.Y;
            Panel(r,selected==i ? Pine : Amber,Cream,selected==i ? 4 : 2);
            Panel(new Rectangle(48,y+18,84,84),new Color(210,143,71),new Color(255,222,155));
            int h = row.Source.Width == row.Source.Height ? 60 : 76;
            int w = (int)Math.Round(h * row.Source.Width / (double)row.Source.Height);
            b.Draw(row.Icon,Screen(new Rectangle(90-w/2,y+60-h/2,w,h)),row.Source,Color.White);
            Label(row.Title,new Rectangle(150,y+7,480,37),Ink,false,true);
            Label(row.Detail,new Rectangle(150,y+46,492,30),Bark);
            Label(row.Hint,new Rectangle(150,y+78,492,30),Pine);
            Label(row.Status,new Rectangle(662,y+14,148,34),Pine,true);
            if (row.Button != null) Button(ActionBox(i),row.Button,selected==i);
        }
        Label(page.Footer,new Rectangle(40,469,776,36),Bark,true);
        Fill(new Rectangle(34,508,788,2),Amber);
        if (First>0) Button(Previous,"<");
        if (First+2<page.Rows.Length) Button(Next,">");
        Label(text("board.controls"),new Rectangle(104,518,648,40),Ink,true);
        if (confirming is BoardRow choice)
        {
            Fill(new Rectangle(0,0,W,H),Color.Black*.58f);
            Panel(new Rectangle(100,119,656,340),Ink,Amber,5);
            Panel(new Rectangle(110,129,636,320),Bark,Cream,3);
            Label(choice.Title,new Rectangle(138,148,580,46),Ink,true,true);
            Fill(new Rectangle(152,206,552,2),Amber);
            Label(choice.Confirm!,new Rectangle(136,218,584,36),Bark,true);
            Label(choice.Detail,new Rectangle(136,261,584,36),Ink,true);
            Label(choice.Hint,new Rectangle(136,304,584,36),Pine,true);
            Button(Cancel,text("trip.cancel"),!approve);
            Button(Confirm,choice.ConfirmButton ?? text("trip.depart"),approve);
        }
        drawMouse(b);
    }
}
