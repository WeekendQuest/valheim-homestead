using Homestead;
using UnityEngine;

static void Check(bool ok, string label)
{
    if (!ok) throw new Exception(label);
    Console.WriteLine("PASS " + label);
}
static Container Chest(float distance, int wood)
{
    var chest = new Container { position = new Vector3(distance) };
    chest.GetInventory().AddItem(new() { m_stack = wood });
    Plugin.Candidates.Add(chest);
    return chest;
}

static void Run(string name, Action<Player, Inventory> test, bool enableSupply = true)
{
    Console.WriteLine(name);
    Plugin.Candidates.Clear();
    var player = Player.m_localPlayer = new Player();
    new Plugin().Frame(f8: enableSupply);
    test(player, player.GetInventory());
    if (SupplyTransfer.Current != null) throw new Exception("Unclosed action");
}

// Drive the actual Update and F8 path. Advance beyond the stock cache between
// frames so an accidental refresh cannot be hidden by a previous preview.
{
    var plugin = new Plugin();
    var player = Player.m_localPlayer = new Player();
    Plugin.Candidates.Clear();
    var searches = ChestDiscovery.Searches;
    InventoryGui.Open = true;
    plugin.Frame();
    plugin.Frame();
    Check(!Plugin.Active && player.TravelChecks == 0 && plugin.Overlay == null && ChestDiscovery.Searches == searches,
        "Supply off skips travel polling and preview work even with inventory open");
    InventoryGui.Open = false;
    plugin.Frame(f8: true);
    plugin.Frame();
    Check(Plugin.Active && plugin.Overlay == null && ChestDiscovery.Searches == searches,
        "Active idle frames do not discover chests or create the overlay");
    InventoryGui.Open = true;
    plugin.Frame();
    var overlay = plugin.Overlay;
    Check(overlay && overlay.enabled && ChestDiscovery.Searches == searches + 1,
        "Opening inventory starts the preview");
    InventoryGui.Open = false;
    Time.time++;
    plugin.Frame();
    Check(!overlay.enabled && ChestDiscovery.Searches == searches + 1,
        "Closing inventory hides the overlay and stops stock refreshes");
    player.Building = true;
    plugin.Frame();
    Check(plugin.Overlay == overlay && overlay.enabled && ChestDiscovery.Searches == searches + 2,
        "The hammer reuses the overlay and refreshes expired stock");
    player.Travelling = true;
    plugin.Frame();
    Check(!overlay.enabled && !Plugin.Active, "Teleporting pauses the preview");
    player.Travelling = false;
    plugin.Frame(f8: true);
    Check(!Plugin.Active && !overlay.enabled && ChestDiscovery.Searches == searches + 2,
        "F8 on the first frame after travel disables supply before refreshing");
    plugin.Frame(f8: true);
    Check(Plugin.Active && overlay.enabled, "Re-enabling supply resumes the preview");
    ZNet.instance = new ZNet();
    plugin.Frame();
    Check(!Plugin.Active && !overlay.enabled, "Changing worlds resets supply and hides the overlay");
}

static Container Cargo(Entity vehicle, Vector3 position) => new()
{
    Parent = vehicle, position = position, View = null, m_name = "cargo",
    m_rootObjectOverride = new ZNetView { Vehicle = vehicle }
};

Run("Nearby storage", (p, pack) =>
{
    var chest = Chest(5, 1);
    Check(StorageSource.TryResolve(chest, out _), "Player-built chests remain eligible");
    chest.View.Piece.Placed = false;
    Check(!StorageSource.TryResolve(chest, out _), "A world chest is excluded even with a recognised chest name");
    Plugin.Candidates.Clear();

    var cart = new Vagon();
    var ship = new Ship();
    var hold = ship.Cargo = Cargo(ship, new Vector3(6, 8));
    var box = cart.m_container = Cargo(cart, new Vector3(3));
    hold.GetInventory().AddItem(new() { m_stack = 3 });
    box.GetInventory().AddItem(new() { m_stack = 2 });
    // The same cart can appear in both collider hits and the vehicle registry.
    Plugin.Candidates.Add(box);
    StorageSource.AddCargo(Plugin.Candidates, p.position, 12, new() { cart }, new() { ship });
    Check(Plugin.Candidates.Count == 2 && StorageSource.TryResolve(hold, out var resolved) && resolved == hold.m_rootObjectOverride &&
        SupplyContainers.Count(p, "Wood", -1, true) == 5, "Cart counted once and ship included at exactly 10 m");
    var action = SupplyTransfer.Begin(p);
    Check(BuildingSupply.EnsurePieceRequirements(action, new Piece()) && pack.Wood == 4 &&
        box.GetInventory().Wood == 0 && hold.GetInventory().Wood == 1, "Build uses nearest cart then ship");
    SupplyTransfer.End(action, true);
    Check(box.GetInventory().Wood == 2 && hold.GetInventory().Wood == 3, "Cancelled build refunds both vehicles");
    hold.position = new Vector3(6, 8.1f);
    Check(SupplyContainers.Eligible(p, "test").SequenceEqual(new[] { box }), "Moving ship leaves range during cached discovery");
    hold.position = new Vector3(6, 8);
    Check(SupplyContainers.Eligible(p, "test").SequenceEqual(new[] { box, hold }), "Returning ship re-enters range without a rescan");
});

Run("Cargo access and exclusions", (p, pack) =>
{
    var cart = new Vagon();
    var ship = new Ship();
    var hold = ship.Cargo = Cargo(ship, new Vector3(2));
    var box = cart.m_container = Cargo(cart, new Vector3(3));
    hold.GetInventory().AddItem(new() { m_stack = 1 });
    StorageSource.AddCargo(Plugin.Candidates, p.position, 12, new() { cart }, new() { ship });
    var root = hold.m_rootObjectOverride;
    root.Owner = false;
    Check(StorageSource.Refusal(hold) == "not locally owned" &&
        SupplyContainers.PrepareSource(p, hold, "Wood", -1) == null, "Remote ship ownership prevents withdrawal");
    root.Owner = true;
    root.Valid = false;
    Check(!StorageSource.TryResolve(hold, out _), "Reject invalid cargo network object");
    root.Valid = true;
    hold.accessible = false;
    Check(StorageSource.Refusal(hold) == "in use", "Busy ship hold rejected");
    hold.accessible = true;
    Check(StorageSource.ToggleExclusion(root) && StorageSource.Refusal(hold) == "excluded" &&
        SupplyContainers.Eligible(p, "test").SequenceEqual(new[] { box }), "Excluding the ship leaves the cart available");
    Check(!StorageSource.ToggleExclusion(root) && StorageSource.Refusal(hold) == null, "Restoring cargo by vehicle ID");
    StorageSource.ToggleExclusion(root);
    StorageSource.ClearExclusions();
    Check(StorageSource.Refusal(hold) == null, "Clearing exclusions restores vehicle access");
    hold.Parent = new Ship();
    Check(!StorageSource.TryResolve(hold, out _), "Reject cargo referencing a different ship");
    hold.Parent = ship;
    Check(!StorageSource.TryResolve(Cargo(cart, default), out _), "Reject unrelated container on cart");
    box.m_rootObjectOverride.Piece.Placed = false;
    Check(!StorageSource.TryResolve(box, out _), "Unplaced cart rejected");
    root.Piece.Placed = false;
    Check(!StorageSource.TryResolve(hold, out _), "Unplaced ship rejected");
    root.Piece.Placed = true;
    cart.m_container = null;
    Plugin.Candidates.Clear();
    hold.position = new Vector3(13);
    StorageSource.AddCargo(Plugin.Candidates, p.position, 12, new() { cart }, new() { ship, new Ship() });
    Check(Plugin.Candidates.Count == 0, "Skip empty vehicles and cargo outside the discovery radius");
});

Run("Building", (p, pack) =>
{
    var outside = Chest(11, 20);
    var far = Chest(10, 6);
    var near = Chest(2, 2);
    var busy = Chest(1, 10);
    busy.accessible = false;
    Check(SupplyContainers.Count(p, "Wood", -1, true) == 8, "Range boundary and inaccessible chest");
    pack.AddItem(new() { m_stack = 1 });
    var a = SupplyTransfer.Begin(p);
    Check(SupplyTransfer.Begin(p) == null, "No nested reservation");
    Check(BuildingSupply.EnsurePieceRequirements(a, new Piece()) && pack.Wood == 4 &&
        near.GetInventory().Wood == 0 && far.GetInventory().Wood == 5, "Split wall payment, backpack then nearest");
    SupplyTransfer.End(a, true);
    Check(pack.Wood == 1 && near.GetInventory().Wood == 2 && far.GetInventory().Wood == 6, "Cancelled placement refunds both chests");

    a = SupplyTransfer.Begin(p);
    Check(BuildingSupply.EnsurePieceRequirements(a, new Piece()), "Second build can proceed");
    int before = SupplyTransfer.DebitBaseline(pack, "Wood");
    foreach (var stack in pack.GetAllItems().ToArray()) pack.RemoveItem(stack, stack.m_stack);
    SupplyTransfer.RecordDebit(pack, "Wood", before);
    SupplyTransfer.End(a, true);
    Check(pack.Wood == 0 && far.GetInventory().Wood == 5 && near.GetInventory().Wood == 0, "Successful build costs exactly four");
    Check(outside.GetInventory().Wood == 20 && busy.GetInventory().Wood == 10, "Excluded chests untouched");
});

Run("Partial stack transfer", (p, pack) =>
{
    var source = Chest(1, 4).GetInventory();
    var wood = source.GetAllItems().Single();
    pack.AddItem(new() { m_stack = 49 });
    pack.Full = true;
    int inserted = 0;
    InventoryMoves.Move(wood, wood.Clone(), source, pack, 4, ref inserted);
    Check(inserted == 1 && pack.Wood == 50 && source.Wood == 3,
        "Partial merge puts the three rejected units back in the chest");
});

Run("Cancelled placement with no empty slots", (p, pack) =>
{
    var source = Chest(1, 4).GetInventory();
    pack.AddItem(new() { m_stack = 3, m_shared = new() { m_maxStackSize = 4 } });
    source.GetAllItems().Single().m_shared.m_maxStackSize = 4;
    pack.Full = true;
    var action = SupplyTransfer.Begin(p);
    Check(BuildingSupply.EnsurePieceRequirements(action, new Piece()) && pack.Wood == 4 && source.Wood == 3,
        "Placement fills the last space in an existing stack");
    SupplyTransfer.End(action, true);
    Check(pack.Wood == 3 && source.Wood == 4, "Cancellation refunds only the merged unit");
});

Run("Full backpack", (p, pack) =>
{
    var far = Chest(10, 5);
    pack.Full = true;
    var a = SupplyTransfer.Begin(p);
    Check(!BuildingSupply.EnsurePieceRequirements(a, new Piece()) && a.InventoryFull, "Full backpack blocks build");
    SupplyTransfer.End(a, true);
    a = SupplyTransfer.Begin(p);
    Check(CraftReservations.Hold(a, "Wood", -1, 3) == 3 && pack.Wood == 0, "Craft reservation needs no backpack slot");
    CraftReservations.ChargeHeld(pack, "Wood", -1, true, 2);
    SupplyTransfer.End(a, true);
    Check(far.GetInventory().Wood == 3, "Unused crafting units returned");
});

Run("Failed withdrawal", (p, pack) =>
{
    var far = Chest(10, 3);
    var a = SupplyTransfer.Begin(p);
    Check(!BuildingSupply.EnsurePieceRequirements(a, new Piece()), "Insufficient materials reject placement");
    SupplyTransfer.End(a, true);
    Check(pack.Wood == 0 && far.GetInventory().Wood == 3, "Partial withdrawal refunded");
    a = SupplyTransfer.Begin(p);
    CraftReservations.Hold(a, "Wood", -1, 3);
    far.accessible = false;
    SupplyTransfer.End(a, false);
    Check(pack.Wood == 3 && far.GetInventory().Wood == 0, "Lost access during cancelled craft returns materials to player");
});

Run("Craft planning", (p, pack) =>
{
    var far = Chest(10, 0);
    pack.AddItem(new() { m_stack = 3 });
    far.GetInventory().AddItem(new() { m_stack = 3, m_quality = 2 });
    SupplyContainers.Clear();
    var recipe = new Recipe();
    Check(CraftPlanner.PlanCraft(p, recipe, 1, 1) == null, "Different qualities cannot be combined");
    far.GetInventory().AddItem(new() { m_stack = 5 });
    SupplyContainers.Invalidate();
    var plan = CraftPlanner.PlanCraft(p, recipe, 1, 2);
    Check(plan.Count == 1 && plan[0].Amount == 5 && plan[0].Quality == 1, "Two crafts take only the shortfall");
    Check(CraftPlanner.PlanCraft(p, recipe, 1, 3) == null, "Too little for third craft");
    far.GetInventory().AddItem(new() { m_stack = 10, m_worldLevel = 0 });
    SupplyContainers.Invalidate();
    Check(CraftPlanner.PlanCraft(p, recipe, 1, 3) == null, "Lower world level excluded");
});

Run("Flagged materials", (p, pack) =>
{
    var chest = Chest(1, 4);
    chest.GetInventory().GetAllItems()[0].m_cheated = true;
    Check(SupplyContainers.Count(p, "Wood", -1, true) == 0, "Flagged wood excluded from stock");
    var a = SupplyTransfer.Begin(p);
    Check(!BuildingSupply.EnsurePieceRequirements(a, new Piece()), "Flagged wood cannot pay for placement");
    Check(CraftReservations.Hold(a, "Wood", -1, 4) == 0, "Flagged wood cannot pay for crafting");
    SupplyTransfer.End(a, true);
    pack.AddItem(new() { m_stack = 1, m_cheated = true });
    var ordinary = Chest(2, 3);
    a = SupplyTransfer.Begin(p);
    Check(BuildingSupply.EnsurePieceRequirements(a, new Piece()), "Normal supplies with flagged backpack stack");
    SupplyTransfer.End(a, true);
    Check(pack.GetAllItems().Single().m_cheated && !ordinary.GetInventory().GetAllItems().Single().m_cheated,
        "Refund preserves flags in both inventories");
});

Run("Unique items", (p, pack) =>
{
    var original = new ItemDrop.ItemData { m_stack = 1 };
    original.m_shared.m_maxStackSize = 1;
    pack.AddItem(original);
    var chest = Chest(1, 1);
    chest.GetInventory().GetAllItems()[0].m_shared.m_maxStackSize = 1;
    var a = SupplyTransfer.Begin(p);
    Check(SupplyTransfer.Pull(a, "Wood", -1, 1) == 1, "Borrow a nonstackable item");
    SupplyTransfer.End(a, true);
    Check(ReferenceEquals(pack.GetAllItems().Single(), original), "Refund leaves original item in backpack");
});

Run("Nested counting", (p, pack) =>
{
    var outer = SupplyScope.Raise(new Recipe());
    var stone = new Piece();
    stone.m_resources[0].m_resItem.m_itemData.m_shared.m_name = "Stone";
    var inner = SupplyScope.Raise(stone);
    Check(SupplyScope.IsRequirement("Stone") && !SupplyScope.IsRequirement("Wood"), "Inner scope restricts materials");
    SupplyScope.Lower(inner);
    Check(SupplyScope.IsRequirement("Wood"), "Returning from the inner scope restores recipe");
    SupplyScope.Suppress();
    Check(!SupplyScope.Counting, "Final payment ignores cached supplies");
    SupplyScope.Unsuppress();
    SupplyScope.Lower(outer);
    Check(!SupplyScope.Counting, "Counting ends outside requirements");
});

// Warm the methods before measuring the steady-state cost of disabled diagnostics.
static void ExerciseClosedLog()
{
    var id = SessionLog.Begin("build");
    SessionLog.CraftRequest("test", 1);
    SessionLog.Placement(id, true);
    SessionLog.Scan(0, "hammer", 1, 1, 1, 0, 0, 0);
    SessionLog.Discovery(0, 1, 1, "hammer", "cold");
}
ExerciseClosedLog();
var allocated = GC.GetAllocatedBytesForCurrentThread();
for (int i = 0; i < 1000; i++) ExerciseClosedLog();
Check(GC.GetAllocatedBytesForCurrentThread() == allocated && SessionLog.Begin("build") == 0,
    "Disabled diagnostic calls allocate no managed memory or trace IDs");

var logs = Path.Combine(AppContext.BaseDirectory, "session-test", Guid.NewGuid().ToString("N"));
SessionLog.Open(logs, error => throw new Exception(error));
Run("Session diagnostics", (player, pack) =>
{
    Chest(2, 5);
    var action = SupplyTransfer.Begin(player, "craft recipe=test");
    action.ObserveOutput("Axe", 1);
    var axe = new ItemDrop.ItemData { m_stack = 1 };
    axe.m_shared.m_name = "Axe";
    pack.AddItem(axe);
    CraftReservations.Hold(action, "Wood", -1, 3);
    CraftReservations.ChargeHeld(pack, "Wood", -1, true, 2);
    SupplyTransfer.End(action, true);
    using var file = File.Open(Directory.GetFiles(logs).Single(), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
    using var reader = new StreamReader(file);
    var lines = reader.ReadToEnd().TrimEnd().Split(Environment.NewLine).Where(line => line.Contains("action=")).ToArray();
    Check(lines.Length == 6 && lines[5].Contains("end exception=False"),
        "Completed transactions flush buffered records before shutdown");
    Check(lines[1].Contains("before=5 after=2 distance=2.000m") && lines[4].Contains("output=Axe quality=1 before=0 after=1 delta=1"),
        "Chest and crafted output changes are measured separately");
    Check(lines.All(line => line.Contains($"action={action.TraceId} ")) &&
        lines[1].Contains("reserved item=Wood units=3") &&
        lines[2].Contains("reserved-payment item=Wood units=2") &&
        lines[3].Contains("craft-refund item=Wood") && lines[3].EndsWith("units=1"),
        "Live log links reservation, consumption and refund");
});
SessionLog.CraftRequest("test", 1);
SessionLog.Placement(2, true);
SessionLog.Placement(3, false);
SessionLog.Close();
Check(File.ReadLines(Directory.GetFiles(logs).Single()).Last().Contains(
    "summary actions=1 craftRequests=1 chestPlacements=1 rejectedPlacements=1 scans=1"), "Session summary");
SessionLog.Open(logs, error => throw new Exception(error));
SessionLog.Close();
Check(Directory.GetFiles(logs).Length == 2, "Next launch preserves previous session");

var rangeLogs = Path.Combine(logs, "range");
SessionLog.Open(rangeLogs, error => throw new Exception(error), detailed: true);
Run("Chest status and range", (player, pack) =>
{
    var chest = Chest(10, 5);
    var busy = Chest(3, 2);
    busy.accessible = false;
    SupplyContainers.Refresh(player);
    Check(ChestStatus.InRange == 2 && ChestStatus.Available == 1, "In range differs from accessible");
    Check(ChestStatus.Hover(3, "in use").Contains("in use") && ChestStatus.Hover(10, null).Contains("10.0 m / 10 m"),
        "Chest hover includes reason and distance at the inclusive limit");
    Check(ChestStatus.Summary.Contains("2 nearby") && ChestStatus.Summary.Contains("3.0 m"),
        "Nearest nearby includes a busy chest");
    chest.position = new Vector3(10.01f);
    var action = SupplyTransfer.Begin(player);
    Check(SupplyTransfer.Pull(action, "Wood", -1, 1) == 0, "Fresh range check blocks withdrawals despite cached stock");
    SupplyTransfer.End(action, true);
    Check(ChestStatus.Available == 0 && ChestStatus.Hover(10.01f, "out of range").Contains(">10 m"), "Just beyond limit stays nearby");
    chest.position = new Vector3(0, 11);
    Time.time += 0.6f;
    Check(SupplyContainers.Count(player, "Wood", -1, true) == 0 && ChestStatus.InRange == 1,
        "Vertical distance excludes stock");
    chest.position = new Vector3(6, 8);
    Time.time += 0.6f;
    Check(SupplyContainers.Count(player, "Wood", -1, true) == 5 && ChestStatus.Available == 1,
        "Return to range restores supply without reselecting");
    busy.accessible = true;
    Time.time += 0.6f;
    SupplyContainers.Refresh(player);
    Check(ChestStatus.Available == 2, "Access restored without moving");
    Plugin.Candidates.Remove(busy);
    SupplyContainers.Invalidate();
    SupplyContainers.Refresh(player);
    Check(ChestStatus.TransferDistance(busy) == "unknown" && ChestStatus.Summary.Contains("1 nearby"),
        "Removing a candidate also removes its status");
    ChestStatus.Clear();
    Check(ChestStatus.Summary == null && ChestStatus.TransferDistance(chest) == "unknown", "Reset clears indicators");
});
SessionLog.Close();
var changes = File.ReadAllLines(Directory.GetFiles(rangeLogs).Single())
    .Where(line => line.Contains(" from=")).ToArray();
Check(changes.Length == 5 && changes.Count(x => x.Contains("to=out of range")) == 1 &&
    changes.Any(x => x.Contains("from=out of range to=available")) &&
    changes.Any(x => x.Contains("from=in use to=available")),
    "Log only initial states and changes, including access recovery");

Check(!DiscoveryPolicy.SearchDue(2.99f, 3.99f), "Reuse nearby candidates within time and movement limits");
Check(DiscoveryPolicy.SearchDue(3, 0) && DiscoveryPolicy.SearchDue(0, 4) && DiscoveryPolicy.SearchDue(-1, 0),
    "Repeat discovery after expiry, movement or clock reset");
string[] ore = { "tin", "copper" };
Check(StationInputs.Choose(ore, n => n == "copper", _ => throw new Exception("unexpected scan"), false,
    out var source) == null && source == "backpack", "Any carried input avoids discovery");
Check(StationInputs.Choose(ore, _ => false, _ => true, false, out source) == null && source == "ambiguous",
    "Never guess between stocked inputs");
Check(StationInputs.Choose(ore, _ => false, n => n == "tin", false, out source) == "tin",
    "Use the only stocked input");
string[] woods = { "fine", "$item_wood" };
Check(StationInputs.Choose(woods, _ => false, _ => true, true, out source) == "$item_wood" &&
    StationInputs.Choose(woods, _ => false, n => n == "fine", true, out source) == null,
    "Kiln pulls ordinary wood only");

Run("Station staging", (p, pack) =>
{
    var chest = Chest(2, 3);
    var a = SupplyTransfer.Begin(p);
    Check(SupplyTransfer.Pull(a, "Wood", -1, 1) == 1 && pack.Wood == 1, "Stage one input");
    SupplyTransfer.End(a, true);
    Check(chest.GetInventory().Wood == 3 && pack.Wood == 0, "Rejected input refunded");
    a = SupplyTransfer.Begin(p);
    SupplyTransfer.Pull(a, "Wood", -1, 1);
    var before = SupplyTransfer.DebitBaseline(pack, "Wood");
    pack.RemoveItem(pack.GetAllItems().Single(), 1);
    SupplyTransfer.RecordDebit(pack, "Wood", before);
    SupplyTransfer.End(a, true);
    Check(chest.GetInventory().Wood == 2 && pack.Wood == 0, "Accepted input charged exactly once");
    pack.Full = true;
    a = SupplyTransfer.Begin(p);
    Check(SupplyTransfer.Pull(a, "Wood", -1, 1) == 0 && a.InventoryFull && chest.GetInventory().Wood == 2,
        "No staging space leaves chest untouched");
    SupplyTransfer.End(a, true);
});

var snapshot = new StockSnapshot();
byte[] data = { 1, 8, 2 };
Check(!snapshot.Matches(data, out _), "Cold preview requires decoding");
snapshot.Remember(data, 27);
Check(snapshot.Matches(new byte[] { 1, 8, 2 }, out var savedUnits) && savedUnits == 27,
    "Identical payload reuses decoded units");
data[1] = 4;
Check(!snapshot.Matches(data, out _) && !snapshot.Matches(new byte[] { 1, 8 }, out _),
    "In-place mutation and truncation invalidate preview");

var samples = new TimingSamples();
Check(samples.Summary() == (0d, 0d), "No scans gives zero timings");
for (int i = 20; i >= 1; i--) samples.Add(i);
Check(samples.Summary() == (10.5d, 19d) && samples.Average == 10.5 && samples.Max == 20,
    "Median, nearest-rank p95, mean and peak");
samples.Add(21);
Check(samples.Summary() == (11d, 20d), "Odd-sized sample percentiles");

foreach (var mode in Enum.GetValues<AchievementCompatibility>())
{
    Check(!AchievementPolicy.CanIgnoreModdedFlag(mode, 0, false) &&
          !AchievementPolicy.CanIgnoreModdedFlag(mode, 1, false),
          $"{mode} requires a loaded Homestead plugin");
    Check(AchievementPolicy.CanIgnoreModdedFlag(mode, 1, true) == (mode != AchievementCompatibility.Vanilla),
          $"{mode} with Homestead alone");
    Check(AchievementPolicy.CanIgnoreModdedFlag(mode, 2, true) == (mode == AchievementCompatibility.AllowOtherMods),
          $"{mode} with another plugin loaded");
}
Check(!AchievementPolicy.CanIgnoreModdedFlag((AchievementCompatibility)99, 1, true),
    "Unknown achievement mode grants no exception");

for (int flags = 0; flags < 16; flags++)
    Check(AchievementPolicy.EligibleForStats((flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, (flags & 8) != 0)
        == (flags == 0), $"Achievement restrictions mask {flags}");

var perfLogs = Path.Combine(logs, "timings");
SessionLog.Open(perfLogs, error => throw new Exception(error), detailed: true);
var slow = System.Diagnostics.Stopwatch.GetTimestamp() - System.Diagnostics.Stopwatch.Frequency;
SessionLog.Discovery(slow, 200, 15, "hammer", "cold");
SessionLog.Scan(slow, "station-lookup", 15, 10, 12, 9, 31, 8);
SessionLog.Close();
var perf = File.ReadAllText(Directory.GetFiles(perfLogs).Single());
Check(perf.Contains("discovery trigger=hammer cause=cold") && perf.Contains("slow-scan trigger=station-lookup") &&
      perf.Contains("slowestChest=31") && perf.Contains("previewChecks=12 reused=9") &&
      perf.Contains("p95ScanMs=") && perf.Contains("medianDiscoveryMs="), "Discovery and slow scan diagnostics");

Run("Partial backpack payment", (p, pack) =>
{
    var chest = Chest(2, 10);
    pack.AddItem(new() { m_stack = 3 });
    var action = SupplyTransfer.Begin(p);
    Check(BuildingSupply.EnsurePieceRequirements(action, new Piece()) && chest.GetInventory().Wood == 9,
        "Only the missing unit is staged");
    int before = SupplyTransfer.DebitBaseline(pack, "Wood");
    foreach (var item in pack.GetAllItems().ToArray()) pack.RemoveItem(item, item.m_stack);
    SupplyTransfer.RecordDebit(pack, "Wood", before);
    SupplyTransfer.End(action, true);
    SupplyTransfer.End(action, true);
    Check(pack.Wood == 0 && chest.GetInventory().Wood == 9, "Mixed payment settles once");
});

Run("Interrupted action", (p, pack) =>
{
    var chest = Chest(3, 8);
    var action = SupplyTransfer.Begin(p);
    SupplyTransfer.Pull(action, "Wood", -1, 2);
    SupplyTransfer.End(action, false);
    Check(pack.Wood == 2 && chest.GetInventory().Wood == 6, "Interrupted staging keeps transferred units in backpack");
    action = SupplyTransfer.Begin(p);
    CraftReservations.Hold(action, "Wood", -1, 3);
    SupplyTransfer.End(action, false);
    Check(pack.Wood == 2 && chest.GetInventory().Wood == 6, "Interrupted reservation returns unspent units");
    Check(SupplyTransfer.Pull(action, "Wood", -1, 1) == 0 && CraftReservations.Hold(action, "Wood", -1, 1) == 0,
        "A closed action cannot withdraw more stock");
});

Run("Transfer guard", (p, pack) =>
{
    var source = Chest(1, 2).GetInventory();
    var stack = source.GetAllItems().Single();
    int moved = 0;
    pack.FailRead = true;
    try
    {
        InventoryMoves.Move(stack, stack.Clone(), source, pack, 1, ref moved);
        throw new Exception("Expected inventory read failure");
    }
    catch (InvalidOperationException)
    {
        Check(!InventoryMoves.InProgress && moved == 0 && source.Wood == 2,
            "Failed measurement releases transfer guard and preserves source");
    }
    pack.FailRead = false;
    InventoryMoves.Move(stack, stack.Clone(), source, pack, 1, ref moved);
    Check(!InventoryMoves.InProgress && moved == 1 && pack.Wood == 1 && source.Wood == 1,
        "The next transfer still works");
});

var compactLogs = Path.Combine(logs, "compact");
SessionLog.Open(compactLogs, error => throw new Exception(error));
SessionLog.Discovery(slow, 200, 15, "hammer", "cold");
SessionLog.Scan(slow, "hammer", 15, 10, 12, 9, 31, 8);
SessionLog.Close();
var compact = File.ReadAllText(Directory.GetFiles(compactLogs).Single());
Check(!compact.Contains("discovery trigger=") && compact.Contains("slow-scan trigger=hammer") &&
    compact.Contains("discoveries=1"), "Compact logs preserve slow scans and totals");

Run("Craft interruption after planning", (p, pack) =>
{
    var near = Chest(1, 2);
    var far = Chest(3, 2);
    var plan = CraftPlanner.PlanCraft(p, new Recipe(), 1, 1);
    Check(plan.Single().Amount == 4, "Two chests can cover one recipe");
    far.accessible = false;
    var action = SupplyTransfer.Begin(p);
    Check(CraftReservations.Hold(action, "Wood", 1, 4) == 2, "Lost access blocks the second withdrawal");
    CraftReservations.ReturnHeld(action);
    SupplyTransfer.End(action, true);
    Check(near.GetInventory().Wood == 2 && far.GetInventory().Wood == 2 && pack.Wood == 0,
        "Failed craft preparation restores the partial reservation exactly once");
});

Run("Single station input", (p, pack) =>
{
    var chest = Chest(2, 3);
    var fuel = StationInputs.Choose(new[] { "Wood" }, _ => false,
        name => SupplyContainers.Count(p, name, -1, true) > 0, false, out var reason);
    Check(fuel == "Wood" && reason == "chest", "Single fuel comes from available stock");
    chest.accessible = false;
    var action = SupplyTransfer.Begin(p);
    Check(SupplyTransfer.Pull(action, fuel, -1, 1) == 0 && chest.GetInventory().Wood == 3,
        "A stale preview cannot spend newly inaccessible fuel");
    SupplyTransfer.End(action, true);
    Check(StationInputs.Choose(new[] { "Dough", "Pie" }, _ => false, n => n == "Dough", false, out _) == "Dough",
        "Oven chooses the sole compatible stocked input");
});

var privacyLogs = Path.Combine(logs, "privacy");
SessionLog.Open(privacyLogs, error => throw new Exception(error));
SessionLog.Write("input=Wood\r\nforged-record");
var observedPlayer = new Player();
var observedAction = new SupplyAction(observedPlayer);
observedAction.ObserveOutput("Wood", 1);
SessionLog.Close();
observedPlayer.GetInventory().FailRead = true;
observedAction.ReportOutput();
Check(!SessionLog.Enabled, "Closing diagnostics mid-craft skips the final inventory read");
var records = File.ReadAllLines(Directory.GetFiles(privacyLogs).Single());
Check(records.Length == 2 && records[0].Contains("forged-record") && records[1].Contains("summary"),
    "Embedded line breaks cannot create additional log entries");

static ItemDrop Ingredient(string name, int amount)
{
    var item = new ItemDrop();
    item.m_itemData.m_shared.m_name = name;
    item.m_itemData.m_stack = amount;
    return item;
}

Run("Ingredient cycling", (player, pack) =>
{
    var tin = Ingredient("Tin", 2);
    var copper = Ingredient("Copper", 1);
    var ores = new[] { tin, copper, tin, Ingredient("Silver", 1) };
    var chest = Chest(1, 0).GetInventory();
    chest.AddItem(tin.m_itemData.Clone());
    chest.AddItem(copper.m_itemData.Clone());
    var smelter = new Smelter { m_conversion = ores.Select(i => new Conversion(i)).ToList() };
    var input = smelter.m_addOreSwitch = new Switch { Parent = smelter };
    player.Hover = input;
    Check(StationSelection.Resolve(input) == smelter &&
        StationSelection.Resolve(new Switch { Parent = smelter }) == null, "Only ore input can cycle");
    SupplyAction action = null;
    StationSupply.PullOne(player, smelter, ores, ref action);
    Check(action == null && StationSelection.For(smelter) == null, "Ambiguous use never silently selects");
    Check(!StationSelection.AllowUse(player, input, false), "Shift + Use consumes the key press");
    Check(!StationSelection.AllowUse(player, input, true) && !StationSelection.AllowUse(player, null, true),
        "Holding Use after releasing Shift does not advance or submit");
    Check(StationSelection.AllowUse(player, null, false), "Fresh normal Use reaches vanilla");
    Check(StationSelection.AllowUse(player, new Switch { Parent = smelter }, false),
        "Shift + Use on a fuel switch reaches vanilla");
    StationSelection.CheckFocus();
    Check(StationSelection.For(smelter) == "Tin" && StationSelection.Hover(smelter).Contains("1/2"),
        "Cycle ignores duplicate and missing inputs");
    StationSelection.Cycle(player, smelter);
    Check(StationSelection.For(smelter) == "Copper" && StationSelection.Hover(smelter).Contains("2/2") &&
          pack.GetAllItems().Count == 0 && chest.GetAllItems().Sum(x => x.m_stack) == 3,
        "Cycle displays the next input without consuming");
    StationSelection.Cycle(player, smelter);
    Check(StationSelection.For(smelter) == "Tin", "Cycle wraps");
    StationSelection.Cycle(player, smelter);
    StationSupply.PullOne(player, smelter, ores, ref action);
    Check(pack.GetAllItems().Single().m_shared.m_name == "Copper", "Only selected input staged");
    SupplyTransfer.End(action, true);
    StationSelection.Settle(action);
    Check(StationSelection.Hover(smelter).Contains("Copper (1)") && !pack.GetAllItems().Any(),
        "Rejected staging preserves count and selection");
    action = null;
    StationSupply.PullOne(player, smelter, ores, ref action);
    var before = SupplyTransfer.DebitBaseline(pack, "Copper");
    pack.RemoveItem(pack.GetAllItems().Single(), 1);
    SupplyTransfer.RecordDebit(pack, "Copper", before);
    SupplyTransfer.End(action, true);
    StationSelection.Settle(action);
    action = null;
    StationSupply.PullOne(player, smelter, ores, ref action);
    Check(action == null && StationSelection.Hover(smelter).Contains("Copper (0)") &&
          chest.GetAllItems().Sum(x => x.m_stack) == 2, "Depletion stops instead of switching");
    Check(!StationSelection.AllowUse(player, null, true), "Depletion blocks held-key repeats");
    StationSelection.Cycle(player, smelter);
    Check(StationSelection.For(smelter) == "Tin" && StationSelection.For(new Smelter()) == null,
        "Manual cycle after depletion, scoped to one station");
    player.Hover = null;
    StationSelection.CheckFocus();
    Check(StationSelection.For(smelter) == null, "Looking away forgets the selection");
    smelter.name = "charcoal_kiln(Clone)";
    Check(!StationSelection.Resolve(input), "No cycling into special woods");
});

Run("Station selection guards", (player, pack) =>
{
    var items = new[] { Ingredient("Wood", 1), Ingredient("Other", 1) };
    var conversions = items.Select(i => new Conversion(i)).ToList();
    var station = new Fermenter { m_conversion = conversions };
    var rack = new CookingStation { m_conversion = conversions };
    Check(StationSelection.Resolve(station) == station && StationSelection.Resolve(rack) == rack,
        "Fermenter and cooking rack inputs recognised");
    rack.m_addFoodSwitch = new Switch { Parent = rack };
    Check(StationSelection.Resolve(rack.m_addFoodSwitch) == rack && !StationSelection.Resolve(rack),
        "Oven selection uses only its food switch");
    Chest(2, 4);
    station.View.Owner = false;
    StationSelection.Cycle(player, station);
    Check(StationSelection.For(station) == null, "Remote ownership blocks selection");
    station.View.Owner = true;
    pack.AddItem(items[1].m_itemData.Clone());
    StationSelection.Cycle(player, station);
    Check(StationSelection.For(station) == null, "Backpack priority preserved");
    pack.GetAllItems().Clear();
    SupplyAction action = null;
    StationSupply.PullOne(player, station, items, ref action);
    Check(StationSelection.For(station) == "Wood" && pack.Wood == 1, "Only available choice works immediately");
    SupplyTransfer.End(action, true);
    StationSelection.Settle(action);
    StationSelection.Reset();
    Check(StationSelection.For(station) == null, "Session reset removes selection");
});

Run("Disabled supply", (player, pack) =>
{
    var chest = Chest(1, 5).GetInventory();
    chest.FailRead = true;
    SupplyAction action = null;
    StationSupply.PullOne(player, new Fermenter(), new[] { Ingredient("Wood", 1) }, ref action);
    Check(action == null && pack.Wood == 0, "Inactive station use skips chest inventory and transfers");
    var frame = SupplyScope.Raise(new Piece());
    Check(!SupplyScope.Counting, "Inactive requirements skip chest counts");
    SupplyScope.Lower(frame);
}, enableSupply: false);
