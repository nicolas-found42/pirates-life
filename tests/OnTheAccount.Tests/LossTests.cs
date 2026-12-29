using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class LossTests
{
    private static Career Beaten(ulong seed, bool sunk, bool byPirates = false)
    {
        var career = new Career(GameData.Rules, seed);
        career.Pass(10);
        career.LeavePort();
        career.Company.Chest = 4000;
        career.Company.Fortune = 1000;
        career.Company.Cargo[Good.Sugar] = 20;
        career.State.Standing[Nation.Spain] = -60;
        var by = career.State.Vessels.First(v => byPirates ? v.Trade == Trade.Pirate : v is { Trade: Trade.Warship, Nation: Nation.Spain });
        TrafficTests.Lay(career, by, new Vec2(300, -300), new Vec2(80, 0));
        career.Defeated(career.World.Find(by.Ship), sunk);
        return career;
    }

    public static TheoryData<bool, string[]> Ways => new()
    {
        { false, ["ransom"] }, { false, ["wait"] }, { false, ["escape", "wait"] }, { true, ["boat"] }, { true, ["wait"] }, { true, ["fire", "wait"] },
    };

    [Theory, MemberData(nameof(Ways))]
    public void Every_way_out_ends_in_port_with_a_ship_and_a_crew(bool sunk, string[] choices)
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var career = Beaten(seed, sunk);
            var (day, ships) = (career.Day, career.State.Vessels.Select(v => (v.Id, v.To, v.Position, v.SailsOn)).ToArray());
            foreach (var choice in choices)
                if (career.Scene is not null) career.Choose(choice);
            Assert.Null(career.Scene);
            Assert.InRange(career.Day - day, 55, 245); // two to eight months
            Assert.Equal((0.0, 0.0), (career.Company.Chest, career.Company.Cargo[Good.Sugar]));
            Assert.True(career.State.InPort is not null && career.Refusal(career.State.InPort) is null);
            Assert.True(career.Player is { Fate: Fate.Afloat, Kind: "sloop" } && career.Player.Crew >= career.Flagship.MinCrew);
            Assert.True(career.MonthsOfFood > 2);

            // Include the sailing date. A coaster may have gone out and come back to the same berth.
            Assert.Equal((long)career.Day, career.State.Calendar);
            Assert.True(career.State.Vessels.Count(v => ships.Contains((v.Id, v.To, v.Position, v.SailsOn))) < 4);

            // And it says what went and why.
            Assert.Contains("Good Intent", career.Loss!.Why);
            Assert.Contains(career.Loss.Lost, l => l.Contains("4000 pesos"));
            Assert.True(career.LeavePort().Done);
            for (var i = 0; i < 120; i++) career.Step();
            Assert.True(career.AtSea);
        }
    }

    [Fact]
    public void Trying_again_and_again_always_ends_within_eight_months()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var career = Beaten(seed, sunk: seed % 2 == 0);
            var day = career.Day;
            for (var i = 0; career.Scene?.Now is { } now; i++)
            {
                Assert.True(i < 6, "stuck");
                career.Choose((now.Choices.FirstOrDefault(c => c.Key is "escape" or "fire" && c.Closed is null) ?? now.Choices.First(c => c.Closed is null)).Key);
            }

            Assert.InRange(career.Day - day, 55, 245);
        }
    }

    [Fact]
    public void Pirates_leave_you_on_a_beach_and_a_nation_puts_you_in_irons()
    {
        Assert.Equal("Taken prisoner", Beaten(3, sunk: false).Scene!.Title);
        Assert.Equal("Marooned", Beaten(3, sunk: false, byPirates: true).Scene!.Title);
        Assert.Equal("Marooned", Beaten(3, sunk: true).Scene!.Title);
    }

    [Fact]
    public void With_a_prize_left_you_shift_your_flag_and_sail_on()
    {
        var career = new Career(GameData.Rules, 3);
        career.LeavePort();
        career.Company.Chest = 3000;
        career.State.Prizes.Add(new Prize { Name = "Rosa", Kind = "brigantine", Hull = 0.7, Sails = 0.8, Guns = 10, Ship = -1 });
        for (var i = 0; i < 30; i++) career.Step();
        career.Defeated(null, sunk: true);
        Assert.Null(career.Scene);
        Assert.Equal(("Rosa", "brigantine", 1500.0), (career.State.Flagship, career.Player.Kind, career.Company.Chest));
        Assert.Empty(career.State.Prizes);
        Assert.Equal("You have lost the Good Intent", career.Loss!.Title);
        for (var i = 0; i < 300; i++) career.Step();
        Assert.True(career.AtSea);
    }

    [Fact]
    public void No_career_ever_gets_stuck()
    {
        // Twelve reckless and unlucky careers, five years each. Every turn has to lead to another.
        Parallel.For(1, 13, seed =>
        {
            var career = new Career(GameData.Rules, (ulong)seed);
            career.State.Peace = 0;
            var bot = new CareerBot(career, raids: seed % 3 != 0) { Eats = seed % 4 != 0, VoyageMonths = 14 + seed };
            bot.Play(365 * 5);
            Assert.True(career.Day >= 365 * 5);
            Assert.True(double.IsFinite(career.Purse) && career.Purse >= 0 && career.Player.Crew >= 1);
        });
    }
}
