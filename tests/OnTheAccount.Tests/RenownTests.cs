using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>Flags, and what being feared or believed is worth.</summary>
public class RenownTests
{
    private static readonly Vec2 Sea = new(-900, 0);

    private static (Career Career, Vessel Her) Meet(Colours flag, double fear, double word, double apart = 180, Trade trade = Trade.Merchant, double hers = 12, ulong seed = 7, Nation nation = Nation.Spain, double mine = 75)
    {
        var career = NationTests.Start(seed);
        career.LeavePort();
        (career.State.Renown.Fear, career.State.Renown.Word) = (fear, word);
        career.Player.Fit(crew: mine);
        var her = career.State.Vessels.First(v => v.Trade == trade && v.Nation == nation);
        GameData.RemoveTraffic(career, v => v != her);
        her.Temper = "cautious";
        career.State.Flag = new Ensign(flag, flag == Colours.Nation ? Nation.England : Nation.Pirates);
        TrafficTests.Lay(career, her, Sea, new Vec2(apart, 0));
        career.World.Find(her.Ship)!.Fit(crew: hers);
        return (career, her);
    }

    private static double Strikes(Colours flag, double fear, double word, double hers = 12)
    {
        var (career, her) = Meet(flag, fear, word, hers: hers);
        return career.WouldStrike(career.World.Find(her.Ship)!);
    }

    [Fact]
    public void Fear_and_a_good_word_together_make_ships_strike_without_a_shot()
    {
        var both = Strikes(Colours.Black, 90, 90);
        Assert.True(both > 0.7, $"{both:0.00}");
        Assert.True(Strikes(Colours.Black, 90, 10) < both * 0.5, "nobody gives up to a liar");
        Assert.True(Strikes(Colours.Black, 10, 90) < both, "nobody gives up to a stranger as easily");
        Assert.True(Strikes(Colours.Own, 90, 90) < both, "the black flag says what you are offering");
        Assert.Equal(0, Strikes(Colours.Black, 0, 50, hers: 70));
    }

    [Fact]
    public void The_chance_shown_is_the_chance_there_is()
    {
        var shown = Strikes(Colours.Black, 60, 70);
        var struck = Enumerable.Range(1, 300).AsParallel().Count(seed =>
        {
            var (career, her) = Meet(Colours.Black, 60, 70);
            for (var i = 0; i < seed; i++) career.Roll();
            var ship = career.World.Find(her.Ship)!;
            ship.Fit(crew: 12);
            career.Step(new Command.CutClock(true), new Command.Engage(ship.Id, false));
            return ship.Fate == Fate.Struck;
        });
        Assert.InRange(struck / 300.0, shown - 0.12, shown + 0.12);
    }

    [Fact]
    public void The_red_flag_breaks_the_weak_and_hardens_the_strong()
    {
        Assert.True(Strikes(Colours.Red, 50, 10) > Strikes(Colours.Black, 50, 5) * 0.9, "it needs nobody's trust");
        var (career, her) = Meet(Colours.Red, 50, 50, trade: Trade.Warship, hers: 60, mine: 40);
        var ship = career.World.Find(her.Ship)!;
        var before = ship.Morale;
        Assert.Equal(0, career.WouldStrike(ship));
        career.Step(new Command.CutClock(true), new Command.Engage(ship.Id, false));
        Assert.True(ship.Morale > before * 1.3);
    }

    [Fact]
    public void False_colours_let_you_close_until_somebody_looks_twice()
    {
        var (career, her) = Meet(Colours.Nation, 20, 50, apart: 150);
        Assert.True(career.FalseColours && career.Fooled(her));
        her.Wits = 0.3;
        var word = career.State.Renown.Word;
        for (var i = 0; i < 60 * World.TicksPerSecond && career.Fooled(her); i++)
        {
            career.World.Find(her.Ship)!.MoveTo(career.Player.Position + new Vec2(100, 0), 0, 0);
            career.Step();
        }

        Assert.False(career.Fooled(her));
        Assert.Equal(1, career.Suspicion(her));
        Assert.True(career.State.Renown.Word < word);
        Assert.Contains(career.Log, l => l.Text.Contains("has seen through your colours"));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Striking_under_false_colours_surprises_them_but_firing_shames_you(bool fires)
    {
        var (career, her) = Meet(Colours.Nation, 20, 50, apart: 60);
        her.Wits = double.MaxValue;
        var ship = career.World.Find(her.Ship)!;
        var (word, england) = (career.State.Renown.Word, career.State.Standing[Nation.England]);
        career.Step(new Command.CutClock(true), new Command.Engage(ship.Id, WithGunfire: fires));
        Assert.Equal(Colours.Own, career.State.Flag.Kind);
        Assert.True(ship.Loaded < ship.Guns * 0.2, "nobody had loaded for a friend");
        Assert.Equal(fires, career.State.Renown.Word < word - 5);
        Assert.Equal(fires, career.State.Standing[Nation.England] < england - 5);
    }

    [Fact]
    public void A_warship_attacking_an_enemy_flag_already_has_her_guns_loaded()
    {
        var (career, her) = Meet(Colours.Nation, 20, 50, trade: Trade.Warship, hers: 90);
        career.State.Flag = new Ensign(Colours.Nation, Nation.France);
        career.State.Peace = career.State.UntilLooked = 0;
        her.Wits = double.MaxValue;
        var ship = career.World.Find(her.Ship)!;
        Assert.True(career.AtWar(her.Nation, Nation.France));
        Assert.True(career.Fooled(her));
        Assert.True(ship.Ready);
        for (var i = 0; i < World.TicksPerSecond && career.World.Engagement is null; i++) career.Step();
        Assert.Same(ship, career.World.Engagement?.StartedBy);
        Assert.True(ship.Ready);
    }

    [Theory, InlineData(Nation.England, true), InlineData(Nation.France, false)]
    public void Only_a_flag_she_welcomes_allows_a_surprise_boarding_in_daylight(Nation flag, bool surprise)
    {
        var (career, her) = Meet(Colours.Nation, 20, 50, apart: 60, hers: 38, mine: 40);
        career.State.Flag = new Ensign(Colours.Nation, flag);
        her.Wits = double.MaxValue;
        var ship = career.World.Find(her.Ship)!;
        ship.Morale = career.Player.Morale;
        career.Player.Fit(guns: 2); // She prefers to outgun us, so we get to choose how to board.
        career.Step(new Command.SetHour(.4), new Command.CutClock(true), new Command.Engage(ship.Id, false));
        ship.MoveTo(career.Player.Position + new Vec2(5, 0), career.Player.Heading, 5);
        for (var i = 0; i < 200 && career.Scene is null; i++) career.Step();
        var boarding = Assert.IsType<Boarding>(career.Scene);
        Assert.Equal(surprise, boarding.Now!.Choices.Single(c => c.Key == "surprise").Closed is null);
    }

    [Fact]
    public void Flags_change_who_comes_for_you_and_who_runs()
    {
        // A Spanish warship wants you. Under a flag she trusts, she lets you by.
        var (hunted, warship) = Meet(Colours.Own, 20, 50, apart: 800, trade: Trade.Warship, hers: 90);
        hunted.State.Peace = 0;
        hunted.State.Standing[Nation.Spain] = -60;
        bool Comes(Ensign flag)
        {
            hunted.State.Flag = flag;
            hunted.State.UntilLooked = 0;
            (warship.Doubt, warship.Wits) = (0, double.MaxValue);
            hunted.Step();
            return hunted.World.Captains.First(c => c.Ship.Id == warship.Ship).Behaviour == Behaviour.Raider;
        }

        Assert.True(Comes(new(Colours.Own)));
        Assert.False(Comes(new(Colours.Nation, Nation.England)));
        Assert.True(Comes(new(Colours.Nation, Nation.France))); // Spain is at war with France

        // A merchant keeps clear of a black flag and not of an honest one.
        var (career, merchant) = Meet(Colours.Black, 20, 50, apart: 200);
        Assert.True(career.Afraid(merchant));
        career.State.Flag = new(Colours.Own);
        Assert.False(career.Afraid(merchant));
        career.State.Renown.Fear = 80;
        Assert.True(career.Afraid(merchant));
    }

    [Fact]
    public void Killing_people_who_gave_up_ruins_your_word_and_it_mends_slowly()
    {
        var career = NationTests.Start();
        career.State.Flag = new(Colours.Red);
        var (fear, word) = (career.State.Renown.Fear, career.State.Renown.Word);
        NationTests.Take(career, Nation.Spain, PrizeFate.NoQuarter);
        Assert.True(career.State.Renown.Word <= word - 20);
        Assert.True(career.State.Renown.Fear > fear + 8);
        var ruined = career.State.Renown.Word;
        NationTests.Call(career, "tortuga");
        career.Pass(365);
        Assert.InRange(career.State.Renown.Word, ruined + 3, ruined + 10);
        Assert.True(career.State.Renown.Fear > fear);
    }

    [Fact]
    public void Terms_can_be_kept_or_broken()
    {
        foreach (var keeps in (bool[])[true, false])
        {
            var (career, her) = Meet(Colours.Own, 20, 50, apart: 100);
            her.Gold = 400;
            var ship = career.World.Find(her.Ship)!;
            career.Step(new Command.CutClock(true), new Command.Engage(ship.Id, false));
            career.Take(ship, share: 0.75);
            Assert.Equal((300, 100), (career.Spoils!.Gold, career.Spoils.Held));
            var (word, chest) = (career.State.Renown.Word, career.Company.Chest);
            if (!keeps) Assert.True(career.BreakTerms().Done);
            Assert.True(career.DecidePrize(PrizeFate.Sink).Done);
            Assert.Equal(keeps ? 0 : 100, career.Company.Chest - chest);
            Assert.Equal(keeps, career.State.Renown.Word > word);
        }
    }

    [Fact]
    public void Prisoners_of_the_red_flag_are_not_ransomed()
    {
        var (career, her) = Meet(Colours.Red, 20, 50, apart: 100, trade: Trade.Warship, hers: 90);
        career.Company.Fortune = 5000;
        career.Defeated(career.World.Find(her.Ship), sunk: false);
        Assert.NotNull(career.Scene!.Now!.Choices.First(c => c.Key == "ransom").Closed);
    }

    [Fact]
    public void Black_colours_end_any_claim_to_be_lawful()
    {
        var career = NationTests.Start();
        career.With(Nation.England).Rank = 1;
        career.State.Standing[Nation.England] = 20;
        Assert.True(career.Lawful(Nation.France));
        career.Hoist(new(Colours.Black));
        Assert.False(career.Lawful(Nation.France));
        NationTests.Take(career, Nation.France);
        Assert.True(career.State.Standing[Nation.England] < 20);
    }

    [Fact]
    public void A_captain_remembers_your_flag_after_the_career_is_loaded()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (career, her) = Meet(Colours.Own, 70, 60, apart: 220, hers: 30, seed: seed);
            Assert.True(career.Hoist(new(Colours.Black)).Done);
            career.Step();
            var loaded = Career.Load(GameData.Rules, career.Save(), "Under the black flag");
            foreach (var one in (Career[])[career, loaded])
            {
                one.Step(new Command.CutClock(true), new Command.Engage(her.Ship, false));
                for (var i = 0; i < 240; i++) one.Step();
            }

            var (now, then) = (career.World.Find(her.Ship)!, loaded.World.Find(her.Ship)!);
            Assert.Equal((now.Position, now.Heading, now.Fate), (then.Position, then.Heading, then.Fate));
            Assert.Equal(career.World.Captains[0].Goal, loaded.World.Captains[0].Goal);
        }
    }
}
