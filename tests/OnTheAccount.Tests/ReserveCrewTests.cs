using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class ReserveCrewTests
{
    [Fact]
    public void Recruitment_above_the_rating_needs_cargo_space_and_feeds_every_hand()
    {
        var career = NationTests.Start();
        var ship = career.Player;
        var rating = career.BerthLimit;
        var hold = career.Hold;
        ship.Fit(crew: rating - 1);
        career.Company.Cargo[Good.Sugar] = career.Room - 1;
        var draw = career.EatenAMonth;

        Assert.Equal(3, career.Berths);
        Assert.True(career.Recruit(10).Done);
        Assert.Equal(rating + 2, ship.Crew);
        Assert.Equal(2, career.ReserveCrew);
        Assert.Equal(rating, ship.FightingCrew);
        Assert.Equal(hold - 1, career.Hold);
        Assert.Equal(0, career.Room);
        Assert.False(career.Recruit(1).Done);
        Assert.True(career.EatenAMonth > draw);
        Assert.Equal(ship.Crew, career.Company.Shares);

        var before = career.Save();
        var loaded = Career.Load(career.Rules, before, "Two reserves");
        Assert.Equal(before, loaded.Save());
        Assert.Equal(ship.Crew, loaded.Player.Crew);
        Assert.Equal(2, loaded.ReserveCrew);
        Assert.Equal(0, loaded.Room);
    }

    [Fact]
    public void Transferring_reserves_can_reuse_berths_and_the_space_they_vacate()
    {
        var career = NationTests.Start();
        var prize = AddPrize(career, "sloop");
        var rating = career.BerthLimit;
        career.Player.Fit(crew: rating + 7);
        prize.Crew = rating - 2;
        career.Company.Cargo[Good.Sugar] = career.Room;
        var men = career.Men;
        var before = career.Hold;

        Assert.Equal(9, career.TransferableHands(prize, toPrize: true));
        Assert.True(career.SetPrizeCrew(prize, rating + 7).Done);
        Assert.Equal(men, career.Men);
        Assert.Equal(before, career.Hold);
        Assert.Equal(rating, career.PrizeFightingCrew(prize));
        Assert.Equal(9, career.TransferableHands(prize, toPrize: false));
        Assert.True(career.SetPrizeCrew(prize, rating - 2).Done);
        Assert.Equal(men, career.Men);
        Assert.Equal(before, career.Hold);
    }

    [Fact]
    public void Bringing_hands_back_cannot_displace_freight_already_in_the_hold()
    {
        var career = NationTests.Start();
        career.Player.Fit(crew: career.BerthLimit);
        var prize = AddPrize(career, "sloop");
        var rating = career.BerthLimit;
        prize.Crew = rating;
        career.Company.Cargo[Good.Sugar] = career.Room;

        Assert.Equal(0, career.TransferableHands(prize, toPrize: false));
        Assert.False(career.SetPrizeCrew(prize, rating - 1).Done);
        career.Company.Cargo[Good.Sugar] -= 1;
        Assert.Equal(2, career.TransferableHands(prize, toPrize: false));
        Assert.True(career.SetPrizeCrew(prize, rating - 2).Done);
        Assert.Equal(rating + 2, career.Player.Crew);
        Assert.Equal(0, career.Room);
    }

    [Fact]
    public void A_prize_sale_returns_only_the_hands_who_fit_without_displacing_cargo()
    {
        var career = NationTests.Start();
        career.Player.Fit(crew: career.BerthLimit);
        var prize = AddPrize(career, "sloop");
        prize.Crew = career.BerthLimit + 8;
        career.Company.Cargo[Good.Sugar] = career.Room - (career.Flagship.Hold - 4) - 1;

        Assert.True(career.SellPrize(prize).Done);
        Assert.Equal(career.BerthLimit + 2, career.Player.Crew);
        Assert.Equal(0, career.Room);
        Assert.Equal(career.Laden, career.Hold);
    }

    [Fact]
    public void Shifting_the_flag_to_a_smaller_ship_needs_room_for_its_new_reserves()
    {
        var career = NationTests.Start();
        var ordinary = career.BerthLimit;
        var bigger = AddPrize(career, "brigantine");
        Assert.True(career.ShiftFlag(bigger).Done);
        var smaller = Assert.Single(career.State.Prizes);
        var flagship = career.Player;
        flagship.Fit(crew: ordinary + 4 + career.Flagship.MinCrew - career.PrizeCrew(smaller));
        career.Company.Cargo[Good.Sugar] = career.Room;
        var men = career.Men;

        Assert.False(career.ShiftFlag(smaller).Done);
        Assert.Same(flagship, career.Player);
        Assert.Equal(men, career.Men);
        career.Company.Cargo[Good.Sugar] -= 2;
        Assert.True(career.ShiftFlag(smaller).Done);
        Assert.Equal(men, career.Men);
        Assert.Equal(4, career.ReserveCrew);
        Assert.Equal(0, career.Room);
    }

    private static Prize AddPrize(Career career, string kind)
    {
        var prize = new Prize { Kind = kind, Name = "Tern", Hull = 1, Sails = 1, Guns = 8, Ship = -1 };
        career.State.Prizes.Add(prize);
        return prize;
    }
}
