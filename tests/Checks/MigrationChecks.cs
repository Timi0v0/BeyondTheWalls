using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using BeyondTheWalls;

internal static class MigrationChecks
{
    public static void Run(Action<bool,string> check, StoryDefinition story, Supply first)
    {
        const string fixtures = "tests/fixtures/migration/";
        var options = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };
        var early = JsonSerializer.Deserialize<Progress>(File.ReadAllText(fixtures+"v01.json"),options)!;
        using var source = JsonDocument.Parse(File.ReadAllText(fixtures+"v02.json"));
        var farm = source.RootElement.GetProperty("progress").Deserialize<Progress>(options)!;
        StoryProgress Post() => source.RootElement.GetProperty("post").Deserialize<StoryProgress>(options)!;

        int calls = 0;
        void Backup() => calls++;
        void Unexpected() => throw new Exception("Unexpected migration");
        static bool Invalid(Action action)
        {
            try { action(); return false; }
            catch (InvalidDataException) { return true; }
        }

        check(SaveMigration.Upgrade(early,Backup) && calls == 1 && early.CanWrite()
            && early.CampEstablished && early.Status(first) == Stage.Sent, "v0.1 keeps pending delivery");
        check(early.AwayUntil.Count + early.ClosureDays.Count + early.KitchenDonations.Count + early.Visits.Count
            + early.Expeditions.Count + early.LetterArchive.Count == 0 && early.Crossing == CrossingState.Unknown,
            "v0.1 defaults only absent systems");
        early.Reconcile(first,false);
        check(early.Status(first) == Stage.Sent, "migration does not manufacture mail");
        early.Reconcile(first,true);
        early.Reconcile(first,true);
        check(early.Status(first) == Stage.Complete, "arrived mail reconciles once");
        var stages = new Progress { Version = 1, Requests = new() {
            ["new"] = (Stage)0, ["taken"] = (Stage)1, ["pending"] = (Stage)2, ["finished"] = (Stage)3 } };
        check(SaveMigration.Upgrade(stages,Backup) && stages.Requests.Values.SequenceEqual(
            new[] { Stage.Available,Stage.Accepted,Stage.Sent,Stage.Complete }),"stable numeric request stages");

        check(SaveMigration.Upgrade(farm,Backup) && farm.LetterArchive.Count == 3
            && farm.Requests["tent-pegs"] == Stage.Complete, "v0.2 without Post keeps archive");
        var serialized = JsonSerializer.Serialize(farm);
        farm = JsonSerializer.Deserialize<Progress>(serialized)!;
        check(!SaveMigration.Upgrade(farm,Unexpected) && JsonSerializer.Serialize(farm) == serialized, "farm upgrade idempotent");
        var post = Post();
        check(SaveMigration.Upgrade(post,story,Backup) && !post.UsedCrossing && post.Reply == story.BasketChoice
            && post.Trip is { Settled: 243, Result: "report" }, "restore optional v0.2 record separately");
        check(!post.Collect(story,244,_ => throw new Exception("duplicate gift")), "spring gift already claimed");
        serialized = JsonSerializer.Serialize(post);
        post = JsonSerializer.Deserialize<StoryProgress>(serialized)!;
        check(!SaveMigration.Upgrade(post,story,Unexpected) && JsonSerializer.Serialize(post) == serialized,
            "story upgrade idempotent");
        check(post.Collect(story,336,_ => true), "next spring gift still available");

        foreach (var stage in new[] { StoryStage.Available,StoryStage.Preparing,StoryStage.AwaitingReply })
        {
            var saved = new StoryProgress { Version = 1, Stage = stage,
                Trip = stage == StoryStage.AwaitingReply ? Post().Trip : null };
            check(SaveMigration.Upgrade(saved,story,Backup) && saved.Stage == stage,"keep story stage "+stage);
        }
        var away = new StoryProgress { Version = 1, Stage = StoryStage.Away, Trip = new Expedition {
            RouteId = story.OutsideRoute!, Departed = 241, Due = 242, Supplies = story.Supplies } };
        farm.ClosureDays.Add(241);
        check(SaveMigration.Upgrade(away,story,Backup) && away.UsedCrossing,"restore outside route from trip");
        var letters = new List<string>();
        away.Advance(story,farm,245,letters.Add);
        away.Advance(story,farm,246,letters.Add);
        check(letters.SequenceEqual(new[] { "evacuated","personal" }),"late return settles once after closure");

        check(Invalid(() => SaveMigration.RequireFields(new[] { "Requests" },"Version","Requests")), "missing envelope");
        foreach (var broken in new Progress[] {
            new() { Version = 3 }, new() { Version = 0 }, new() { Version = 1, Requests = null! },
            new() { Version = 1, Requests = new() { ["bad"] = (Stage)44 } },
            new() { ReopensOn = 45 }, new() { KitchenDonations = new() { ["bad"] = -1 } },
            new() { Expeditions = new() { ["bad"] = new Expedition() } }
        })
            check(Invalid(() => SaveMigration.Upgrade(broken,Unexpected)),"invalid farm rejected before backup");
        foreach (var damage in new Action<StoryProgress>[] {
            s => s.Version = 3, s => s.Stage = (StoryStage)99, s => s.Trip = null, s => s.Trip!.Due = 240,
            s => s.Trip!.Supplies = Array.Empty<Cargo>(), s => s.Trip!.RouteId = "missing",
            s => s.Reply = "unknown", s => s.Decided = 241, s => s.GiftYear = 1, s => s.UsedCrossing = true
        })
        {
            var broken = Post();
            damage(broken);
            check(Invalid(() => SaveMigration.Upgrade(broken,story,Unexpected)),"invalid story rejected before backup");
        }

        var interrupted = new Progress { Version = 1 };
        check(Invalid(() => SaveMigration.Upgrade(interrupted,() => throw new InvalidDataException()))
            && interrupted.Version == 1 && !interrupted.CanWrite(),"backup failure prevents upgrade");
        var root = Directory.CreateTempSubdirectory("btw-checks-");
        try
        {
            string dir = root.CreateSubdirectory("Saves/Farm_1").FullName;
            File.WriteAllText(Path.Combine(dir,"Farm_1"),"before");
            try { FarmBackup.Create(dir); throw new Exception("missing SaveGameInfo accepted"); }
            catch (IOException) { check(!Directory.Exists(Path.Combine(root.FullName,"BeyondTheWalls-Backups")),"incomplete farm"); }
            File.WriteAllText(Path.Combine(dir,"SaveGameInfo"),"info");
            File.WriteAllText(Path.Combine(dir,"Farm_1_old"),"older");
            Directory.CreateDirectory(Path.Combine(dir,"other"));
            File.WriteAllBytes(Path.Combine(dir,"other","mod.bin"),new byte[] { 0,255,4 });
            string zip = FarmBackup.Create(dir);
            check(FarmBackup.Create(dir) == zip && root.GetFiles("*.zip",SearchOption.AllDirectories).Length == 1,
                "unchanged farm reuses verified backup");
            string restore = Path.Combine(root.FullName,"restore");
            ZipFile.ExtractToDirectory(zip,restore);
            check(Directory.GetFiles(dir,"*",SearchOption.AllDirectories).All(f =>
                File.ReadAllBytes(f).SequenceEqual(File.ReadAllBytes(Path.Combine(restore,"Farm_1",Path.GetRelativePath(dir,f))))),
                "full folder restoration including previous day and nested data");
            File.WriteAllText(Path.Combine(dir,"Farm_1"),"after");
            string later = FarmBackup.Create(dir);
            check(later != zip && File.Exists(zip),"changed save gets separate backup");
            using (var archive = ZipFile.Open(later,ZipArchiveMode.Update))
            {
                archive.GetEntry("Farm_1/Farm_1")!.Delete();
                using var writer = new StreamWriter(archive.CreateEntry("Farm_1/Farm_1").Open());
                writer.Write("damaged");
            }
            check(Invalid(() => FarmBackup.Create(dir)) && File.ReadAllText(Path.Combine(dir,"Farm_1")) == "after",
                "corrupt existing backup blocks migration without touching original");
        }
        finally { root.Delete(true); }
    }
}
