using System.Diagnostics;
using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class SaveTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"account-saves-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    private static Career Played(ulong seed, bool raids, double days)
    {
        var career = new Career(GameData.Rules, seed);
        var bot = new CareerBot(career, raids);
        bot.Play(days);
        while (!career.CanSave || career.State.InPort is not null) bot.Turn(); // mid-ocean, with ships about
        for (var i = 0; i < 200 && career.AtSea; i++) career.Step();
        while (!career.CanSave) bot.Turn();
        return career;
    }

    [Fact]
    public void Saving_and_loading_gives_the_same_result_as_never_saving() => Parallel.For(1, 7, seed => PlayOn((ulong)seed, raids: seed % 3 != 0));

    private static void PlayOn(ulong seed, bool raids)
    {
        var original = Played(seed, raids, 200 + seed * 60);
        var loaded = Career.Load(GameData.Rules, original.Save(), "test");
        Assert.Equal(original.Save(), loaded.Save());

        // Two years later, having made the same choices, they still match to the last figure.
        var (one, other) = (new CareerBot(original, raids), new CareerBot(loaded, raids));
        for (var years = 0; years < 2; years++)
        {
            one.Play(365);
            other.Play(365);
            while (!original.CanSave) one.Turn();
            while (!loaded.CanSave) other.Turn();
            Assert.Equal(original.Save(), loaded.Save());
        }
    }

    [Fact]
    public void Ships_arriving_together_draw_the_same_gold_and_layover_after_loading()
    {
        var original = new Career(GameData.Rules, 5);
        original.LeavePort();
        var harbour = original.Rules.Chart.Places["portRoyal"];
        var offing = harbour + new Vec2(0, 160);
        var pair = original.State.Vessels.Where(v => v.Nation == Nation.England).Take(2).ToArray();
        GameData.RemoveTraffic(original, v => !pair.Contains(v));
        foreach (var vessel in pair) vessel.Lying = true;
        // They came into sight in the opposite order to the list in the save.
        TrafficTests.Lay(original, pair[1], offing, new Vec2(90, 0));
        TrafficTests.Lay(original, pair[0], offing, new Vec2(-90, 0));
        for (var i = 0; i < 2; i++) original.World.Find(pair[i].Ship)!.MoveTo(harbour + new Vec2(60 * i - 30, 0), 0, 0);
        original.State.UntilLooked = 0;
        var loaded = Career.Load(GameData.Rules, original.Save(), "arrivals");
        original.Step();
        loaded.Step();
        Assert.All(pair, vessel => Assert.True(vessel.Lying));
        Assert.Equal(original.Save(), loaded.Save());
    }

    [Fact]
    public void Saves_carry_a_version_and_newer_ones_are_refused_politely()
    {
        var json = new Career(GameData.Rules, 1).Save();
        Assert.StartsWith("{\"version\":6,", json);
        var error = Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, json.Replace("\"version\":6,", "\"version\":99,"), "Later"));
        Assert.Contains("newer version of the game", error.Message);
    }

    [Fact]
    public void An_old_career_keeps_its_berth_hold_and_market_on_the_larger_chart()
    {
        var file = SaveFile.Read(new Career(GameData.Rules, 3).Save(), "Tortuga") with { Version = 1 };
        var state = file.Career;
        string[] ports = ["portRoyal", "santiago", "baracoa", "petitGoave", "portDePaix", "tortuga"];
        foreach (var key in state.Ports.Keys.Except(ports).ToArray()) state.Ports.Remove(key);
        state.Standing.Remove(Nation.Netherlands);
        state.Notebook.Clear();
        state.Vessels.Clear();
        state.Rivals.Clear();
        state.RivalChronicle.Clear();
        state.RivalLuck = 0;
        foreach (var good in new[] { Good.Hides, Good.Logwood, Good.Cocoa, Good.Munitions })
        {
            state.Company.Cargo.Remove(good);
            foreach (var port in state.Ports.Values) port.Stores.Remove(good);
        }
        state.Company.Cargo[Good.Sugar] = 7;
        state.Ports["tortuga"].Stores[Good.Cloth] = 23;
        var expanded = Career.Load(GameData.Rules, DataFile.Write(file), "Tortuga");
        Assert.Equal("tortuga", expanded.State.InPort);
        Assert.Equal(GameData.Chart.Places["tortuga"], expanded.Player.Position);
        Assert.Equal(53, expanded.State.Ports.Count);
        Assert.Equal(7, expanded.Company.Cargo[Good.Sugar]);
        Assert.Equal(0, expanded.Company.Cargo[Good.Cocoa]);
        Assert.Equal(23, expanded.State.Ports["tortuga"].Stores[Good.Cloth]);
        var json = expanded.Save();
        Assert.Equal(json, Career.Load(GameData.Rules, json, "Caribbean").Save());

        state.Ports.Remove("santiago");
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, DataFile.Write(file), "Incomplete"));
    }

    [Fact]
    public void A_stage_four_command_keeps_its_captain_and_sails_on_after_rivals_arrive()
    {
        using var file = new System.IO.Compression.GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "saves", "stage-4.career.gz")), System.IO.Compression.CompressionMode.Decompress);
        var json = new StreamReader(file).ReadToEnd();
        var old = SaveFile.Read(json, "Tide Runner");
        Assert.Equal(4, old.Version);
        var career = Career.Load(GameData.Rules, json, "Tide Runner");
        Assert.Equal("portRoyal", career.State.InPort);
        var detached = Assert.Single(career.State.Cruises);
        Assert.Equal("Tide Runner", detached.Prize.Name);
        Assert.Equal("Mary Blake", career.Skipper(detached.Prize)!.Name);
        Assert.Equal(old.Career.Vessels.Count, career.State.Vessels.Count);
        Assert.NotEmpty(career.State.Rivals);
        Assert.All(career.State.Ports, p => Assert.Equal(GameData.Rules.Data.Towns[p.Key].Nation, career.RulerOf(p.Key)));
        var replay = Career.Load(GameData.Rules, career.Save(), "Converted");
        Assert.True(career.LeavePort().Done && replay.LeavePort().Done);
        for (var i = 0; i < 500; i++)
        {
            career.Step();
            replay.Step();
        }
        Assert.Equal(career.Save(), replay.Save());
    }

    [Fact]
    public void A_stage_three_escort_keeps_her_ship_and_distance_under_way()
    {
        using var file = new System.IO.Compression.GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "saves", "stage-3.career.gz")), System.IO.Compression.CompressionMode.Decompress);
        var json = new StreamReader(file).ReadToEnd();
        var old = SaveFile.Read(json, "Providence");
        Assert.Equal(3, old.Version);
        var career = Career.Load(GameData.Rules, json, "Providence");
        var escort = Assert.Single(career.Orders);
        Assert.Equal(Errand.Escort, escort.Kind);
        Assert.True(escort.Sailed > 0);
        Assert.Equal(old.Career.Missions.Single(m => m.Id == escort.Id).Sailed, escort.Sailed);
        Assert.Equal(escort.Ship, career.ShipOf(escort)!.Name);
        Assert.Empty(career.State.Officers);
        Assert.Empty(career.State.Fittings);
        Assert.Empty(career.State.Cruises);
        var replay = Career.Load(GameData.Rules, career.Save(), "Converted");
        for (var i = 0; i < 300; i++)
        {
            career.Step();
            replay.Step();
        }
        Assert.True(escort.Sailed > old.Career.Missions.Single(m => m.Id == escort.Id).Sailed);
        Assert.Equal(career.Save(), replay.Save());
    }

    [Fact]
    public void A_career_from_before_there_were_ranks_carries_on()
    {
        using var file = new System.IO.Compression.GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "saves", "stage-2.career.gz")), System.IO.Compression.CompressionMode.Decompress);
        var json = new StreamReader(file).ReadToEnd();
        var old = SaveFile.Read(json, "Before");
        Assert.Equal(2, old.Version);
        var career = Career.Load(GameData.Rules, json, "Before");
        Assert.Equal(old.Career.Company.Chest, career.Company.Chest);
        Assert.Equal(old.Career.Standing, career.State.Standing);
        Assert.Equal(old.Career.Vessels.Count, career.State.Vessels.Count);
        Assert.All(Career.Crowns, c => Assert.Equal(0, career.With(c).Rank));
        Assert.Equal(new Ensign(Colours.Own), career.State.Flag);

        // What history had already brought about by that day is true, and it is no news.
        var made = new DateOnly(1697, 9, 20);
        if (career.Date < made) Assert.True(career.AtWar(Nation.England, Nation.France));
        Assert.Equal(career.AtWar(Nation.England, Nation.France), career.ThoughtAtWar(Nation.England, Nation.France));
        var saved = career.Save();
        Assert.StartsWith("{\"version\":6,", saved);
        Assert.Equal(saved, Career.Load(GameData.Rules, saved, "After").Save());
        new CareerBot(career, raids: true) { Serves = Nation.England, Spares = [Nation.England] }.Play(365);
    }

    [Fact]
    public void A_career_in_service_plays_on_the_same_after_loading() => Parallel.ForEach([Nation.England, Nation.France, Nation.Pirates], nation =>
    {
        CareerBot Captain(Career c) => new(c, raids: true) { Serves = nation, Spares = [nation], Flag = new(nation == Nation.Pirates ? Colours.Black : Colours.Own) };
        var original = new Career(GameData.Rules, 11);
        var bot = Captain(original);
        bot.Play(300);
        bool Active(Mission m) => m.For == nation && m.State == Progress.Taken;
        bool Ready() => original.AtSea && original.CanSave && original.Orders.Any(Active);
        // Make a real port call if the unscripted voyage has not found an active contract.
        bool CallForWork()
        {
            if (!original.CanSave || original.Orders.Any(Active)) return false;
            var ports = original.State.Ports.Keys
                .Where(p => original.RulerOf(p) == nation && original.Refusal(p) is null)
                .OrderBy(p => original.Rules.Chart.StillToSail(p, original.Player.Position)).ToArray();
            foreach (var port in ports)
            {
                if (original.State.InPort is not null && !original.LeavePort().Done) return false;
                if (!NationTests.Call(original, port).Done) continue;
                var offer = original.Offers.Where(m => m.For == nation && original.CannotTake(m) is null)
                    .OrderBy(m => m.Kind == Errand.Freight ? 0 : 1).FirstOrDefault();
                if (offer is null || !original.Accept(offer).Done) continue;
                Assert.True(original.LeavePort().Done);
                return true;
            }
            return false;
        }

        for (var i = 0; i < 400_000 && !Ready(); i++)
        {
            if (i % 15_000 == 0 && CallForWork()) break;
            bot.Turn();
        }
        Assert.True(original.AtSea && original.CanSave && original.Orders.Any(Active), $"No active work for {nation} at sea");
        var loaded = Career.Load(GameData.Rules, original.Save(), "test");
        var (one, other) = (Captain(original), Captain(loaded));
        one.Play(500);
        other.Play(500);
        while (!original.CanSave) one.Turn();
        while (!loaded.CanSave) other.Turn();
        Assert.Equal(original.Save(), loaded.Save());
    });

    [Fact]
    public void A_damaged_save_says_so_and_never_crashes()
    {
        var json = new Career(GameData.Rules, 1).Save();
        var random = new SimRandom(6);
        for (var i = 0; i < 300; i++)
        {
            var at = (int)random.Range(0, json.Length);
            var broken = (i % 3) switch
            {
                0 => json[..at],
                1 => json.Remove(at, Math.Min(json.Length - at, 1 + (int)random.Range(0, 60))),
                _ => json[..at] + (char)random.Range(32, 126) + json[Math.Min(json.Length, at + 1)..],
            };
            try
            {
                Career.Load(GameData.Rules, broken, "Broken"); // a changed digit may still be a fine save
            }
            catch (DataFileException e)
            {
                Assert.Contains("Broken", e.Message);
            }
        }

        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, "", "Empty"));
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, "not json", "Text"));
    }

    [Fact]
    public void A_well_formed_save_with_missing_references_is_refused_before_play()
    {
        var career = new Career(GameData.Rules, 1);
        var file = SaveFile.Read(career.Save(), "intact");
        var broken = file with { World = file.World with { Ships = [] } };
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, DataFile.Write(broken), "No flagship"));
        file.Career.Company.Cargo.Remove(Good.Provisions);
        Assert.Throws<DataFileException>(() => Career.Load(GameData.Rules, DataFile.Write(file), "No cargo record"));
    }

    [Fact]
    public void An_interrupted_save_never_destroys_the_one_before()
    {
        var saves = new SaveFolder(folder);
        saves.Write("Captain", "first");
        // Power fails halfway through writing the next one.
        var written = Directory.GetFiles(folder).Single();
        File.WriteAllText(written + ".unfinished", "sec");
        Assert.Equal("first", saves.Read("Captain"));
        saves.Write("Captain", "second");
        Assert.Equal("second", saves.Read("Captain"));
        Assert.Equal("first", saves.Read("Captain", previous: true));
        Assert.True(Assert.Single(saves.All).HasPrevious);
        saves.Delete("Captain");
        Assert.Empty(saves.All);
        Assert.Throws<DataFileException>(() => saves.Read("Captain"));
    }

    [Fact]
    public void Nothing_can_be_saved_in_a_fight()
    {
        var career = new Career(GameData.Rules, 7);
        career.LeavePort();
        TrafficTests.Lay(career, career.State.Vessels[0], new Vec2(300, -300), new Vec2(80, 0));
        Assert.True(career.CanSave);
        career.Step(new Command.Engage(career.State.Vessels[0].Ship, false));
        Assert.False(career.CanSave);
        Assert.Throws<InvalidOperationException>(career.Save);
    }

    [Fact]
    public void A_raider_can_take_a_prize_sell_divide_and_resume_at_sea()
    {
        var career = new Career(GameData.Rules, 2);
        var captain = new CareerBot(career, raids: true) { Divides = false };
        // Take over in port as soon as the raider has brought home a saleable prize.
        Prize? prize = null;
        string? lastPort = null;
        var lastDockTick = -1L;
        var returns = 0;
        for (var turn = 0; turn < 400_000 && prize is null; turn++)
        {
            captain.Turn();
            var port = career.State.InPort;
            if (port is null) continue;
            prize = career.State.Prizes.FirstOrDefault(p => career.CannotSell(p) is null);
            returns = port == lastPort && career.World.Tick - lastDockTick < World.TicksPerSecond ? returns + 1 : 0;
            Assert.True(returns < 4, $"The raider stopped making sailing progress at {career.PlaceName(port)}. {career.MonthsOfFood:0.##} months of food, hull {career.Player.Hull:P0}, {career.Purse:N0} pesos.");
            (lastPort, lastDockTick) = (port, career.World.Tick);
        }

        Assert.True(career.State.Deeds.Prizes > 0);
        Assert.NotNull(prize);
        var chest = career.Company.Chest;
        var price = career.Fetches(prize);
        Assert.True(price > 0);
        Assert.True(career.SellPrize(prize).Done);
        Assert.Equal(chest + price, career.Company.Chest);
        Assert.DoesNotContain(prize, career.State.Prizes);

        var fortune = career.Company.Fortune;
        var share = career.Forecast().Yours;
        Assert.True(share > 0);
        Assert.True(career.Divide().Done);
        Assert.Equal(fortune + share, career.Company.Fortune);
        Assert.Equal(1, career.State.Deeds.Voyages);
        Assert.True(career.LeavePort().Done);
        Assert.True(career.AtSea);
        var saves = new SaveFolder(folder);
        saves.Write("Raider", career.Save());
        var resumed = Career.Load(GameData.Rules, saves.Read("Raider"), "Raider");
        Assert.Equal(career.Save(), resumed.Save());
        resumed.Step();
        Assert.True(resumed.Day > career.Day);
    }

    [Fact]
    public void An_accented_captain_name_has_one_save_across_unicode_spellings()
    {
        var saves = new SaveFolder(folder);
        saves.Write("Andre\u0301", "at sea");
        Assert.Equal("at sea", saves.Read("André"));
        saves.Write("André", "ashore");
        Assert.Single(saves.All);
        Assert.Equal("ashore", saves.Read(saves.All.Single().Name));
    }

    [Fact]
    public void Loading_is_quick()
    {
        var json = Played(2, raids: true, 700).Save();
        var watch = Stopwatch.StartNew();
        Career.Load(GameData.Rules, json, "test");
        Assert.True(watch.Elapsed.TotalSeconds < 2, $"{watch.Elapsed.TotalSeconds:0.0} s");
    }
}
