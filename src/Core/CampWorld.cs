using Microsoft.Xna.Framework;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private bool TownDesk => Game1.currentLocation?.Name == "Town" && !Game1.eventUp
        && state?.CampEstablished == true && stories.Count != 0
        && (state.Crossing == CrossingState.Sealed || state.ClosureDays.Count > 0);

    private string CrossingLabel() => T("world."+state!.Crossing.ToString().ToLowerInvariant());
    private string ReturnDate(string actor) => pack.Translation.Get("world.due",new { date=DateLabel(state!.AwayUntil[actor]) });
    private string CourierSummary() => state!.Present(Progress.Courier,Today) ? T("board.resident")
        : T("name")+"　"+T("board.away")+"　"+ReturnDate(Progress.Courier);

    private string WorldSummary()
    {
        if (state?.CampEstablished != true) return "";
        string status = T("world.path")+"　"+CrossingLabel();
        if (state.ReopensOn is int due) status += "　"+DateLabel(due)+T("world.reopen");
        return status;
    }

    private BoardPage CrossingPage()
    {
        var farm = state!;
        var torch = ItemRegistry.GetDataOrErrorItem("(O)93");
        bool open = farm.Crossing == CrossingState.Open;
        bool canChange = !TownDesk && (farm.CanOpen(routes) || open && farm.Present(Progress.Repairer,Today));
        string button = T(open ? "world.repair" : "world.start");
        string detail = farm.Crossing switch {
            CrossingState.Unknown => T(farm.CanOpen(routes) ? "world.surveyed" : "world.locked"),
            CrossingState.Open => T("world.clear"),
            _ => farm.ReopensOn is int day ? DateLabel(day)+T("world.reopen") : T("world.permanent")
        };
        string hint = T(open ? "world.works" : farm.Crossing == CrossingState.Sealed ? "world.detour" : "world.guide");
        var path = new BoardRow(torch.GetTexture(),torch.GetSourceRect(),T("world.path"),detail,hint,CrossingLabel(),
            canChange ? button : null, canChange ? () => {
                if (!PlayingSolo) return;
                if (!open) farm.OpenCrossing(routes);
                else if (farm.Repair(Today))
                {
                    if (Game1.currentLocation.Name==Camp) ClearEntrance();
                    calendar!.BeginDay(Today);
                    SyncGuest();
                }
            } : null,T(open ? "world.repairConfirm" : "world.openConfirm"),button);
        bool here = farm.Present(Progress.Courier,Today);
        string work = farm.Present(Progress.Repairer,Today) ? T("world.offDuty") : ReturnDate(Progress.Repairer);
        var courier = new BoardRow(ResidentTexture("visitor"),new Rectangle(0,0,schedule.FrameWidth,schedule.FrameHeight),T("name")+"　·　"+T("world.courier"),
            here ? T("world.home") : ReturnDate(Progress.Courier),
            T(here ? "world.help" : "world.hold"),T(here ? "world.present" : "board.away"));
        return new BoardPage(T("world.worker"),work,T("world.access"),T("world.townRoute"),
            T(TownDesk ? "world.townRules" : farm.Crossing==CrossingState.Sealed && stories.Count>0
                ? "world.townEntry" : "world.rules"),new[] { path,courier });
    }
}
