using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class SystemsAudit233To241Tests : IDisposable
{
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), $"syt-233-241-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "OnTheAccount.slnx"))
               && !File.Exists(Path.Combine(dir.FullName, "README.md")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    // =========================================================================
    // #233 — Platform & Language Support (SYT-009, SYT-029)
    // =========================================================================

    [Fact]
    public void Issue233_InvariantCultureFormatting_PreventsMixedLanguageDatesUnderNonEnglishLocale()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        var spanish = CultureInfo.GetCultureInfo("es-ES");
        var saves = new SaveFolder(tempDir);
        var career = new Career(GameData.Rules, 7, captain: "Anne Bonny");
        career.State.Log.Add(new LogLine(0, LogKind.Port, "Signed articles"));
        saves.Write("Anne Bonny - latest", career.Save());

        try
        {
            CultureInfo.CurrentCulture = spanish;
            CultureInfo.CurrentUICulture = spanish;

            var summary = saves.Describe("Anne Bonny - latest", GameData.Rules.Data.Start.Year);
            var progress = saves.DescribeProgress("Anne Bonny - latest", GameData.Rules.Data.Start.Year);

            Assert.Contains("1 Mar 1690", summary, StringComparison.Ordinal);
            Assert.Contains("1 Mar 1690", progress, StringComparison.Ordinal);
            Assert.DoesNotContain("mar.", summary, StringComparison.OrdinalIgnoreCase);

            // Negative control: raw Spanish culture formatting differs from invariant English,
            // proving this assertion catches accidental CurrentCulture formatting.
            var localized = career.Date.ToString("d MMM yyyy", spanish);
            Assert.NotEqual("1 Mar 1690", localized);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    [Fact]
    public void Issue233_ExportPresetProjectAndReadme_DeclareMacOsArm64MinVersionAndEnglishOnlyPolicy()
    {
        var root = RepoRoot();
        var exportPresets = File.ReadAllText(Path.Combine(root, "game", "export_presets.cfg"));
        var projectGodot = File.ReadAllText(Path.Combine(root, "game", "project.godot"));
        var readme = File.ReadAllText(Path.Combine(root, "README.md"));
        var mainCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "Main.cs"));

        Assert.Contains("platform=\"macOS\"", exportPresets, StringComparison.Ordinal);
        Assert.Contains("binary_format/architecture=\"arm64\"", exportPresets, StringComparison.Ordinal);
        Assert.Contains("application/min_macos_version_arm64=\"27.3\"", exportPresets, StringComparison.Ordinal);
        Assert.DoesNotContain("locale/translations=PackedStringArray(\"", projectGodot, StringComparison.Ordinal);
        Assert.Contains("macOS 27.3", readme, StringComparison.Ordinal);
        Assert.Contains("clean-install", readme, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("English only", readme, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CultureInfo.InvariantCulture", mainCs, StringComparison.Ordinal);
    }

    // =========================================================================
    // #234 — Career Record Return Navigation (SYT-001, SYT-002, SYT-033)
    // =========================================================================

    [Fact]
    public void Issue234_DirectCareerRecordShortcuts_AreClashFreeInFullAndCompactLayouts()
    {
        var entries = StandardLayoutEntries();
        var emptyCustom = new Dictionary<string, string?>();

        var full = ControlLayoutPreview.Build(compact: false, entries, emptyCustom);
        var compact = ControlLayoutPreview.Build(compact: true, entries, emptyCustom);

        Assert.Contains(full, l => l.Action == "logbook" && l.EffectiveKeys == "F4" && l.Clashes.Length == 0);
        Assert.Contains(full, l => l.Action == "treasure" && l.EffectiveKeys == "F5" && l.Clashes.Length == 0);
        Assert.Contains(full, l => l.Action == "encyclopedia" && l.EffectiveKeys == "F8" && l.Clashes.Length == 0);
        Assert.Contains(full, l => l.Action == "quest_log" && l.EffectiveKeys == "F11" && l.Clashes.Length == 0);

        Assert.Contains(compact, l => l.Action == "logbook" && l.EffectiveKeys == "Shift+O" && l.Clashes.Length == 0);
        Assert.Contains(compact, l => l.Action == "treasure" && l.EffectiveKeys == "Shift+T" && l.Clashes.Length == 0);
        Assert.Contains(compact, l => l.Action == "encyclopedia" && l.EffectiveKeys == "Shift+P" && l.Clashes.Length == 0);
        Assert.Contains(compact, l => l.Action == "quest_log" && l.EffectiveKeys == "Shift+J" && l.Clashes.Length == 0);

        // Negative control: binding Captain's log to J clashes with Ship's papers during sailing.
        var clash = ControlLayoutPreview.Build(compact: false, entries, new Dictionary<string, string?> { ["logbook"] = "J" });
        Assert.Contains(clash, l => l.Action == "logbook" && l.Clashes.Contains("Ship's papers"));
    }

    [Fact]
    public void Issue234_RetirementRoll_RetainsAndRanksRecords_AndIgnoresCorruptEntry()
    {
        var roll = new CareerRoll(tempDir);
        var first = new Career(GameData.Rules, 7, captain: "Captain Avery");
        first.AssignCareerRecord();
        first.Company.Chest = 500;
        first.Company.Fortune = 8_000;
        Assert.True(first.Retire().Done);
        roll.Record(first);

        var second = new Career(GameData.Rules, 19, captain: "Captain Morgan");
        second.AssignCareerRecord();
        second.Company.Chest = 500;
        second.Company.Fortune = 40_000;
        Assert.True(second.Retire().Done);
        roll.Record(second);

        // Negative control: a malformed .retired file in the folder must not crash or erase valid roll entries.
        File.WriteAllText(Path.Combine(tempDir, "corrupt.retired"), "{ invalid json");

        var entries = roll.Top();
        Assert.Equal(2, entries.Count);
        Assert.Equal("Captain Morgan", entries[0].Captain);
        Assert.Equal("Captain Avery", entries[1].Captain);
        Assert.True(entries[0].Score >= entries[1].Score);
    }

    [Fact]
    public void Issue234_SheetReturnNavigation_PreservesScrollAndFooterFocusInUiSource()
    {
        var root = RepoRoot();
        var sheetsCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "ui", "Sheets.cs"));
        var papersCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "career", "PapersSheet.cs"));
        var stageCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "career", "CareerStage.cs"));

        Assert.Contains("keptScroll = scroll.ScrollVertical;", sheetsCs, StringComparison.Ordinal);
        Assert.Contains("EnsureControlVisible", sheetsCs, StringComparison.Ordinal);
        Assert.Contains("savedScroll", papersCs, StringComparison.Ordinal);
        Assert.Contains("Controls.JustPressed(\"logbook\")", stageCs, StringComparison.Ordinal);
        Assert.Contains("Controls.JustPressed(\"treasure\")", stageCs, StringComparison.Ordinal);
        Assert.Contains("Controls.JustPressed(\"encyclopedia\")", stageCs, StringComparison.Ordinal);
    }

    // =========================================================================
    // #235 — Helm Orders & Activity Controls (SYT-003, SYT-004, SYT-005)
    // =========================================================================

    [Fact]
    public void Issue235_ControlLayoutPreview_FormatsReadableKeys_ReflectsCustomOverrides_AndRevertsOnReset()
    {
        var entries = StandardLayoutEntries();
        var custom = new Dictionary<string, string?>
        {
            ["quest_log"] = "F9",
            ["rivals"] = "Shift+N",
        };

        var full = ControlLayoutPreview.Build(compact: false, entries, custom);
        var compact = ControlLayoutPreview.Build(compact: true, entries, custom);

        Assert.Contains(full, l => l.Action == "shot_round" && l.EffectiveKeys == "1 / R");
        Assert.Contains(full, l => l.Action == "quest_log" && l.EffectiveKeys == "F9" && l.LayoutDefaultOverride == "F11");
        Assert.Contains(compact, l => l.Action == "quest_log" && l.EffectiveKeys == "F9" && l.LayoutDefaultOverride == "Shift+J");
        Assert.Contains(full, l => l.Action == "rivals" && l.EffectiveKeys == "Shift+N" && l.IsCustomNonLayout);

        // Reset custom bindings -> layout defaults cleanly restored and non-layout override disappears.
        custom.Clear();
        var resetFull = ControlLayoutPreview.Build(compact: false, entries, custom);
        Assert.Contains(resetFull, l => l.Action == "quest_log" && l.EffectiveKeys == "F11" && l.LayoutDefaultOverride is null);
        Assert.DoesNotContain(resetFull, l => l.Action == "rivals");

        // Negative controls: overlapping scopes clash; disjoint scopes do not false-positive clash.
        var clash = ControlLayoutPreview.Build(compact: false, entries, new Dictionary<string, string?> { ["port"] = "Space" });
        Assert.Contains(clash, l => l.Action == "port" && l.Clashes.Contains("Fire"));

        var disjoint = ControlLayoutPreview.Build(compact: false, entries, new Dictionary<string, string?> { ["shot_round"] = "F4" });
        Assert.Contains(disjoint, l => l.Action == "shot_round" && !l.Clashes.Contains("Captain's log"));
    }

    [Fact]
    public void Issue235_ShiftBindings_StayIsolatedFromUnshiftedKeys()
    {
        Assert.True(KeyBindingFormat.Matches("Shift+S", "S", pressedShift: true));
        Assert.False(KeyBindingFormat.Matches("Shift+S", "S", pressedShift: false));
        Assert.False(KeyBindingFormat.Matches("S", "S", pressedShift: true));
        Assert.Equal(("", false), KeyBindingFormat.Parse("   "));
        Assert.Equal("Shift+1", ControlLayoutPreview.FormatSpec("Shift+Key1"));
        Assert.Equal("[", ControlLayoutPreview.FormatSpec("Bracketleft"));
    }

    [Fact]
    public void Issue235_ActiveHudAndSceneHints_UseDynamicControlTokens()
    {
        var root = RepoRoot();
        var hudCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "career", "CareerHud.cs"));
        var trialsCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "SeaTrials.cs"));
        var stageCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "career", "CareerStage.cs"));
        var shoreCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "career", "ShoreWalkSheet.cs"));
        var landingCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "career", "LandingSheet.cs"));

        Assert.DoesNotContain("\"N for the dossier\"", hudCs, StringComparison.Ordinal);
        Assert.Contains("Controls.KeyName(\"rivals\")", hudCs, StringComparison.Ordinal);
        Assert.Contains("[fire] Fire", hudCs, StringComparison.Ordinal);
        Assert.DoesNotContain("Left stick   Steer", trialsCs, StringComparison.Ordinal);
        Assert.DoesNotContain("(Shift+S to save)", stageCs, StringComparison.Ordinal);
        Assert.Contains("Controls.KeyName(\"quick_save\")", stageCs, StringComparison.Ordinal);
        Assert.Contains("Controls.KeyName(\"helm_port\")", hudCs, StringComparison.Ordinal);
        Assert.Contains("Controls.KeyName(\"helm_starboard\")", hudCs, StringComparison.Ordinal);
        Assert.Contains("Foot.Say", shoreCs, StringComparison.Ordinal);
        Assert.DoesNotContain("Esc  return", shoreCs, StringComparison.Ordinal);
        Assert.Contains("Foot.Say", landingCs, StringComparison.Ordinal);
    }

    // =========================================================================
    // #236 — Career Saves Recovery & Slot Progress Preview (SYT-006..SYT-008)
    // =========================================================================

    [Fact]
    public void Issue236_SaveFolder_DescribeProgress_DistinguishesCheckpointsAndSameDaySlotsWithoutLoading()
    {
        var saves = new SaveFolder(tempDir);
        var career = new Career(GameData.Rules, 7, captain: "Mary Read");
        career.Company.Cargo[Good.Sugar] = 12;
        career.State.Log.Add(new LogLine(0, LogKind.Trade, "Loaded sugar in port"));
        var daySlot = $"Mary Read - {career.Date:d MMMM yyyy}";
        var slot1 = saves.NewSlot(daySlot);
        saves.Write(slot1, career.Save());

        Assert.True(career.LeavePort().Done);
        career.Player.Fit(hull: 0.65);
        career.Company.Cargo[Good.Sugar] = 28;
        career.State.Log.Add(new LogLine(0, LogKind.Sea, "Out at sea after skirmish"));
        var slot2 = saves.NewSlot(daySlot);
        saves.Write(slot2, career.Save());
        saves.Write("Mary Read - latest", career.Save());
        saves.Write("Mary Read - before battle", career.Save());
        saves.Write("Mary Read - quicksave", career.Save());

        var single = new Career(GameData.Rules, 11, singleSave: true, captain: "Grace O'Malley");
        saves.Write("Grace O'Malley", single.Save());

        var preview1 = saves.DescribeProgress(slot1, 1690, placeName: key => GameData.Rules.Chart.Map.Harbours[key].Name);
        var preview2 = saves.DescribeProgress(slot2, 1690, placeName: key => GameData.Rules.Chart.Map.Harbours[key].Name);
        var latest = saves.DescribeProgress("Mary Read - latest", 1690);
        var beforeBattle = saves.DescribeProgress("Mary Read - before battle", 1690);
        var quick = saves.DescribeProgress("Mary Read - quicksave", 1690);
        var oneSave = saves.DescribeProgress("Grace O'Malley", 1690);

        Assert.Contains("Manual save", preview1, StringComparison.Ordinal);
        Assert.Contains("Tortuga", preview1, StringComparison.Ordinal);
        Assert.Contains("Hull 100%", preview1, StringComparison.Ordinal);
        Assert.Contains("Cargo 22 t", preview1, StringComparison.Ordinal); // 10 provisions + 12 sugar

        Assert.Contains("Manual save", preview2, StringComparison.Ordinal);
        Assert.Contains("At sea", preview2, StringComparison.Ordinal);
        Assert.Contains("Hull 65%", preview2, StringComparison.Ordinal);
        Assert.Contains("Cargo 38 t", preview2, StringComparison.Ordinal); // 10 provisions + 28 sugar

        Assert.Contains("Latest autosave", latest, StringComparison.Ordinal);
        Assert.Contains("Before battle", beforeBattle, StringComparison.Ordinal);
        Assert.Contains("Quick-save", quick, StringComparison.Ordinal);
        Assert.Contains("Single save", oneSave, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void Issue236_HistoricSaves_Stage2ThroughStage7_MigrateCleanlyToCurrentSaveVersion(int stage)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "saves", $"stage-{stage}.career.gz");
        Assert.True(File.Exists(path), $"Expected historic save fixture {path}");

        string rawJson;
        using (var file = File.OpenRead(path))
        using (var gzip = new GZipStream(file, CompressionMode.Decompress))
        using (var reader = new StreamReader(gzip))
            rawJson = reader.ReadToEnd();

        var migrated = Career.Load(GameData.Rules, rawJson, $"stage-{stage}");
        Assert.False(string.IsNullOrWhiteSpace(migrated.State.Captain));
        Assert.NotNull(migrated.Player);
        Assert.True(migrated.StartYear >= 1600);

        var resaved = migrated.Save();
        using (var doc = JsonDocument.Parse(resaved))
            Assert.Equal(Career.SaveVersion, doc.RootElement.GetProperty("version").GetInt32());

        var roundTripped = Career.Load(GameData.Rules, resaved, $"stage-{stage}-roundtrip");
        Assert.Equal(migrated.State.Captain, roundTripped.State.Captain);
        Assert.Equal(migrated.Date, roundTripped.Date);
        Assert.Equal(migrated.Log.Count, roundTripped.Log.Count);
        Assert.Equal(migrated.Company.Fortune, roundTripped.Company.Fortune);
    }

    [Fact]
    public void Issue236_SaveRecovery_AndFaultControls_DistinguishDamagedFutureAndPcBinarySaves()
    {
        var saves = new SaveFolder(tempDir);
        var captain = new Career(GameData.Rules, 33, captain: "Calico Jack");
        var firstJson = captain.Save();
        saves.Write("Calico Jack - latest", firstJson);

        // Second write creates .previous backup, then corrupting latest triggers recovery.
        captain.State.Log.Add(new LogLine(1, LogKind.Battle, "Won a skirmish"));
        saves.Write("Calico Jack - latest", captain.Save());
        File.WriteAllText(Path.Combine(tempDir, "Calico Jack - latest.career.unfinished"), "{\"partial");
        File.WriteAllText(Path.Combine(tempDir, "Calico Jack - latest.career"), "{corrupt");

        var info = Assert.Single(saves.All);
        Assert.True(info.HasPrevious);
        Assert.Contains("Cannot read", saves.DescribeProgress("Calico Jack - latest", 1690), StringComparison.Ordinal);
        Assert.Contains("Earlier backup", saves.DescribeProgress("Calico Jack - latest", 1690, previous: true), StringComparison.Ordinal);
        var recovered = Career.Load(GameData.Rules, saves.Read("Calico Jack - latest", previous: true), "Calico Jack - latest");
        Assert.Equal("Calico Jack", recovered.State.Captain);

        // Negative control 1: Future save version gives a distinct update message, not "damaged".
        var futureNode = System.Text.Json.Nodes.JsonNode.Parse(firstJson)!.AsObject();
        futureNode["version"] = 99;
        var futureJson = futureNode.ToJsonString();
        saves.Write("Future Captain", futureJson);
        Assert.Contains("newer version", saves.DescribeProgress("Future Captain", 1690), StringComparison.OrdinalIgnoreCase);
        var futureError = Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, futureJson, "Future Captain"));
        var futureExplained = SaveFile.ExplainProblem(futureError);
        Assert.Contains("newer version", futureExplained, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("damaged", futureExplained, StringComparison.OrdinalIgnoreCase);

        // Negative control 2: Original PC binary save extension gives a distinct incompatible message.
        var pcDiag = SaveFile.DiagnoseFile("/tmp/Governor.pirates_savegame");
        Assert.NotNull(pcDiag);
        Assert.Contains("original PC game", pcDiag, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("incompatible", pcDiag, StringComparison.OrdinalIgnoreCase);

        // Negative control 3: SaveFileLocator ignores recovery switches and finds direct save paths.
        Assert.Null(SaveFileLocator.FindCareerArg(["--safe-window", "--safe-mode", "--seed=7"]));
        Assert.Equal("/tmp/Édouard.career", SaveFileLocator.FindCareerArg(["--safe-window", "--open-file=/tmp/Édouard.career"]));
    }

    // =========================================================================
    // #237 — Presentation Tuning & Safe-Window Recovery (SYT-011..015, SYT-032)
    // =========================================================================

    [Fact]
    public void Issue237_WindowSizing_SafeRecoverySwitches_AndMonitorFitBoundaries()
    {
        var safeWin = WindowSizing.InspectRecoveryArgs(["--safe-window"]);
        Assert.True(safeWin.Active);
        Assert.False(safeWin.LowCost);

        var safeMode = WindowSizing.InspectRecoveryArgs(["--safe-mode"]);
        Assert.True(safeMode.Active);
        Assert.True(safeMode.LowCost);

        var pcStyleSafe = WindowSizing.InspectRecoveryArgs(["/SAFEMODE"]);
        Assert.True(pcStyleSafe.Active);
        Assert.True(pcStyleSafe.LowCost);

        // Negative control: ordinary args do not trigger recovery.
        var normal = WindowSizing.InspectRecoveryArgs(["--scene=career", "--seed=7"]);
        Assert.False(normal.Active);
        Assert.False(normal.LowCost);

        // Large preferred size fits inside smaller display usable bounds without clipping either axis.
        var fitted = WindowSizing.Fit(3024, 1964, 1440, 900, 1280, 720);
        Assert.InRange(fitted.Width, 1, 1280);
        Assert.InRange(fitted.Height, 1, 720);
        Assert.Equal((1280, 720), (WindowSizing.SafeWidth, WindowSizing.SafeHeight));

        // Negative controls: below-minimum preference falls back to startup/default; zero usable size never divides by zero.
        Assert.Equal((1440, 900), WindowSizing.Fit(640, 480, 0, 0, 1920, 1080));
        Assert.Equal((1280, 720), WindowSizing.Fit(1280, 720, 1440, 900, 0, 0));
    }

    // =========================================================================
    // #238 — Custom Sails & Flags Preview & Safe Application (SYT-010)
    // =========================================================================

    [Fact]
    public void Issue238_CustomArtStaging_SupportsPairedApplyCancelResetAccentedPathsAndFaultIsolation()
    {
        Assert.True(CustomArtStaging.IsSupportedExtension("Étendard d'Or.png"));
        Assert.True(CustomArtStaging.IsSupportedExtension("Signal west.jpg"));
        Assert.True(CustomArtStaging.IsSupportedExtension("Cœur de Soleil.jpeg"));
        Assert.True(CustomArtStaging.IsSupportedExtension("Crest.dds"));
        Assert.True(CustomArtStaging.IsSupportedExtension("Emblem.tga"));
        Assert.True(CustomArtStaging.IsSupportedExtension("Banner.webp"));
        Assert.False(CustomArtStaging.IsSupportedExtension("unsupported.bmp")); // Negative control

        var valid = new HashSet<string>(StringComparer.Ordinal)
        {
            "/custom/Étendard d'Or.png",
            "/custom/Cœur de Soleil.jpeg",
            "/custom/compass-flag.dds",
            "/custom/sun-sail.webp",
        };
        bool CanLoad(string path) => valid.Contains(path);

        var staging = new CustomArtStaging("/custom/Étendard d'Or.png", "/custom/Cœur de Soleil.jpeg");

        // Staging and cancelling leaves applied pair unchanged.
        staging.Stage("/custom/compass-flag.dds", "/custom/sun-sail.webp");
        Assert.Equal("/custom/Étendard d'Or.png", staging.AppliedFlag);
        staging.Cancel();
        Assert.Equal("/custom/Étendard d'Or.png", staging.StagedFlag);
        Assert.Equal("/custom/Cœur de Soleil.jpeg", staging.StagedSail);

        // Negative control 1: Invalid flag with valid sail reports custom flag explicitly and keeps applied pair.
        staging.Stage("/custom/corrupt-flag.png", "/custom/sun-sail.webp");
        var badFlag = staging.TryApply(CanLoad);
        Assert.NotNull(badFlag);
        Assert.Contains("custom flag", badFlag, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("corrupt-flag.png", badFlag, StringComparison.Ordinal);
        Assert.Equal("/custom/Étendard d'Or.png", staging.AppliedFlag);
        Assert.Equal("/custom/Cœur de Soleil.jpeg", staging.AppliedSail);

        // Negative control 2: Valid flag with invalid sail reports custom sail explicitly and keeps applied pair.
        staging.Stage("/custom/compass-flag.dds", "/custom/missing-sail.tga");
        var badSail = staging.TryApply(CanLoad);
        Assert.NotNull(badSail);
        Assert.Contains("custom sail", badSail, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("missing-sail.tga", badSail, StringComparison.Ordinal);
        Assert.Equal("/custom/Étendard d'Or.png", staging.AppliedFlag);

        // Negative control 3: Both invalid reports BOTH flag and sail.
        staging.Stage("/custom/corrupt-flag.png", "/custom/missing-sail.tga");
        var badBoth = staging.TryApply(CanLoad);
        Assert.NotNull(badBoth);
        Assert.Contains("custom flag", badBoth, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("custom sail", badBoth, StringComparison.OrdinalIgnoreCase);

        // Replacing invalid files lets paired apply commit atomically.
        staging.Stage("/custom/compass-flag.dds", "/custom/sun-sail.webp");
        Assert.Null(staging.TryApply(CanLoad));
        Assert.Equal("/custom/compass-flag.dds", staging.AppliedFlag);
        Assert.Equal("/custom/sun-sail.webp", staging.AppliedSail);

        // Resetting to defaults commits null overrides cleanly.
        staging.ResetStagedToDefaults();
        Assert.Null(staging.TryApply(CanLoad));
        Assert.Null(staging.AppliedFlag);
        Assert.Null(staging.AppliedSail);
    }

    [Fact]
    public void Issue238_CustomArtPreviewFraming_KeepsMastheadFlagUnclippedAndBroadsideAcrossFleet()
    {
        // Positive control: preview wind and camera present the masthead flag broadside rather than edge-on.
        var flagDir = CustomArtPreviewFraming.FlagDirection(CustomArtPreviewFraming.PreviewWindFromDegrees);
        var flagBroadside = CustomArtPreviewFraming.HorizontalProjection(flagDir, CustomArtPreviewFraming.CameraDirection);
        Assert.True(flagBroadside >= 0.75f, $"Expected broadside flag projection >= 0.75, got {flagBroadside:F3}");

        // Exercise hulls spanning the fleet's length and mast-height ratios (sloop, tallest royal_sloop, smallest war_canoe, largest galleon).
        const float previewAspect = 872f / 240f;
        var hulls = new (string Name, float Length, float MastHeightRatio, float MastStation)[]
        {
            ("war_canoe", 18f, 0.79f * 0.94f, 0.015f),
            ("sloop", 24f, 1.13f * 0.94f, 0.082f),
            ("royal_sloop", 28f, 1.13f * 1.054f, 0.082f),
            ("flag_galleon", 49f, 1.07f * 1.054f, -0.018f),
            ("treasure_galleon", 54f, 0.84f * 1.054f, -0.107f),
        };

        foreach (var (name, length, mastHeightRatio, mastStation) in hulls)
        {
            var mastTop = length * mastHeightRatio;
            var mastZ = -length * mastStation;
            var flagPoints = new PreviewPoint[]
            {
                new(0, mastTop, mastZ),
                new(0, mastTop - 3f, mastZ),
                new(flagDir.X * 5f, mastTop, mastZ + flagDir.Z * 5f),
                new(flagDir.X * 5f, mastTop - 3f, mastZ + flagDir.Z * 5f),
            };
            var hullAndRigPoints = new List<PreviewPoint>(flagPoints)
            {
                new(-length * 0.25f, -length * 0.08f, length * 0.55f),
                new(length * 0.25f, -length * 0.08f, -length * 0.85f),
                new(-length * 0.35f, mastTop * 0.65f, length * 0.4f),
                new(length * 0.35f, mastTop * 0.65f, -length * 0.5f),
            };

            foreach (var aspect in new[] { previewAspect, 1.0f })
            {
                var framed = CustomArtPreviewFraming.Fit(hullAndRigPoints, aspect, length);
                Assert.True(framed.FlagHorizontalProjection >= 0.75f);

                var allProj = CustomArtPreviewFraming.ProjectNormalized(hullAndRigPoints, framed, aspect);
                Assert.True(allProj.MinX > 0f && allProj.MaxX < 1f, $"{name} (aspect {aspect:F2}) clipped horizontally: [{allProj.MinX:F3}, {allProj.MaxX:F3}]");
                Assert.True(allProj.MinY > 0f && allProj.MaxY < 1f, $"{name} (aspect {aspect:F2}) clipped vertically: [{allProj.MinY:F3}, {allProj.MaxY:F3}]");

                var flagProj = CustomArtPreviewFraming.ProjectNormalized(flagPoints, framed, aspect);
                Assert.True(flagProj.MinY > 0f && flagProj.MaxY < 1f, $"{name} flag clipped vertically: [{flagProj.MinY:F3}, {flagProj.MaxY:F3}]");
                Assert.True(flagProj.MaxX - flagProj.MinX > 0.01f, $"{name} flag collapsed horizontally: width {flagProj.MaxX - flagProj.MinX:F4}");
                Assert.True(flagProj.MaxY - flagProj.MinY > 0.04f, $"{name} flag collapsed vertically: height {flagProj.MaxY - flagProj.MinY:F4}");
            }
        }

        // Negative / fault control 1: the previous 67b8146 fixed camera (wind=105, dir=(2,0.85,0.62), targetY=0.37*L, size=1.2*L)
        // placed the sloop flag nearly edge-on (< 10% horizontal projection) and clipped its masthead above the viewport (MinY < 0).
        var oldCamDir = new PreviewPoint(2f, 0.85f, 0.62f);
        var oldFlagDir = CustomArtPreviewFraming.FlagDirection(105);
        var oldBroadside = CustomArtPreviewFraming.HorizontalProjection(oldFlagDir, oldCamDir);
        Assert.True(oldBroadside < 0.10f, $"Historical regression control should be near edge-on, got {oldBroadside:F3}");

        const float sloopLen = 24f;
        var sloopMastTop = sloopLen * 1.13f * 0.94f;
        var sloopMastZ = -sloopLen * 0.082f;
        var oldCamera = new PreviewCamera(
            new PreviewPoint(2f * sloopLen, 0.85f * sloopLen, 0.62f * sloopLen),
            new PreviewPoint(0, 0.37f * sloopLen, 0),
            sloopLen * 1.2f,
            oldBroadside);
        var oldSloopFlag = new PreviewPoint[]
        {
            new(0, sloopMastTop, sloopMastZ),
            new(0, sloopMastTop - 3f, sloopMastZ),
            new(oldFlagDir.X * 5f, sloopMastTop, sloopMastZ + oldFlagDir.Z * 5f),
            new(oldFlagDir.X * 5f, sloopMastTop - 3f, sloopMastZ + oldFlagDir.Z * 5f),
        };
        var oldFlagProj = CustomArtPreviewFraming.ProjectNormalized(oldSloopFlag, oldCamera, previewAspect);
        Assert.True(oldFlagProj.MinY < 0f, $"Historical sloop camera should clip masthead above viewport, got MinY={oldFlagProj.MinY:F3}");

        // Negative / fault control 2: empty, degenerate, or non-finite inputs fall back cleanly without NaN or zero size.
        var fallback = CustomArtPreviewFraming.Fit(
            [new PreviewPoint(float.NaN, 0, 0), new PreviewPoint(float.PositiveInfinity, 1, 2)],
            aspect: 0f,
            fallbackLength: 0f,
            margin: -1f);
        Assert.True(float.IsFinite(fallback.OrthographicSize) && fallback.OrthographicSize > 0f);
        Assert.True(float.IsFinite(fallback.Position.X) && float.IsFinite(fallback.Position.Y) && float.IsFinite(fallback.Position.Z));
        Assert.True(float.IsFinite(fallback.Target.X) && float.IsFinite(fallback.Target.Y) && float.IsFinite(fallback.Target.Z));

        // Verify CustomArtSheet wires the dynamic framing helper rather than hardcoded camera offsets.
        var customArtCs = File.ReadAllText(Path.Combine(RepoRoot(), "game", "scripts", "career", "CustomArtSheet.cs"));
        Assert.Contains("CustomArtPreviewFraming.PreviewWindFromDegrees", customArtCs, StringComparison.Ordinal);
        Assert.Contains("CustomArtPreviewFraming.Fit(", customArtCs, StringComparison.Ordinal);
        Assert.Contains("view.SizeChanged +=", customArtCs, StringComparison.Ordinal);
    }

    // =========================================================================
    // #239 — Activity Rehearsal & Teaching Replay (SYT-016..SYT-018)
    // =========================================================================

    [Fact]
    public void Issue239_SocialRehearsalAndStandaloneTrials_PreserveSaveIsolationAndLessonRules()
    {
        // Standalone sailing & boarding rehearsal never creates or mutates career saves.
        var saves = new SaveFolder(tempDir);
        var sea = new SeaData { Radius = 20_000, Islands = [] };
        var standalone = new World(GameData.Rules.Tuning, sea, seed: 1690);
        standalone.AddShip(GameData.Rules.Ships["sloop"], default, 0, "sloop");
        standalone.Step(new Command.SetSail(0, Sail.Full));
        Assert.Empty(saves.All);

        // In-career social rehearsal requires being at the contact's port and takes 6 hours on completion.
        var career = new Career(GameData.Rules, 29);
        var contact = GameData.Rules.Data.Partners.First();
        if (career.State.InPort is not null) Assert.True(career.LeavePort().Done);

        // Negative control: cannot rehearse when not in the contact's home port.
        Assert.False(career.CanRehearseWith(contact));
        Assert.False(career.FinishSocialRehearsal(contact, inStep: true).Done);

        career.Player.MoveTo(GameData.Rules.Chart.Places[contact.Port], 0, 0);
        Assert.True(career.EnterPort().Done);
        career.State.Ports[contact.Port].Visits = 3;
        Assert.True(career.ChoosePartner(contact, "meet").Done);
        Assert.True(career.ChoosePartner(contact, contact.Preference == Confidence.Kept ? "private" : "public").Done);
        Assert.True(career.CanRehearseWith(contact));
        var dayBefore = career.Day;
        var practiced = career.FinishSocialRehearsal(contact, inStep: true);
        Assert.True(practiced.Done);
        Assert.InRange(career.Day - dayBefore, 0.24, 0.26);

        // Verify UI teaching toggle preserves completed lessons and CoverSheet coaches first cover action.
        var root = RepoRoot();
        var menuCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "career", "MenuSheets.cs"));
        var coverCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "career", "CoverSheet.cs"));
        Assert.DoesNotContain("if (o.Teaching) o.Learnt.Clear();", menuCs, StringComparison.Ordinal);
        Assert.Contains("o.Learnt.Clear();", menuCs, StringComparison.Ordinal);
        Assert.Contains("Coach(\"cover\",", coverCs, StringComparison.Ordinal);
    }

    [Fact]
    public void Issue239_SeaLessonSelector_CoversAllEightLessonsAndBombardment_WithTeachingAndClosedHarbourControls()
    {
        var learnt = new List<string>();

        // 1. Fresh profile progression across all 8 persisted sea lessons plus bombardment hint.
        var (steerKey, steerText) = SeaLessonSelector.Select(true, learnt, false, false, 0, true, false, true);
        Assert.Equal("steer", steerKey);
        Assert.Contains("[helm_port]", steerText, StringComparison.Ordinal);
        learnt.Add("steer");

        var (chartKey, chartText) = SeaLessonSelector.Select(true, learnt, false, false, 0, true, false, true);
        Assert.Equal("chart", chartKey);
        Assert.Contains("[chart]", chartText, StringComparison.Ordinal);
        learnt.Add("chart");

        // Port lesson must appear when between open harbour buoys even if traffic is in sight or tick > 1800.
        var (portKey, portText) = SeaLessonSelector.Select(true, learnt, false, false, 2400, true, true, true);
        Assert.Equal("port", portKey);
        Assert.Contains("[port]", portText, StringComparison.Ordinal);

        // Negative control 1: Closed or refused harbour (openPortInOffing: false) must NOT trigger the port lesson.
        var (notPortKey, _) = SeaLessonSelector.Select(true, learnt, false, false, 500, false, false, false);
        Assert.Null(notPortKey);

        learnt.Add("port");

        // Negative control 2: Sail lesson waits until worldTick > 1800.
        var (earlySailKey, _) = SeaLessonSelector.Select(true, learnt, false, false, 1800, false, false, false);
        Assert.Null(earlySailKey);

        var (sailKey, sailText) = SeaLessonSelector.Select(true, learnt, false, false, 1801, false, false, false);
        Assert.Equal("sail", sailKey);
        Assert.Contains("[sail_reduced]", sailText, StringComparison.Ordinal);
        learnt.Add("sail");

        var (targetKey, targetText) = SeaLessonSelector.Select(true, learnt, false, false, 2000, true, false, false);
        Assert.Equal("target", targetKey);
        Assert.Contains("[target]", targetText, StringComparison.Ordinal);
        learnt.Add("target");

        var (attackKey, attackText) = SeaLessonSelector.Select(true, learnt, false, false, 2000, true, true, false);
        Assert.Equal("attack", attackKey);
        Assert.Contains("[attack]", attackText, StringComparison.Ordinal);
        learnt.Add("attack");

        var (coloursKey, coloursText) = SeaLessonSelector.Select(true, learnt, false, false, 2000, true, true, false);
        Assert.Equal("colours", coloursKey);
        Assert.Contains("[colours]", coloursText, StringComparison.Ordinal);
        learnt.Add("colours");

        Assert.Equal((null, ""), SeaLessonSelector.Select(true, learnt, false, false, 2000, true, true, true));

        // Combat lesson and bombardment hint.
        var (fightKey, fightText) = SeaLessonSelector.Select(true, learnt, false, true, 2000, true, true, false);
        Assert.Equal("fight", fightKey);
        Assert.Contains("[fire]", fightText, StringComparison.Ordinal);
        learnt.Add("fight");
        Assert.Equal((null, ""), SeaLessonSelector.Select(true, learnt, false, true, 2000, true, true, false));

        var (bombKey, bombText) = SeaLessonSelector.Select(true, learnt, true, true, 2000, true, true, false);
        Assert.Equal("bombard", bombKey);
        Assert.Contains("Round shot breaks the battery", bombText, StringComparison.Ordinal);

        // Negative control 3: Disabling teaching suppresses every lesson and the bombardment hint.
        Assert.Equal((null, ""), SeaLessonSelector.Select(false, [], true, true, 2000, true, true, true));
        Assert.Equal((null, ""), SeaLessonSelector.Select(false, [], false, false, 2000, true, true, true));

        // Reset makes lessons eligible again.
        learnt.Clear();
        Assert.Equal("steer", SeaLessonSelector.Select(true, learnt, false, false, 0, false, false, false).Key);

        // Source invariants: CareerHud never suppresses lessons with !promptPanel.Visible, SettlementSheet learns on leave,
        // and Main visibly distinguishes standalone rehearsals on the title menu.
        var root = RepoRoot();
        var hudCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "career", "CareerHud.cs"));
        var settlementCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "career", "SettlementSheet.cs"));
        var mainCs = File.ReadAllText(Path.Combine(root, "game", "scripts", "Main.cs"));
        Assert.DoesNotContain("&& !promptPanel.Visible", hudCs, StringComparison.Ordinal);
        Assert.Contains("SeaLessonSelector.Select(", hudCs, StringComparison.Ordinal);
        Assert.Contains("Stage.Learn(\"shore-settlements\")", settlementCs, StringComparison.Ordinal);
        Assert.Contains("Try a ship\\nStandalone sailing rehearsal", mainCs, StringComparison.Ordinal);
        Assert.Contains("Prototypes & development trials\\nStandalone rehearsals", mainCs, StringComparison.Ordinal);
    }

    // =========================================================================
    // #240 — In-Game Encyclopedia (SYT-019..SYT-026)
    // =========================================================================

    [Theory]
    [InlineData(0, 400)]
    [InlineData(400, 600)]
    public void Issue240_SavingsExamplesMatchTheOperatingReserve(int cash, int protectedPesos)
    {
        var career = new Career(GameData.Rules, 7);
        career.Company.Fortune = cash;
        var locked = career.ProtectedDivisionGain(800);
        Assert.Equal(protectedPesos, locked);
        var article = Assert.IsType<EncyclopediaArticle>(EncyclopediaBook.Build(GameData.Rules).Find("term:protected-savings"));
        Assert.Contains($"with {cash} pesos on hand, you save {locked} pesos", string.Join(" ", article.Paragraphs),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Issue240_Encyclopedia_CoversGlossarySearchGearTiersPortServicesAndOriginalMechanics()
    {
        var book = EncyclopediaBook.Build(GameData.Rules);
        Assert.True(book.All.Count >= 217);

        // Every link across the entire book resolves to a distinct, valid article.
        var byId = book.All.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
        Assert.All(book.All, article =>
        {
            Assert.False(string.IsNullOrWhiteSpace(article.Title));
            Assert.False(string.IsNullOrWhiteSpace(article.Summary));
            Assert.NotEmpty(article.Paragraphs);
            Assert.All(article.Links, link =>
            {
                Assert.NotEqual(article.Id, link);
                Assert.True(byId.ContainsKey(link), $"Broken link {link} on {article.Id}");
            });
        });

        // All 10 nautical glossary terms exist and rank #1 when searched.
        foreach (var (id, title) in new[]
        {
            ("sea:anchor", "Anchor"), ("sea:fore", "Fore"), ("sea:aft", "Aft"), ("sea:abaft", "Abaft"),
            ("sea:bow", "Bow"), ("sea:stern", "Stern"), ("sea:port", "Port"), ("sea:starboard", "Starboard"),
            ("sea:windward", "Windward"), ("sea:leeward", "Leeward"),
        })
        {
            var entry = Assert.IsType<EncyclopediaArticle>(book.Find(id));
            Assert.Equal(title, entry.Title);
            var results = book.Search(title);
            Assert.NotEmpty(results);
            Assert.Equal(id, results[0].Id);
        }

        // All 34 personal gear tier articles match live names, effects, and prices.
        var gearCount = 0;
        foreach (var kind in Enum.GetValues<Gear>())
        for (var tier = 1; tier <= 2; tier++)
        {
            var id = $"gear:{kind.ToString().ToLowerInvariant()}:{tier}";
            var entry = Assert.IsType<EncyclopediaArticle>(book.Find(id));
            Assert.Equal(Career.GearName(kind, tier), entry.Title);
            var fullText = string.Join(" ", entry.Paragraphs);
            Assert.Contains(Career.GearEffect(kind, tier), fullText, StringComparison.Ordinal);
            Assert.Contains(Career.GearPrice(kind, tier).ToString(CultureInfo.InvariantCulture), fullText, StringComparison.Ordinal);
            Assert.Contains(Career.GearPrice(kind, tier, smallSettlement: true).ToString(CultureInfo.InvariantCulture), fullText, StringComparison.Ordinal);
            gearCount++;
        }
        Assert.Equal(34, gearCount);

        // Every port article links to rank:services as well as its nation and trade goods.
        var ports = book.InCategory("Ports").ToArray();
        Assert.Equal(GameData.Rules.Data.Towns.Count, ports.Length);
        Assert.All(ports, port => Assert.Contains("rank:services", port.Links));

        // Courtship guide explicitly notes deliberate untimed choices; original mechanics document live rules.
        var courtship = Assert.IsType<EncyclopediaArticle>(book.Find("guide:courtship"));
        Assert.Contains("untimed", string.Join(" ", courtship.Paragraphs), StringComparison.OrdinalIgnoreCase);

        var hideout = Assert.IsType<EncyclopediaArticle>(book.Find("term:hideout"));
        var hideoutText = string.Join(" ", hideout.Paragraphs);
        Assert.Contains(Career.HideoutFoundingCost.ToString(CultureInfo.InvariantCulture), hideoutText, StringComparison.Ordinal);
        Assert.Contains("4,000", hideoutText, StringComparison.Ordinal);
        Assert.Contains("16 tons", hideoutText, StringComparison.Ordinal);
        Assert.Contains("undivided crew chest", hideoutText, StringComparison.OrdinalIgnoreCase);

        var savings = Assert.IsType<EncyclopediaArticle>(book.Find("term:protected-savings"));
        var savingsText = string.Join(" ", savings.Paragraphs);
        Assert.Contains("75%", savingsText, StringComparison.Ordinal);
        Assert.Contains("400-peso", savingsText, StringComparison.Ordinal);
        Assert.Contains("cannot pay", savingsText, StringComparison.OrdinalIgnoreCase);

        var northers = Assert.IsType<EncyclopediaArticle>(book.Find("weather:northers"));
        var northersText = string.Join(" ", northers.Paragraphs);
        Assert.Contains("December", northersText, StringComparison.Ordinal);
        Assert.Contains("February", northersText, StringComparison.Ordinal);
        Assert.Contains("45%", northersText, StringComparison.Ordinal);
        Assert.Contains(Enumerable.Range(1, 19), d => Passage.Norther(new DateOnly(1690, 1, d), new Vec2(-3200, 1000)) > 0);
        Assert.All(Enumerable.Range(1, 31), d => Assert.Equal(0, Passage.Norther(new DateOnly(1690, 7, d), new Vec2(-3200, 1000))));

        var currents = Assert.IsType<EncyclopediaArticle>(book.Find("weather:currents"));
        var currentsText = string.Join(" ", currents.Paragraphs);
        Assert.Contains("Yucatan Channel", currentsText, StringComparison.Ordinal);
        Assert.Contains("Florida Channel", currentsText, StringComparison.Ordinal);
        Assert.Contains("Panama", currentsText, StringComparison.Ordinal);

        // Negative controls: nonexistent searches and category mismatches return empty cleanly.
        Assert.Empty(book.Search("zz-nonexistent-term-999"));
        Assert.Null(book.Find("port:nonexistent"));
        Assert.Empty(book.Search("Windward", "Nations"));
    }

    // =========================================================================
    // #241 — Long-Voyage & Consequential News Traceability (SYT-028, SYT-034..051)
    // =========================================================================

    [Fact]
    public void Issue241_LogPagination_ExposesAllRetainedEntriesAcrossPagesAndTrimBoundary()
    {
        var career = new Career(GameData.Rules, 7);
        var note = typeof(Career).GetMethod("Note", BindingFlags.Instance | BindingFlags.NonPublic)!;
        career.State.Log.Clear();

        for (var i = 1; i <= 400; i++)
            note.Invoke(career, [LogKind.Sea, $"Voyage entry {i:D3}", null]);

        Assert.Equal(400, career.Log.Count);
        Assert.Equal(5, career.LogPageCount());
        var allPaged = Enumerable.Range(0, career.LogPageCount()).SelectMany(p => career.LogPage(p)).ToArray();
        Assert.Equal(400, allPaged.Length);
        Assert.Equal("Voyage entry 400", allPaged[0].Text);
        Assert.Equal("Voyage entry 001", allPaged[^1].Text);

        // 401st append trims oldest 100 -> 301 retained across 4 pages, oldest visible on last page is 101.
        note.Invoke(career, [LogKind.Sea, "Voyage entry 401", null]);
        Assert.Equal(301, career.Log.Count);
        Assert.Equal(4, career.LogPageCount());
        Assert.Equal("Voyage entry 401", career.LogPage(0)[0].Text);
        Assert.Equal("Voyage entry 322", career.LogPage(0)[^1].Text);
        Assert.Equal("Voyage entry 101", career.LogPage(3)[^1].Text);

        var reopened = Career.Load(GameData.Rules, career.Save(), "Log pagination round-trip");
        Assert.Equal(career.Log, reopened.Log);
        Assert.Equal("Voyage entry 101", reopened.LogPage(3)[^1].Text);

        // Negative controls: out-of-range page index and non-positive pageSize clamp cleanly.
        Assert.Equal(career.LogPage(0), career.LogPage(-5));
        Assert.Equal(career.LogPage(3), career.LogPage(999));
        Assert.Single(career.LogPage(0, pageSize: 0));
    }

    [Fact]
    public void Issue241_AmnestyHighStanding_DiplomaticInterception_PrizeRole_AndSmuggling_AreTraceableInLog()
    {
        // 1. Amnesty arrival when standing is already >= 10 still clears heat AND logs a traceable entry (SYT-043).
        var amnesty = new Career(GameData.Rules, 7);
        amnesty.State.Peace = double.MaxValue;
        amnesty.Company.Chest = 1_000;
        Assert.True(amnesty.LeavePort().Done);
        var mission = amnesty.Settlements.First(s => s.Kind == SettlementKind.Mission);
        amnesty.State.Standing[Nation.Spain] = GameData.Rules.Data.Standing.Hostile - 30;
        amnesty.Player.MoveTo(GameData.Rules.Chart.Aim(mission.Mark), 0, 0);
        Assert.True(amnesty.VisitSettlement(mission).Done);
        Assert.True(amnesty.DispatchAmnestyPriest(Nation.Spain).Done);
        var priest = amnesty.State.Vessels.Single(v => v.Dispatch?.Purpose == Consignment.Amnesty);
        amnesty.State.Standing[Nation.Spain] = 25; // Standing rose while priest was at sea; port heat still needs clearing.
        amnesty.State.Ports[priest.To].Heat = 25;
        Assert.True(amnesty.LeaveSettlement().Done);
        if (priest.Lying) amnesty.Pass(priest.SailsOn - amnesty.Day + 0.4);
        var logBeforeAmnesty = amnesty.Log.Count;
        priest.SailsOn = amnesty.Day - 1;
        priest.Along = priest.Way.Zip(priest.Way.Skip(1)).Sum(p => (p.First - p.Second).Length) + 100;
        amnesty.Pass(0.2);

        Assert.Equal(0, amnesty.State.Ports[priest.To].Heat);
        Assert.Contains(amnesty.Log.Skip(logBeforeAmnesty), line =>
            line.Kind == LogKind.Nation &&
            line.Text.Contains(priest.Name, StringComparison.Ordinal) &&
            line.Text.Contains(amnesty.PlaceName(priest.To), StringComparison.Ordinal) &&
            line.Text.Contains("heat", StringComparison.OrdinalIgnoreCase));

        // 2. Intercepted diplomatic decree ship records both crowns in the log (SYT-044).
        var diplo = new Career(GameData.Rules, 7);
        diplo.State.Peace = double.MaxValue;
        Assert.True(diplo.LeavePort().Done);
        var courier = diplo.State.Vessels.First(v => v.Nation == Nation.England && GameData.Rules.Chart.Places.ContainsKey(v.To));
        courier.Dispatch = new Dispatch(courier.To, Consignment.War, null, new Decree(Nation.England, Nation.France, War: true));
        var courierHull = BringIntoView(diplo, courier);
        var logBeforeDiplo = diplo.Log.Count;
        diplo.Take(courierHull);
        Assert.True(diplo.DecidePrize(PrizeFate.Sink).Done);

        Assert.Contains(diplo.Log.Skip(logBeforeDiplo), line =>
            line.Kind == LogKind.Sea &&
            line.Text.Contains(courier.Name, StringComparison.Ordinal) &&
            line.Text.Contains("declaration of war", StringComparison.Ordinal) &&
            line.Text.Contains("England", StringComparison.Ordinal) &&
            line.Text.Contains("France", StringComparison.Ordinal));

        // 3. Capturing a dispatch ship logs its role even if released (SYT-042); ordinary merchant omits empty parens.
        var spoilsCareer = new Career(GameData.Rules, 7);
        spoilsCareer.State.Peace = double.MaxValue;
        Assert.True(spoilsCareer.LeavePort().Done);
        var payrollShip = spoilsCareer.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant && spoilsCareer.RivalOf(v) is null);
        payrollShip.Dispatch = new Dispatch(payrollShip.To, Consignment.Payroll, null, Payroll: 800);
        var payrollHull = BringIntoView(spoilsCareer, payrollShip);
        var beforePayroll = spoilsCareer.Log.Count;
        spoilsCareer.Take(payrollHull);
        Assert.True(spoilsCareer.DecidePrize(PrizeFate.LetGo).Done);
        Assert.Contains(spoilsCareer.Log.Skip(beforePayroll), line =>
            line.Kind == LogKind.Battle &&
            line.Text.Contains(payrollShip.Name, StringComparison.Ordinal) &&
            line.Text.Contains("(the garrison's payroll)", StringComparison.Ordinal));

        // Negative control: plain merchant without dispatch or silver-convoy role has no empty "()" in capture log.
        var plainShip = spoilsCareer.State.Vessels.First(v => v.Id != payrollShip.Id && v.Trade == Trade.Merchant && v.Dispatch is null && spoilsCareer.RivalOf(v) is null);
        var plainHull = BringIntoView(spoilsCareer, plainShip);
        var beforePlain = spoilsCareer.Log.Count;
        spoilsCareer.Take(plainHull);
        Assert.True(spoilsCareer.DecidePrize(PrizeFate.LetGo).Done);
        var plainLog = spoilsCareer.Log.Skip(beforePlain).First(l => l.Kind == LogKind.Battle && l.Text.Contains(plainShip.Name, StringComparison.Ordinal));
        Assert.DoesNotContain("()", plainLog.Text, StringComparison.Ordinal);

        // 4. Clandestine player smuggling at a closed harbour logs traceable trade/customs event and survives save/load (SYT-045).
        var smuggle = new Career(GameData.Rules, 7);
        smuggle.State.Peace = double.MaxValue;
        Assert.True(smuggle.LeavePort().Done);
        var closedPort = smuggle.ActivePorts.First(p => smuggle.RulerOf(p) == Nation.Spain && smuggle.Town(p).Purse >= 500);
        smuggle.State.Standing[Nation.Spain] = GameData.Rules.Data.Standing.Hostile - 15;
        smuggle.Company.Cargo[Good.Sugar] = 8;
        smuggle.Player.MoveTo(GameData.Rules.Chart.Places[closedPort], 0, 0);
        var beforeSmuggle = smuggle.Log.Count;
        var smuggleReply = smuggle.Smuggle(Good.Sugar, 4);
        Assert.Contains(smuggle.Log.Skip(beforeSmuggle), line =>
            line.Text.Contains(smuggle.PlaceName(closedPort), StringComparison.Ordinal) &&
            (smuggleReply.Done ? line.Kind == LogKind.Trade : line.Kind == LogKind.Nation));
        var loadedSmuggle = Career.Load(GameData.Rules, smuggle.Save(), "Smuggle round-trip");
        Assert.Equal(smuggle.Log, loadedSmuggle.Log);
        Assert.Contains(Enum.GetNames<Consignment>(), name => name.Equals("Smuggler", StringComparison.Ordinal));
    }

    [Fact]
    public void Issue241_SmugglerOriginDeparture_LogsOnlyWhenInOriginPort_AndSurvivesReload()
    {
        // Positive case: witness an actual wartime smuggler departing Santa Marta in 1660 (seed 7) while docked there.
        var docked = new Career(GameData.Rules, 7, startYear: 1660);
        Assert.True(docked.LeavePort().Done);
        docked.State.Standing[docked.RulerOf("santaMarta")] = 10;
        docked.Stand(GameData.Rules.Chart.Places["santaMarta"], 0);
        Assert.True(docked.EnterPort().Done);
        var logBefore = docked.Log.Count;
        Vessel? smuggler = null;
        for (var day = 0; day < 14 && smuggler is null; day++)
        {
            Assert.True(docked.WaitForTavernNews().Done);
            smuggler = docked.State.Vessels.FirstOrDefault(v => v.Dispatch?.Purpose == Consignment.Smuggler && !v.Lying && v.From == "santaMarta");
        }
        Assert.NotNull(smuggler);
        Assert.True(docked.AtWar(smuggler!.Nation, docked.RulerOf(smuggler.To)));
        var destName = docked.PlaceName(smuggler.To);
        Assert.Contains(docked.Log.Skip(logBefore), line =>
            line.Kind == LogKind.Trade &&
            line.Text.Contains(smuggler.Name, StringComparison.Ordinal) &&
            line.Text.Contains("Santa Marta", StringComparison.Ordinal) &&
            line.Text.Contains("smuggler", StringComparison.OrdinalIgnoreCase) &&
            line.Text.Contains(destName, StringComparison.Ordinal));

        // Barmaid lead is fresh while underway and turns stale after the smuggler finishes the crossing.
        var lead = docked.BarmaidLeads().Single(l => l.Kind == BarmaidLeadKind.Transport && l.Transport == Consignment.Smuggler && l.VesselId == smuggler.Id);
        Assert.True(docked.RecordTavernLead(lead).Done);
        Assert.True(docked.IsBarmaidLeadCurrent(lead));

        var reloaded = Career.Load(GameData.Rules, docked.Save(), "Smuggler departure round-trip");
        Assert.Equal(docked.Log, reloaded.Log);
        Assert.True(reloaded.IsBarmaidLeadCurrent(reloaded.State.TavernReports.Single(r => r.VesselId == smuggler.Id)));

        var reloadedVessel = reloaded.State.Vessels.Single(v => v.Id == smuggler.Id);
        reloadedVessel.Along = reloadedVessel.Way.Zip(reloadedVessel.Way.Skip(1)).Sum(p => (p.First - p.Second).Length) + 100;
        reloaded.Pass(0.2);
        Assert.False(reloaded.IsBarmaidLeadCurrent(reloaded.State.TavernReports.Single(r => r.VesselId == smuggler.Id)));
        Assert.Contains("smuggler", reloaded.State.Ports[smuggler.To].Tidings, StringComparison.OrdinalIgnoreCase);

        // Negative control 1: when the captain is at sea (not in the origin port), no omniscient departure entry is written.
        var atSea = new Career(GameData.Rules, 7, startYear: 1660);
        Assert.True(atSea.LeavePort().Done);
        Vessel? seaSmuggler = null;
        for (var day = 0; day < 14 && seaSmuggler is null; day++)
        {
            atSea.Pass(1);
            seaSmuggler = atSea.State.Vessels.FirstOrDefault(v => v.Dispatch?.Purpose == Consignment.Smuggler && !v.Lying);
        }
        Assert.NotNull(seaSmuggler);
        Assert.DoesNotContain(atSea.Log, line => line.Text.Contains(seaSmuggler!.Name, StringComparison.Ordinal));

        // Negative control 2: under universal peace, zero autonomous smugglers depart or log.
        var peace = new Career(GameData.Rules, 7, startYear: 1660);
        foreach (var pact in peace.State.Pacts) { pact.Crown = false; pact.Local = null; pact.Heard = false; }
        foreach (var v in peace.State.Vessels) if (v.Dispatch?.Purpose == Consignment.Smuggler) v.Dispatch = null;
        Assert.True(peace.LeavePort().Done);
        peace.State.Standing[peace.RulerOf("santaMarta")] = 10;
        peace.Stand(GameData.Rules.Chart.Places["santaMarta"], 0);
        Assert.True(peace.EnterPort().Done);
        var peaceBefore = peace.Log.Count;
        for (var day = 0; day < 14; day++) Assert.True(peace.WaitForTavernNews().Done);
        Assert.DoesNotContain(peace.State.Vessels, v => v.Dispatch?.Purpose == Consignment.Smuggler);
        Assert.DoesNotContain(peace.Log.Skip(peaceBefore), line => line.Text.Contains("smuggler", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Issue241_WarrantMendozaAndTownVoyageBranches_ProduceDistinctTraceableRecordsAcrossReload()
    {
        // 1. Warrant capture/hand-in vs escape branches (#241.2).
        var warrant = new Career(GameData.Rules, 7);
        var lead = warrant.FugitiveLeads.First();
        Assert.True(warrant.OpenFugitiveCase(lead.Id).Done);
        var fugitive = warrant.FugitiveCasesKnown.Single(f => f.Id == lead.Id);
        var hidingPort = warrant.FugitiveHidingPort(fugitive);
        if (warrant.State.InPort != hidingPort)
        {
            Assert.True(warrant.LeavePort().Done);
            warrant.Stand(GameData.Rules.Chart.Places[hidingPort], 0);
            Assert.True(warrant.EnterPort().Done);
        }
        foreach (var witness in Enum.GetValues<FugitiveWitness>())
            Assert.True(warrant.QuestionFugitiveWitness(fugitive, witness).Done);
        warrant.Player.Fit(crew: warrant.Flagship.MinCrew + 12);

        var warrantSnap = warrant.Save();
        var caughtBranch = Career.Load(GameData.Rules, warrantSnap, "warrant-catch");
        var caughtFug = caughtBranch.FugitiveCasesKnown.Single(f => f.Id == lead.Id);
        var trustGood = Enum.GetValues<FugitiveWitness>().First(w => w != caughtFug.PaidWitness);
        var otherExit = Enum.GetValues<FugitiveExit>().First(e => e != caughtFug.EscapeExit);
        Assert.True(caughtBranch.SearchForFugitive(caughtFug, trustGood, caughtFug.EscapeExit, otherExit).Done);
        Assert.Equal(FugitiveStatus.Caught, caughtFug.Status);
        if (caughtBranch.State.InPort != caughtBranch.FugitivePort(caughtFug))
        {
            Assert.True(caughtBranch.LeavePort().Done);
            caughtBranch.Stand(GameData.Rules.Chart.Places[caughtBranch.FugitivePort(caughtFug)], 0);
            Assert.True(caughtBranch.EnterPort().Done);
        }
        Assert.True(caughtBranch.ResolveFugitive(caughtFug, "hand-in").Done);
        var caughtReload = Career.Load(GameData.Rules, caughtBranch.Save(), "warrant-caught-reload");
        Assert.Equal(FugitiveStatus.HandedIn, caughtReload.FugitiveCasesKnown.Single(f => f.Id == lead.Id).Status);
        Assert.Contains(caughtReload.Log, l => l.Kind == LogKind.Name && l.Text.Contains(caughtReload.FugitiveName(caughtFug), StringComparison.Ordinal) && l.Text.Contains("handed over", StringComparison.OrdinalIgnoreCase));

        // Divergent branch: wrong exits let the fugitive flee by sea.
        var fledBranch = Career.Load(GameData.Rules, warrantSnap, "warrant-flee");
        var fledFug = fledBranch.FugitiveCasesKnown.Single(f => f.Id == lead.Id);
        var wrongExits = Enum.GetValues<FugitiveExit>().Where(e => e != fledFug.EscapeExit).Take(2).ToArray();
        Assert.True(fledBranch.SearchForFugitive(fledFug, trustGood, wrongExits[0], wrongExits[1]).Done);
        Assert.Equal(FugitiveStatus.Fled, fledFug.Status);
        Assert.Contains(fledBranch.Log, l => l.Kind == LogKind.Name && l.Text.Contains(fledBranch.FugitiveName(fledFug), StringComparison.Ordinal) && l.Text.Contains("sailed for", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(fledBranch.Log, l => l.Text.Contains("handed over", StringComparison.OrdinalIgnoreCase));

        // 2. Mendoza rescue vs waiting departure branch (#241.4).
        var romance = new Career(GameData.Rules, 7);
        var partner = GameData.Rules.Data.Partners.First();
        Assert.True(romance.LeavePort().Done);
        if (Career.Crowns.Contains(romance.RulerOf(partner.Port)))
            romance.State.Standing[romance.RulerOf(partner.Port)] = 10;
        romance.Stand(GameData.Rules.Chart.Places[partner.Port], 0);
        Assert.True(romance.EnterPort().Done);
        romance.State.Ports[partner.Port].Visits = 3;
        Assert.True(romance.ChoosePartner(partner, "meet").Done);
        Assert.True(romance.ChoosePartner(partner, partner.Preference == Confidence.Kept ? "private" : "public").Done);
        var prec = romance.PartnerRecord(partner)!;
        prec.Favour = true;
        prec.Gift = true;
        if (romance.PartnerChoices(partner).Any(c => c.Key == "invitation" && c.Closed is null))
            Assert.True(romance.ChoosePartner(partner, "invitation").Done);
        Assert.True(romance.ChoosePartner(partner, "court").Done);
        Assert.True(romance.TriggerKidnapping(partner).Done);
        Assert.True(romance.AskGovernorKidnappingLead().Done);
        var mendozaSnap = romance.Save();

        // Rescue branch at sea.
        var rescueBranch = Career.Load(GameData.Rules, mendozaSnap, "mendoza-rescue");
        Assert.True(rescueBranch.LeavePort().Done);
        var mendozaVessel = rescueBranch.State.Vessels.Single(v => v.Id == rescueBranch.ActiveKidnapping!.VesselId);
        var mendozaShip = BringIntoView(rescueBranch, mendozaVessel);
        rescueBranch.Take(mendozaShip);
        Assert.True(rescueBranch.DecidePrize(PrizeFate.Sink).Done);
        var rescueReload = Career.Load(GameData.Rules, rescueBranch.Save(), "mendoza-rescue-reload");
        Assert.True(rescueReload.WasPartnerRescued(partner));
        Assert.Contains(rescueReload.Log, l => l.Kind == LogKind.Name && l.Text.Contains(partner.Name, StringComparison.Ordinal) && l.Text.Contains("1,500 pesos", StringComparison.Ordinal));

        // Waiting branch: Mendoza arrives ashore and later departs for next Spanish port.
        var waitBranch = Career.Load(GameData.Rules, mendozaSnap, "mendoza-wait");
        var waitShip = waitBranch.State.Vessels.Single(v => v.Id == waitBranch.ActiveKidnapping!.VesselId);
        waitShip.Along = waitShip.Way.Zip(waitShip.Way.Skip(1)).Sum(p => (p.First - p.Second).Length) + 100;
        waitBranch.Pass(0.2);
        waitBranch.Pass(36);
        Assert.False(waitBranch.WasPartnerRescued(partner));
        Assert.Contains(waitBranch.Log, l => l.Kind == LogKind.Name && l.Text.Contains("Colonel Mendoza sailed from", StringComparison.Ordinal));
        Assert.DoesNotContain(waitBranch.Log, l => l.Text.Contains("1,500 pesos", StringComparison.Ordinal));

        // 3. Delivered vs intercepted seedlings, governor, and settlers voyages agree with resulting town state (#241.7).
        var townBase = new Career(GameData.Rules, 7);
        townBase.State.Peace = double.MaxValue;
        Assert.True(townBase.LeavePort().Done);
        var seedTarget = townBase.ActivePorts.First(p => townBase.RulerOf(p) == Nation.Spain && townBase.State.Ports[p].SugarBonus < 0.01);
        var govTarget = townBase.ActivePorts.First(p => townBase.RulerOf(p) == Nation.Spain && p != seedTarget);
        var setTarget = townBase.ActivePorts.First(p => townBase.RulerOf(p) == Nation.Spain && p != seedTarget && p != govTarget);
        var origSugar = townBase.State.Ports[seedTarget].SugarBonus;
        var origGov = townBase.State.Ports[govTarget].Governor;
        var origPop = townBase.State.Ports[setTarget].Population;

        // Delivered branch
        var delivered = Career.Load(GameData.Rules, townBase.Save(), "town-delivered");
        var spanishShips = delivered.State.Vessels.Where(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant && delivered.RivalOf(v) is null).Take(3).ToArray();
        void StageDispatch(Vessel v, string to, Consignment kind, string? nominee = null)
        {
            v.Lying = false;
            v.To = to;
            v.Way = [v.Position, GameData.Rules.Chart.Places[to]];
            v.Along = v.Way.Zip(v.Way.Skip(1)).Sum(p => (p.First - p.Second).Length) + 100;
            v.Dispatch = new Dispatch(to, kind, null, Recipient: Nation.Spain, GovernorNominee: nominee);
        }
        StageDispatch(spanishShips[0], seedTarget, Consignment.Seedlings);
        StageDispatch(spanishShips[1], govTarget, Consignment.Governor, "Governor Navarro");
        StageDispatch(spanishShips[2], setTarget, Consignment.Settlers);
        delivered.Pass(0.2);
        var deliveredReload = Career.Load(GameData.Rules, delivered.Save(), "town-delivered-reload");
        Assert.InRange(deliveredReload.State.Ports[seedTarget].SugarBonus - origSugar, 0.44, 0.46);
        Assert.Equal("Governor Navarro", deliveredReload.State.Ports[govTarget].Governor);
        Assert.Equal(origPop + 110, deliveredReload.State.Ports[setTarget].Population);
        Assert.Contains("sugar seedlings", deliveredReload.State.Ports[seedTarget].Tidings, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("new governor", deliveredReload.State.Ports[govTarget].Tidings, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("settlers", deliveredReload.State.Ports[setTarget].Tidings, StringComparison.OrdinalIgnoreCase);

        // Intercepted branch: state stays unchanged and failed deliveries are logged + recorded overdue.
        var intercepted = Career.Load(GameData.Rules, townBase.Save(), "town-intercepted");
        var intShips = intercepted.State.Vessels.Where(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant && intercepted.RivalOf(v) is null).Take(3).ToArray();
        var plans = new (Vessel Ship, string To, Consignment Kind, string? Nominee)[]
        {
            (intShips[0], seedTarget, Consignment.Seedlings, null),
            (intShips[1], govTarget, Consignment.Governor, "Governor Navarro"),
            (intShips[2], setTarget, Consignment.Settlers, null),
        };
        foreach (var (ship, to, kind, nominee) in plans)
        {
            ship.Lying = false;
            ship.To = to;
            ship.Dispatch = new Dispatch(to, kind, null, Recipient: Nation.Spain, GovernorNominee: nominee);
            var hull = BringIntoView(intercepted, ship);
            intercepted.Take(hull);
            Assert.True(intercepted.DecidePrize(PrizeFate.Sink).Done);
        }
        Assert.Contains(intercepted.Log, l => l.Kind == LogKind.Sea && l.Text.Contains("sugar seedlings", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(intercepted.Log, l => l.Kind == LogKind.Sea && l.Text.Contains("new governor", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(intercepted.Log, l => l.Kind == LogKind.Sea && l.Text.Contains("settlers", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(origSugar, intercepted.State.Ports[seedTarget].SugarBonus);
        Assert.Equal(origGov, intercepted.State.Ports[govTarget].Governor);
        Assert.Equal(origPop, intercepted.State.Ports[setTarget].Population);
    }

    private static Ship BringIntoView(Career career, Vessel vessel)
    {
        var offset = new Vec2(65, 0);
        var position = career.Rules.Chart.Clear(vessel.Position - offset);
        career.Player.MoveTo(position, 90, 5);
        if (vessel.Ship >= 0)
            career.World.Find(vessel.Ship)!.MoveTo(position + offset, 90, 5);
        else
        {
            vessel.Lying = false;
            vessel.Position = position + offset;
            vessel.Way = career.Rules.Chart.RouteFrom(vessel.Position, vessel.To);
            vessel.Along = 0;
        }
        career.State.UntilLooked = 0;
        career.Step();
        return career.World.Find(vessel.Ship) ?? throw new InvalidOperationException("Vessel did not appear in world.");
    }

    private static ControlLayoutEntry[] StandardLayoutEntries() =>
    [
        new("fire", "Fire", "sailing and fighting", ["Space"], ["Space"]),
        new("shot_round", "Load round shot", "fighting", ["Key1", "R"], ["R"]),
        new("shot_chain", "Load chain shot", "fighting", ["Key2", "C"], ["C"]),
        new("shot_grape", "Load grape shot", "fighting", ["Key3", "G"], ["G"]),
        new("port", "Put into port", "sailing and fighting", ["Enter"], ["B"]),
        new("papers", "Ship's papers", "sailing and fighting", ["J"], ["J"]),
        new("logbook", "Captain's log", "sailing", ["F4"], ["Shift+O"]),
        new("treasure", "Active treasure", "sailing", ["F5"], ["Shift+T"]),
        new("encyclopedia", "Pirate-o-pedia", "sailing and fighting", ["F8"], ["Shift+P"]),
        new("quest_log", "Quest log", "sailing", ["F11"], ["Shift+J"]),
        new("rivals", "Rival captains", "sailing and fighting", ["N"], ["N"]),
    ];
}
