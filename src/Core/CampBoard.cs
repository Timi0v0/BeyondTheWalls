using Microsoft.Xna.Framework;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private Guest[] guests = Array.Empty<Guest>();
    private VisitCalendar? calendar;
    private NPC? guestNpc;
    private Guest? present;
    private static int Today => Game1.Date.TotalDays;

    private static bool Festival(int day)
    {
        var date = new WorldDate { TotalDays = day };
        return Utility.isFestivalDay(date.DayOfMonth, date.Season);
    }

    private string DateLabel(int day)
    {
        var date = new WorldDate { TotalDays = day };
        return pack.Translation.Get("board.date", new {
            year = date.Year, season = Utility.getSeasonNameFromNumber(date.SeasonIndex), day = date.DayOfMonth
        });
    }

    private string SentKey(Supply job) => Speaker(job.Id + ".sent").Translation.Get(job.Id + ".sent").HasValue()
        ? job.Id + ".sent" : "sent";
    private string NameOf(Guest g) => stories.FirstOrDefault(s => s.Data.Appointment == g)?.Text("visitor")
        ?? T($"guest.{g.Id}.name");
    private static string Hours(Guest g) => $"{g.Start / 100:00}:{g.Start % 100:00}–{g.End / 100:00}:{g.End % 100:00}";

    private string Schedule(int day)
    {
        if (Festival(day)) return T("board.festival");
        var g = calendar!.On(day);
        if (g == null) return T("board.none");
        return NameOf(g) + "  " + Hours(g);
    }

    private string VisitSummary()
    {
        var next = AllGuests().Where(g => calendar!.Date(g) is int day
                && (day > Today || day == Today && Game1.timeOfDay < g.End))
            .OrderBy(g => calendar!.Date(g)).FirstOrDefault();
        if (next == null) return CourierSummary();
        int day = calendar!.Date(next)!.Value;
        string booking = $"{NameOf(next)}　{DateLabel(day)}　{Hours(next)}　{GuestPlace(day)}";
        return state!.Present(Progress.Courier,Today) ? booking : CourierSummary()+"^"+booking;
    }

    private void RemoveGuest()
    {
        if (guestNpc != null) guestNpc.currentLocation?.characters.Remove(guestNpc);
        guestNpc = null;
        present = null;
    }

    private void SyncGuest()
    {
        if (!PlayingSolo || Game1.currentLocation?.Name != Camp) return;
        var guest = calendar!.On(Today);
        // The resident courier attends story appointments herself.
        if (guest != null && stories.Any(s => s.Data.Appointment == guest))
        {
            RemoveGuest();
            return;
        }
        if (guest == null || !calendar.Present(guest,Today) || !guest.Present(Game1.timeOfDay)) { RemoveGuest(); return; }
        if (present == guest) return;
        RemoveGuest();
        var path = pack.ModContent.GetInternalAssetName($"assets/{guest.Sprite}.png").BaseName;
        guestNpc = new NPC(new AnimatedSprite(path, 0, 16, 32), GuestTile.ToVector2()*64,
            2, "Timi0v0_BTW_Guest_" + guest.Id) {
            displayName = NameOf(guest), AllowDynamicAppearance = false, farmerPassesThrough = true,
            currentLocation = Game1.currentLocation
        };
        Game1.currentLocation.characters.Add(guestNpc);
        present = guest;
    }

    private void OpenBoard(bool town = false)
    {
        if (state == null || calendar == null) return;
        int current = Array.IndexOf(jobs, state.Next(jobs));
        Game1.activeClickableMenu = new BoardMenu(T, ReadBoard, Texture("Decorations/NoticeBoard"),
            DateLabel(Today), current < 0 ? jobs.Length-1 : current, state.CampEstablished && stories.Count > 0, town);
        Game1.playSound("bigSelect");
    }

    private BoardPage ReadBoard(BoardTab tab)
    {
        if (tab == BoardTab.Trips) return ExpeditionPage();
        if (tab == BoardTab.Stories) return StoryPage();
        if (tab == BoardTab.Construction) return ConstructionPage();
        if (tab == BoardTab.Crossing) return CrossingPage();
        bool visiting = tab == BoardTab.Guests;
        var rows = visiting ? guests.Select(GuestRow).ToArray() : jobs.Select(JobRow).ToArray();
        var footer = !state!.CampEstablished ? T("board.meet") : visiting ? T("board.rules") : CourierSummary();
        return new BoardPage(T("board.today"), Schedule(Today), T("board.tomorrow"), Schedule(Today+1), footer, rows);
    }

    private BoardRow JobRow(Supply job)
    {
        var item = ItemRegistry.GetDataOrErrorItem(job.ItemId);
        var stage = state!.Status(job);
        var count = Inventory().Where(i => i.Id == job.ItemId).Sum(i => i.Count);
        bool canAccept = state.CanAccept(job, jobs);
        string status = stage switch {
            Stage.Accepted => count >= job.Quantity ? "ready" : "accepted",
            Stage.Sent => "sent",
            Stage.Complete => "complete",
            _ => canAccept ? "available" : "pending"
        };
        string hint = stage switch {
            Stage.Sent => "board.wait",
            Stage.Complete => "board.done",
            Stage.Available when state.Next(jobs) != job => "board.locked",
            _ when !state.Present(Progress.Courier,Today) => "world.hold",
            _ => state.CampEstablished ? "board.deliver" : "board.meet"
        };
        var title = pack.Translation.Get(job.Id+".title");
        return new BoardRow(item.GetTexture(), item.GetSourceRect(), title.HasValue() ? title.ToString() : item.DisplayName,
            $"{item.DisplayName} × {job.Quantity}　·　{T("board.bag")} {count}", T(hint), T("board."+status),
            canAccept ? T("board.accept") : null, canAccept ? () => state.Accept(job,jobs) : null);
    }

    private BoardRow GuestRow(Guest guest)
    {
        var visits = calendar!;
        int? booked = visits.Date(guest);
        int? day = booked ?? visits.NextFree(Today,guest);
        string detail = day is int date ? (booked == null ? T("board.next")+" " : "")+DateLabel(date) : T("board.full");
        string status = booked == null ? (day != null && state!.CampEstablished ? "free" : "pending") : booked != Today || Game1.timeOfDay < guest.Start
            ? "reserved" : guest.Present(Game1.timeOfDay) ? "here" : "left";
        bool book = state!.CampEstablished && booked == null && day != null;
        bool cancel = booked > Today;
        if (!visits.Present(guest,Today)) status = "away";
        return new BoardRow(Texture(guest.Sprite), new Rectangle(0,0,16,32), NameOf(guest), detail,
            Hours(guest)+"　"+GuestPlace(day ?? Today), T("board."+status),
            book ? T("board.book") : cancel ? T("board.cancel") : null,
            book ? () => visits.Book(guest,Today) : cancel ? () => visits.Cancel(guest,Today) : null);
    }
}
