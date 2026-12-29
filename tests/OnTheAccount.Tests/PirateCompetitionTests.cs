using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class PirateCompetitionTests
{
    [Fact]
    public void RIVAL_01_Live_top_ten_standings_rank_player_among_nine_competing_captains_and_update_live()
    {
        var c = NationTests.Start(41);
        var initial = c.TopTenPirates();
        Assert.Equal(10, initial.Count);
        Assert.Equal(Enumerable.Range(1, 10), initial.Select(e => e.Rank));
        Assert.Single(initial, e => e.IsPlayer);
        Assert.Equal(9, initial.Count(e => !e.IsPlayer));

        var startRank = c.PlayerPirateRank;
        // Player climbs the live Top Ten through gold, prizes, cities sacked, and ranks.
        c.Company.Fortune += 25000;
        c.State.Deeds.Prizes += 18;
        c.State.Deeds.CitiesSacked += 5;
        c.With(Nation.England).Rank = 4;

        var after = c.TopTenPirates();
        Assert.Equal(1, c.PlayerPirateRank);
        Assert.True(c.PlayerPirateRank <= startRank);
        var playerRow = after.Single(e => e.IsPlayer);
        Assert.Equal(1, playerRow.Rank);
        Assert.Equal(18, playerRow.Prizes);
        Assert.Equal(5, playerRow.CitiesSacked);
        Assert.Equal(4, playerRow.RanksHeld);
    }

    [Fact]
    public void RIVAL_02_All_four_classic_missing_historical_rivals_are_in_the_cast_with_era_notes_and_caches()
    {
        var c = NationTests.Start(7);
        var cast = c.Rules.Data.Rivals.Cast;
        string[] added = ["morgan", "lolonnais", "brasiliano", "lafitte"];
        foreach (var id in added)
        {
            Assert.True(cast.TryGetValue(id, out var profile), $"Missing rival profile {id}");
            Assert.True(profile!.History);
            Assert.True(profile.ClassicNine);
            Assert.False(string.IsNullOrWhiteSpace(profile.HistoricalEra));
            Assert.Contains(c.RivalCaches, cache => cache.Rival == id);
        }
        Assert.Equal("Henry Morgan", cast["morgan"].Name);
        Assert.Equal("François l’Olonnais", cast["lolonnais"].Name);
        Assert.Equal("Roc Brasiliano", cast["brasiliano"].Name);
        Assert.Equal("Jean Lafitte", cast["lafitte"].Name);
        Assert.Equal(9, cast.Values.Count(p => p.ClassicNine));

        // Legacy 12-cache save cleanly upgrades to 16 caches on load without corrupting existing caches.
        var json = c.Save();
        c.State.RivalCaches.RemoveAll(cache => added.Contains(cache.Rival));
        Assert.Equal(12, c.State.RivalCaches.Count);
        var upgraded = Career.Load(GameData.Rules, c.Save(), "upgrade-12-to-16-caches");
        Assert.Equal(16, upgraded.RivalCaches.Count);
        foreach (var id in added)
            Assert.Contains(upgraded.RivalCaches, cache => cache.Rival == id);
        Assert.NotEmpty(json);
    }

    [Fact]
    public void RIVAL_03_Nine_rivals_progress_provides_nine_named_slots_and_running_defeated_counter()
    {
        var c = NationTests.Start(41);
        var slots = c.NineRivalsProgress();
        Assert.Equal(9, slots.Count);
        Assert.Equal(Enumerable.Range(1, 9), slots.Select(s => s.Slot));
        Assert.Equal(0, c.PiratesDefeatedCount);
        Assert.Contains(slots, s => s.Id == "morgan" && s.Name == "Henry Morgan");
        Assert.Contains(slots, s => s.Id == "lafitte" && s.Name == "Jean Lafitte");
        Assert.Contains(slots, s => s.Id == "teach" && s.Name == "Edward Teach");

        // Defeating/settling a classic rival increments PiratesDefeatedCount and marks its individual slot.
        c.State.Rivals.Add(new Rival
        {
            Id = "morgan",
            Home = "tortuga",
            Status = RivalStatus.Captured,
            Started = c.Day,
            Encounters = new RivalEncounters { Captive = true },
        });
        c.State.Fame.SettledCaptains.Add("teach");

        Assert.Equal(2, c.PiratesDefeatedCount);
        var updated = c.NineRivalsProgress();
        Assert.True(updated.Single(s => s.Id == "morgan").Defeated);
        Assert.True(updated.Single(s => s.Id == "teach").Defeated);
        Assert.False(updated.Single(s => s.Id == "kidd").Defeated);

        // An NPC capture (Status == Captured without Encounters.Captive) must NOT count as a player defeat.
        c.State.Rivals.Add(new Rival
        {
            Id = "kidd",
            Home = "tortuga",
            Status = RivalStatus.Captured,
            Started = c.Day,
        });
        Assert.Equal(2, c.PiratesDefeatedCount);
        var kiddSlot = c.NineRivalsProgress().Single(s => s.Id == "kidd");
        Assert.False(kiddSlot.Defeated);
        Assert.Equal("Captured by another captain", kiddSlot.StatusText);

        // After rival fame is capped at 5 settled captains, capturing and releasing a 6th classic rival keeps defeat credit across save/reload.
        foreach (var id in new[] { "morgan", "teach", "lafitte", "roberts", "lolonnais" })
            c.State.Fame.SettledCaptains.Add(id);
        c.State.Fame.Rivals.Progress = 1;
        c.State.Fame.Rivals.Earned = 15;
        var rackham = new Rival
        {
            Id = "rackham",
            Home = "keys",
            Status = RivalStatus.Captured,
            Started = c.Day,
            Encounters = new RivalEncounters
            {
                Captive = true,
                Intel = new RivalIntel(c.Player.Position, c.Day, "Your prisoner", null, "Taken alive at the rail.", RivalStatus.Captured),
            },
        };
        c.State.Rivals.Add(rackham);
        Assert.Equal(6, c.PiratesDefeatedCount);
        Assert.True(c.ChooseRival(rackham, "release").Done);
        Assert.False(rackham.Encounters.Captive);
        Assert.Equal(RivalStatus.Retired, rackham.Status);
        Assert.Equal(6, c.PiratesDefeatedCount);
        Assert.True(c.NineRivalsProgress().Single(s => s.Id == "rackham").Defeated);

        var reloaded = Career.Load(GameData.Rules, c.Save(), "sixth-rival-released");
        Assert.Equal(6, reloaded.PiratesDefeatedCount);
        Assert.True(reloaded.NineRivalsProgress().Single(s => s.Id == "rackham").Defeated);
    }

    [Fact]
    public void RIVAL_04_and_05_Tavern_and_barmaid_leads_carry_estimated_gold_notoriety_rank_and_separate_destination()
    {
        var c = NationTests.Start(41);
        var rival = c.State.Rivals.First(r => r.Status == RivalStatus.Active && c.RivalShip(r) is not null);
        var ship = c.RivalShip(rival)!;
        rival.Fortune = 1380; // banked ashore — must NOT inflate gold reported aboard
        ship.Gold = 420;      // aboard strongroom -> rounded estimate ~400

        // Put the rival ship underway off Tortuga bound for Havana (separate destination from Tortuga sighting).
        var tortuga = c.Rules.Chart.Places["tortuga"];
        ship.From = "tortuga";
        ship.To = "havana";
        ship.Lying = false;
        ship.Way = [tortuga + new Vec2(120, 0), c.Rules.Chart.Places["havana"]];
        ship.Position = ship.Way[0];
        ship.Along = 0;

        Assert.True(NationTests.Call(c, "tortuga").Done);

        // 1. Tavern rumour (AskAboutRival) records aboard EstimatedGold (excluding shore fortune) AND separate ReportedDestination.
        var reply = c.AskAboutRival(rival, RivalClueSource.Tavern);
        Assert.True(reply.Done, reply.Text);
        var intel = Assert.IsType<RivalIntel>(c.RivalIntel(rival));
        Assert.Equal(400, intel.EstimatedGold);
        Assert.Equal("havana", intel.ReportedDestination);
        Assert.Equal("havana", c.RivalReportedDestination(rival));
        Assert.NotEqual("havana", c.Nearest(intel.At));

        // 2. Barmaid pirate lead includes notoriety rank, aboard estimated gold, sighting, and destination.
        var pirateLead = c.BarmaidLeads().FirstOrDefault(l => l.Kind == BarmaidLeadKind.Pirate);
        Assert.NotNull(pirateLead);
        Assert.Equal("havana", pirateLead!.To);
        Assert.True(pirateLead.EstimatedGold is >= 0);
        if (pirateLead.RivalId == rival.Id)
        {
            Assert.Equal(400, pirateLead.EstimatedGold);
            Assert.NotNull(pirateLead.RivalRank);
            Assert.Contains("Top Ten", pirateLead.Detail, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("400 pesos", pirateLead.Detail, StringComparison.OrdinalIgnoreCase);
        }

        // Empty strongroom reports 0 aboard even when shore-held fortune is large.
        ship.Gold = 0;
        Assert.Equal(0, c.EstimateRivalGold(rival));

        // 3. Intel fields persist cleanly across save and reload.
        var reloaded = Career.Load(GameData.Rules, c.Save(), "rival-intel-gold-dest");
        var savedRival = reloaded.State.Rivals.Single(r => r.Id == rival.Id);
        var savedIntel = Assert.IsType<RivalIntel>(reloaded.RivalIntel(savedRival));
        Assert.Equal(400, savedIntel.EstimatedGold);
        Assert.Equal("havana", savedIntel.ReportedDestination);
    }
}
