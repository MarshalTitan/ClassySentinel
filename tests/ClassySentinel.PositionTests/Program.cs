using System.Numerics;
using System.Text.Json;
using ClassySentinel;

var tests = new (string Name, Action Run)[]
{
    ("Class Swap appearance preserves old defaults and round-trips all percentages through reload and Hub", SwapOptionsTests.Run),
    ("Floating button stays in bounds and separates clicks from drags", LauncherPlacementTests.Run),
    ("Both inputs close only after exact confirmation at all eleven delay settings", TestDelays),
    ("Retries, cancellation, timeouts and reopened panels invalidate old deadlines", TestSessions),
    ("Compact limits and launcher settings survive a reload", TestLauncherConfig),
    ("Hub preferences round-trip and reject unsafe values without partial writes", TestLauncherBackup),
    ("Exact loadouts and job history survive reload without slot substitution", () =>
    {
        var source=new Configuration();
        var book=source.Books["local"]=new GearBook();
        var first=Gearset(1,19,"Tank");
        var entry=book.Ensure(first);entry.Favourite=true;entry.Note="local-only";
        book.Observe(first);
        if(book.Observe(first))throw new Exception("Spurious change");
        book.Observe(Gearset(2,19,"Tank II"));
        if(book.Recent.Count!=1 || book.Find(Gearset(1,19,"Changed"))!=null)throw new Exception("Slot drift");
        var copy=JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(source))!;
        if(copy.Books["local"].Find(first)?.Note!="local-only")throw new Exception("Persistence");
        var portable=PanelOptions.Export(source);
        if(portable.Contains("local") || PanelOptions.Restore(copy,portable.Replace("Scale","Bad"),true))throw new Exception("Private settings");
        source.ButtonSize=61;
        if(!PanelOptions.Restore(source,portable,false) || source.ButtonSize!=61 ||
            !PanelOptions.Restore(source,portable,true) || source.ButtonSize!=40)throw new Exception("Preview or restore");
    }),
    ("Optional D-pad wrapping preserves clamping by default", () =>
    {
        if(GearBook.Next(0,-1,3,false)!=0 || GearBook.Next(0,-1,3,true)!=2 || GearBook.Next(2,1,3,true)!=0 ||
            GearBook.Next(2,1,3,false)!=2 || GearBook.Next(0,-1,0,true)!=0)throw new Exception("Navigation");
    }),
    ("Hub summary only exposes current job code and gear set count", () =>
    {
        if (HubSummary.Format("MCH", 1) != "Current job · MCH\n1 gear set" ||
            HubSummary.Format(null, -3) != "Job unavailable\n0 gear sets" ||
            HubSummary.Format("A\nB", 20) != "Job unavailable\n20 gear sets" ||
            HubSummary.Format(new string('A', 161), int.MaxValue).Length > 160)
            throw new Exception("Unsafe or unexpected dashboard values.");
    }),
    ("keeps a valid saved position unchanged", () => AssertPosition(
        new Vector2(1400f, 700f),
        PanelPositionPolicy.KeepReachable(
            new Vector2(1400f, 700f),
            new Vector2(180f, 220f),
            Vector2.Zero,
            new Vector2(1920f, 1080f),
            new Vector2(420f, 280f)))),
    ("keeps a bottom-right panel reachable after a display shrink", () => AssertPosition(
        new Vector2(860f, 440f),
        PanelPositionPolicy.KeepReachable(
            new Vector2(1400f, 700f),
            new Vector2(180f, 220f),
            Vector2.Zero,
            new Vector2(1280f, 720f),
            new Vector2(420f, 280f)))),
    ("clamps a completely off-screen position", () => AssertPosition(
        new Vector2(1500f, 800f),
        PanelPositionPolicy.KeepReachable(
            new Vector2(4000f, 3000f),
            new Vector2(180f, 220f),
            new Vector2(100f, 50f),
            new Vector2(1800f, 1000f),
            new Vector2(400f, 250f)))),
    ("clamps coordinates above and left of the work area", () => AssertPosition(
        new Vector2(100f, 50f),
        PanelPositionPolicy.KeepReachable(
            new Vector2(-900f, -500f),
            new Vector2(180f, 220f),
            new Vector2(100f, 50f),
            new Vector2(1800f, 1000f),
            new Vector2(400f, 250f)))),
    ("uses the fallback for invalid saved coordinates", () => AssertPosition(
        new Vector2(180f, 220f),
        PanelPositionPolicy.KeepReachable(
            new Vector2(float.NaN, float.PositiveInfinity),
            new Vector2(180f, 220f),
            Vector2.Zero,
            new Vector2(1920f, 1080f),
            new Vector2(420f, 280f)))),
    ("anchors an oversized panel in the work area", () => AssertPosition(
        new Vector2(100f, 50f),
        PanelPositionPolicy.KeepReachable(
            new Vector2(900f, 600f),
            new Vector2(180f, 220f),
            new Vector2(100f, 50f),
            new Vector2(800f, 600f),
            new Vector2(1200f, 900f)))),
    ("migrates existing users explicitly to Classic", () => AssertThemeMigration(
        initialVersion: 4,
        initialTheme: ThemeMigrationPolicy.Classic,
        expectedChanged: true,
        expectedVersion: 5,
        expectedTheme: ThemeMigrationPolicy.Classic)),
    ("defers theme migration until legacy gear sets migrate", () => AssertThemeMigration(
        initialVersion: 3,
        initialTheme: ThemeMigrationPolicy.Modern,
        expectedChanged: false,
        expectedVersion: 3,
        expectedTheme: ThemeMigrationPolicy.Modern)),
    ("preserves an explicit Modern selection", () => AssertThemeMigration(
        initialVersion: 5,
        initialTheme: ThemeMigrationPolicy.Modern,
        expectedChanged: false,
        expectedVersion: 5,
        expectedTheme: ThemeMigrationPolicy.Modern)),
    ("persists the Modern compact-header state and restore size", () => AssertModernWindowStatePersists(ThemeMigrationPolicy.Modern)),
    ("persists the Obsidian compact header and restore size", () => AssertModernWindowStatePersists(ThemeMigrationPolicy.Obsidian)),
    ("new installs use Obsidian while older files retain Classic", () =>
    {
        if (Configuration.CreateNew().Theme != ThemeMigrationPolicy.Obsidian ||
            new Configuration().Theme != ThemeMigrationPolicy.Classic)
            throw new InvalidOperationException("Theme defaults do not distinguish old configurations.");
    }),
    ("preserves Obsidian on reload", () => AssertThemeMigration(
        initialVersion: 5,
        initialTheme: ThemeMigrationPolicy.Obsidian,
        expectedChanged: false,
        expectedVersion: 5,
        expectedTheme: ThemeMigrationPolicy.Obsidian)),
    ("normalizes an invalid theme to Classic", () => AssertThemeMigration(
        initialVersion: 5,
        initialTheme: 99,
        expectedChanged: true,
        expectedVersion: 5,
        expectedTheme: ThemeMigrationPolicy.Classic)),
    ("repairs null saved gear-set references without removing valid entries", AssertNullReferencesAreRepaired),
    ("repairs null saved gear-set collections", AssertNullCollectionsAreRepaired),
    ("treats a null exact gear-set lookup as no match", AssertNullLookupIsSafe),
    ("keeps a valid unavailable gear-set reference", AssertUnavailableReferenceIsPreserved),
    ("keeps a normal valid gear-set configuration unchanged", AssertValidConfigurationIsUnchanged),
    ("persists repaired gear-set references across restart", AssertRepairPersists),
};

foreach (var test in tests)
{
    test.Run();
    Console.WriteLine($"PASS: {test.Name}");
}

Console.WriteLine($"{tests.Length} regression tests passed.");

static void AssertPosition(Vector2 expected, Vector2 actual)
{
    if (Vector2.DistanceSquared(expected, actual) >= 0.0001f)
        throw new InvalidOperationException($"Expected {expected}, received {actual}.");
}

static void AssertThemeMigration(
    int initialVersion,
    int initialTheme,
    bool expectedChanged,
    int expectedVersion,
    int expectedTheme)
{
    var version = initialVersion;
    var theme = initialTheme;
    var changed = ThemeMigrationPolicy.Apply(ref version, ref theme);
    if (changed != expectedChanged || version != expectedVersion || theme != expectedTheme)
    {
        throw new InvalidOperationException(
            $"Expected changed={expectedChanged}, version={expectedVersion}, theme={expectedTheme}; " +
            $"received changed={changed}, version={version}, theme={theme}.");
    }
}

static void AssertModernWindowStatePersists(int theme)
{
    var configuration = new Configuration
    {
        Theme = theme,
        ModernWindowCollapsed = true,
        ModernExpandedWidth = 930f,
        ModernExpandedHeight = 740f,
    };

    var json = JsonSerializer.Serialize(configuration);
    var reloaded = JsonSerializer.Deserialize<Configuration>(json)
                   ?? throw new InvalidOperationException("Modern window state did not deserialize.");
    if (reloaded.Theme != theme || !reloaded.ModernWindowCollapsed
        || reloaded.ModernExpandedWidth != 930f
        || reloaded.ModernExpandedHeight != 740f)
    {
        throw new InvalidOperationException("Modern compact-header state or restore size did not persist.");
    }
}

static void AssertNullReferencesAreRepaired()
{
    var validDefault = Reference(2, 19, "WAR");
    var validExtra = Reference(3, 19, "WAR Alt");
    var validHidden = Reference(4, 24, "WHM");
    var configuration = JsonSerializer.Deserialize<Configuration>(
        """
        {
          "DefaultGearsetEntries": {
            "19": { "GearsetId": 2, "ClassJobId": 19, "GearsetName": "WAR" },
            "24": null
          },
          "AdditionalGearsets": [
            { "GearsetId": 3, "ClassJobId": 19, "GearsetName": "WAR Alt" },
            null,
            { "GearsetId": -1, "ClassJobId": 0, "GearsetName": "" }
          ],
          "HiddenDefaultGearsets": [
            { "GearsetId": 4, "ClassJobId": 24, "GearsetName": "WHM" },
            null
          ]
        }
        """) ?? throw new InvalidOperationException("Malformed configuration did not deserialize.");

    if (!configuration.TryRepairSavedGearsetReferences())
        throw new InvalidOperationException("Expected malformed references to be repaired.");
    if (configuration.DefaultGearsetEntries.Count != 1
        || !configuration.DefaultGearsetEntries[19].Equals(validDefault)
        || configuration.AdditionalGearsets.Count != 1
        || !configuration.AdditionalGearsets[0].Equals(validExtra)
        || configuration.HiddenDefaultGearsets.Count != 1
        || !configuration.HiddenDefaultGearsets[0].Equals(validHidden))
    {
        throw new InvalidOperationException("Repair did not preserve every valid saved reference.");
    }
}

static void AssertNullCollectionsAreRepaired()
{
    var configuration = JsonSerializer.Deserialize<Configuration>(
        """
        {
          "DefaultGearsetEntries": null,
          "AdditionalGearsets": null,
          "HiddenDefaultGearsets": null
        }
        """) ?? throw new InvalidOperationException("Null collections did not deserialize.");

    if (!configuration.TryRepairSavedGearsetReferences()
        || configuration.DefaultGearsetEntries is null
        || configuration.AdditionalGearsets is null
        || configuration.HiddenDefaultGearsets is null)
    {
        throw new InvalidOperationException("Null saved-reference collections were not repaired.");
    }
}

static void AssertUnavailableReferenceIsPreserved()
{
    var unavailable = Reference(7, 35, "BLU Solo");
    var configuration = new Configuration();
    configuration.AdditionalGearsets.Add(unavailable);

    if (configuration.TryRepairSavedGearsetReferences())
        throw new InvalidOperationException("A valid unavailable reference was treated as malformed.");
    if (GearsetReferenceLookup.FindExact(Array.Empty<GearsetInfo>(), unavailable) is not null)
        throw new InvalidOperationException("An unavailable reference unexpectedly matched a live gear set.");
    if (!configuration.AdditionalGearsets.Contains(unavailable))
        throw new InvalidOperationException("A valid unavailable reference was removed.");
}

static void AssertNullLookupIsSafe()
{
    if (GearsetReferenceLookup.FindExact(new[] { Gearset(1, 19, "WAR") }, null) is not null)
        throw new InvalidOperationException("A null saved reference unexpectedly resolved.");
}

static void AssertValidConfigurationIsUnchanged()
{
    var live = Gearset(9, 37, "GNB");
    var reference = GearsetReference.From(live);
    var configuration = new Configuration();
    configuration.DefaultGearsetEntries[live.ClassJobId] = reference;
    configuration.AdditionalGearsets.Add(Reference(10, 37, "GNB Alt"));
    configuration.HiddenDefaultGearsets.Add(reference);

    if (configuration.TryRepairSavedGearsetReferences())
        throw new InvalidOperationException("A normal valid configuration was modified.");
    if (!Reference(9, 37, "GNB").Equals(reference)
        || GearsetReferenceLookup.FindExact(new[] { live }, reference) != live)
    {
        throw new InvalidOperationException("A valid exact gear-set reference no longer resolves correctly.");
    }
}

static void AssertRepairPersists()
{
    var valid = Reference(12, 22, "DRG");
    var configuration = new Configuration();
    configuration.DefaultGearsetEntries[22] = valid;
    configuration.AdditionalGearsets.Add(null!);
    configuration.HiddenDefaultGearsets.Add(Reference(13, 22, "DRG Alt"));

    if (!configuration.TryRepairSavedGearsetReferences())
        throw new InvalidOperationException("Expected the source configuration to be repaired.");

    var json = JsonSerializer.Serialize(configuration);
    var reloaded = JsonSerializer.Deserialize<Configuration>(json)
                   ?? throw new InvalidOperationException("Repaired configuration did not deserialize.");
    if (reloaded.TryRepairSavedGearsetReferences()
        || reloaded.DefaultGearsetEntries.Count != 1
        || !reloaded.DefaultGearsetEntries[22].Equals(valid)
        || reloaded.AdditionalGearsets.Count != 0
        || reloaded.HiddenDefaultGearsets.Count != 1)
    {
        throw new InvalidOperationException("The repaired configuration did not persist cleanly.");
    }
}

static GearsetReference Reference(int gearsetId, uint classJobId, string name)
    => new()
    {
        GearsetId = gearsetId,
        ClassJobId = classJobId,
        GearsetName = name,
    };

static GearsetInfo Gearset(int gearsetId, uint classJobId, string name)
    => new(
        gearsetId,
        classJobId,
        name,
        "Job",
        "JOB",
        0,
        0,
        0,
        JobCategory.Tank,
        RoleHue.Tank);

static void TestDelays()
{
    var live = Gearset(4, 19, "Set");
    var target = GearsetReference.From(live);
    foreach (var controller in new[] { false, true })
    for (var steps = 0; steps <= 10; steps++)
    {
        var c = new Configuration
        {
            MouseDelaySteps = controller ? (steps + 1) % 11 : steps,
            ControllerDelaySteps = controller ? steps : (steps + 1) % 11,
        };
        var panel = new PanelSession();
        if (!controller) panel.Open(fromButton: true);
        panel.EquipRequested(target, controller, c, 500);
        panel.Update(510, live, 20);
        panel.Update(520, Gearset(5, 19, "Set"), 19);
        panel.Update(530, Gearset(4, 19, "Renamed"), 19);
        panel.Update(540, Gearset(4, 23, "Set"), 19);
        panel.Update(1000, null, 0);
        if (!panel.NeedsConfirmation || !panel.IsOpen || panel.FromButton == controller)
            throw new Exception("Premature close or incorrect opening mode");
        panel.Update(1400, live, 19);
        if (panel.NeedsConfirmation) throw new Exception("Exact set did not confirm");
        var end = 1400 + 500 * steps;
        if (steps > 0)
        {
            panel.Update(end - 1, live, 19);
            if (!panel.IsOpen) throw new Exception("Panel closed early");
        }
        else if (panel.IsOpen) throw new Exception("Immediate dismissal missed confirmation");
        panel.Update(end, null, 0);
        if (panel.IsOpen || panel.FromButton) throw new Exception("Missed close deadline");
    }
}

static void TestSessions()
{
    var c = new Configuration { MouseDelaySteps = 2 };
    var panel = new PanelSession();
    var first = Gearset(1, 19, "A");
    var second = Gearset(2, 19, "B");
    void Start(GearsetInfo g, long now)
    {
        panel.EquipRequested(GearsetReference.From(g), false, c, now);
        panel.Update(now, g, 19);
    }
    Start(first, 0);
    Start(second, 800);
    panel.Update(1000, null, 0);
    if (!panel.IsOpen) throw new Exception("Earlier deadline closed newer swap");
    panel.CancelTimer(); // Rejected retry
    panel.Update(2000, null, 0);
    if (!panel.IsOpen) throw new Exception("Rejected retry closed panel");
    Start(first, 3000);
    panel.Close();
    panel.Open(true);
    panel.Update(4100, null, 0);
    if (!panel.FromButton || !panel.IsOpen) throw new Exception("Stale close crossed reopen");
    panel.EquipRequested(GearsetReference.From(first), false, c, 4200);
    panel.Update(9300, first, 19);
    panel.Update(15000, first, 19);
    if (!panel.IsOpen || panel.NeedsConfirmation) throw new Exception("Late swap dismissed panel");
    panel.EquipRequested(GearsetReference.From(first), false, c, 15500);
    panel.Close();
    panel.Update(15600, first, 19);
    if (panel.IsOpen || panel.NeedsConfirmation) throw new Exception("Close leaked pending swap");
}

static void TestLauncherConfig()
{
    var c = JsonSerializer.Deserialize<Configuration>("{}")!;
    if (c.ShowLauncherButton || c.LauncherSize != 32 || c.ControllerDelaySteps != 0 || c.MouseDelaySteps != 1)
        throw new Exception("Existing config lost defaults");
    c.ShowLauncherButton = c.LauncherLocked = true;
    c.LauncherPosition = new() { X = .3f, Y = .7f };
    c.PanelPosition = new() { X = 324, Y = 511 };
    c.LauncherSize = 2;
    c.PanelScale = .1f;
    c.ButtonSize = 10;
    c.ControllerDelaySteps = 14;
    c.MouseDelaySteps = -1;
    LauncherOptions.Normalize(c);
    var copy = JsonSerializer.Deserialize<Configuration>(JsonSerializer.Serialize(c))!;
    if (!copy.ShowLauncherButton || !copy.LauncherLocked || copy.LauncherSize != 18 ||
        copy.PanelScale != .4f || copy.ButtonSize != 20 || copy.ControllerDelaySteps != 10 ||
        copy.MouseDelaySteps != 0 || copy.LauncherPosition is not { X: .3f, Y: .7f } ||
        copy.PanelPosition is not { X: 324, Y: 511 })
        throw new Exception("Launcher reload");
    copy.PanelScale = float.NaN;
    copy.ButtonSize = float.PositiveInfinity;
    copy.LauncherSize = int.MaxValue;
    copy.LauncherPosition.X = float.NaN;
    LauncherOptions.Normalize(copy);
    if (copy.PanelScale != 1 || copy.ButtonSize != 40 || copy.LauncherSize != 72 || copy.LauncherPosition != null)
        throw new Exception("Bad config bounds");
}

static void TestLauncherBackup()
{
    var source = new Configuration
    {
        ButtonSize = 20, PanelScale = .4f, LauncherSize = 18, ShowLauncherButton = true,
        LauncherLocked = true, MouseDelaySteps = 10, ControllerDelaySteps = 4,
        LauncherPosition = new() { X = .7f, Y = .3f },
    };
    var dest = new Configuration { LauncherPosition = new() { X = .4f, Y = .2f } };
    var portable = PanelOptions.Export(source);
    using var doc = JsonDocument.Parse(portable);
    if (doc.RootElement.EnumerateObject().Any(p =>
        p.Name.Contains("key", StringComparison.OrdinalIgnoreCase) ||
        p.Value.ValueKind is not (JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)))
        throw new Exception("Hub requires flat safe preferences");
    if (!PanelOptions.Restore(dest, portable, false) || dest.ShowLauncherButton ||
        !PanelOptions.Restore(dest, portable, true) || PanelOptions.Export(dest) != portable ||
        dest.LauncherPosition?.X != .4f) throw new Exception("Portable preview, restore or local anchor");
    var old = """{"ButtonSize":40,"PanelScale":1,"ButtonsPerRow":8,"Headers":true,"Wrap":false,"Swap":false,"Start":0}""";
    if (!PanelOptions.Restore(dest, old, true) || dest.ButtonSize != 40 || dest.MouseDelaySteps != 10 ||
        !dest.ShowLauncherButton || dest.ControllerDelaySteps != 4) throw new Exception("Legacy restore");
    var valid = JsonSerializer.Deserialize<PanelOptions>(portable)!;
    foreach (var bad in new[] { valid with { MouseDelay = 11 }, valid with { ControllerDelay = -1 },
        valid with { ButtonSize = 19 }, valid with { PanelScale = .39f }, valid with { LauncherSize = 73 } })
        if (PanelOptions.Restore(dest, JsonSerializer.Serialize(bad), true) || dest.ButtonSize != 40)
            throw new Exception("Invalid preference applied");
}
