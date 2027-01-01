using System.Xml.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using xTile.Tiles;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private KitchenPlan kitchen = null!;
    private Rectangle eastBoard, westBoard, tableSite, kitchenSite;
    private Point eastGuest, westGuest;
    private const string Opening = "Timi0v0.BTW.Kitchen.Open";
    private bool Upgraded => state?.KitchenReady(Today) == true;
    private Rectangle board => Upgraded ? westBoard : eastBoard;
    private Point GuestTile => Upgraded ? westGuest : eastGuest;
    private string GuestPlace(int day) => T(state!.KitchenReady(day) ? "build.west" : "board.where");

    private void ReadLayout(XDocument map)
    {
        var props = map.Root!.Element("properties")!.Elements("property")
            .ToDictionary(p => (string)p.Attribute("name")!, p => (string)p.Attribute("value")!);
        int[] Values(string name) => props["BTW"+name].Split(' ').Select(int.Parse).ToArray();
        Rectangle Bounds(string name)
        {
            int[] r = Values(name);
            return new Rectangle(r[0],r[1],r[2],r[3]);
        }
        Point Slot(string name)
        {
            int[] p = Values(name);
            return new Point(p[0],p[1]);
        }
        eastBoard = Bounds("Board");
        westBoard = Bounds("WestBoard");
        tableSite = Bounds("Table");
        kitchenSite = Bounds("Kitchen");
        eastGuest = Slot("Guest");
        westGuest = Slot("WestGuest");
    }

    private void ApplyLayout(GameLocation location)
    {
        var layer = location.Map.GetLayer("Buildings");
        // Rebuild both footprints on entry so cached maps also work across farm changes.
        void Place(Rectangle bounds, string? name)
        {
            var sheet = name == null ? null : location.Map.TileSheets.First(t => t.Id == name
                || Path.GetFileNameWithoutExtension(t.ImageSource).Equals(name,StringComparison.OrdinalIgnoreCase));
            for (int y=0; y<bounds.Height; y++)
                for (int x=0; x<bounds.Width; x++)
                    layer.Tiles[bounds.X+x,bounds.Y+y] = sheet == null ? null :
                        new StaticTile(layer,sheet,BlendMode.Alpha,y*sheet.SheetWidth+x);
        }
        Place(tableSite, Upgraded ? null : "Table");
        Place(kitchenSite, Upgraded ? "Kitchen" : null);
        Place(board,"NoticeBoard");
        UpdateBoard(location);
    }

    private bool AtKitchen() => Upgraded && Game1.player.TilePoint.Y == kitchenSite.Bottom
        && kitchenSite.Contains(Game1.player.TilePoint.X,kitchenSite.Bottom-1);

    private string BuildSummary()
    {
        if (Upgraded) return T(state!.LastSoup == Today ? "build.served" : "build.open");
        if (state?.KitchenOpens != null) return T("build.tomorrow");
        return state?.CanBuild(kitchen) == true ? T("build.invite") : "";
    }

    private BoardPage ConstructionPage()
    {
        int total = kitchen.Materials.Sum(c => c.Quantity);
        int left = kitchen.Materials.Sum(state!.Needed);
        string hint = Upgraded ? BuildSummary() : state.KitchenOpens != null ? T("build.tomorrow")
            : state.CanBuild(kitchen) ? T("build.rules") : T("build.locked");
        return new BoardPage(T("build.project"),T("build.name"),T("build.progress"),$"{total-left} / {total}",
            hint,Notices().Concat(kitchen.Materials.Select(DonationRow)).ToArray());
    }

    private IEnumerable<BoardRow> Notices()
    {
        foreach (var scene in gatherings.Where(g=>g.PostsNotice))
        {
            if (!state!.Memories.TryGetValue(scene.Id,out var entry) || !scene.Choices.ContainsKey(entry.Choice)) continue;
            string Text(string key) => FireText(scene,entry.Choice+"."+key);
            var icon=ItemRegistry.GetDataOrErrorItem("(O)388");
            yield return new BoardRow(icon.GetTexture(),icon.GetSourceRect(),Text("board"),Text("detail"),
                Text("hint"),entry.Name);
        }
    }

    private BoardRow DonationRow(Cargo cost)
    {
        var item = ItemRegistry.GetDataOrErrorItem(cost.ItemId);
        int left = state!.Needed(cost);
        var supply=Supplies(cost with { Quantity=left });
        int count = supply.Count(cost.ItemId);
        int take = Math.Min(left,count);
        bool offer = state.CanBuild(kitchen) && take>0;
        string status = left==0 ? "build.enough" : !state.CanBuild(kitchen) ? "board.pending"
            : offer ? "build.ready" : "build.short";
        string hint = offer ? pack.Translation.Get(TestMode?"test.take":"build.take",new { count=take, item=item.DisplayName }).ToString()
            : T(left==0 ? "build.thanks" : "build.partial");
        return new BoardRow(item.GetTexture(),item.GetSourceRect(),item.DisplayName,
            $"{T("build.given")} {cost.Quantity-left} / {cost.Quantity}　·　{StockLabel(count)}",hint,T(status),
            offer ? T("build.donate") : null,offer ? () => {
                if (PlayingSolo) state.Donate(kitchen,Today,new Cargo(cost.ItemId,take),supply.Items,supply.Remove);
            } : null,T(TestMode?"test.confirm":"build.confirm"),T("build.approve"));
    }

    private void ServeSoup()
    {
        var player = Game1.player;
        float gain = state!.Serve(kitchen,Today,player.Stamina,player.MaxStamina);
        if (gain <= 0)
        {
            Game1.drawObjectDialogue(T(state.LastSoup == Today ? "build.empty" : "build.full"));
            return;
        }
        player.Stamina += gain;
        Game1.playSound("gulp");
        Game1.drawObjectDialogue(pack.Translation.Get("build.soup",new { amount = gain.ToString("0.##") }));
    }
}
