using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private sealed record Story(IContentPack Pack, StoryDefinition Data, StoryProgress Progress, string ResidentName, bool Migrated = false)
    {
        public string Text(string key) => Pack.Translation.Get(key,new { resident = ResidentName });
        public string Key => "story-" + Pack.Manifest.UniqueID.ToLowerInvariant();
        public string Letter(string kind) => Pack.Manifest.UniqueID + ".Mail." + kind;
    }

    private readonly List<Story> stories = new();
    private Guest[] AllGuests() => guests.Concat(stories.Select(s => s.Data.Appointment)).ToArray();

    private void ReadStories(Action backup)
    {
        foreach (var owner in Helper.ContentPacks.GetOwned().Where(p => p.HasFile("story.json"))
            .OrderBy(p => p.Manifest.UniqueID, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var data = owner.ReadJsonFile<StoryDefinition>("story.json") ?? throw new InvalidDataException("Missing story");
                data.Validate(owner.Manifest.UniqueID);
                var keys = new[] { "title","visitor","intro","route","offer","confirm","sent","notice",
                    "question","letterChoice","basketChoice","letterEnd","basketEnd" }.Concat(data.Letters());
                if (data.OutsideRoute != null)
                    keys = keys.Concat(new[] { "outside","outsideOffer","outsideConfirm","outsideSent","sealedOffer","escapeQuestion" });
                foreach (string key in keys)
                    if (!owner.Translation.Get(key).HasValue()) throw new InvalidDataException("Missing story text: "+key);
                var story = new Story(owner,data,new StoryProgress(),ResidentName);
                var saved = SavedRecord<StoryProgress>(story.Key,"Version","Stage");
                if (saved != null)
                {
                    bool migrated = SaveMigration.Upgrade(saved,data,backup);
                    story = story with { Progress = saved, Migrated = migrated };
                }
                stories.Add(story);
            }
            catch (Exception ex) when (migrationStatus != "backup-failed")
            {
                Monitor.Log($"Skipped {owner.Manifest.UniqueID}: {ex.Message}", LogLevel.Warn);
            }
        }
    }

    private void SaveProgress()
    {
        if (!PlayingSolo || state == null) return;
        ArchiveCampLetters(false);
        Helper.Data.WriteSaveData(SaveKey,state);
        foreach (var s in stories)
            if (s.Migrated || s.Progress.Stage != StoryStage.Available)
                Helper.Data.WriteSaveData(s.Key,s.Progress);
    }

    private void StoryMail(Story story, string kind, string? message = null)
        => SendArchivedLetter(story.Letter(kind),message ?? story.Text(kind));

    private void SendArchivedLetter(string key,string message)
    {
        var archive = state!.LetterArchive;
        archive.TryAdd(key,message);
        // Publish to the current mailbox as well as the archive used on subsequent loads.
        var mail = Game1.content.Load<Dictionary<string,string>>("Data/mail");
        mail[key] = archive[key];
        if (!Game1.player.mailReceived.Contains(key) && !Game1.player.mailbox.Contains(key))
            Game1.addMail(key);
    }

    private void AdvanceStories()
    {
        foreach (var s in stories)
        {
            s.Progress.Resume(s.Data,calendar!,Today);
            s.Progress.Advance(s.Data,state!,Today,kind => StoryMail(s,kind));
            if (s.Progress.Stage == StoryStage.Away) state!.Travel(Progress.Courier,s.Progress.Trip!.Due);
        }
    }

    private Story? AppointmentNow()
    {
        if (calendar?.On(Today) is not Guest guest || !calendar.Present(guest,Today)
            || !guest.Present(Game1.timeOfDay)) return null;
        return stories.FirstOrDefault(s => s.Data.Appointment == guest && s.Progress.Stage == StoryStage.Preparing);
    }

    private string StoryCosts(Story s) => string.Join("　",s.Data.Supplies.Select(c =>
        $"{ItemRegistry.GetDataOrErrorItem(c.ItemId).DisplayName} ×{c.Quantity}（{T("board.bag")} {Inventory().Where(i=>i.Id==c.ItemId).Sum(i=>i.Count)}）"));

    private string AppointmentLabel(Story s)
    {
        var guest = s.Data.Appointment;
        return calendar!.Date(guest) is int day && (day > Today || Game1.timeOfDay < guest.End)
            ? $"{DateLabel(day)}  {Hours(guest)}  {(TownDesk ? T("world.townBoard") : GuestPlace(day))}" : T("story.retry");
    }

    private BoardPage StoryPage() => new(T("board.today"),Schedule(Today),T("board.tomorrow"),Schedule(Today+1),
        T(TownDesk ? "world.townRules" : stories.Any(s => s.Progress.Stage is StoryStage.Available or StoryStage.Preparing)
            ? "story.rules" : "story.records"),stories.Select(StoryRow).ToArray());

    private BoardRow StoryRow(Story s)
    {
        var p = s.Progress;
        var item = ItemRegistry.GetDataOrErrorItem(s.Data.Supplies[0].ItemId);
        string route = p.UsedCrossing ? s.Text("outside")
            : p.Trip == null && s.Data.CanGoOutside(state!) ? T("world.twoRoutes") : s.Text("route");
        BoardRow Row(string detail,string hint,string status,string? button=null,Action? action=null) =>
            new(item.GetTexture(),item.GetSourceRect(),s.Text("title")+"　·　"+route,detail,hint,
                T(status),button == null ? null : T(button),action);
        switch (p.Stage)
        {
            case StoryStage.Available:
                bool open = calendar!.NextFree(Today,s.Data.Appointment) != null;
                return Row(s.Text("intro"),StoryCosts(s),open ? "board.available" : "board.pending",
                    open ? "story.accept" : null,open ? () => AcceptStory(s) : null);
            case StoryStage.Preparing:
                bool now = AppointmentNow() == s;
                return Row(AppointmentLabel(s),StoryCosts(s),now ? "story.here" : "story.reserved",
                    now && TownDesk ? "world.contact" : null,
                    now && TownDesk ? () => { Game1.exitActiveMenu(); TalkStory(s); } : null);
            case StoryStage.Away:
                return Row(DateLabel(p.Trip!.Due)+" "+T("trip.return"),T("story.mail"),"story.away");
            case StoryStage.AwaitingReply:
                bool read = Game1.player.mailReceived.Contains(s.Letter("personal"));
                return Row(T(read ? "story.choose" : "story.read"),s.Text("question"),"story.wait",
                    read ? "story.reply" : null, read ? () => ReplyStory(s) : null);
            default:
                bool letter = p.Reply == s.Data.LetterChoice;
                return Row(s.Text(letter ? "letterChoice" : "basketChoice"),
                    p.FollowupSent ? T("story.followed") : s.Text(letter ? "letterEnd" : "basketEnd"),"board.complete");
        }
    }

    private void AcceptStory(Story s)
    {
        if (!PlayingSolo || !s.Progress.Accept(s.Data,calendar!,Today)) return;
        var guest = s.Data.Appointment;
        int day = calendar!.Date(guest)!.Value;
        if (calendar.On(Today) != null || day > Today+1)
            StoryMail(s,"notice",s.Pack.Translation.Get("notice",new {
                resident = ResidentName, date = DateLabel(day), hours = Hours(guest), where = GuestPlace(day)
            }));
    }

    private void ReplyStory(Story s)
    {
        Game1.exitActiveMenu();
        SetExpression("post.reply");
        Game1.currentLocation.createQuestionDialogue(s.Text(s.Progress.Trip?.Result == "evacuated"
            ? "escapeQuestion" : "question"),new[] {
            new Response(s.Data.LetterChoice,s.Text("letterChoice")),
            new Response(s.Data.BasketChoice,s.Text("basketChoice")),
            new Response("Later",T("story.later"))
        },(_,choice) => pending = () => {
            if (!PlayingSolo || !s.Progress.Decide(s.Data,choice,Today,Game1.player.mailReceived.Contains(s.Letter("personal")))) return;
            Game1.drawObjectDialogue(s.Text(choice == s.Data.LetterChoice ? "letterEnd" : "basketEnd"));
        },visitor);
    }

    private void TalkStory(Story s)
    {
        SetExpression("post.offer");
        bool canCross = s.Data.CanGoOutside(state!);
        var choices = new List<Response> { new("Story",s.Text("route")) };
        if (canCross) choices.Add(new Response("Outside",s.Text("outside")));
        if (!TownDesk) choices.Add(new Response("Regular",T("story.regular")));
        choices.Add(new Response("Later",T("story.later")));
        string offer = canCross ? "outsideOffer" : s.Data.OutsideRoute != null
            && state!.Crossing == CrossingState.Sealed ? "sealedOffer" : "offer";
        Game1.currentLocation.createQuestionDialogue(s.Text(offer),choices.ToArray(),(_,answer) => pending = () => {
            if (answer == "Regular") { Offer(); return; }
            if (answer is not ("Story" or "Outside")) return;
            bool outside = answer == "Outside";
            if (outside && !s.Data.CanGoOutside(state!)) { TalkStory(s); return; }
            string cost = StoryCosts(s);
            if (s.Data.Supplies.Any(c => Inventory().Where(i => i.Id == c.ItemId).Sum(i => i.Count) < c.Quantity))
            {
                Game1.drawObjectDialogue(T("story.short")+"^"+cost);
                return;
            }
            SetExpression("post.confirm");
            Ask(s.Text(outside ? "outsideConfirm" : "confirm")+"^"+cost,"story.depart","story.later",yes => {
                if (!yes || !PlayingSolo) return;
                if (outside && !s.Data.CanGoOutside(state!)) { TalkStory(s); return; }
                if (s.Progress.Depart(s.Data,calendar!,Today,Game1.timeOfDay,Inventory(),RemoveStock,outside))
                {
                    RemoveCourier();
                    SyncPeople();
                    Game1.playSound("Ship");
                    Game1.drawObjectDialogue(s.Text(outside ? "outsideSent" : "sent"));
                }
                else Game1.drawObjectDialogue(T("story.short"));
            });
        },visitor);
    }

    private Point BasketTile => new(board.Right,board.Bottom-1);
    private IEnumerable<Story> Baskets() => stories.Where(s => s.Progress.HasBasket(s.Data,Today));

    private void DrawBasket(SpriteBatch batch)
    {
        if (!Baskets().Any()) return;
        var pos = Game1.GlobalToLocal(Game1.viewport,BasketTile.ToVector2()*64);
        var dark = new Color(95,46,29);
        var honey = new Color(229,152,64);
        void Bar(int x,int y,int w,int h,Color color) =>
            batch.Draw(Game1.staminaRect,new Rectangle((int)pos.X+x*4,(int)pos.Y+y*4,w*4,h*4),color);
        Bar(2,14,12,2,Color.Black*.3f);
        Bar(4,3,8,2,dark); Bar(3,4,2,5,dark); Bar(11,4,2,5,dark);
        Bar(6,5,4,5,new Color(245,226,139)); Bar(8,6,3,4,Color.ForestGreen);
        Bar(1,8,14,3,dark); Bar(2,10,12,5,dark); Bar(2,9,12,1,honey);
        for (int x=3;x<13;x+=2) Bar(x,11,1,3,honey);
        Bar(3,12,10,1,new Color(185,103,43));
        if (Context.IsPlayerFree && Near(BasketTile,1))
            DrawLabel(batch,pos+new Vector2(32,0),T("story.basket"));
    }

    private void CollectBasket()
    {
        var s = Baskets().FirstOrDefault(s => s.Progress.GiftYear != Today/112);
        if (s == null) { Game1.drawObjectDialogue(T("story.empty")); return; }
        var item = ItemRegistry.Create(s.Data.Gift.ItemId,s.Data.Gift.Quantity);
        bool got = s.Progress.Collect(s.Data,Today,_ =>
            Game1.player.couldInventoryAcceptThisItem(item) && Game1.player.addItemToInventoryBool(item));
        Game1.drawObjectDialogue(got ? pack.Translation.Get("story.gift",new {
            item = item.DisplayName, count = s.Data.Gift.Quantity
        }).ToString() : T("story.full"));
    }
}
