using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class UsabilityPresentationTests
{
    [Fact]
    public void Encyclopedia_covers_all_seven_categories_all_ports_ships_goods_and_valid_cross_links()
    {
        var book = EncyclopediaBook.Build(GameData.Rules);

        foreach (var category in EncyclopediaBook.Categories)
            Assert.NotEmpty(book.InCategory(category));

        // Every port, ship class, nation, trade good, and historical rival has an entry.
        Assert.Equal(GameData.Rules.Data.Towns.Count, book.InCategory("Ports").Count());
        Assert.Equal(GameData.Rules.Ships.Count, book.InCategory("Ship Classes").Count());
        Assert.Equal(Enum.GetValues<Nation>().Length, book.InCategory("Nations").Count());
        Assert.Equal(GameData.Rules.Data.Goods.Count, book.InCategory("Trade Goods").Count());
        var expectedFigures = GameData.Rules.Data.Rivals.Cast.Count(p => p.Value.History);
        Assert.Equal(expectedFigures, book.InCategory("Historical Figures").Count());
        Assert.True(book.InCategory("Weather & Sea").Count() >= 5);
        Assert.True(book.InCategory("Game Terms").Count() >= 8);

        // Every cross-link resolves to a real distinct article in the book.
        foreach (var article in book.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(article.Title));
            Assert.NotEmpty(article.Paragraphs);
            foreach (var linkId in article.Links)
            {
                Assert.NotEqual(article.Id, linkId);
                Assert.NotNull(book.Find(linkId));
            }
        }

        // Known cross-link chain: Port Royal -> England -> Letter of Marque -> Ranks & Land.
        var portRoyal = book.Find("port:portRoyal");
        Assert.NotNull(portRoyal);
        Assert.Contains("nation:england", portRoyal!.Links);
        var england = book.Find("nation:england");
        Assert.NotNull(england);
        Assert.Contains("term:letter-of-marque", england!.Links);
    }

    [Fact]
    public void Shift_modified_key_bindings_parse_format_and_distinguish_from_unshifted_keys()
    {
        var (keyShiftS, isShiftS) = KeyBindingFormat.Parse("Shift+S");
        Assert.Equal("S", keyShiftS);
        Assert.True(isShiftS);

        var (keyPlainS, isPlainS) = KeyBindingFormat.Parse("S");
        Assert.Equal("S", keyPlainS);
        Assert.False(isPlainS);

        Assert.Equal("Shift+S", KeyBindingFormat.Format("S", shift: true));
        Assert.Equal("L", KeyBindingFormat.Format("L", shift: false));
        Assert.False(KeyBindingFormat.SameBinding("S", "Shift+S"));
        Assert.False(KeyBindingFormat.SameBinding("L", "Shift+L"));
        Assert.True(KeyBindingFormat.SameBinding("shift+s", "Shift+S"));

        // Exact modifier matching isolates Shift+A from unshifted A (e.g. Shift+A Fire vs A port helm).
        Assert.True(KeyBindingFormat.Matches("Shift+A", "A", pressedShift: true));
        Assert.False(KeyBindingFormat.Matches("Shift+A", "A", pressedShift: false));
        Assert.True(KeyBindingFormat.Matches("A", "A", pressedShift: false));
        Assert.False(KeyBindingFormat.Matches("A", "A", pressedShift: true));
    }

    [Fact]
    public void Save_file_locator_and_direct_file_read_open_career_saves_from_cli_arguments()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pirates-direct-open-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            var folder = new SaveFolder(dir);
            var career = NationTests.Start(seed: 55);
            var saved = career.Save();
            folder.Write("direct-test", saved);
            var savePath = Path.Combine(dir, "direct-test.career");
            Assert.True(File.Exists(savePath));

            // Both positional .career path and --open-file=<path> are discovered while flags are skipped.
            Assert.Equal(savePath, SaveFileLocator.FindCareerArg(["--headless", savePath]));
            Assert.Equal(savePath, SaveFileLocator.FindCareerArg([$"--open-file={savePath}", "--scene=career"]));
            Assert.Null(SaveFileLocator.FindCareerArg(["--scene=career", "--rich=1"]));

            var raw = SaveFolder.ReadFile(savePath);
            var loaded = Career.Load(GameData.Rules, raw, Path.GetFileName(savePath));
            Assert.Equal(saved, loaded.Save());

            // Missing direct file throws DataFileException cleanly.
            Assert.Throws<DataFileException>(() => SaveFolder.ReadFile(Path.Combine(dir, "missing.career")));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Chart_filter_state_toggles_layers_independently_and_clamps_zoom_and_pan()
    {
        var state = new ChartFilterState();
        Assert.True(state.Events && state.Romance && state.Soldiers && state.Wealth);
        Assert.Equal(1.0, state.Zoom);
        Assert.Equal(0.0, state.PanX);
        Assert.Equal(0.0, state.PanY);

        // Toggle one layer at a time without disturbing the others.
        state.Events = false;
        Assert.False(state.Events);
        Assert.True(state.Romance && state.Soldiers && state.Wealth);

        state.Soldiers = false;
        Assert.False(state.Soldiers);
        Assert.True(state.Romance && state.Wealth);

        // Zoom clamps to [1.0, 3.0] and panning clamps within the zoomed viewport bounds.
        state.PanBy(0.5, 0.5);
        Assert.Equal(0.0, state.PanX); // Cannot pan at 1x zoom.
        Assert.Equal(0.0, state.PanY);

        state.ZoomBy(2.0);
        Assert.Equal(2.0, state.Zoom);
        state.PanBy(2.0, -2.0);
        Assert.Equal(0.25, state.PanX, 6);
        Assert.Equal(-0.25, state.PanY, 6);

        state.ZoomBy(10.0);
        Assert.Equal(3.0, state.Zoom);

        state.ResetView();
        Assert.Equal(1.0, state.Zoom);
        Assert.Equal(0.0, state.PanX);
        Assert.Equal(0.0, state.PanY);

        // Segment clipping retains visible interior span when one or both endpoints lie outside the chart frame.
        var clippedBothOutside = ChartFilterState.ClipSegment(-10, 50, 110, 50, 0, 0, 100, 100);
        Assert.NotNull(clippedBothOutside);
        Assert.Equal(0, clippedBothOutside!.Value.X0, 6);
        Assert.Equal(50, clippedBothOutside.Value.Y0, 6);
        Assert.Equal(100, clippedBothOutside.Value.X1, 6);
        Assert.Equal(50, clippedBothOutside.Value.Y1, 6);

        var clippedOneOutside = ChartFilterState.ClipSegment(50, 50, 150, 150, 0, 0, 100, 100);
        Assert.NotNull(clippedOneOutside);
        Assert.Equal(50, clippedOneOutside!.Value.X0, 6);
        Assert.Equal(50, clippedOneOutside.Value.Y0, 6);
        Assert.Equal(100, clippedOneOutside.Value.X1, 6);
        Assert.Equal(100, clippedOneOutside.Value.Y1, 6);

        Assert.Null(ChartFilterState.ClipSegment(-20, -20, -5, -10, 0, 0, 100, 100));
    }

    [Fact]
    public void Achievement_recaps_cover_career_milestones_and_persist_in_retirement_roll()
    {
        var rollDir = Path.Combine(Path.GetTempPath(), "pirates-recap-roll-" + Guid.NewGuid().ToString("N"));
        try
        {
            var career = NationTests.Start(seed: 61);
            Assert.True(NationTests.Call(career, "portRoyal").Done);
            career.Company.Fortune = 25000;
            career.Company.Chest = 4000;
            career.State.Standing[Nation.England] = 100;

            // Earn crown promotions (generating promotion ceremonies + land grants).
            Assert.True(career.AcceptHonour().Done);
            Assert.True(career.AcceptHonour().Done);
            Assert.True(career.TotalLandAcres > 0);

            // Settle a historical rival, uncover a lost city, solve a treasure & legend, and marry a rescued partner.
            var firstHistorical = career.Rules.Data.Rivals.Cast.First(p => p.Value.History).Key;
            career.State.Fame.SettledCaptains.Add(firstHistorical);
            var city = career.State.LostCities[0];
            city.Pieces.AddRange([0, 1, 2, 3]);
            city.Discovered = true;
            city.DiscoveredDay = career.Day;
            career.State.Treasures[0].Solved = true;
            career.State.LegendsSolved.Add(0);
            var partner = career.Rules.Data.Partners[0];
            career.State.RescuedPartners.Add(partner.Id);
            career.State.MarriedOnce = partner.Id;
            career.State.Partners.Add(new Partner { Id = partner.Id, Relationship = Relationship.Married, Helped = true });

            var recaps = career.AchievementRecaps();
            Assert.Contains(recaps, r => r.Category == "Rank & Estate" && r.CeremonyId is not null);
            Assert.Contains(recaps, r => r.Category == "Rivals");
            Assert.Contains(recaps, r => r.Category == "Lost Cities" && r.Title == city.Name);
            Assert.Contains(recaps, r => r.Category == "Treasures");
            Assert.Contains(recaps, r => r.Category == "Sea Legends");
            Assert.Contains(recaps, r => r.Category == "Romance" && r.Title.Contains("Rescued"));
            Assert.Contains(recaps, r => r.Category == "Romance" && r.Title.Contains("Married"));

            // Retire and persist into CareerRoll; recaps and retirement metadata round-trip cleanly.
            Assert.True(career.Retire().Done);
            var roll = new CareerRoll(rollDir);
            roll.Record(career);
            var entry = Assert.Single(roll.Top());
            Assert.Equal("Port Royal", entry.Residence);
            Assert.Equal(career.TotalLandAcres, entry.LandAcres);
            Assert.True(entry.ProtectedSavings > 0);
            Assert.NotNull(entry.Achievements);
            Assert.True(entry.Achievements!.Length >= 7);
            Assert.Contains(entry.Achievements, a => a.Category == "Rank & Estate" && a.CeremonyId is not null);

            // Reopening a legacy completed save (no RecordId) whose 10-field hash record already exists must not create a duplicate.
            var legacyDir = Path.Combine(rollDir, "legacy-id");
            Directory.CreateDirectory(legacyDir);
            var ending = career.Epilogue!;
            var legacyEntry = new
            {
                career.State.Captain,
                ending.Title,
                ending.Occupation,
                ending.Date,
                ending.Age,
                ending.Score,
                career.State.Deeds.Voyages,
                career.Company.Fortune,
                career.State.Profile,
                Fame = career.Fame.ToArray(),
            };
            var legacyHash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(DataFile.Write(new { entry = legacyEntry, ending, career.State.Luck, career.World.Tick }))));
            File.WriteAllText(Path.Combine(legacyDir, legacyHash + ".retired"), DataFile.Write(legacyEntry));
            var legacyRoll = new CareerRoll(legacyDir);
            legacyRoll.Record(career);
            Assert.Single(legacyRoll.Top());
        }
        finally
        {
            if (Directory.Exists(rollDir)) Directory.Delete(rollDir, recursive: true);
        }
    }
}
