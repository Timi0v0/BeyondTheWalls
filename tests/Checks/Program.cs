using System.Text.Json;
using System.Xml.Linq;
using BeyondTheWalls;

int checks = 0;
void Check(bool condition, string description)
{
    if (!condition) throw new Exception(description);
    checks++;
}

const string root = "content/Base/";
var jobs = JsonSerializer.Deserialize<List<Supply>>(File.ReadAllText(root + "requests.json"))!;
var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(root + "i18n/default.json"))!;
var test = JsonDocument.Parse(File.ReadAllText("tests/fixtures/second.json")).RootElement;
var second = test.GetProperty("request").Deserialize<Supply>()!;
Check(jobs.All(j => j.Id != second.Id), "fixture excluded by default");
jobs.Add(second);
foreach (var text in test.GetProperty("texts").EnumerateObject()) texts.Add(text.Name, text.Value.GetString()!);
Supply.Validate(jobs);
foreach (var job in jobs)
    foreach (string part in new[] { "offer", "need", "confirm", "letter", "thanks" })
        Check(texts.ContainsKey(job.Id + "." + part), "translation for " + job.Id + "." + part);

var a = jobs[0];
var state = new Progress();
var farmB = new Progress();
Progress Reload() => JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(state))!;
state.Accept(a);
Check(state.Status(a) == Stage.Available, "requires introduction");
state.Meet();
state.Meet();
state.Accept(a);
state = Reload();
Check(state.CampEstablished && state.Status(a) == Stage.Accepted, "persist acceptance");
Check(!farmB.CampEstablished && farmB.Status(a) == Stage.Available, "farm isolation");
var stock = new List<Stock> { new(0,a.ItemId,2,4), new(1,second.ItemId,5,0) };
var removed = new List<(int slot, int amount)>();
var letters = new List<string>();
bool Ship(Supply job) => state.Deliver(job, stock, (i,n) => removed.Add((i,n)), letters.Add);
Check(!Ship(a) && removed.Count == 0 && letters.Count == 0, "no partial deduction");
stock.Add(new Stock(2,a.ItemId,2,0));
Check(Ship(a) && removed.SequenceEqual(new[] { (2,2), (0,1) }), "prefer lowest quality across slots");
state = Reload();
state.Accept(a);
state.Reconcile(a, false);
Check(state.Status(a) == Stage.Sent && !Ship(a) && letters.Count == 1, "do not resend");
state.Reconcile(a, true);
state = Reload();
state.Reconcile(a, true);
Check(!Ship(a) && state.Next(jobs) == second, "advance queue once");
state.Accept(second);
Check(Ship(second) && removed.Last() == (1,2) && letters.Distinct().Count() == 2, "data-only second job");
state.Reconcile(second, true);
Check(Reload().Next(jobs) == null, "all done");
state = new Progress { Version = Progress.CurrentVersion + 1 };
state.Meet();
state.Accept(a);
Check(!state.CanWrite() && !Ship(a) && state.Requests.Count == 0 && !state.CampEstablished, "future format read-only");

var map = XDocument.Load(root + "assets/camp.tmx").Root!;
int width = (int)map.Attribute("width")!, height = (int)map.Attribute("height")!;
var layers = map.Elements("layer").ToDictionary(l => (string)l.Attribute("name")!,
    l => l.Element("data")!.Value.Split(',').Select(int.Parse).ToArray());
Check(layers.Values.All(a => a.Length == width*height), "layer size");
var reachable = new HashSet<(int,int)>();
var todo = new Queue<(int,int)>();
todo.Enqueue((18,18));
while (todo.TryDequeue(out var p))
{
    var (x,y) = p;
    if (x < 0 || x >= width || y < 0 || y >= height) throw new Exception("map edge open");
    if (layers["Buildings"][y*width+x] != 0 || !reachable.Add(p) || y == 22) continue;
    foreach (var q in new[] {(x-1,y),(x+1,y),(x,y-1),(x,y+1)}) todo.Enqueue(q);
}
Check(Enumerable.Range(14,9).All(x => reachable.Contains((x,12))), "all visitor positions reachable");
Check(Enumerable.Range(17,3).All(x => reachable.Contains((x,22))), "all exits reachable");
Check(!reachable.Contains((18,14)) && !reachable.Contains((13,9)), "fire and tent blocked");
Console.WriteLine($"{checks} checks passed.");
