using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class BartenderTests
{
    [Fact]
    public void A_local_service_tip_points_to_a_promotion_the_governor_can_grant()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        career.State.Standing[Nation.England] = 99;
        var next = career.NextRank(Nation.England)!;

        var tip = Assert.IsType<TavernAdvice>(career.BartenderService());
        Assert.Contains(next.Title, tip.Text);
        Assert.Equal("portRoyal", tip.Port);
        Assert.True(career.AcceptHonour().Done);
        Assert.Equal(next, career.RankOf(Nation.England));
    }

    [Fact]
    public void The_yard_tip_finds_the_nearest_open_workshop_and_changes_when_a_port_closes()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, "tortuga").Done);
        const Fitting fitting = Fitting.StrongFrames;

        // The home shipwright stocks Clean Hull but not Strong Frames.
        Assert.Equal("tortuga", career.BartenderFitting(Fitting.CleanHull)?.Port);
        Assert.DoesNotContain(fitting, career.FittingOffers);
        var first = Assert.IsType<TavernAdvice>(career.BartenderFitting(fitting));
        AssertNearest(career, fitting, first.Port!);
        Assert.Contains("of here", first.Text);

        // Retain the same chart and close that nation's ports between consultations.
        var ruler = career.RulerOf(first.Port!);
        career.State.Standing[ruler] = -100;
        Assert.NotNull(career.Refusal(first.Port!));
        var next = Assert.IsType<TavernAdvice>(career.BartenderFitting(fitting));
        Assert.NotEqual(first.Port, next.Port);
        AssertNearest(career, fitting, next.Port!);
        Assert.True(NationTests.Call(career, next.Port!).Done);
        Assert.Contains(fitting, career.FittingOffers);
    }

    [Fact]
    public void Under_cover_only_tavern_guests_can_hear_advice_and_the_local_yard_is_closed()
    {
        foreach (var guise in new[] { ShoreCover.Merchant, ShoreCover.Fisherman, ShoreCover.Envoy })
        {
            var career = SlipIntoHavana(guise);
            Assert.Null(career.State.InPort);

            if (guise == ShoreCover.Envoy)
            {
                Assert.False(career.CanConsultBartender);
                Assert.Null(career.BartenderService());
                Assert.Null(career.BartenderFitting(Fitting.FinePowder));
                continue;
            }

            Assert.True(career.CanConsultBartender);
            Assert.Equal("havana", career.BartenderService()?.Port);
            var yard = Assert.IsType<TavernAdvice>(career.BartenderFitting(Fitting.FinePowder));
            Assert.NotEqual("havana", yard.Port);
            Assert.Null(career.Refusal(yard.Port!));
            Assert.True(career.LeaveCover().Done);
            Assert.Null(career.BartenderCourtship());
        }
    }

    [Fact]
    public void An_introduction_and_warrant_point_to_real_actions_and_reading_tips_does_not_change_the_save()
    {
        var career = NationTests.Start();
        Assert.True(NationTests.Call(career, "tortuga").Done);
        var before = career.Save();

        var introduction = Assert.IsType<TavernAdvice>(career.BartenderCourtship());
        var contact = Assert.Single(career.PartnersHere);
        Assert.Equal(contact.Port, introduction.Port);
        Assert.Contains(contact.Name, introduction.Text);

        var tip = Assert.IsType<TavernAdvice>(career.BartenderWanted());
        var lead = Assert.Single(career.FugitiveLeads);
        Assert.Equal(lead.Port, tip.Port);
        Assert.Contains(lead.Name, tip.Text);
        Assert.Equal(before, career.Save());

        Assert.True(career.ChoosePartner(contact, "meet").Done);
        Assert.NotEqual(contact.Port, career.BartenderCourtship()?.Port);
        Assert.True(career.OpenFugitiveCase(lead.Id).Done);
        var active = Assert.IsType<TavernAdvice>(career.BartenderWanted());
        Assert.Contains(lead.Name, active.Text);
        Assert.Contains("witnesses", active.Text);

        career.Pass(46);
        var fled = Assert.IsType<TavernAdvice>(career.BartenderWanted());
        Assert.Contains(lead.Name, fled.Text);
        Assert.DoesNotContain("witnesses", fled.Text);
        Assert.Contains("fled aboard", fled.Text);

        while (career.FugitivePursuit is not null) career.Pass(1);
        Assert.DoesNotContain(lead.Name, career.BartenderWanted()?.Text ?? "");
    }

    private static void AssertNearest(Career career, Fitting fitting, string actual)
    {
        var from = career.State.InPort!;
        var chart = career.Rules.Chart;
        var distances = career.WhereFitted(fitting).Where(port => career.Refusal(port) is null)
            .ToDictionary(port => port, port =>
            {
                var way = chart.Route(from, port);
                return way.Zip(way.Skip(1), (a, b) => (b - a).Length).Sum();
            });
        Assert.Equal(distances.Values.Min(), distances[actual], 6);
    }

    private static Career SlipIntoHavana(ShoreCover guise)
    {
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var career = NationTests.Start(seed);
            career.State.Standing[Nation.Spain] = -100;
            Assert.False(NationTests.Call(career, "havana").Done);
            if (career.EnterUnderCover(guise, ShoreWatch.Night, ShoreBribe.Generous).Done) return career;
        }

        throw new InvalidOperationException("No successful example of the chosen cover.");
    }
}
