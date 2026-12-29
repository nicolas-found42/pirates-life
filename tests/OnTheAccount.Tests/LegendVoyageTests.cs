using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class LegendVoyageTests
{
    [Fact]
    public void The_twenty_legend_legs_resolve_from_the_clues_and_pay_once_across_reloads()
    {
        var career = NationTests.Start(23);
        var startChest = career.Company.Chest;
        var startPlunder = career.State.Deeds.Plunder;
        var first = career.State.Treasures.First(hunt => hunt.Legend < 0 && !hunt.AtSea && hunt.Price == 0);
        var legends = SeaLegends.All;
        var paid = first.Reward;
        var corrected = 0;

        Assert.DoesNotContain(career.State.Treasures, hunt => hunt.Legend >= 0 && career.HasChart(hunt));
        career = FollowChart(career, first.Id, ref corrected);
        Assert.Equal(legends.Count, career.State.Treasures.Count(hunt =>
            hunt.Legend >= 0 && career.HasChart(hunt)));

        for (var legend = 0; legend < legends.Count; legend++)
        {
            var tale = legends[legend];
            var answer = AnswerFromFinds(tale);
            Assert.False(career.AnswerLegend(legend, answer).Done);
            for (var chapter = 0; chapter < tale.Chapters.Length; chapter++)
            {
                var hunt = career.State.Treasures.Single(h => h.Legend == legend && h.Chapter == chapter);
                Assert.Equal(chapter % 2 == 0 ? tale.SeaFirst : !tale.SeaFirst, hunt.AtSea);
                Assert.True(career.HasChart(hunt));
                var next = career.State.Treasures.FirstOrDefault(h => h.Legend == legend && h.Chapter == chapter + 1);
                if (next is not null)
                {
                    Assert.False(career.HasChart(next));
                    Assert.False(career.MatchTreasure(next, ClosestToBearing(career, next)).Done);
                }

                career = FollowChart(career, hunt.Id, ref corrected);
                paid += hunt.Reward;
                Assert.Equal(startChest + paid, career.Company.Chest);
                Assert.Equal(startPlunder + paid, career.State.Deeds.Plunder);
                if (next is not null)
                {
                    Assert.True(career.HasChart(career.State.Treasures[next.Id]));
                    Assert.False(career.AnswerLegend(legend, answer).Done);
                }
            }

            Assert.False(career.AnswerLegend(legend, (answer + 1) % tale.Answers.Length).Done);
            Assert.Equal(startChest + paid, career.Company.Chest);
            Accept(career.AnswerLegend(legend, answer));
            paid += Career.LegendReward;
            career = Reload(career);
            Assert.Contains(legend, career.State.LegendsSolved);
            Assert.False(career.AnswerLegend(legend, answer).Done);
            Assert.Equal(startChest + paid, career.Company.Chest);
            Assert.Equal(startPlunder + paid, career.State.Deeds.Plunder);
        }

        Assert.True(corrected > 0);
        Assert.Equal(20, career.State.Treasures.Count(hunt => hunt.Legend >= 0 && hunt.Solved));
        Assert.Equal(4, career.State.LegendsSolved.Count);
    }

    private static int AnswerFromFinds(SeaLegend tale)
    {
        var finds = tale.Chapters.Select(chapter => chapter.Find).ToArray();
        // These observations discriminate between causes. A lamp stamp identifies its maker,
        // for example, while the dated sailing entry puts the second vessel on the water.
        var evidence = tale.Title switch
        {
            "The Bell Beneath the Tide" => ("the note dies", "the diver plugged the pipe"),
            "The Lantern with Two Names" => ("the very night the pilot saw", "the disguised cutter sailing that night"),
            "The Well That Answered the Sea" => ("both cuts on the float", "A marked float released underwater"),
            "The Wake Across the Sand" => ("glow dies as the water settles", "Stirring one bucket"),
            _ => throw new InvalidOperationException($"Add an evidence deduction for {tale.Title}."),
        };
        Assert.Contains(finds, find => find.Contains(evidence.Item1));
        return Assert.Single(Enumerable.Range(0, tale.Answers.Length), i => tale.Answers[i].Contains(evidence.Item2));
    }

    private static Career FollowChart(Career career, int id, ref int corrected)
    {
        var hunt = career.State.Treasures[id];
        if (hunt.Misprint)
        {
            // Follow the ink first, then ask a pilot to resolve the discrepancy.
            Assert.False(career.MatchTreasure(hunt, ClosestToBearing(career, hunt)).Done);
            if (career.State.InPort is null) Accept(NationTests.Call(career, "tortuga"));
            Accept(career.CheckBearing(hunt));
            corrected++;
        }

        Assert.False(career.AtTreasure(hunt));
        var mark = ClosestToBearing(career, hunt);
        Accept(career.MatchTreasure(hunt, mark));

        // Direct arrivals isolate the investigations from passage and combat. Give the
        // boat a clear weather window and the sailors enough food for each day's work.
        if (career.State.InPort is not null) Accept(career.LeavePort());
        career.Company.Cargo[Good.Provisions] = 10;
        career.Company.Morale = 75;
        career.Player.MoveTo(career.Rules.Chart.Aim(mark), 0, 0);
        career.World.Weather!.Restore(new WeatherState(.32, 1000, null));
        Assert.True(career.AtTreasure(hunt));
        career = Reload(career);
        hunt = career.State.Treasures[id];

        var chest = career.Company.Chest;
        var plunder = career.State.Deeds.Plunder;
        if (hunt.AtSea)
            RecoverWreck(career, hunt);
        else
            FollowTrails(career, hunt);

        career = Reload(career);
        hunt = career.State.Treasures[id];
        Assert.True(hunt.Solved);
        Assert.False(career.AtTreasure(hunt));
        Assert.DoesNotContain(hunt, career.TreasureCourses);
        if (hunt.AtSea)
        {
            foreach (var station in career.SalvageSites(hunt))
                Assert.False(career.DiveWreck(hunt, station.Site).Done);
        }
        else
        {
            Assert.Empty(career.ExpeditionRoutes(hunt));
            Assert.False(career.FollowExpedition(hunt, 0).Done);
        }

        Assert.Equal(chest + hunt.Reward, career.Company.Chest);
        Assert.Equal(plunder + hunt.Reward, career.State.Deeds.Plunder);
        return career;
    }

    private static string ClosestToBearing(Career career, TreasureHunt hunt)
    {
        var marks = career.Rules.Chart.Marks;
        var origin = marks[hunt.Reference].Spot();
        return hunt.Options.MinBy(mark => Angles.Between((marks[mark].Spot() - origin).Bearing, hunt.ShownBearing))!;
    }

    private static void FollowTrails(Career career, TreasureHunt hunt)
    {
        for (var leg = 0; leg < Career.ExpeditionLegs; leg++)
        {
            var clue = career.ExpeditionClue(hunt);
            var landmark = clue switch
            {
                _ when clue.Contains("roots have swallowed") => ExpeditionLandmark.FigTree,
                _ when clue.Contains("stones piled by hand") => ExpeditionLandmark.DryCairn,
                _ when clue.Contains("axe-cut") => ExpeditionLandmark.SplitRock,
                _ when clue.Contains("reeds hide") => ExpeditionLandmark.ReedFord,
                _ when clue.Contains("stones bear") => ExpeditionLandmark.StoneBridge,
                _ when clue.Contains("trunk") => ExpeditionLandmark.FallenPalm,
                _ when clue.Contains("burned shells") => ExpeditionLandmark.LimeKiln,
                _ when clue.Contains("two standing stones") => ExpeditionLandmark.TwinStones,
                _ when clue.Contains("bucket") => ExpeditionLandmark.BrokenWell,
                _ => throw new InvalidOperationException($"The test could not interpret the clue: {clue}"),
            };
            var route = career.ExpeditionRoutes(hunt).Single(option => option.Landmark == landmark);
            Accept(career.FollowExpedition(hunt, route.Index));
            Assert.Equal(leg + 1, hunt.Expedition.Leg);
        }
    }

    private static void RecoverWreck(Career career, TreasureHunt hunt)
    {
        var clue = career.WreckClue(hunt);
        Accept(career.TakeWreckBearings(hunt));
        bool InArc(WreckSounding station) =>
            (station.Bearing - clue.First + 360) % 360 <= (clue.Last - clue.First + 360) % 360;
        foreach (var station in career.SalvageSites(hunt).Where(InArc).ToArray())
            Accept(career.SoundWreck(hunt, station.Site));
        var target = Assert.Single(career.SalvageSites(hunt), station =>
            InArc(station) && station.Fathoms == clue.Fathoms && station.Bottom == clue.Trace);
        Accept(career.DiveWreck(hunt, target.Site));
    }

    private static Career Reload(Career career)
    {
        Assert.True(career.CanSave);
        var save = career.Save();
        var restored = Career.Load(career.Rules, save, "Legend voyager");
        Assert.Equal(save, restored.Save());
        return restored;
    }

    private static void Accept(Reply reply) => Assert.True(reply.Done, reply.Text);
}
