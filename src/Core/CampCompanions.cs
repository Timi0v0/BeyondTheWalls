using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private sealed record Companion(Guest Data, IContentPack Owner, Dictionary<int,Texture2D> Faces, Point Tile)
    {
        public NPC? Actor { get; set; }
        public string Text(string part) => Owner.Translation.Get($"guest.{Data.Id}.{part}");
        public Texture2D Face(string key) => Faces[Data.Expressions.GetValueOrDefault(key)];
    }

    private readonly Dictionary<string,Companion> companions = new();
    private readonly Dictionary<Gathering,IContentPack> sceneOwners = new();
    private Guest[] fireCast = Array.Empty<Guest>();

    private void LoadCompanions()
    {
        fireCast = guests;
        foreach (var owner in Helper.ContentPacks.GetOwned().Where(p => p.HasFile("companions.json"))
            .OrderBy(p => p.Manifest.UniqueID,StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var group = owner.ReadJsonFile<CompanionPack>("companions.json") ?? throw new InvalidDataException("No companions.");
                if (group.Host != null && !group.Host.Equals(ResidentId,StringComparison.OrdinalIgnoreCase))
                {
                    Monitor.Log($"Skipping {owner.Manifest.UniqueID}, requires host {group.Host}.",LogLevel.Info);
                    continue;
                }
                group.Validate(owner.Manifest.UniqueID,fireCast,gatherings,jobs,key => {
                    var value = owner.Translation.Get(key);
                    return value.HasValue() && !string.IsNullOrWhiteSpace(value);
                });
                if (group.Scenes.Any(s => s.RequiresEpisode != null && s.RequiresEpisode != episode?.Id))
                    throw new InvalidDataException("Missing resident episode for campfire event.");
                if (companions.Count+group.Members.Length > CompanionPack.Positions.Length)
                    throw new InvalidDataException("No free companion slots.");
                // Validate the entire pack before registering any actors, text, or scenes.
                var loaded = new List<Companion>();
                foreach (var g in group.Members)
                {
                    var sheet = owner.ModContent.Load<Texture2D>($"assets/{g.Sprite}.png");
                    var faces = new Dictionary<int,Texture2D>();
                    foreach (int index in g.Expressions.Values.Append(0).Distinct())
                    {
                        string suffix = index == 0 ? "portrait" : $"{index:D2}";
                        var face = owner.ModContent.Load<Texture2D>($"assets/{g.Sprite}-{suffix}.png");
                        new ResidentSchedule().Validate(sheet.Width,sheet.Height,face.Width,face.Height);
                        faces.Add(index,face);
                    }
                    int x = CompanionPack.Positions[companions.Count+loaded.Count];
                    loaded.Add(new Companion(g,owner,faces,new Point(x,13)));
                }
                foreach (var member in loaded) companions.Add(member.Data.Id,member);
                foreach (var script in group.Scenes) sceneOwners.Add(script,owner);
                fireCast = fireCast.Concat(group.Members).ToArray();
                gatherings = gatherings.Concat(group.Scenes).ToArray();
                Monitor.Log($"Camp companions: {string.Join(", ",loaded.Select(c=>c.Text("name")))}",LogLevel.Info);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Skipped companion pack {owner.Manifest.UniqueID}: {ex.Message}",LogLevel.Warn);
            }
        }
    }

    private NPC SpawnGuest(Guest guest, Point tile)
    {
        if (people.GetValueOrDefault(guest.Id)?.Actor is NPC existing)
        {
            existing.Position=tile.ToVector2()*64;
            existing.IsInvisible=false;
            return existing;
        }
        var member = companions.GetValueOrDefault(guest.Id);
        var path = (member?.Owner ?? pack).ModContent.GetInternalAssetName($"assets/{guest.Sprite}.png").BaseName;
        var actor = new NPC(new AnimatedSprite(path,0,16,32),tile.ToVector2()*64,2,"Timi0v0_BTW_Guest_"+guest.Id) {
            displayName = member?.Text("name") ?? NameOf(guest), AllowDynamicAppearance = false,
            currentLocation = Game1.currentLocation, farmerPassesThrough = true
        };
        if (member != null) actor.Portrait = member.Faces[0];
        Game1.currentLocation.characters.Add(actor);
        return actor;
    }

    private void RemoveCompanions()
    {
        foreach (var member in companions.Values)
        {
            if (member.Actor is NPC actor && !Native(actor)) actor.currentLocation?.characters.Remove(actor);
            member.Actor = null;
        }
    }

    private void SyncCompanions()
    {
        SyncPeople();
        if (companions.Count == 0 || !PlayingSolo || Game1.currentLocation?.Name != Camp || gatheringActors.Count > 0) return;
        bool open = state!.HasMet(ResidentId) && !Festival(Today);
        foreach (var member in companions.Values)
        {
            var g = member.Data;
            if (open && g.Unlocked(state!) && calendar!.Present(g,Today) && g.Present(Game1.timeOfDay))
                member.Actor ??= SpawnGuest(g,member.Tile);
            else if (member.Actor is NPC actor)
            {
                if (!Native(actor)) actor.currentLocation?.characters.Remove(actor);
                member.Actor = null;
            }
        }
    }

    private void TalkCompanion(Companion member)
    {
        var actor = member.Actor!;
        string key = CompanionPack.Greeting(state!,member.Data.Id,Game1.currentLocation.IsRainingHere());
        state!.MeetResident("guest."+member.Data.Id,Today);
        FaceFarmer(actor);
        actor.Portrait = member.Face($"guest.{member.Data.Id}.{key}");
        Game1.DrawDialogue(new Dialogue(actor,null,member.Text(key)));
        pending = () => { actor.faceDirection(2); actor.Sprite.CurrentFrame = 0; };
    }
}
