using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private Gathering[] gatherings = Array.Empty<Gathering>();
    private readonly List<NPC> gatheringActors = new();
    private Vector2 hostPosition;

    private void LoadGatherings()
    {
        try
        {
            var scripts = pack.ReadJsonFile<Gathering[]>("gatherings.json") ?? Array.Empty<Gathering>();
            Gathering.Validate(scripts,guests,jobs,key => pack.Translation.Get(key).HasValue());
            gatherings = scripts;
        }
        catch (Exception ex)
        {
            Monitor.Log($"Campfire events disabled: {ex.Message}",LogLevel.Warn);
        }
    }

    private static bool AtFire() => Game1.player.TilePoint is { X: >= 17 and <= 19, Y: 16 }
        && Game1.player.FacingDirection == 0;

    private GatheringStatus FireStatus(Gathering script) =>
        script.Status(calendar!,guests,ResidentId,Today,Game1.timeOfDay,Festival(Today));

    private Gathering? NextGathering() =>
        gatherings.FirstOrDefault(s => FireStatus(s) == GatheringStatus.Ready)
        ?? gatherings.FirstOrDefault(s => FireStatus(s) is not (GatheringStatus.Complete or GatheringStatus.Locked));

    private string? FirePrompt() => NextGathering() != null ? T("fire.ready")
        : gatherings.Any(s => state!.Memories.ContainsKey(s.Id)) ? T("fire.recall") : null;

    private string FireSummary()
    {
        if (NextGathering() is not Gathering script) return "";
        var group = guests.Where(g => script.Guests.Contains(g.Id)).ToArray();
        string hours = Hours(new Guest { Start = group.Max(g => g.Start), End = group.Min(g => g.End) });
        string hint = FireStatus(script) switch {
            GatheringStatus.Away => T("fire.away"),
            GatheringStatus.Busy => T("fire.busy"),
            _ => pack.Translation.Get("fire.hours",new { hours }).ToString()
        };
        return $"《{T(script.Key("title"))}》{hint}";
    }

    private void OpenFire()
    {
        var notes = gatherings.Where(s => state!.Memories.ContainsKey(s.Id)).ToArray();
        void Review()
        {
            Game1.drawObjectDialogue(string.Join("^",notes.Select(s => {
                var entry = state!.Memories[s.Id];
                return pack.Translation.Get("fire.note",new {
                    date = DateLabel(entry.Day), title = T(s.Key("title")), name = entry.Name,
                    memory = T(s.Key(entry.Choice+".memory")), points = state.Trust(entry.Trusted)
                }).ToString();
            })));
        }
        var next = NextGathering();
        if (next == null) { Review(); return; }
        bool ready = FireStatus(next) == GatheringStatus.Ready;
        if (!ready && notes.Length == 0) { Game1.drawObjectDialogue(FireSummary()); return; }
        var options = new List<Response>();
        if (ready) options.Add(new Response("Join",T("fire.join")));
        if (notes.Length > 0) options.Add(new Response("Review",T("fire.recall")));
        options.Add(new Response("Later",T("fire.later")));
        Game1.currentLocation.createQuestionDialogue(ready ? T(next.Key("invite")) : FireSummary(),
            options.ToArray(),(_,answer) => pending = () => {
                if (answer == "Review") Review();
                else if (answer == "Join") BeginGathering(next);
            });
    }

    private void ClearGathering()
    {
        if (gatheringActors.Count == 0) return;
        foreach (var actor in gatheringActors) actor.currentLocation?.characters.Remove(actor);
        gatheringActors.Clear();
        if (visitor != null) visitor.Position = hostPosition;
    }

    private void BeginGathering(Gathering script)
    {
        if (!PlayingSolo || visitor == null || guestNpc != null || FireStatus(script) != GatheringStatus.Ready) return;
        hostPosition = visitor.Position;
        for (int i = 0; i < script.Guests.Length; i++)
        {
            var guest = guests.Single(g => g.Id == script.Guests[i]);
            var path = pack.ModContent.GetInternalAssetName($"assets/{guest.Sprite}.png").BaseName;
            var actor = new NPC(new AnimatedSprite(path,0,16,32),new Vector2(16+i*4,13)*64,
                2,"Timi0v0_BTW_Guest_"+guest.Id) {
                displayName = NameOf(guest), AllowDynamicAppearance = false, farmerPassesThrough = true,
                currentLocation = Game1.currentLocation
            };
            gatheringActors.Add(actor);
            Game1.currentLocation.characters.Add(actor);
        }
        visitor.Position = new Vector2(18,12)*64;
        visitor.faceDirection(2);
        visitor.Sprite.CurrentFrame = 0;
        motion.Begin(ResidentGesture.Rest);
        ShowGathering(script,0);
    }

    private string SpeakerName(string role) => role == Gathering.Host ? ResidentName
        : NameOf(guests.Single(g => g.Id == role));

    private void SpeakAtFire(string role, string key)
    {
        if (role == Gathering.Host) Say(key);
        else Game1.drawObjectDialogue(SpeakerName(role)+"　"+T(key));
    }

    // Tick runs the next line only after the previous dialogue has closed.
    private void ShowGathering(Gathering script, int index)
    {
        if (index < script.Lines.Length)
        {
            SpeakAtFire(script.Lines[index],script.Key($"line.{index}"));
            pending = () => ShowGathering(script,index+1);
            return;
        }
        var options = script.Choices.Keys.Select(k => new Response(k,T(script.Key(k+".option"))))
            .Append(new Response("Later",T("fire.later"))).ToArray();
        Game1.currentLocation.createQuestionDialogue(T(script.Key("question")),options,(_,answer) => pending = () => {
            if (!PlayingSolo || !script.Choices.TryGetValue(answer,out var role)) { ClearGathering(); return; }
            string name = SpeakerName(role);
            if (!script.Complete(calendar!,guests,ResidentId,Today,Game1.timeOfDay,Festival(Today),answer,name))
            {
                ClearGathering();
                return;
            }
            SpeakAtFire(role,script.Key(answer+".reply"));
            pending = () => {
                ClearGathering();
                Game1.showGlobalMessage(pack.Translation.Get("fire.trust",new { name }));
            };
        });
    }
}
