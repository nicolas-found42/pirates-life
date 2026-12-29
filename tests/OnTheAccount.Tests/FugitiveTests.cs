using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class FugitiveTests
{
    [Fact]
    public void Every_witness_can_be_paid_and_corroboration_still_yields_a_working_watch()
    {
        var seen = new HashSet<FugitiveWitness?>();
        foreach (var seed in Enumerable.Range(1, 50))
        {
            var (career, f) = Investigate((ulong)seed);
            var (trust, a, b) = Corroborate(career, f);
            Assert.True(career.SearchForFugitive(f, trust, a, b).Done);
            Assert.Equal(FugitiveStatus.Caught, f.Status);
            seen.Add(f.PaidWitness);
        }

        Assert.True(seen.SetEquals(new FugitiveWitness?[]
        {
            null, FugitiveWitness.Lamplighter, FugitiveWitness.Hawker, FugitiveWitness.WharfClerk,
        }));
    }

    [Fact]
    public void Corroborating_witnesses_and_posting_two_exits_catches_the_fugitive_after_reload()
    {
        var (career, f) = Investigate(seed: 7);
        var loaded = Career.Load(career.Rules, career.Save(), "pending warrant");
        var warrant = Assert.Single(loaded.FugitiveCasesKnown);
        Assert.Equal(career.FugitiveClues(f), loaded.FugitiveClues(warrant));
        Assert.False(loaded.SearchForFugitive(warrant, FugitiveWitness.WharfClerk, FugitiveExit.FishSteps, FugitiveExit.FishSteps).Done);
        var (trust, a, b) = Corroborate(loaded, warrant);
        Assert.True(loaded.SearchForFugitive(warrant, trust, a, b).Done);
        Assert.Equal(FugitiveStatus.Caught, warrant.Status);
        Assert.True(loaded.HasCaughtFugitive);
        Assert.False(loaded.SearchForFugitive(warrant, FugitiveWitness.WharfClerk, a, b).Done);

        var chest = loaded.Company.Chest;
        Assert.True(NationTests.Call(loaded, loaded.FugitivePort(warrant)).Done);
        Assert.True(loaded.ResolveFugitive(warrant, "hand-in").Done);
        Assert.Equal(chest + loaded.FugitiveBounty(warrant), loaded.Company.Chest);
        Assert.False(loaded.ResolveFugitive(warrant, "hand-in").Done);
        Assert.False(loaded.OpenFugitiveCase(warrant.Id).Done);
    }

    [Fact]
    public void Believing_the_paid_witness_launches_a_real_pursuit_that_survives_saving()
    {
        var (career, f) = Enumerable.Range(1, 30).Select(seed => Investigate((ulong)seed))
            .First(entry => entry.Fugitive.PaidWitness is not null);
        var (_, a, b) = Corroborate(career, f);
        Assert.True(career.SearchForFugitive(f, f.PaidWitness!.Value, a, b).Done);
        var ship = Assert.Single(career.FugitivePursuits);
        Assert.Equal("Three Bells", ship.Name);
        Assert.Equal("nassau", ship.To);
        Assert.Contains(ship, career.State.Vessels);
        Assert.False(career.HasCaughtFugitive);

        var loaded = Career.Load(career.Rules, career.Save(), "fugitive under sail");
        var wanted = Assert.Single(loaded.FugitivePursuits);
        Assert.Equal(ship.Id, wanted.Id);
        Assert.True(loaded.LeavePort().Done);
        var at = loaded.Rules.Chart.Clear(wanted.Position + new Vec2(-65, 0));
        TrafficTests.Lay(loaded, wanted, at, new Vec2(65, 0), wanted.To);
        var hull = Assert.IsType<Ship>(loaded.World.Find(wanted.Ship));
        var gold = loaded.Company.Chest;
        loaded.Take(hull);

        var record = Assert.Single(loaded.FugitiveCasesKnown);
        Assert.Equal(FugitiveStatus.Caught, record.Status);
        Assert.Empty(loaded.FugitivePursuits);
        Assert.DoesNotContain(wanted, loaded.State.Vessels);
        Assert.Null(loaded.World.Find(hull.Id));
        Assert.Null(loaded.Spoils);
        Assert.Equal(gold, loaded.Company.Chest);

        Assert.True(loaded.ResolveFugitive(record, "recruit").Done);
        var recruit = Assert.Single(loaded.State.Officers);
        Assert.Equal(record.Id, recruit.Id);
        Assert.Equal(Job.Boatswain, recruit.Job);
        Assert.False(loaded.ResolveFugitive(record, "recruit").Done);
        var restored = Career.Load(loaded.Rules, loaded.Save(), "signed on");
        Assert.Equal(recruit.Name, Assert.Single(restored.State.Officers).Name);
        Assert.True(restored.HasCaughtFugitive);
    }

    [Fact]
    public void A_warrant_cannot_add_a_seventh_officer_even_if_the_job_is_open()
    {
        var (career, f) = Investigate();
        var (trust, a, b) = Corroborate(career, f);
        Assert.True(career.SearchForFugitive(f, trust, a, b).Done);
        career.Company.Fortune = 2500;
        var job = career.Rules.Data.Officers.Roster[f.Id].Job;
        foreach (var other in Enum.GetValues<Job>().Where(j => j != job).Take(6)) OfficerTests.Hire(career, other);
        Assert.True(NationTests.Call(career, career.FugitivePort(f)).Done);
        Assert.False(career.ResolveFugitive(f, "recruit").Done);
        Assert.Equal(FugitiveStatus.Caught, f.Status);
        Assert.True(career.DismissOfficer(career.State.Officers[0]).Done);
        Assert.True(career.ResolveFugitive(f, "recruit").Done);
        Assert.Equal(6, career.State.Officers.Count);
    }

    [Fact]
    public void Release_buys_real_provisions_once()
    {
        var (career, f) = Investigate();
        var (trust, a, b) = Corroborate(career, f);
        Assert.True(career.SearchForFugitive(f, trust, a, b).Done);
        Assert.True(career.ResolveFugitive(f, "release").Done);

        var hold = career.Company.Cargo[Good.Provisions];
        var market = career.State.InPort!;
        var merchant = career.State.Ports[market].Stores[Good.Provisions];
        Assert.True(career.ResolveFugitive(f, "favour").Done);
        Assert.True(career.Company.Cargo[Good.Provisions] > hold);
        Assert.Equal(career.Company.Cargo[Good.Provisions] - hold,
            merchant - career.State.Ports[market].Stores[Good.Provisions], 6);
        Assert.False(career.ResolveFugitive(f, "favour").Done);
        var loaded = Career.Load(career.Rules, career.Save(), "redeemed favour");
        Assert.Empty(loaded.FugitiveChoices(Assert.Single(loaded.FugitiveCasesKnown)));
    }

    [Fact]
    public void Failure_to_cover_either_escape_route_and_waiting_lets_the_target_reach_shelter()
    {
        var (career, f) = Investigate();
        var (trust, a, b) = Corroborate(career, f);
        var wrong = Enum.GetValues<FugitiveExit>().Where(e => e != a && e != b).ToArray();
        Assert.True(career.SearchForFugitive(f, trust, wrong[0], wrong[1]).Done);
        var ship = Assert.Single(career.FugitivePursuits);
        career.Pass(240);
        Assert.Contains(f.Status, new[] { FugitiveStatus.Escaped, FugitiveStatus.Lost });
        Assert.False(career.HasCaughtFugitive);
        Assert.Empty(career.FugitivePursuits);
        Assert.DoesNotContain(ship, career.State.Vessels);
        Assert.False(career.OpenFugitiveCase(f.Id).Done);
    }

    [Fact]
    public void The_same_issuing_port_offers_distinct_places_offenses_and_bounties_across_seeds()
    {
        var seen = new HashSet<(string Hiding, string Charge, int Price)>();
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var career = NationTests.Start(seed);
            var lead = Assert.Single(career.FugitiveLeads);
            Assert.Equal("tortuga", lead.Port);
            Assert.True(career.OpenFugitiveCase(lead.Id).Done);
            var opened = Assert.Single(career.FugitiveCasesKnown);
            var location = career.FugitiveHidingPort(opened);
            seen.Add((location, career.FugitiveCharge(opened), career.FugitiveBounty(opened)));
            Assert.Contains(career.Log, line => line.Text.Contains(career.PlaceName(location), StringComparison.Ordinal));
            Assert.True(NationTests.Call(career, location).Done);
            Assert.True(career.CanInvestigate(opened));
        }
        Assert.True(seen.Select(entry => entry.Hiding).Distinct().Count() > 1);
        Assert.Equal(2, seen.Select(entry => entry.Charge).Distinct().Count());
        Assert.Equal(2, seen.Select(entry => entry.Price).Distinct().Count());
    }

    private static (Career Career, Fugitive Fugitive) Investigate(ulong seed = 7)
    {
        var career = NationTests.Start(seed);
        var lead = Assert.Single(career.FugitiveLeads);
        Assert.True(career.OpenFugitiveCase(lead.Id).Done);
        var record = Assert.Single(career.FugitiveCasesKnown);
        Assert.True(NationTests.Call(career, career.FugitiveHidingPort(record)).Done);
        Assert.False(career.SearchForFugitive(record, FugitiveWitness.WharfClerk, FugitiveExit.FishSteps, FugitiveExit.MarketArch).Done);
        foreach (var witness in Enum.GetValues<FugitiveWitness>())
            Assert.True(career.QuestionFugitiveWitness(record, witness).Done);
        Assert.Equal(3, career.FugitiveClues(record).Count());
        return (career, record);
    }

    private static (FugitiveWitness Trust, FugitiveExit First, FugitiveExit Second) Corroborate(Career career, Fugitive fugitive)
    {
        var accounts = Assert.Single(career.FugitiveClues(fugitive).GroupBy(clue => clue.Place), claims => claims.Count() >= 2);
        var names = Enum.GetValues<FugitiveExit>().Where(exit =>
            accounts.Any(clue => clue.Testimony.Contains(Career.ExitName(exit), StringComparison.OrdinalIgnoreCase))).ToArray();
        Assert.Equal(2, names.Length);
        return (accounts.First().Witness, names[0], names[1]);
    }
}
