using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.Mods;
using System.Xml.Linq;

namespace BeyondTheWalls;

public sealed partial class ModEntry : Mod
{
    internal const string Camp = Frontier.Camp;
    private const string Welcome = "Timi0v0.BTW.Trail";
    private const string SaveKey = "progress";
    private static readonly Point Steps = new(Frontier.Stairs.X,Frontier.Stairs.Y+1);
    private IContentPack pack = null!;
    private Supply[] jobs = Array.Empty<Supply>();
    private Progress? state;
    private NPC? visitor;
    private Texture2D stepsArt = null!, mouthArt = null!;
    private Action? pending;
    private bool writable;
    private bool readAttempted;
    private string migrationStatus = "current";
    private bool PlayingSolo => writable && Context.IsMainPlayer && !Context.IsMultiplayer;

    public override void Entry(IModHelper helper)
    {
        var content = Helper.ContentPacks.GetOwned().FirstOrDefault(p => p.Manifest.UniqueID == ModManifest.UniqueID + ".Base");
        if (content == null)
        {
            Monitor.Log("Install BeyondTheWalls.Base beside BeyondTheWalls. No save changes made.", LogLevel.Error);
            return;
        }
        pack = content;
        ConfigureTesting();
        jobs = pack.ReadJsonFile<Supply[]>("requests.json") ?? Array.Empty<Supply>();
        Supply.Validate(jobs);
        routes = pack.ReadJsonFile<Route[]>("routes.json") ?? Array.Empty<Route>();
        Route.Validate(routes, jobs);
        guests = pack.ReadJsonFile<Guest[]>("guests.json") ?? Array.Empty<Guest>();
        Guest.Validate(guests);
        LoadGatherings();
        try
        {
            var map = XDocument.Load(Path.Combine(pack.DirectoryPath, "assets", "camp.tmx"));
            var images = map.Descendants("tileset").Select(s => (string?)s.Element("image")?.Attribute("source"));
            foreach (var file in images.Concat(guests.Select(g => g.Sprite+".png"))
                .Concat(new[] { "visitor.png", "portrait.png", "MountainSteps.png" }))
                if (string.IsNullOrEmpty(file) || !pack.HasFile("assets/" + file))
                    throw new InvalidDataException($"Missing camp image: {file}");
            kitchen = pack.ReadJsonFile<KitchenPlan>("kitchen.json") ?? throw new InvalidDataException("Missing kitchen plan");
            kitchen.Validate(jobs);
            ReadLayout(map);
        }
        catch (Exception ex)
        {
            Monitor.Log($"Cannot load camp layout: {ex.Message}. Reinstall the base pack.", LogLevel.Error);
            return;
        }
        var events = Helper.Events;
        PrepareFrontier();
        PrepareTraining();
        events.GameLoop.GameLaunched += (_, _) => {
            stepsArt = Texture("MountainSteps");
            LoadResident();
            LoadOpening();
            LoadEpisode();
            LoadCompanions();
            LoadPeople();
            LoadShelves();
            LoadTables();
            LoadSeaside();
            LoadAtlas();
            LoadTrailArt();
        };
        events.Content.AssetRequested += LoadData;
        events.Content.AssetRequested += PeopleAssets;
        events.GameLoop.SaveLoaded += (_, _) => Read();
        events.GameLoop.DayStarted += (_, _) => DayStarted();
        events.GameLoop.TimeChanged += (_, _) => { SyncGuest(); SyncCompanions(); };
        events.GameLoop.DayEnding += (_, _) => { EndTraining(); RemoveVisitor(); };
        events.GameLoop.Saving += (_, _) => { EndPeople(); SaveProgress(); };
        events.GameLoop.ReturnedToTitle += (_, _) => {
            EndTraining();
            ClearEntrance();
            ResetGuide();
            EndPeople();
            Helper.GameContent.InvalidateCache(EggDay);
            RemoveVisitor();
            landslide = false;
            stories.Clear();
            state = null;
            calendar = null;
            writable = false;
            readAttempted = false;
            Helper.GameContent.InvalidateCache("Data/mail");
        };
        events.GameLoop.UpdateTicked += (_, _) => Tick();
        events.GameLoop.UpdateTicked += RefreshGuide;
        events.Display.RenderedHud += DrawGuide;
        events.Display.RenderedActiveMenu += DrawGuideMap;
        events.Display.MenuChanged += (_, _) => guideDirty=true;
        events.Player.InventoryChanged += (_, _) => guideDirty=true;
        events.GameLoop.TimeChanged += (_, _) => guideDirty=true;
        events.Player.Warped += Warped;
        events.Player.Warped += (_, _) => guideDirty=true;
        events.Display.RenderingStep += DrawFrontier;
        events.Display.RenderingStep += LiftFarmer;
        events.Display.RenderedStep += RestoreFarmer;
        events.Display.RenderedHud += DrawTrainingHud;
        events.Input.ButtonReleased += (_,e) => ReleaseTrainingButton(e.Button);
        events.Display.RenderedWorld += Draw;
        events.Input.ButtonPressed += Press;
        Helper.ConsoleCommands.Add("btw_status", "Show saved camp and request progress.", (_, _) =>
            Monitor.Log(!writable || state == null ? "No writable farm loaded" : $"v{state.Version} migration={migrationStatus} writable={writable} story.camp_established={state.CampEstablished} resident={ResidentId} met={state.HasMet(ResidentId)} "
                + string.Join(", ", jobs.Select(j => $"{j.Id}={state.Status(j)}")) + " " + TripSummary()
                + " " + BuildSummary() + " " + WorldSummary() + " " + CourierSummary()
                + $" testMode={TestMode} trail={Frontier.Status(state,TrailReady,"birch")} visits={string.Join(",",state.TrailVisits.Keys)} clues={state.TrailInspections.Count}"
                + string.Concat(stories.Select(s => $" {s.Key}={s.Progress.Stage}"))
                + string.Concat(state.Episodes.Select(e => $" {e.Key}={e.Value.Choice}@{e.Value.Day}"))
                + string.Concat(state.Memories.Where(m=>m.Value.Sea!=null).Select(m=>
                    $" {m.Key}.sea={m.Value.Sea!.Trip?.Choice??"later"}@{m.Value.Sea.Trip?.Day??m.Value.Sea.Deferred}"))
                + string.Concat(state.Memories.Where(m=>m.Value.ShelfDay!=null).Select(m=>$" {m.Key}.shelf@{m.Value.ShelfDay}"))
                + string.Concat(state.Memories.Where(m=>m.Value.Parcel!=null).Select(m=>$" {m.Key}.parcel={m.Value.Parcel!.Choice}@{m.Value.Parcel.Day}"))
                + string.Concat(state.Memories.Where(m=>m.Value.Dinner!=null).Select(m =>
                    $" {m.Key}.dinner={m.Value.Dinner!.Food}/{m.Value.Dinner.Introduction}@{m.Value.Dinner.Day}"))
                + string.Concat(state.Memories.Select(m => $" {m.Key}={m.Value.Choice}@{m.Value.Day}:{m.Value.Trusted}")), LogLevel.Info));
        Helper.ConsoleCommands.Add("btw_return", "Return from camp or the mountain trail.", (_, _) => {
            if (Context.IsPlayerFree && (Game1.currentLocation.Name is Camp or TrainingFlight.Location || Frontier.Find(Game1.currentLocation.Name)!=null)) Return();
        });
        Monitor.Log($"Mountain Camp ready. Requests: {jobs.Length}", LogLevel.Info);
    }

    private string T(string key) => Speaker(key).Translation.Get(key,new { resident = ResidentName });
    private Texture2D Texture(string key) => pack.ModContent.Load<Texture2D>($"assets/{key}.png");
    private string JobText(Supply job, string part) =>
        Speaker($"{job.Id}.{part}").Translation.Get($"{job.Id}.{part}", new { resident = ResidentName, count = job.Quantity, item = ItemRegistry.GetDataOrErrorItem(job.ItemId).DisplayName });

    private void LoadData(object? sender, AssetRequestedEventArgs e)
    {
        if (e.NameWithoutLocale.IsEquivalentTo("Data/Locations"))
            e.Edit(asset => asset.AsDictionary<string, LocationData>().Data[Camp] = new LocationData {
                DisplayName = T("camp"),
                ExcludeFromNpcPathfinding = true,
                CanHaveGreenRainSpawns = false,
                CreateOnLoad = new CreateLocationData { MapPath = pack.ModContent.GetInternalAssetName("assets/camp.tmx").BaseName }
            });
        if (e.NameWithoutLocale.IsEquivalentTo("Data/Locations") && trailInstalled)
            e.Edit(asset => RegisterTrail(asset.AsDictionary<string, LocationData>().Data));
        if (e.NameWithoutLocale.IsEquivalentTo("Data/Locations") && trainingReady)
            e.Edit(asset => asset.AsDictionary<string, LocationData>().Data[TrainingFlight.Location]=new LocationData {
                DisplayName=T("flight.name"), ExcludeFromNpcPathfinding=true, CanHaveGreenRainSpawns=false,
                CreateOnLoad=new CreateLocationData { MapPath=pack.ModContent.GetInternalAssetName("assets/Training.tmx").BaseName }
            });
        if (e.NameWithoutLocale.IsEquivalentTo("Data/mail"))
            e.Edit(asset => {
                var mail = asset.AsDictionary<string, string>().Data;
                foreach (var story in stories)
                    foreach (string kind in story.Data.Letters())
                        mail[story.Letter(kind)] = story.Text(kind);
                foreach (var (id,text) in CampLetters(false)) mail[id] = text;
                if (state?.LetterArchive != null)
                    foreach (var pair in state.LetterArchive) mail[pair.Key] = pair.Value;
            });
    }

    private TModel? SavedRecord<TModel>(string key, params string[] required) where TModel : class
    {
        // Check the envelope first: model initializers must not turn truncated saves into new farms.
        var raw = Helper.Data.ReadSaveData<Dictionary<string,object>>(key);
        if (raw == null) return null;
        SaveMigration.RequireFields(raw.Where(pair => pair.Value != null).Select(pair => pair.Key),required);
        var model = Helper.Data.ReadSaveData<TModel>(key) ?? throw new InvalidDataException($"Empty record {key}.");
        if (model is Progress { Version: Progress.CurrentVersion })
            SaveMigration.RequireFields(raw.Keys,"Expeditions","Visits","LetterArchive","KitchenDonations",
                "KitchenOpens","LastSoup","Crossing","ReopensOn","ClosureDays","AwayUntil");
        if (model is StoryProgress { Version: StoryProgress.CurrentVersion })
            SaveMigration.RequireFields(raw.Keys,"Trip","UsedCrossing","Reply","Decided","FollowupSent","GiftYear");
        return model;
    }

    private void Read()
    {
        stories.Clear();
        chatIndex = 0;
        state = null;
        calendar = null;
        writable = false;
        migrationStatus = "current";
        if (!Context.IsMainPlayer || Context.IsMultiplayer) return;
        readAttempted = true;
        try
        {
            void Backup()
            {
                if (migrationStatus == "backed-up") return;
                migrationStatus = "backup-failed";
                string path = FarmBackup.Create(Constants.CurrentSavePath);
                migrationStatus = "backed-up";
                Monitor.Log($"升级前的农场备份已校验。{path}",LogLevel.Info);
            }
            var loaded = SavedRecord<Progress>(SaveKey,"Version","CampEstablished","Requests") ?? new Progress();
            SaveMigration.Upgrade(loaded,Backup);
            ReadStories(Backup);
            state = loaded;
            if (resident != null) ArchiveCampLetters(true);
            calendar = new VisitCalendar(state, AllGuests(), Festival);
            Helper.GameContent.InvalidateCache("Data/mail");
            writable = true;
            if (migrationStatus == "backed-up")
                Monitor.Log("存档兼容检查通过。下次正常保存时写入新版进度。",LogLevel.Info);
        }
        catch (Exception ex)
        {
            writable = false;
            Monitor.Log($"Cannot read camp data: {ex.Message}", LogLevel.Error);
        }
        if (!writable) Monitor.Log("未能安全加载营地进度，本模组已停止写入。请先退出到标题画面，检查版本和备份。", LogLevel.Warn);
    }

    private void DayStarted()
    {
        if (!readAttempted && Context.IsMainPlayer && !Context.IsMultiplayer) Read();
        if (!PlayingSolo || state == null) return;
        state.BeginWorldDay(Today);
        calendar!.BeginDay(Today);
        bool Arrived(string id) => Game1.player.mailbox.Contains(id) || Game1.player.mailReceived.Contains(id);
        if (Upgraded && !Arrived(Opening)) Game1.addMail(Opening);
        foreach (var job in jobs) state.Reconcile(job, Arrived(job.Letter));
        SendTrailLetter();
        state.Settle(Today, routes, Arrived, id => Game1.addMail(id));
        AdvanceStories();
        TableLetters();
        Delivery.SendDue(state,Today,SendArchivedLetter);
        SyncPeople();
        Helper.GameContent.InvalidateCache(EggDay);
        seaPrompted=false;
        shelfReminder = shelfArt.Keys.Any(s=>ShelfStatus(s)==GatheringStatus.Ready);
    }

    private void RemoveVisitor()
    {
        RemoveSeaVisitor();
        pending = null;
        episodeDismissed = false;
        ClearGathering(false);
        RemoveCompanions();
        RemoveGuest();
        RemoveCourier();
    }

    private void RemoveCourier()
    {
        if (visitor != null && !Native(visitor)) visitor.currentLocation?.characters.Remove(visitor);
        visitor = null;
    }

    private int TargetX() => schedule.Position(Game1.timeOfDay,Game1.currentLocation.IsRainingHere(),
        AppointmentNow() != null ? GuestTile.X : null);

    private void Warped(object? sender, WarpedEventArgs e)
    {
        if (!e.IsLocalPlayer) return;
        EndTraining();
        ClearEntrance();
        RemoveVisitor();
        if (PlayingSolo) OpenEntrance(e.NewLocation);
        if (e.NewLocation.Name==TrainingFlight.Location)
        {
            if (!PlayingSolo || !trainingReady) pending=Return;
            else BeginTraining();
            return;
        }
        if (ArriveOnTrail(e.NewLocation)) return;
        if (PlayingSolo && TownDesk) Game1.showGlobalMessage(T("world.townEntry"));
        if (PlayingSolo && e.NewLocation.Name=="Saloon") pending = PickUpDinner;
        if (PlayingSolo && e.OldLocation?.Name=="FarmHouse" && e.NewLocation.Name=="Farm")
            pending = GreetAtDoor;
        if (e.NewLocation.Name != Camp) return;
        if (!PlayingSolo) { pending = Return; return; }
        try
        {
            ApplyLayout(e.NewLocation);
            SyncPeople();
            if (visitor!=null) motion.Begin(ResidentGesture.Wave);
            if (visitor==null && people.GetValueOrDefault(ResidentId)?.Actor==null && state!.Present(Progress.Courier,Today))
            {
                var sprite = new AnimatedSprite(ResidentPack.ModContent.GetInternalAssetName("assets/visitor.png").BaseName,
                    0, schedule.FrameWidth, schedule.FrameHeight);
                visitor = new NPC(sprite, new Vector2(TargetX(), 12) * 64, 2, NpcName) {
                    AllowDynamicAppearance = false, Portrait = ResidentTexture("portrait"), displayName = ResidentName, currentLocation = e.NewLocation,
                    farmerPassesThrough = true
                };
                if (schedule.HighResolution)
                {
                    // NPC drawing multiplies Scale by four. Keep movement and interaction on the original tile.
                    visitor.forceOneTileWide.Value = true;
                    visitor.Scale = 0.25f;
                    visitor.breather.Value = false;
                }
                e.NewLocation.characters.Add(visitor);
                if (AwaitingRescue) visitor.Sprite.CurrentFrame = 27;
                else motion.Begin(ResidentGesture.Wave);
            }
            SyncGuest();
            SyncCompanions();
            Game1.showGlobalMessage(T("arrive"));
        }
        catch (Exception ex)
        {
            Monitor.Log($"Camp unavailable: {ex.Message}", LogLevel.Error);
            pending = Return;
        }
    }

    private void UpdateBoard(GameLocation location)
    {
        // Both frames occupy the same solid cells. Set absolute indices on each visit.
        var job = state!.Next(jobs);
        bool posted = job != null && state.Status(job) is Stage.Available or Stage.Accepted;
        posted |= DeliveryScene()!=null;
        var layer = location.Map.GetLayer("Buildings");
        for (int y = 0; y < board.Height; y++)
            for (int x = 0; x < board.Width; x++)
                layer.Tiles[board.X+x, board.Y+y].TileIndex =
                    y * board.Width * 2 + x + (posted ? board.Width : 0);
    }

    private bool AtBoard() => Game1.player.TilePoint.Y == board.Bottom
        && board.Contains(Game1.player.TilePoint.X, board.Bottom - 1);

    private void Tick()
    {
        if (flight!=null) { UpdateTraining(); return; }
        if (!Context.IsPlayerFree) return;
        RemoveSeaVisitor();
        if (pending != null)
        {
            var run = pending;
            pending = null;
            run();
            return;
        }
        if (PlayingSolo && (WalkToTraining() || WalkTrail())) return;
        if (landslide && PlayingSolo && !Game1.eventUp)
        {
            landslide = false;
            Game1.playSound("thunder");
            Game1.showGlobalMessage(TrailText("rumble"));
        }
        if (gatheringActors.Count > 0) ClearGathering();
        if (shelfReminder && HomeShelf() is Gathering shelf)
        {
            shelfReminder=false;
            Game1.showGlobalMessage(ShelfText(shelf,"reminder"));
        }
        if (visitor == null || Game1.currentLocation.Name != Camp) return;
        float dx = TargetX() * 64 - visitor.Position.X;
        if (dx == 0)
        {
            if (schedule.ExtraActions)
            {
                if (visitor.FacingDirection != 2) visitor.faceDirection(2);
                visitor.Sprite.CurrentFrame = AwaitingRescue ? 27 : motion.Advance();
            }
            return;
        }
        motion.Begin(ResidentGesture.Rest);
        visitor.Position += new Vector2(Math.Clamp(dx, -2, 2), 0);
        visitor.faceDirection(Math.Abs(dx) <= 2 ? 2 : dx > 0 ? 1 : 3);
        visitor.Sprite.CurrentFrame = Math.Abs(dx) <= 2 ? 0 : (dx > 0 ? 4 : 12) + (int)(Game1.ticks / 10 % 4);
    }

    private static bool Near(Point target, int distance) =>
        Math.Abs(Game1.player.TilePoint.X - target.X) <= distance && Math.Abs(Game1.player.TilePoint.Y - target.Y) <= distance;

    private static void DrawLabel(SpriteBatch batch, Vector2 position, string label)
    {
        var size = Game1.smallFont.MeasureString(label);
        int x = (int)(position.X - size.X / 2);
        int y = (int)(position.Y - size.Y - 12);
        var box = new Rectangle(x - 12, y - 6, (int)size.X + 24, (int)size.Y + 12);
        batch.Draw(Game1.staminaRect, box, new Color(65, 36, 33) * 0.92f);
        batch.DrawString(Game1.smallFont, label, new Vector2(x, y), new Color(255, 237, 176));
    }

    private void Draw(object? sender, RenderedWorldEventArgs e)
    {
        if (!Context.IsWorldReady || Game1.eventUp || !PlayingSolo) return;
        if (flight!=null) { DrawFlight(e.SpriteBatch); return; }
        if (Game1.currentLocation.Name==Camp && trainingReady) DrawTrainingGate(e.SpriteBatch);
        if (Game1.currentLocation.Name == Camp) DrawBasket(e.SpriteBatch);
        DrawTrailPrompt(e.SpriteBatch);
        if (Game1.currentLocation.Name == Camp && Context.IsPlayerFree && AtFire() && FirePrompt() is string label)
        {
            DrawLabel(e.SpriteBatch, Game1.GlobalToLocal(Game1.viewport, new Vector2(18.5f*64,14*64)), label);
        }
        else if (Game1.currentLocation.Name == Camp && Context.IsPlayerFree && AtKitchen() && Game1.player.FacingDirection == 0)
        {
            var p = Game1.GlobalToLocal(Game1.viewport, new Vector2(kitchenSite.Center.X*64,kitchenSite.Top*64));
            DrawLabel(e.SpriteBatch,p,T("build.action"));
        }
        else if (Game1.currentLocation.Name == Camp && Context.IsPlayerFree && AtBoard()
            && Game1.player.FacingDirection == 0)
        {
            var p = Game1.GlobalToLocal(Game1.viewport, new Vector2(board.Center.X * 64, board.Top * 64));
            DrawLabel(e.SpriteBatch, p, T("board"));
        }
        DrawTarget(e.SpriteBatch);
    }

    private void Press(object? sender, ButtonPressedEventArgs e)
    {
        if (!Context.IsPlayerFree || !PlayingSolo || state == null || pending != null) return;
        if (flight!=null && (TrainingPanelClick(e) || TrainingButton(e.Button,e.Cursor.AbsolutePixels)))
        {
            Helper.Input.Suppress(e.Button);
            return;
        }
        if (GuideClick(e)) return;
        if (e.Button == SButton.F8)
        {
            Helper.Input.Suppress(e.Button);
            if (Helper.Input.IsDown(SButton.LeftShift) || Helper.Input.IsDown(SButton.RightShift)) { OpenGuide(); return; }
            if (TownDesk) { OpenBoard(true); return; }
            if (AtMemoryFlag()) { InviteOpening(true); return; }
            if (SaloonTable() is Gathering table) { OfferTable(table); return; }
            if (Bakery() is Gathering kitchen) { OfferBake(kitchen); return; }
            if (HomeSea() is Gathering sea) { InviteSea(sea); return; }
            if (HomeShelf() is Gathering shelf) OfferShelf(shelf);
            else OpenGuide();
            return;
        }
        if (!e.Button.IsActionButton()) return;
        if (TrailAction()) { Helper.Input.Suppress(e.Button); return; }
        bool Targets(Point tile) => Near(tile, 2) && (Near(tile, 1) || e.Cursor.Tile.ToPoint() == tile);
        if (Game1.currentLocation.Name!=Camp && !Game1.eventUp && TryVisitTalk(e)) return;
        if (Game1.currentLocation.Name == Camp)
        {
            if (AtFire() && FirePrompt() != null)
            {
                Helper.Input.Suppress(e.Button);
                OpenFire();
            }
            else if (AtKitchen() && (Game1.player.FacingDirection == 0 || kitchenSite.Contains(e.Cursor.Tile.ToPoint())))
            {
                Helper.Input.Suppress(e.Button);
                ServeSoup();
            }
            else if (Targets(BasketTile) && Baskets().Any() && (Game1.player.TilePoint.X >= board.Right || e.Cursor.Tile.ToPoint() == BasketTile))
            {
                Helper.Input.Suppress(e.Button);
                CollectBasket();
            }
            else if (AtBoard() && (Game1.player.FacingDirection == 0 || board.Contains(e.Cursor.Tile.ToPoint())))
            {
                Helper.Input.Suppress(e.Button);
                OpenBoard();
            }
            else if (companions.Values.FirstOrDefault(c => c.Actor != null && Targets(c.Tile)
                && (c.Tile == Game1.player.GetGrabTile().ToPoint() || c.Tile == e.Cursor.Tile.ToPoint()
                    || (visitor == null || !Targets(visitor.TilePoint)) && (guestNpc == null || !Targets(guestNpc.TilePoint)))) is Companion member)
            {
                Helper.Input.Suppress(e.Button);
                SocialAction(member.Actor!,()=>TalkCompanion(member));
            }
            else if (guestNpc != null && Targets(guestNpc.TilePoint))
            {
                Helper.Input.Suppress(e.Button);
                if (state.CampEstablished) state.MeetResident("guest." + present!.Id,Today);
                Game1.drawObjectDialogue(T($"guest.{present!.Id}.talk"));
            }
            else if (visitor != null && Targets(visitor.TilePoint)) { Helper.Input.Suppress(e.Button); SocialAction(visitor,Talk); }
        }
    }

    private static void Return() => Game1.warpFarmer(Frontier.Mountain,
        Frontier.Downhill.Landing.X,Frontier.Downhill.Landing.Y,2);

    private string Summary()
    {
        string directions = AwaitingRescue ? TrailText("hint") : T("directions");
        if (state?.CampEstablished != true) return directions;
        var job = state.Next(jobs);
        if (job == null) return AwaitingRescue ? directions : T("finished");
        return state.Status(job) switch {
            Stage.Accepted => (TestMode?T("test.job"):JobText(job, "need")) + " " + directions,
            Stage.Sent => T("board.wait"),
            _ => directions
        };
    }

    private void Ask(string prompt, string yes, string no, Action<bool> next)
    {
        Game1.currentLocation.createQuestionDialogue(prompt, new[] {
            new Response("Yes", T(yes)), new Response("No", T(no))
        }, (_, answer) => pending = () => next(answer == "Yes"), visitor);
    }

    private IEnumerable<Stock> Inventory()
    {
        for (int i = 0; i < Game1.player.Items.Count; i++)
            if (Game1.player.Items[i] is StardewValley.Object item)
                yield return new Stock(i, item.QualifiedItemId, item.Stack, item.Quality);
    }

    private static void RemoveStock(int slot, int amount)
    {
        var item = Game1.player.Items[slot];
        if (item.Stack == amount) Game1.player.Items[slot] = null;
        else item.Stack -= amount;
    }

    private void Talk()
    {
        if (state == null || visitor == null) return;
        motion.Begin(ResidentGesture.Rest);
        FaceFarmer(visitor);
        if (!state.HasMet(ResidentId))
        {
            if (AwaitingRescue) { InviteOpening(false); return; }
            SetExpression("intro");
            Ask(T("intro"), "listen", "skip", listen => {
                state.MeetResident(ResidentId,Today);
                SyncCompanions();
                if (listen) Say("story");
                else ContinueTalk();
            });
            return;
        }
        if (AppointmentNow() == null && InviteToEpisode()) return;
        ContinueTalk();
    }

    private void ContinueTalk()
    {
        if (AppointmentNow() is Story story) TalkStory(story);
        else Offer();
    }

    private void Offer()
    {
        if (state == null) return;
        var job = state.Next(jobs);
        if (job == null)
        {
            string key = resident == null ? jobs.Last().Id + ".thanks"
                : schedule.Greeting(Game1.currentLocation.IsRainingHere(),Game1.timeOfDay,chatIndex);
            if (schedule.Chatter.Length > 0 && key != "rain" && key != "evening")
                chatIndex = (chatIndex + 1) % schedule.Chatter.Length;
            if (trailArt != null) key = TrailOpening.Recall(state,ResidentId,key);
            Say(episode?.Recall(state,ResidentId,key) ?? key);
            return;
        }
        switch (state.Status(job))
        {
            case Stage.Available:
                SetExpression(job.Id+".offer");
                Ask(JobText(job, "offer"), "accept", "later", accept => {
                    if (!accept) return;
                    state.Accept(job, jobs);
                    ExplainJob(job);
                });
                break;
            case Stage.Accepted:
                var supply=Supplies(new Cargo(job.ItemId,job.Quantity));
                if (supply.Count(job.ItemId) < job.Quantity)
                {
                    ExplainJob(job);
                    return;
                }
                SetExpression(job.Id+".confirm");
                Ask(TestMode?T("test.confirm"):JobText(job, "confirm"), "give", "later", confirm => {
                    if (!confirm) return;
                    bool sent = state.Deliver(job, supply.Items, supply.Remove, id => {
                        state.LetterArchive.TryAdd(id,T(job.Id+".letter"));
                        Game1.addMailForTomorrow(id);
                    });
                    if (sent)
                    {
                        UpdateBoard(Game1.currentLocation);
                        motion.Begin(ResidentGesture.Letter);
                        Game1.playSound("Ship");
                        Say(SentKey(job));
                    }
                    else ExplainJob(job);
                });
                break;
            case Stage.Sent: Say(SentKey(job)); break;
        }
    }
}
