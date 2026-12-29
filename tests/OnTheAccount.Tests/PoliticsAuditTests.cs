using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class PoliticsAuditTests
{
    [Fact]
    public void Heat_closes_an_audience_without_changing_rank_eligibility()
    {
        var career = NationTests.Start();
        career.State.Standing[Nation.England] = 72;
        career.State.Ports["antigua"].Heat = 250;
        Assert.NotEqual("antigua", career.GovernorRecommendation(Nation.England));
        Assert.Contains("shut", career.HarbourTerms("antigua"));
        Assert.Null(career.WhyNoHonour(Nation.England));
        Assert.True(NationTests.Call(career, career.GovernorRecommendation(Nation.England)!).Done);
        Assert.True(career.AcceptHonour().Done);
        Assert.True(career.AcceptHonour().Done);
        var acres = career.With(Nation.England).LandAcres;
        Assert.Equal(Career.LandGrantForRank(2), acres);
        career.With(Nation.England).Rank = 1;
        var reloaded = Career.Load(career.Rules, career.Save(), "Before reappointment");
        var ceremonies = reloaded.PromotionCeremonies.Count();
        Assert.True(reloaded.AcceptHonour().Done);
        Assert.Equal(ceremonies, reloaded.PromotionCeremonies.Count());
        Assert.Equal(acres, reloaded.With(Nation.England).LandAcres);
        Assert.Equal(2, reloaded.With(Nation.England).Rank);
    }

    [Fact]
    public void Commission_fee_depends_on_other_titles_across_difficulties()
    {
        foreach (var difficulty in Enum.GetValues<Difficulty>())
        {
            var career = new Career(GameData.Rules, 7, difficulty: difficulty);
            var peers = Career.Crowns.Where(crown => crown != Nation.England).ToArray();
            for (var n = 0; n <= peers.Length; n++)
            {
                career.State.Standing[Nation.England] = -1;
                Assert.NotNull(career.WhyNoHonour(Nation.England));
                var fee = career.LetterPrice(Nation.England);
                Assert.Equal(new double[] { 0, 250, 500, 1000 }[n], fee);
                career.State.Standing[Nation.England] = 40;
                Assert.Equal(fee, career.LetterPrice(Nation.England));
                if (n < peers.Length) career.With(peers[n]).Rank = 1;
            }
        }
    }

    [Fact]
    public void Temporary_terms_have_an_expiry_and_uninvolved_ports_hear_later()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, "havana").Done);
        var pact = career.PactOf(Nation.England, Nation.France)!;
        var expires = career.Day + 90;
        career.Proclaim(new Decree(Nation.England, Nation.France, false, 90));
        Assert.False(pact.War);
        Assert.True(pact.Heard);
        Assert.Null(pact.HeardUntil);
        Assert.True(NationTests.Call(career, "antigua").Done);
        Assert.False(pact.Heard);
        Assert.Equal(expires, pact.HeardUntil);
        Assert.Contains("local arrangement", career.RecentCrownNews(pact));
        career = Career.Load(career.Rules, career.Save(), "Truce news");
        career.Pass(91);
        pact = career.PactOf(Nation.England, Nation.France)!;
        Assert.True(pact.Heard);
        Assert.Null(pact.HeardUntil);
    }

    [Fact]
    public void Nine_named_slots_distinguish_waiting_and_closed_outcomes()
    {
        var career = NationTests.Start();
        var waiting = career.NineRivalsProgress().Single(slot => slot.Id == "roberts");
        Assert.StartsWith("Expected from", waiting.StatusText);
        Assert.True(waiting.StillReachable);
        career.Pass(365 * 8);
        var rival = Assert.Single(career.State.Rivals, r => r.Id == "kidd");
        career.EndRival(rival, RivalStatus.Retired);
        var closed = career.NineRivalsProgress().Single(slot => slot.Id == rival.Id);
        Assert.False(closed.StillReachable);
        Assert.False(closed.Defeated);
        Assert.Equal("Retired", closed.StatusText);
        Assert.StartsWith("No settlement credit", career.RivalCredit(rival));
    }

    [Fact]
    public void First_rival_settlement_survives_ending_the_alliance()
    {
        var career = NationTests.Start();
        // Enter the alliance before simulated battles can remove the rival.
        const string id = "kidd";
        for (var days = 0; days < 365 * 8 && career.State.Rivals.All(r => r.Id != id); days += 7)
            career.Pass(7);
        var rival = Assert.Single(career.State.Rivals, r => r.Id == id);
        Assert.Equal(RivalStatus.Active, rival.Status);
        rival.Encounters.Allied = true;
        career.Pass(1);
        Assert.Contains("Allied", career.RivalCredit(rival));
        career.EndRival(rival, RivalStatus.Retired);
        career = Career.Load(career.Rules, career.Save(), "After ally retires");
        var retired = Assert.Single(career.State.Rivals, r => r.Id == id);
        Assert.Contains("Allied", career.RivalCredit(retired));
        Assert.Contains("Allied", career.NineRivalsProgress().Single(slot => slot.Id == id).StatusText);
        Assert.True(career.NineRivalsProgress().Single(slot => slot.Id == id).EarnedFameCredit);
    }

    [Fact]
    public void Banking_already_counted_wealth_keeps_score_and_recruitment_stable()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, "antigua").Done);
        career.Company.Chest += 500;
        var before = career.TopTenPirates().Single(row => row.IsPlayer);
        var recruits = career.Willing;
        career.Company.Chest -= 500;
        career.Company.Fortune += 500;
        var after = career.TopTenPirates().Single(row => row.IsPlayer);
        Assert.Equal(before.Gold, after.Gold);
        Assert.Equal(before.Notoriety, after.Notoriety);
        Assert.Equal(before.CareerPlunder, after.CareerPlunder);
        Assert.Equal(recruits, career.Willing);
        career.Company.Fortune += 500000;
        Assert.Equal(1, career.PlayerPirateRank);
        Assert.Equal(recruits, career.Willing);
    }
}
