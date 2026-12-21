using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.Mods;

namespace BeyondTheWalls;

public sealed class ModEntry : Mod
{
    internal const string Camp = "Timi0v0_BTW_Camp";
    private const string Welcome = "Timi0v0.BTW.Trail";
    private const string SaveKey = "progress";
    private static readonly Point Sign = new(18, 28);
    private static readonly Point Exit = new(20, 20);
    private IContentPack pack = null!;
    private Supply[] jobs = Array.Empty<Supply>();
    private Progress? state;
    private NPC? visitor;
    private Texture2D sign = null!;
    private Action? pending;
    private bool writable;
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
        jobs = pack.ReadJsonFile<Supply[]>("requests.json") ?? Array.Empty<Supply>();
        Supply.Validate(jobs);
        foreach (string file in new[] { "camp.tmx", "terrain.png", "visitor.png", "portrait.png", "sign.png" })
            if (!pack.HasFile("assets/" + file))
            {
                Monitor.Log("Missing camp asset: " + file + ". Reinstall the base pack.", LogLevel.Error);
                return;
            }
        var events = Helper.Events;
        events.GameLoop.GameLaunched += (_, _) => sign = Texture("sign");
        events.Content.AssetRequested += LoadData;
        events.GameLoop.SaveLoaded += (_, _) => Read();
        events.GameLoop.DayStarted += (_, _) => DayStarted();
        events.GameLoop.DayEnding += (_, _) => RemoveVisitor();
        events.GameLoop.Saving += (_, _) => { if (PlayingSolo && state != null) Helper.Data.WriteSaveData(SaveKey, state); };
        events.GameLoop.ReturnedToTitle += (_, _) => { state = null; writable = false; visitor = null; pending = null; };
        events.GameLoop.UpdateTicked += (_, _) => Tick();
        events.Player.Warped += Warped;
        events.Display.RenderingStep += DrawSign;
        events.Display.RenderedWorld += Draw;
        events.Input.ButtonPressed += Press;
        Helper.ConsoleCommands.Add("btw_status", "Show saved camp and request progress.", (_, _) =>
            Monitor.Log(!writable || state == null ? "No writable farm loaded" : $"v{state.Version} writable={writable} story.camp_established={state.CampEstablished} "
                + string.Join(", ", jobs.Select(j => $"{j.Id}={state.Status(j)}")), LogLevel.Info));
        Helper.ConsoleCommands.Add("btw_return", "Return from camp to the mountain.", (_, _) => {
            if (Context.IsWorldReady && Game1.currentLocation.Name == Camp && !Game1.eventUp) Return();
        });
        Monitor.Log($"Mountain Camp ready. Requests: {jobs.Length}", LogLevel.Info);
    }

    private string T(string key) => pack.Translation.Get(key);
    private Texture2D Texture(string key) => pack.ModContent.Load<Texture2D>($"assets/{key}.png");
    private string JobText(Supply job, string part) =>
        pack.Translation.Get($"{job.Id}.{part}", new { count = job.Quantity, item = ItemRegistry.GetDataOrErrorItem(job.ItemId).DisplayName });

    private void LoadData(object? sender, AssetRequestedEventArgs e)
    {
        if (e.NameWithoutLocale.IsEquivalentTo("Data/Locations"))
            e.Edit(asset => asset.AsDictionary<string, LocationData>().Data[Camp] = new LocationData {
                DisplayName = T("camp"),
                ExcludeFromNpcPathfinding = true,
                CanHaveGreenRainSpawns = false,
                CreateOnLoad = new CreateLocationData { MapPath = pack.ModContent.GetInternalAssetName("assets/camp.tmx").BaseName }
            });
        if (e.NameWithoutLocale.IsEquivalentTo("Data/mail"))
            e.Edit(asset => {
                var mail = asset.AsDictionary<string, string>().Data;
                mail[Welcome] = T("welcome");
                foreach (var job in jobs) mail[job.Letter] = T(job.Id + ".letter");
            });
    }

    private void Read()
    {
        state = null;
        writable = false;
        if (!Context.IsMainPlayer || Context.IsMultiplayer) return;
        try
        {
            state = Helper.Data.ReadSaveData<Progress>(SaveKey) ?? new Progress();
            writable = state.CanWrite() && state.Requests != null;
        }
        catch (Exception ex)
        {
            Monitor.Log($"Cannot read camp data: {ex.Message}", LogLevel.Error);
        }
        if (!writable) Monitor.Log("Incompatible data. Camp progress is read-only.", LogLevel.Warn);
    }

    private void DayStarted()
    {
        if (state == null && Context.IsMainPlayer && !Context.IsMultiplayer) Read();
        if (!PlayingSolo || state == null) return;
        Game1.addMail(Welcome);
        foreach (var job in jobs)
            state.Reconcile(job, Game1.player.mailbox.Contains(job.Letter) || Game1.player.mailReceived.Contains(job.Letter));
    }

    private void RemoveVisitor()
    {
        pending = null;
        if (visitor != null) visitor.currentLocation?.characters.Remove(visitor);
        visitor = null;
    }

    private int TargetX() => Game1.currentLocation.IsRainingHere() || Game1.timeOfDay >= 1800 ? 14
        : Game1.timeOfDay < 1200 ? 18 : 22;

    private void Warped(object? sender, WarpedEventArgs e)
    {
        if (!e.IsLocalPlayer) return;
        RemoveVisitor();
        if (e.NewLocation.Name != Camp) return;
        if (!PlayingSolo) { pending = Return; return; }
        try
        {
            var sprite = new AnimatedSprite(pack.ModContent.GetInternalAssetName("assets/visitor.png").BaseName, 0, 16, 32);
            visitor = new NPC(sprite, new Vector2(TargetX(), 12) * 64, 2, "Timi0v0_BTW_Courier") {
                AllowDynamicAppearance = false, Portrait = Texture("portrait"), displayName = T("name"), currentLocation = e.NewLocation,
                farmerPassesThrough = true
            };
            e.NewLocation.characters.Add(visitor);
            Game1.showGlobalMessage(T("arrive"));
        }
        catch (Exception ex)
        {
            Monitor.Log($"Camp unavailable: {ex.Message}", LogLevel.Error);
            pending = Return;
        }
    }

    private void Tick()
    {
        if (!Context.IsPlayerFree) return;
        if (pending != null)
        {
            var run = pending;
            pending = null;
            run();
            return;
        }
        if (visitor == null || Game1.currentLocation.Name != Camp) return;
        float dx = TargetX() * 64 - visitor.Position.X;
        if (dx == 0) return;
        visitor.Position += new Vector2(Math.Clamp(dx, -2, 2), 0);
        visitor.faceDirection(dx > 0 ? 1 : 3);
        visitor.Sprite.CurrentFrame = Math.Abs(dx) <= 2 ? 0 : (dx > 0 ? 4 : 12) + (int)(Game1.ticks / 10 % 4);
    }

    private static bool Near(Point target, int distance) =>
        Math.Abs(Game1.player.TilePoint.X - target.X) <= distance && Math.Abs(Game1.player.TilePoint.Y - target.Y) <= distance;

    private static Vector2 SignPosition() =>
        Game1.GlobalToLocal(Game1.viewport, Sign.ToVector2() * 64 - new Vector2(0, 64));

    private void DrawSign(object? sender, RenderingStepEventArgs e)
    {
        if (e.Step != RenderSteps.World_Sorted || !Context.IsWorldReady || !PlayingSolo
            || Game1.eventUp || Game1.currentLocation.Name != "Mountain") return;
        // Draw at the post's base so the farmer can walk in front of it.
        e.SpriteBatch.Draw(sign, SignPosition(), null, Color.White, 0, Vector2.Zero, 4,
            SpriteEffects.None, (Sign.Y * 64 + 32) / 10000f);
    }

    private void Draw(object? sender, RenderedWorldEventArgs e)
    {
        if (!Context.IsWorldReady || Game1.eventUp || !PlayingSolo) return;
        if (Game1.currentLocation.Name == "Mountain")
        {
            if (Near(Sign, 2) && Context.IsPlayerFree)
            {
                var p = SignPosition();
                string label = T("trail");
                var size = Game1.smallFont.MeasureString(label);
                int x = (int)(p.X + 32 - size.X / 2);
                int y = (int)(p.Y - size.Y - 12);
                var box = new Rectangle(x - 12, y - 6, (int)size.X + 24, (int)size.Y + 12);
                e.SpriteBatch.Draw(Game1.staminaRect, box, new Color(65, 36, 33) * 0.92f);
                e.SpriteBatch.DrawString(Game1.smallFont, label, new Vector2(x, y), new Color(255, 237, 176));
            }
        }
        else if (visitor != null && Game1.currentLocation.Name == Camp && state?.Next(jobs) != null)
        {
            var p = Game1.GlobalToLocal(Game1.viewport, visitor.Position + new Vector2(21, -113 + 4 * MathF.Sin(Game1.ticks / 15f)));
            e.SpriteBatch.DrawString(Game1.dialogueFont, "!", p + new Vector2(2, 2), Color.SaddleBrown);
            e.SpriteBatch.DrawString(Game1.dialogueFont, "!", p, Color.Gold);
        }
    }

    private void Press(object? sender, ButtonPressedEventArgs e)
    {
        if (!Context.IsPlayerFree || !PlayingSolo || state == null || pending != null) return;
        if (e.Button == SButton.F8)
        {
            Helper.Input.Suppress(e.Button);
            Game1.drawObjectDialogue(Summary());
            return;
        }
        if (!e.Button.IsActionButton()) return;
        bool Targets(Point tile) => Near(tile, 2) && (Near(tile, 1) || e.Cursor.Tile.ToPoint() == tile);
        if (Game1.currentLocation.Name == "Mountain" && Targets(Sign))
        {
            Helper.Input.Suppress(e.Button);
            if (Game1.getLocationFromName(Camp) != null) Game1.warpFarmer(Camp, 18, 18, 0);
            else Game1.drawObjectDialogue(T("missing"));
        }
        else if (Game1.currentLocation.Name == Camp)
        {
            if (Targets(Exit)) { Helper.Input.Suppress(e.Button); Return(); }
            else if (visitor != null && Targets(visitor.TilePoint)) { Helper.Input.Suppress(e.Button); Talk(); }
        }
    }

    private static void Return() => Game1.warpFarmer("Mountain", Sign.X, Sign.Y + 1, 2);

    private string Summary()
    {
        if (state?.CampEstablished != true) return T("directions");
        var job = state.Next(jobs);
        return job == null ? T("finished") : state.Status(job) switch {
            Stage.Accepted => JobText(job, "need") + " " + T("directions"),
            Stage.Sent => T("sent"),
            _ => T("directions")
        };
    }

    private void Say(string key) => Game1.DrawDialogue(new Dialogue(visitor, null, T(key)));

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

    private void Talk()
    {
        if (state == null || visitor == null) return;
        visitor.faceDirection(2);
        if (!state.CampEstablished)
        {
            Ask(T("intro"), "listen", "skip", listen => {
                state.Meet();
                if (listen) Say("story");
                else Offer();
            });
            return;
        }
        Offer();
    }

    private void Offer()
    {
        if (state == null) return;
        var job = state.Next(jobs);
        if (job == null) { Say(jobs.Last().Id + ".thanks"); return; }
        switch (state.Status(job))
        {
            case Stage.Available:
                Ask(JobText(job, "offer"), "accept", "later", accept => {
                    if (!accept) return;
                    state.Accept(job);
                    Game1.drawObjectDialogue(JobText(job, "need"));
                });
                break;
            case Stage.Accepted:
                if (Inventory().Where(i => i.Id == job.ItemId).Sum(i => i.Count) < job.Quantity)
                {
                    Game1.drawObjectDialogue(JobText(job, "need"));
                    return;
                }
                Ask(JobText(job, "confirm"), "give", "later", confirm => {
                    if (!confirm) return;
                    bool sent = state.Deliver(job, Inventory(), (slot, amount) => {
                        var item = Game1.player.Items[slot];
                        if (item.Stack == amount) Game1.player.Items[slot] = null;
                        else item.Stack -= amount;
                    }, id => Game1.addMailForTomorrow(id));
                    if (sent) { Game1.playSound("Ship"); Say("sent"); }
                    else Game1.drawObjectDialogue(JobText(job, "need"));
                });
                break;
            case Stage.Sent: Say("sent"); break;
        }
    }
}
