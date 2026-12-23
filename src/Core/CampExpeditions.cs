using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private Route[] routes = Array.Empty<Route>();

    private string TripSummary()
    {
        if (state!.ActiveTrip() is Expedition trip)
            return $"{T($"trip.{trip.RouteId}.name")}　{DateLabel(trip.Due)} {T("trip.return")}";
        if (!routes.Any(state.Unlocked)) return "";
        return T("board.trips") + "　" + (routes.Any(state.CanDepart) ? T("trip.ready") : T("trip.finished"));
    }

    private BoardPage ExpeditionPage()
    {
        var trip = state!.ActiveTrip();
        var count = routes.Count(r => state.Expeditions.GetValueOrDefault(r.Id)?.Settled != null);
        return new BoardPage(T("trip.team"), trip == null ? T("trip.idle") : T($"trip.{trip.RouteId}.name"),
            T(trip == null ? "trip.progress" : "trip.return"), trip == null ? $"{count} / {routes.Length}" : DateLabel(trip.Due),
            T(trip == null ? "trip.rules" : "trip.mail"), routes.Select(TripRow).ToArray());
    }

    private BoardRow TripRow(Route route)
    {
        var item = ItemRegistry.GetDataOrErrorItem(route.Reward.ItemId);
        var name = T($"trip.{route.Id}.name");
        var reward = $"{item.DisplayName} ×{route.Reward.Quantity}";
        if (state!.Expeditions.TryGetValue(route.Id, out var trip))
        {
            bool returned = trip.Settled.HasValue;
            string dates = $"{DateLabel(trip.Departed)} {T("trip.left")}　{DateLabel(trip.Settled ?? trip.Due)} {T("trip.return")}";
            return new BoardRow(item.GetTexture(), item.GetSourceRect(), name, dates,
                returned ? T($"trip.{route.Id}.result") : T("trip.reward") + " " + reward,
                T(returned ? "trip.back" : "trip.away"));
        }

        int Count(Cargo c) => Inventory().Where(i => i.Id == c.ItemId).Sum(i => i.Count);
        string SupplyLabel(Cargo c) => $"{ItemRegistry.GetDataOrErrorItem(c.ItemId).DisplayName} ×{c.Quantity}（{T("board.bag")} {Count(c)}）";
        bool enough = route.Supplies.All(c => Count(c) >= c.Quantity);
        bool available = state.CanDepart(route);
        bool offer = available && enough;
        string title = name + "　·　" + pack.Translation.Get("trip.nights", new { nights = route.Nights });
        string hint = state.Unlocked(route)
            ? $"{DateLabel((state.ActiveTrip()?.Due ?? Today) + route.Nights)} {T("trip.return")}　·　{T("trip.reward")} {reward}"
            : pack.Translation.Get("trip.locked", new { job = T(route.Requires + ".title") }).ToString();
        string status = !state.Unlocked(route) ? "board.pending" : !available ? "trip.busy" : enough ? "trip.available" : "trip.short";
        return new BoardRow(item.GetTexture(), item.GetSourceRect(), title,
            string.Join("  ", route.Supplies.Select(SupplyLabel)), hint, T(status),
            offer ? T("trip.prepare") : null, offer ? () => {
                if (PlayingSolo && state.Depart(route, Today, Inventory(), RemoveStock))
                    UpdateBoard(Game1.currentLocation);
            } : null, T("trip.confirm"));
    }
}
