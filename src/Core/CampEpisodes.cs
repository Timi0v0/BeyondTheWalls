using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private ResidentEpisode? episode;
    private bool episodeDismissed;

    private void LoadEpisode()
    {
        if (resident == null || !resident.HasFile("episode.json")) return;
        try
        {
            var script = resident.ReadJsonFile<ResidentEpisode>("episode.json")
                ?? throw new InvalidDataException("Empty episode.");
            script.Validate(schedule,key => {
                var line = resident.Translation.Get(key);
                return line.HasValue() && !string.IsNullOrWhiteSpace(line);
            });
            episode = script;
        }
        catch (Exception ex)
        {
            Monitor.Log($"Skipped episode for {ResidentId}: {ex.Message}",LogLevel.Warn);
        }
    }

    private string EpisodeHint() => episode != null && episode.Available(state!,ResidentId,Today)
        && AppointmentNow() == null && !episodeDismissed ? T(episode.Key("hint")) : "";

    private bool InviteToEpisode()
    {
        if (episode is not ResidentEpisode script || episodeDismissed || Game1.timeOfDay is < 1200 or >= 1800
            || !script.Available(state!,ResidentId,Today)) return false;
        SetExpression(script.Key("invite"));
        Game1.currentLocation.createQuestionDialogue(T(script.Key("invite")),new[] {
            new Response("Begin",T(script.Key("start"))),
            new Response("Regular",T(script.Key("regular"))),
            new Response("Later",T("later"))
        },(_,answer) => pending = () => {
            if (answer == "Regular")
            {
                episodeDismissed = true;
                Offer();
            }
            else if (answer == "Begin") PlayLines(script,script.Opening,0,() => ChooseBranch(script));
        },visitor);
        return true;
    }

    private void PlayLines(ResidentEpisode script, string[] lines, int index, Action done)
    {
        if (!PlayingSolo || visitor == null || !script.Available(state!,ResidentId,Today)) return;
        if (index == lines.Length) { done(); return; }
        if (script.ShowMap)
        {
            visitor.faceDirection(2);
            visitor.Sprite.CurrentFrame = 27;
        }
        string part = lines[index], key = script.Key(part);
        if (part.StartsWith("player.",StringComparison.Ordinal))
            Game1.drawObjectDialogue(Game1.player.Name+"　"+T(key));
        else if (part.StartsWith("note.",StringComparison.Ordinal)) Game1.drawObjectDialogue(T(key));
        else Say(key);
        pending = () => PlayLines(script,lines,index+1,done);
    }

    private void ChooseBranch(ResidentEpisode script)
    {
        var options = script.Branches.Keys.Select(id => new Response(id,T(script.Key(id+".option"))))
            .Append(new Response("Later",T("later"))).ToArray();
        Game1.currentLocation.createQuestionDialogue(T(script.Key("question")),options,(_,answer) => pending = () => {
            if (!script.Branches.TryGetValue(answer,out var selected)) return;
            // A warp, quit or interrupted dialogue must never mark an unseen ending complete.
            PlayLines(script,selected,0,() => PlayLines(script,script.Ending,0,
                () => script.Finish(state!,ResidentId,Today,answer)));
        });
    }
}
