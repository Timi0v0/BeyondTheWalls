using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private IContentPack? resident;
    private ResidentSchedule schedule = new();
    private readonly ResidentMotion motion = new();
    private int chatIndex;
    private static string PortraitFile(int index) => index == 0 ? "portrait" : $"Faces/{index:D2}";
    private IContentPack ResidentPack => resident ?? pack;
    private string ResidentId => resident?.Manifest.UniqueID.ToLowerInvariant() ?? Progress.Courier;
    private string ResidentName => ResidentPack.Translation.Get("name");
    private string NpcName => resident == null ? "Timi0v0_BTW_Courier" : "Timi0v0_BTW_Resident_" + ResidentId;
    private Dictionary<string,Texture2D> residentTextures = new();
    private Texture2D ResidentTexture(string key)
    {
        if (!residentTextures.TryGetValue(key,out var texture) || texture.IsDisposed)
            residentTextures[key] = texture = ResidentPack.ModContent.Load<Texture2D>($"assets/{key}.png");
        return texture;
    }

    private void LoadResident()
    {
        var candidates = Helper.ContentPacks.GetOwned().Where(p => p != pack && p.HasFile("resident.json")).ToArray();
        if (candidates.Length == 0) return;
        if (candidates.Length > 1)
        {
            Monitor.Log("Only one resident pack can use the courier slot. Using the base visitor.",LogLevel.Warn);
            return;
        }
        var owner = candidates[0];
        try
        {
            var data = owner.ReadJsonFile<ResidentSchedule>("resident.json") ?? throw new InvalidDataException("Empty schedule.");
            foreach (string key in new[] { "name","intro","story","again","rain","evening" })
            {
                var text = owner.Translation.Get(key);
                if (!text.HasValue() || string.IsNullOrWhiteSpace(text))
                    throw new InvalidDataException("Missing resident text: " + key);
            }
            var sprite = owner.ModContent.Load<Texture2D>("assets/visitor.png");
            var portrait = owner.ModContent.Load<Texture2D>("assets/portrait.png");
            data.Validate(sprite.Width,sprite.Height,portrait.Width,portrait.Height);
            var textures = new Dictionary<string,Texture2D> { ["visitor"] = sprite, ["portrait"] = portrait };
            for (int index = 1; index < data.PortraitCount; index++)
            {
                var face = owner.ModContent.Load<Texture2D>($"assets/{PortraitFile(index)}.png");
                data.Validate(sprite.Width,sprite.Height,face.Width,face.Height);
                textures[PortraitFile(index)] = face;
            }
            foreach (string key in data.Chatter)
                if (!owner.Translation.Get(key).HasValue())
                    throw new InvalidDataException("Missing conversation: " + key);
            residentTextures = textures;
            schedule = data;
            resident = owner;
            Monitor.Log($"Camp resident: {ResidentId} ({ResidentName})",LogLevel.Info);
        }
        catch (Exception ex)
        {
            Monitor.Log($"Skipped {owner.Manifest.UniqueID}: {ex.Message} Using the base visitor.",LogLevel.Warn);
        }
    }

    private IContentPack Speaker(string key) =>
        resident != null && resident.Translation.Get(key).HasValue() ? resident : pack;

    private void SetExpression(string key)
    {
        if (visitor != null && schedule.PortraitCount > 1)
            visitor.Portrait = ResidentTexture(PortraitFile(schedule.Expression(key)));
    }

    private void Say(string key, string? message = null)
    {
        SetExpression(key);
        Game1.DrawDialogue(new Dialogue(visitor,null,message ?? T(key)));
    }

    private void ExplainJob(Supply job)
    {
        string text = TestMode?T("test.job"):JobText(job,"need");
        if (schedule.PortraitCount > 1) Say(job.Id+".need",text);
        else Game1.drawObjectDialogue(text);
    }

    private IEnumerable<KeyValuePair<string,string>> CampLetters(bool legacy)
    {
        string name = legacy ? pack.Translation.Get("name").ToString() : ResidentName;
        string Letter(string key) => (legacy ? pack : Speaker(key)).Translation.Get(key,new { resident = name });
        yield return new(Welcome,Letter("welcome"));
        yield return new(Opening,Letter("build.letter"));
        foreach (var job in jobs) yield return new(job.Letter,Letter(job.Id+".letter"));
        foreach (var route in routes)
            yield return new(route.Letter,pack.Translation.Get($"trip.{route.Id}.letter",
                new { resident = name, reward = route.Reward.ItemId, count = route.Reward.Quantity }));
    }

    // Pre-0.3.3 camp letters were all sent by the base visitor. Never re-sign old mail.
    private void ArchiveCampLetters(bool legacy)
    {
        var player = Game1.player;
        foreach (var (id,text) in CampLetters(legacy))
            if (player.mailReceived.Contains(id) || player.mailbox.Contains(id) || player.mailForTomorrow.Contains(id))
                state!.LetterArchive.TryAdd(id,text);
    }

    private static void FaceFarmer(NPC actor)
    {
        var delta = Game1.player.TilePoint - actor.TilePoint;
        int direction = Math.Abs(delta.X) > Math.Abs(delta.Y) ? (delta.X > 0 ? 1 : 3) : (delta.Y < 0 ? 0 : 2);
        actor.faceDirection(direction);
        actor.Sprite.CurrentFrame = direction switch { 0 => 8, 1 => 4, 3 => 12, _ => 0 };
    }
}
