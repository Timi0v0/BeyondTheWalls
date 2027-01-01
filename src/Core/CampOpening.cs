using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private Texture2D? trailArt;
    private bool landslide;
    private bool AwaitingRescue => trailArt!=null && state!=null && !state.HasMet(ResidentId);
    private string TrailText(string key) => T("opening."+key);

    private void LoadOpening()
    {
        if (resident==null || !resident.HasFile("assets/Footprints.png")) return;
        try
        {
            foreach (string key in TrailOpening.TextKeys)
            {
                var line=resident.Translation.Get("opening."+key);
                if (!line.HasValue() || string.IsNullOrWhiteSpace(line))
                    throw new InvalidDataException("Missing opening text: "+key);
            }
            var image=ResidentTexture("Footprints");
            if (image.Width*2!=image.Height*3 || !schedule.ExtraActions)
                throw new InvalidDataException("Expected 3:2 opening art and map pose.");
            trailArt=image;
        }
        catch (Exception ex)
        {
            Monitor.Log($"Using short introduction for {ResidentId}: {ex.Message}",LogLevel.Warn);
        }
    }

    private void SendTrailLetter()
    {
        landslide=false;
        if (TrailOpening.Delivered(state!)!=null) return;
        if (!AwaitingRescue) { Game1.addMail(Welcome); return; }
        string route=TrailOpening.Route(state!);
        SendArchivedLetter(TrailOpening.Mail(route),TrailText(route+".mail"));
        landslide=true;
    }

    private bool AtMemoryFlag() => trailArt!=null && state!.HasMet(ResidentId)
        && Game1.currentLocation.Name==Frontier.Mountain && Near(Steps,2) && !Game1.eventUp;

    private void InviteOpening(bool replay)
    {
        Game1.currentLocation.createQuestionDialogue(TrailText(replay?"title":"invite"),new[] {
            new Response("Begin",TrailText(replay?"review":"start")),
            new Response("Regular",TrailText(replay?"progress":"skip")),
            new Response("Later",T("later"))
        },(_,answer) => pending = () => {
            if (!PlayingSolo || state==null || (replay ? !AtMemoryFlag() : visitor==null || !AwaitingRescue)) return;
            if (answer=="Regular")
            {
                if (replay) ShowProgress();
                else CompleteOpening("skip");
            }
            else if (answer=="Begin")
            {
                Game1.activeClickableMenu=new OpeningMenu(TrailText,trailArt!,TrailOpening.Route(state),
                    ResidentName,key=>ResidentTexture(PortraitFile(schedule.Expression("opening."+key))),
                    replay ? null : CompleteOpening);
            }
        });
    }

    private void CompleteOpening(string choice)
    {
        if (!PlayingSolo || visitor==null || !AwaitingRescue || Game1.currentLocation.Name!=Camp
            || !TrailOpening.Finish(state!,ResidentId,Today,choice)) return;
        SyncCompanions();
        if (choice=="skip") ContinueTalk();
        else Game1.showGlobalMessage(TrailText("after"));
    }
}
