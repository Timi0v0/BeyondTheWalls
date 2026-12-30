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

    private string FireText(Gathering script, string part) =>
        sceneOwners.TryGetValue(script,out var owner)
            ? owner.Translation.Get(script.Key(part),new { resident = ResidentName }).ToString()
            : T(script.Key(part));

    private GatheringStatus FireStatus(Gathering script) =>
        script.Status(calendar!,fireCast,ResidentId,Today,Game1.timeOfDay,Festival(Today));

    // Offer an available reunion first, preserving pack order for ties.
    private IEnumerable<Gathering> PendingGatherings() =>
        gatherings.Select(s => (Script: s, Status: FireStatus(s)))
            .Where(x => x.Status is not (GatheringStatus.Complete or GatheringStatus.Locked))
            .OrderByDescending(x => x.Status == GatheringStatus.Ready)
            .ThenByDescending(x => x.Script.RequiresEpisode != null)
            .Select(x => x.Script);

    private string? FirePrompt() => PendingGatherings().Any() ? T("fire.ready")
        : gatherings.Any(s => state!.Memories.ContainsKey(s.Id)) ? T("fire.recall") : null;

    private string FireSummary() => string.Join("^", DinnerHints().Concat(PendingGatherings().Select(FireHint)).Take(2));

    private string FireHint(Gathering script)
    {
        if (script.WaitingOvernight(state!,Today)) return FireText(script,"tomorrow");
        var group = fireCast.Where(g => script.Guests.Contains(g.Id)).ToArray();
        string hours = Hours(new Guest { Start = group.Max(g => g.Start), End = group.Min(g => g.End) });
        string hint = FireStatus(script) switch {
            GatheringStatus.Away => T("fire.away"),
            GatheringStatus.Busy => T("fire.busy"),
            _ => pack.Translation.Get("fire.hours",new { hours }).ToString()
        };
        return $"《{FireText(script,"title")}》{hint}";
    }

    private void OpenFire()
    {
        var notes = gatherings.Where(s => state!.Memories.ContainsKey(s.Id)).ToArray();
        void Review()
        {
            Game1.drawObjectDialogue(string.Join("^",notes.Select(s => {
                var entry = state!.Memories[s.Id];
                string note = pack.Translation.Get("fire.note",new {
                    date = DateLabel(entry.Day), title = FireText(s,"title"), name = entry.Name,
                    memory = FireText(s,entry.Choice+".memory"), points = state.Trust(entry.Trusted)
                }).ToString();
                if (s.DinnerAt!=0 && entry.Dinner?.Day is int day)
                    note+="^"+DateLabel(day)+"　"+FireText(s,"dinner."+entry.Dinner.Introduction+".note");
                if (s.HasShelf && entry.ShelfDay is int found)
                    note+="^"+DateLabel(found)+"　"+ShelfText(s,"note")+"^"+ShelfText(s,"loan")+"^"+ShelfText(s,"return");
                if (s.HasTable && entry.Parcel is EpisodeRecord parcel)
                    note+="^"+DateLabel(parcel.Day)+"　"+TableText(s,parcel.Choice+".note");
                if (s.HasSea && entry.Sea?.Trip is EpisodeRecord trip)
                    note+="^"+DateLabel(trip.Day)+"　"+SeaText(s,trip.Choice+".note");
                if (s.HasDelivery && entry.Delivery?.Returned is int returned)
                    note+="^"+DateLabel(returned)+"　"+FireText(s,"delivery.note");
                return note.Replace("\n","^");
            })));
        }
        var pendingScenes = PendingGatherings().ToArray();
        var next = pendingScenes.FirstOrDefault();
        var dinner = gatherings.FirstOrDefault(s => DinnerStatus(s)==GatheringStatus.Ready);
        if (next == null && dinner == null && !DinnerHints().Any()) { Review(); return; }
        bool ready = next != null && FireStatus(next) == GatheringStatus.Ready;
        if (!ready && notes.Length == 0) { Game1.drawObjectDialogue(FireSummary()); return; }
        var options = new List<Response>();
        if (dinner != null) options.Add(new Response("Dinner",FireText(dinner,"dinner.title")));
        if (ready) options.Add(new Response("Join",T("fire.join")));
        var other = pendingScenes.Skip(1).FirstOrDefault(s => FireStatus(s) == GatheringStatus.Ready);
        if (other != null) options.Add(new Response("Other","《"+FireText(other,"title")+"》"));
        if (notes.Length > 0) options.Add(new Response("Review",T("fire.recall")));
        options.Add(new Response("Later",T("fire.later")));
        string prompt = ready ? FireText(next!,"invite") : dinner!=null ? FireText(dinner,"dinner.invite") : FireSummary();
        Game1.currentLocation.createQuestionDialogue(prompt,
            options.ToArray(),(_,answer) => pending = () => {
                if (answer == "Review") Review();
                else if (answer == "Dinner" && dinner != null) BeginDinner(dinner);
                else if (answer == "Join" && next != null) BeginGathering(next);
                else if (answer == "Other" && other != null) BeginGathering(other);
            });
    }

    private void ClearGathering(bool restore = true)
    {
        if (gatheringActors.Count == 0) return;
        foreach (var actor in gatheringActors)
            if (!Native(actor)) actor.currentLocation?.characters.Remove(actor);
        gatheringActors.Clear();
        if (visitor != null) visitor.Position = hostPosition;
        if (restore) SyncCompanions();
    }

    private void BeginGathering(Gathering script)
    {
        if (!PlayingSolo || visitor == null || guestNpc != null || FireStatus(script) != GatheringStatus.Ready) return;
        SeatGathering(script);
        ShowGathering(script,0);
    }

    private void SeatGathering(Gathering script)
    {
        hostPosition = visitor!.Position;
        RemoveCompanions();
        for (int i = 0; i < script.Guests.Length; i++)
        {
            var guest = fireCast.Single(g => g.Id == script.Guests[i]);
            gatheringActors.Add(SpawnGuest(guest,new Point(Gathering.GuestPositions[i],13)));
        }
        visitor.Position = new Vector2(18,12)*64;
        visitor.faceDirection(2);
        visitor.Sprite.CurrentFrame = 0;
        motion.Begin(ResidentGesture.Rest);
    }

    private string SpeakerName(string role) => role == Gathering.Host ? ResidentName
        : companions.TryGetValue(role,out var member) ? member.Text("name") : NameOf(guests.Single(g => g.Id == role));

    private void SpeakAtFire(Gathering script, string role, string part)
    {
        string text = FireText(script,part);
        if (role == Gathering.Host) Say(script.Key(part),text);
        else if (role == Gathering.Narration) Game1.drawObjectDialogue(text);
        else if (companions.TryGetValue(role,out var member))
        {
            var actor = gatheringActors[Array.IndexOf(script.Guests,role)];
            actor.Portrait = member.Face(script.Key(part));
            Game1.DrawDialogue(new Dialogue(actor,null,text));
        }
        else Game1.drawObjectDialogue(SpeakerName(role)+"　"+text);
    }

    // Tick runs the next line only after the previous dialogue has closed.
    private void ShowGathering(Gathering script, int index)
    {
        if (index < script.Lines.Length)
        {
            SpeakAtFire(script,script.Lines[index],script.LinePart(state!,index));
            pending = () => ShowGathering(script,index+1);
            return;
        }
        var options = script.Choices.Keys.Select(k => new Response(k,FireText(script,k+".option")))
            .Append(new Response("Later",T("fire.later"))).ToArray();
        Game1.currentLocation.createQuestionDialogue(FireText(script,"question"),options,(_,answer) => pending = () => {
            if (!PlayingSolo || !script.Choices.TryGetValue(answer,out var role)) { ClearGathering(); return; }
            string name = SpeakerName(role);
            if (!script.Complete(calendar!,fireCast,ResidentId,Today,Game1.timeOfDay,Festival(Today),answer,name))
            {
                ClearGathering();
                return;
            }
            SpeakAtFire(script,role,answer+".reply");
            pending = () => {
                ClearGathering();
                Game1.showGlobalMessage(pack.Translation.Get("fire.trust",new { name }));
            };
        });
    }
}
