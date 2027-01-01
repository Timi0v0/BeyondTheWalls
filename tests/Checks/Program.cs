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
jobs.Insert(1,second);
foreach (var text in test.GetProperty("texts").EnumerateObject()) texts.Add(text.Name, text.Value.GetString()!);
Supply.Validate(jobs);
foreach (var job in jobs)
    foreach (string part in new[] { "offer", "need", "confirm", "letter", "thanks" })
        Check(texts.ContainsKey(job.Id + "." + part), "translation for " + job.Id + "." + part);

var a = jobs[0];
var state = new Progress();
var farmB = new Progress();
Progress Reload() => JsonSerializer.Deserialize<Progress>(JsonSerializer.Serialize(state))!;
state.Accept(a, jobs);
Check(state.Status(a) == Stage.Available, "requires introduction");
state.Meet();
state.Meet();
state.Accept(a, jobs);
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
state.Accept(a, jobs);
state.Reconcile(a, false);
Check(state.Status(a) == Stage.Sent && !Ship(a) && letters.Count == 1, "do not resend");
state.Reconcile(a, true);
state = Reload();
state.Reconcile(a, true);
Check(!Ship(a) && state.Next(jobs) == second, "advance queue once");
state.Accept(second, jobs);
Check(Ship(second) && removed.Last() == (1,2) && letters.Distinct().Count() == 2, "data-only second job");
state.Reconcile(second, true);
Check(Reload().Next(jobs) == jobs[2], "new request after fixture");
state = new Progress { Version = Progress.CurrentVersion + 1 };
state.Meet();
state.Accept(a, jobs);
Check(!state.CanWrite() && !Ship(a) && state.Requests.Count == 0 && !state.CampEstablished, "future format read-only");

var map = XDocument.Load(root + "assets/camp.tmx").Root!;
int width = (int)map.Attribute("width")!, height = (int)map.Attribute("height")!;
var layers = map.Elements("layer").ToDictionary(l => (string)l.Attribute("name")!,
    l => l.Element("data")!.Value.Split(',').Select(int.Parse).ToArray());
Check(layers.Values.All(a => a.Length == width*height), "layer size");
HashSet<(int,int)> Walkable(int[] tiles)
{
    var found = new HashSet<(int,int)>();
    var todo = new Queue<(int,int)>();
    todo.Enqueue((18,18));
    while (todo.TryDequeue(out var p))
    {
        var (x,y) = p;
        if (x < 0 || x >= width || y < 0 || y >= height) throw new Exception("map edge open");
        if (tiles[y*width+x] != 0 || !found.Add(p) || y == 22) continue;
        foreach (var q in new[] {(x-1,y),(x+1,y),(x,y-1),(x,y+1)}) todo.Enqueue(q);
    }
    return found;
}
var reachable = Walkable(layers["Buildings"]);
Check(Enumerable.Range(14,9).All(x => reachable.Contains((x,12))), "all visitor positions reachable");
Check(Enumerable.Range(17,3).All(x => reachable.Contains((x,22))), "all exits reachable");
Check(!reachable.Contains((18,14)) && !reachable.Contains((13,9)), "fire and tent blocked");
Check(width == 36 && height == 24 && layers["Back"].All(gid => gid > 0), "complete ground");
var props = map.Element("properties")!.Elements("property")
    .ToDictionary(p => (string)p.Attribute("name")!, p => (string)p.Attribute("value")!);
var downhill=Frontier.Downhill;
Check(props["Warp"] == string.Join(" ",Enumerable.Range(17,3).Select(x=>
    $"{x} {downhill.Y} {downhill.To} {downhill.Landing.X} {downhill.Landing.Y}")), "south warps to foot of stairs");
var sheets = map.Elements("tileset").ToDictionary(s => (string)s.Attribute("name")!);
Check(sheets.Values.All(s => File.Exists(root + "assets/" + (string)s.Element("image")!.Attribute("source")!)),
    "all tilesheets exist");
var validIds = sheets.Values.SelectMany(s => Enumerable.Range((int)s.Attribute("firstgid")!,
    (int)s.Attribute("tilecount")!)).ToHashSet();
Check(layers.Values.SelectMany(ids => ids).All(id => id == 0 || validIds.Contains(id)), "valid map tile references");
int Building(int x, int y) => layers["Buildings"][y*width+x];
int First(string key) => (int)sheets[key].Attribute("firstgid")!;
var fire = sheets["Campfire"].Elements("tile").ToDictionary(t => (int)t.Attribute("id")!,
    t => t.Element("animation")!.Elements("frame").ToArray());
Check(fire.Count == 6 && fire.All(pair =>
    pair.Value.Select(f => (int)f.Attribute("tileid")!).SequenceEqual(Enumerable.Range(0,4).Select(i => pair.Key+i*3))
    && pair.Value.All(f => (int)f.Attribute("duration")! == 160)), "four synchronized fire frames");
Check(Enumerable.Range(0,6).All(i => fire.ContainsKey(Building(17+i%3,14+i/3)-First("Campfire"))), "animated fire footprint");
var board = props["BTWBoard"].Split(' ').Select(int.Parse).ToArray();
Check(board.SequenceEqual(new[] {22,15,4,3}) && (int)sheets["NoticeBoard"].Attribute("columns")! == 8
    && (int)sheets["NoticeBoard"].Attribute("tilecount")! == 24, "two noticeboard states");
Check(Enumerable.Range(0,12).All(i => Building(board[0]+i%4,board[1]+i/4)
    == First("NoticeBoard")+i%4+8*(i/4)), "solid noticeboard with empty default");
Check(Enumerable.Range(18,8).All(x => reachable.Contains((x,18))), "walk from entrance along board");
Check(Enumerable.Range(12,7).All(y => reachable.Contains((20,y))), "east path around fire");
Check(Building(7,16) != 0 && Building(28,17) != 0 && Building(16,20) != 0 && Building(20,20) != 0,
    "boulders and southern fences");
Check(layers["Front"][20*width+20] == First("Sign")+1 && reachable.Contains((19,19)), "exit marker and approach");
Check(new[] {"board", "board.jobs", "board.guests", "board.wait", "sent", "finished"}.All(texts.ContainsKey), "noticeboard text");
var shipped = jobs.Where(job => job != second).ToArray();
var guests = JsonSerializer.Deserialize<Guest[]>(File.ReadAllText(root+"guests.json"))!;
Guest.Validate(guests);
Check(guests.Length >= 2 && guests.All(g => File.Exists(root+"assets/"+g.Sprite+".png")
    && texts.ContainsKey($"guest.{g.Id}.name") && texts.ContainsKey($"guest.{g.Id}.talk")), "visitor data");
Check(reachable.Contains((25,12)) && reachable.Contains((25,13)), "visitor slot and approach");
state = new Progress();
state.Meet();
state.Accept(shipped[1],shipped);
Check(state.Requests.Count==0, "board rejects locked jobs");
state = JsonSerializer.Deserialize<Progress>("""{"Version":1,"CampEstablished":true,"Requests":{"first-harvest":3}}""")!;
SaveMigration.Upgrade(state,()=>{});
Check(state.Visits.Count==0 && state.CanAccept(shipped[1],shipped), "upgrade completed v0.1 farm");
state.Accept(shipped[1],shipped);
Check(!state.CanAccept(shipped[1],shipped) && Reload().Status(shipped[1])==Stage.Accepted,"accept once");
var holidays = new HashSet<int>{28,29};
var calendar = new VisitCalendar(state,guests,holidays.Contains);
var firstGuest = guests[0];
var secondGuest = guests[1];
Check(calendar.Book(firstGuest,27) && calendar.Date(firstGuest)==30, "skip festivals across season");
Check(!calendar.Book(firstGuest,27), "reject duplicate booking");
Check(calendar.Book(secondGuest,27) && calendar.Date(secondGuest)==31, "queue second visitor");
Check(farmB.Visits.Count==0,"visits isolated per save");
state = Reload();
calendar = new VisitCalendar(state,guests,holidays.Contains);
calendar.BeginDay(30);
Check(calendar.On(30)==firstGuest && calendar.On(31)==secondGuest, "reload bookings");
Check(!calendar.Cancel(firstGuest,30) && !calendar.Book(firstGuest,30), "today fixed");
Check(calendar.Cancel(secondGuest,30) && calendar.On(31)==null && calendar.Book(secondGuest,30),"release and rebook");
Check(firstGuest.Present(firstGuest.Start) && !firstGuest.Present(firstGuest.End)
    && !firstGuest.Present(firstGuest.Start-10), "visit time bounds");
holidays.Add(30);
calendar.BeginDay(30);
Check(calendar.On(30)==null && calendar.On(31)==secondGuest && calendar.On(32)==firstGuest, "new festival conflict");
calendar.BeginDay(33);
Check(state.Visits.Count==0 && calendar.Book(firstGuest,33),"missed visits can be rebooked");
Check(new VisitCalendar(state,guests,_=>true).NextFree(33)==null, "bounded calendar");
state.Version++;
Check(!calendar.Book(secondGuest,33) && !calendar.Cancel(firstGuest,33), "future calendar read only");

var routes = JsonSerializer.Deserialize<Route[]>(File.ReadAllText(root+"routes.json"))!;
Route.Validate(routes,shipped);
var ridge = routes.Single(r => r.Id == "ridge");
var stream = routes.Single(r => r.Id == "stream");
Check(texts.ContainsKey("board.trips") && routes.All(r => texts.ContainsKey($"trip.{r.Id}.name")
    && texts.ContainsKey($"trip.{r.Id}.result") && texts.ContainsKey(r.Requires+".title")
    && texts[$"trip.{r.Id}.letter"].Contains("%item id {{reward}} {{count}} %%[#]")), "route translations and attachment");
bool InvalidRoutes(params Route[] data)
{
    try { Route.Validate(data,shipped); return false; }
    catch (InvalidDataException) { return true; }
}
Check(InvalidRoutes(ridge,ridge), "reject duplicate route ids");
Check(InvalidRoutes(new Route {Id="bad", Requires="unknown", Nights=1, Supplies=ridge.Supplies,
    Reward=ridge.Reward}), "validate route prerequisites");
Check(InvalidRoutes(new Route {Id="bad", Requires=a.Id, Nights=0, Supplies=ridge.Supplies,
    Reward=ridge.Reward}), "reject same day settlement");
Check(!state.CanDepart(stream), "future farm cannot depart");
state = new Progress();
state.Meet();
state.Requests[a.Id] = Stage.Sent;
Check(!state.CanDepart(ridge), "await first reply before departing");
state = JsonSerializer.Deserialize<Progress>("""{"Version":1,"CampEstablished":true,"Requests":{"first-harvest":3}}""")!;
SaveMigration.Upgrade(state,()=>{});
Check(state.Expeditions.Count==0 && routes.All(state.CanDepart), "legacy save can choose either route");
stock = new() { new(0,"(O)216",3,2), new(1,"(O)216",1,0) };
letters.Clear();
removed.Clear();
bool SendTeam(Route r,int day) => state.Depart(r,day,stock,(i,n) => removed.Add((i,n)));
bool ReturnTeam(int day) => state.Settle(day,routes,letters.Contains,letters.Add);
Check(!SendTeam(ridge,27) && removed.Count==0 && state.ActiveTrip()==null, "missing torch consumes no bread");
stock.Add(new Stock(2,"(O)93",1,0));
Check(SendTeam(ridge,27) && removed.SequenceEqual(new[] {(1,1),(0,1),(2,1)}), "all supplies by quality");
state = Reload();
Check(state.ActiveTrip() is { Departed:27, Due:29 } away && away.Supplies.SequenceEqual(ridge.Supplies),
    "persist departure, due date and supplies across season");
Check(!ReturnTeam(28) && letters.Count==0 && !SendTeam(ridge,28) && !state.CanDepart(stream)
    && removed.Count==3, "one team, no early settlement or double charge");
Check(!state.Settle(29,new[]{stream},letters.Contains,letters.Add) && state.ActiveTrip()!=null, "keep missing route pending");
state.Version++;
Check(!ReturnTeam(29) && letters.Count==0, "future farm cannot settle");
state.Version--;
Check(ReturnTeam(32) && letters.SequenceEqual(new[]{ridge.Letter}), "missed return date posts once");
state = Reload();
Check(!ReturnTeam(32) && !ReturnTeam(33) && !state.CanDepart(ridge) && state.CanDepart(stream)
    && state.Expeditions[ridge.Id].Settled==32 && state.Expeditions[ridge.Id].Result==ridge.Letter
    && letters.Count==1, "persist result and unlock next trip");
stock = new() { new(0,"(O)403",1,0), new(1,"(O)388",5,0) };
Check(SendTeam(stream,111) && state.ActiveTrip()?.Due==112, "second trip crosses year");
letters.Add(stream.Letter);
Check(ReturnTeam(112) && letters.Count==2 && state.ActiveTrip()==null, "existing mail settles without reposting");
Check(farmB.Expeditions.Count==0 && state.Expeditions.Count==2, "expeditions isolated per farm");

const string optional = "content/Post/";
var manifest = JsonDocument.Parse(File.ReadAllText(optional+"manifest.json")).RootElement;
var owner = manifest.GetProperty("UniqueID").GetString()!;
var story = JsonSerializer.Deserialize<StoryDefinition>(File.ReadAllText(optional+"story.json"))!;
story.Validate(owner);
var storyText = JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(optional+"i18n/default.json"))!;
Check(new[] { "title","visitor","intro","route","offer","confirm","sent","notice","report","personal",
    "question","letterChoice","basketChoice","letterEnd","basketEnd","followup" }.All(storyText.ContainsKey), "story text");
Check(!File.Exists(root+"story.json") && !texts.Keys.Any(key=>key.StartsWith("post.")), "no dependency in base content");
var enrolled = guests.Append(story.Appointment).ToArray();
state = new Progress();
calendar = new VisitCalendar(state,enrolled,_=>false);
var saga = new StoryProgress();
StoryProgress Restore() => JsonSerializer.Deserialize<StoryProgress>(JsonSerializer.Serialize(saga))!;
Check(!saga.Accept(story,calendar,8) && state.Visits.Count==0,"hidden before camp");
state.Meet();
Check(calendar.Book(firstGuest,8) && saga.Accept(story,calendar,8) && calendar.On(10)==story.Appointment,
    "first opening after existing guest");
Check(!saga.Accept(story,calendar,8) && state.Visits.Count==2,"no duplicate visit");
state = Reload();
calendar = new VisitCalendar(state,guests,_=>false);
calendar.BeginDay(9);
Check(calendar.On(9)==firstGuest && state.Visits.Count==1 && calendar.Book(secondGuest,9)
    && calendar.On(10)==secondGuest,"disable frees slot and preserves other guests");
saga = Restore();
calendar = new VisitCalendar(state,enrolled,day=>day==11);
saga.Resume(story,calendar,9);
Check(calendar.On(12)==story.Appointment,"resume after another booking and festival");
calendar.BeginDay(13);
saga.Resume(story,calendar,13);
Check(calendar.On(14)==story.Appointment,"missed visit automatically rebooks");
stock = new() { new(0,"(O)262",6,0) };
removed.Clear();
bool DepartStory(int day,int time) => saga.Depart(story,calendar,day,time,stock,(i,n)=>removed.Add((i,n)));
Check(!DepartStory(14,1000) && removed.Count==0,"missing cloth costs nothing");
stock.Add(new Stock(1,"(O)428",1,0));
Check(!DepartStory(13,1000) && !DepartStory(14,1700) && removed.Count==0, "appointment required");
Check(DepartStory(14,900) && removed.SequenceEqual(new[]{(0,5),(1,1)}),"spend once on departure");
Check(calendar.On(14)==null,"finished appointment removed on departure");
saga = Restore();
Check(!DepartStory(14,1000) && saga.Trip is {RouteId:"post.town",Due:15} && removed.Count==2,"reload departure");
letters.Clear();
saga.Advance(story,state,14,letters.Add);
Check(letters.Count==0,"no early mail");
saga = Restore();
saga.Advance(story,state,25,letters.Add);
saga = Restore();
saga.Advance(story,state,26,letters.Add);
Check(saga.Stage==StoryStage.AwaitingReply && letters.SequenceEqual(new[]{"report","personal"}),"overdue story delivers once");
Check(!saga.Decide(story,"forward",26,false) && !saga.Decide(story,"Later",26,true),"unread or postponed reply");
var alternative = Restore();
Check(saga.Decide(story,"forward",113,true) && !saga.Decide(story,"share",113,true), "lock reply once");
saga.Advance(story,state,200,letters.Add);
Check(letters.Count==2 && !saga.HasBasket(story,113),"spring based on decision day");
saga.Advance(story,state,224,letters.Add);
saga = Restore();
saga.Advance(story,state,340,letters.Add);
Check(letters.SequenceEqual(new[]{"report","personal","followup"}),"one followup after reload");
saga = alternative;
Check(saga.Decide(story,"share",26,true) && !saga.Collect(story,26,_=>false) && saga.GiftYear==null,"full bag can retry");
Check(saga.Collect(story,26,g=>g.ItemId=="(O)472" && g.Quantity==5),"spring gift");
saga = Restore();
Check(!saga.Collect(story,27,_=>true) && !saga.HasBasket(story,28) && saga.Collect(story,112,_=>true),
    "one basket gift per spring");
saga.Version++;
Check(!saga.Collect(story,224,_=>true),"future extension save untouched");

var plan = JsonSerializer.Deserialize<KitchenPlan>(File.ReadAllText(root+"kitchen.json"))!;
plan.Validate(shipped);
state = JsonSerializer.Deserialize<Progress>("""{"Version":1,"CampEstablished":true,"Requests":{"first-harvest":2}}""")!;
SaveMigration.Upgrade(state,()=>{});
stock = new() { new(0,"(O)388",40,0), new(1,"(O)390",20,0) };
removed.Clear();
bool Give(string id, int count) => state.Donate(plan,111,new Cargo(id,count),stock,(i,n)=>removed.Add((i,n)));
Check(!Give("(O)388",1) && removed.Count==0 && !state.KitchenReady(111),"legacy farm locked pending letter");
state.Reconcile(a,true);
state.Accept(shipped[1],shipped);
Check(!Give("(O)388",0) && !Give("(O)388",31) && !Give("(O)403",1) && removed.Count==0, "reject invalid pledge");
Check(Give("(O)388",12) && !Give("(O)388",19) && removed.SequenceEqual(new[]{(0,12)}),"partial donations capped");
state = Reload();
Check(state.KitchenDonations["(O)388"]==12 && state.KitchenOpens==null, "save partial progress");
stock[1]=new Stock(1,"(O)390",10,0);
Check(!Give("(O)390",20) && removed.Count==1,"inventory changed before confirmation");
stock[1]=new Stock(1,"(O)390",20,0);
Check(Give("(O)390",20) && Give("(O)388",18) && !Give("(O)388",1)
    && state.KitchenOpens==112 && !state.KitchenReady(111),"schedule once for next morning");
Check(state.Serve(plan,111,5,100)==0 && state.LastSoup==null,"closed during construction");
state = Reload();
Check(state.KitchenReady(112) && state.Status(shipped[1])==Stage.Accepted,"next year open, active quest preserved");
Check(state.Serve(plan,112,100,100)==0 && state.LastSoup==null,"no waste at full stamina");
Check(state.Serve(plan,112,93,100)==7 && Reload().Serve(plan,112,0,100)==0,"clamp and limit per day");
Check(state.Serve(plan,113,5,100)==30 && !farmB.KitchenReady(113),"daily renewal and farm isolation");
state.Version++;
Check(state.Serve(plan,114,5,100)==0 && state.LastSoup==113,"future data is read only");

int[] Layout(string key) => props["BTW"+key].Split(' ').Select(int.Parse).ToArray();
int[] upgraded = layers["Buildings"].ToArray();
void Place(string key, int block)
{
    var r=Layout(key);
    for(int y=r[1];y<r[1]+r[3];y++)
        for(int x=r[0];x<r[0]+r[2];x++) upgraded[y*width+x]=block;
}
Place("Table",0);
Place("Kitchen",1);
Place("WestBoard",1);
var after = Walkable(upgraded);
Check(Enumerable.Range(12,3).All(y=>reachable.Contains((4,y)) && after.Contains((4,y))) &&
    reachable.Contains((8,14)) && after.Contains((8,14)), "west gate and landing in both layouts");
var fireTiles = new[] { (16,13),(18,12),(20,13),(17,16),(18,16),(19,16) };
Check(fireTiles.All(reachable.Contains) && fireTiles.All(after.Contains),"all campfire actors and approaches in both layouts");
var places = CompanionPack.Positions.Select(x=>(x,13)).ToArray();
Check(places.Length>=5 && places.All(p=>new[]{p.x-1,p.x+1}.Any(x=>reachable.Contains((x,13)) && after.Contains((x,13)))),
    "approach every companion in both layouts");
Check(Gathering.GuestPositions.Length==5 && Gathering.GuestPositions.Distinct().Count()==5
    && Gathering.GuestPositions.All(x=>reachable.Contains((x,13)) && after.Contains((x,13))),
    "six cast positions with host in both layouts");
Check(places.Distinct().Count()==places.Length && !places.Intersect(fireTiles).Any()
    && places.All(reachable.Contains) && places.All(after.Contains),"companion tiles free in both layouts");
var west = Layout("WestBoard");
var stove = Layout("Kitchen");
var slot = Layout("WestGuest");
Check(stove[2]==(int)sheets["Kitchen"].Attribute("columns")! && stove[2]*stove[3]==(int)sheets["Kitchen"].Attribute("tilecount")!,
    "kitchen art fits footprint");
Check(Enumerable.Range(17,3).All(x=>after.Contains((x,22))) && after.Contains((19,20)), "exits remain accessible");
Check(Enumerable.Range(slot[0],15).All(x=>after.Contains((x,slot[1]))) && after.Contains((slot[0],slot[1]+1)),
    "guest and courier access after upgrade");
Check(new[]{west,stove}.All(r=>Enumerable.Range(r[0],r[2]).All(x=>after.Contains((x,r[1]+r[3]))))
    && after.Contains((west[0]+west[2],west[1]+west[3]-1)),"board, basket and kitchen access");
Check(story.Letters().All(storyText.ContainsKey) && new[] { "outside","outsideOffer","outsideConfirm",
    "outsideSent","sealedOffer","escapeQuestion" }.All(storyText.ContainsKey), "outside route translations");
state = JsonSerializer.Deserialize<Progress>("""{"Version":1,"CampEstablished":true}""")!;
SaveMigration.Upgrade(state,()=>{});
Check(state.Crossing==CrossingState.Unknown && state.AwayUntil.Count==0 && !state.CanOpen(routes)
    && !state.Repair(1) && !story.CanGoOutside(state),"old saves start unknown");
state.Expeditions[stream.Id] = new Expedition { Settled=1 };
state.Expeditions[ridge.Id] = new Expedition { Due=3 };
Check(!state.OpenCrossing(routes),"only a returned ridge survey qualifies");
state.Expeditions[ridge.Id].Settled = 3;
Check(state.OpenCrossing(routes) && !state.OpenCrossing(routes) && story.CanGoOutside(state),
    "opening requires the survey and is idempotent");
var openFarm = JsonSerializer.Serialize(state);
calendar = new VisitCalendar(state,enrolled,d=>d==112);
Check(calendar.Book(firstGuest,109) && calendar.Book(secondGuest,109),"two visitors before works");
Check(state.Repair(110) && !state.Repair(110) && state.ReopensOn==112 && state.ClosureDays.SetEquals(new[]{110}),
    "repair across year");
calendar.BeginDay(110);
Check(calendar.On(110)==null && calendar.On(111)==secondGuest && calendar.On(113)==firstGuest,
    "move only repairer, preserving booked day and festival");
state = Reload();
state.BeginWorldDay(111);
Check(state.Crossing==CrossingState.Sealed && !state.Present(Progress.Repairer,111) && !state.OpenCrossing(routes),
    "no early opening on reload");
state.BeginWorldDay(112);
Check(state.Crossing==CrossingState.Open && state.Present(Progress.Repairer,112) && state.ReopensOn==null,
    "reopen on time");
Check(state.Repair(113),"next inspection");
state.SealCrossing(114);
state.BeginWorldDay(130);
Check(state.Crossing==CrossingState.Sealed && !state.OpenCrossing(routes) && state.ReopensOn==null,
    "ending overrides pending reopening");
Check(farmB.Crossing==CrossingState.Unknown && farmB.AwayUntil.Count==0,"world isolation");

void PrepareJourney(bool closed=false)
{
    state = JsonSerializer.Deserialize<Progress>(openFarm)!;
    if (closed) state.SealCrossing(19);
    calendar = new VisitCalendar(state,enrolled,_=>false);
    saga = new StoryProgress();
    stock = new() { new(0,"(O)262",6,0), new(1,"(O)428",1,0) };
    removed.Clear();
    letters.Clear();
    Check(saga.Accept(story,calendar,20),"story can start independently of crossing");
}
bool Dispatch(bool outside) => saga.Depart(story,calendar,21,1000,stock,(i,n)=>removed.Add((i,n)),outside);
PrepareJourney();
state.SealCrossing(21);
Check(!Dispatch(true) && removed.Count==0 && saga.Stage==StoryStage.Preparing && calendar.On(21)==story.Appointment,
    "closure at confirmation preserves supplies and visit");
Check(Dispatch(false) && saga.Trip?.RouteId==story.Route && removed.Count==2,"explicit town fallback");
saga.Advance(story,state,22,letters.Add);
Check(letters.SequenceEqual(new[]{"report","personal"}),"town report survives closure");
PrepareJourney();
Check(Dispatch(true) && !state.Present(Progress.Courier,21) && !Dispatch(true) && removed.Count==2,
    "one courier, one payment");
Check(saga.Trip is { Due:22 } outsideTrip && outsideTrip.RouteId==story.OutsideRoute,"outside trip snapshot");
saga.Advance(story,state,21,letters.Add);
Check(letters.Count==0 && saga.Stage==StoryStage.Away,"no early report");
state=Reload(); saga=Restore();
state.BeginWorldDay(22);
saga.Advance(story,state,22,letters.Add);
Check(state.Present(Progress.Courier,22) && letters.SequenceEqual(new[]{"ledger","personal"}),
    "safe outside return after reload");
PrepareJourney();
Check(Dispatch(true) && state.Repair(21),"closure does not wait for outside party");
state=Reload(); saga=Restore();
state.BeginWorldDay(30);
saga.Advance(story,state,30,letters.Add);
saga=Restore();
saga.Advance(story,state,31,letters.Add);
Check(state.Crossing==CrossingState.Open && saga.Trip?.Result=="evacuated"
    && letters.SequenceEqual(new[]{"evacuated","personal"}),"disabled pack remembers closure even after reopening");
PrepareJourney();
Check(Dispatch(true),"outside until ending");
state.SealCrossing(21);
saga.Advance(story,state,22,letters.Add);
Check(letters.SequenceEqual(new[]{"evacuated","personal"}) && saga.Decide(story,"share",23,true),
    "permanent closure does not cancel personal letter");
PrepareJourney();
Check(Dispatch(true),"trip before a later closure");
state.SealCrossing(23);
saga.Advance(story,state,35,letters.Add);
Check(letters.SequenceEqual(new[]{"ledger","personal"}),"late restore ignores closure after due date");
PrepareJourney(true);
Check(!Dispatch(true) && Dispatch(false),"late install town route");
saga.Advance(story,state,22,letters.Add);
Check(saga.Decide(story,"forward",22,true) && state.Crossing==CrossingState.Sealed && saga.Stage==StoryStage.Complete,
    "finish after ending without reopening");
PrepareJourney();
state.Version++;
state.SealCrossing(21);
state.Travel(Progress.Courier,27);
Check(!Dispatch(true) && !state.Repair(21) && removed.Count==0 && state.Crossing==CrossingState.Open
    && state.AwayUntil.Count==0,"future farm refuses world and travel changes");
MigrationChecks.Run(Check,story,a);
ResidentChecks.Run(Check);
GatheringChecks.Run(Check);
CompanionChecks.Run(Check);
EpisodeChecks.Run(Check);
OpeningChecks.Run(Check);
ReunionChecks.Run(Check);
DinnerChecks.Run(Check);
ShelfChecks.Run(Check);
TableChecks.Run(Check);
ScoutsChecks.Run(Check);
SeaChecks.Run(Check);
DeliveryChecks.Run(Check);
AtlasChecks.Run(Check);
FrontierChecks.Run(Check);
TrainingChecks.Run(Check);
TestModeChecks.Run(Check,story);
GuideChecks.Run(Check);
PeopleChecks.Run(Check);
Console.WriteLine($"{checks} checks passed.");
