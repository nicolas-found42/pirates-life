using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public class FittingTests
{
    private static Career Start() => new(GameData.Rules, 7);

    private static Prize Prize(Career career)
    {
        var prize = new Prize { Name = "Albatross", Kind = "sloop", Ship = -1, Hull = .8, Sails = .8, Guns = 9 };
        career.State.Prizes.Add(prize);
        return prize;
    }

    [Fact]
    public void Shipwrights_offer_different_fittings_and_charge_once()
    {
        var career = Start();
        career.Company.Chest = 2000;
        var local = career.FittingOffers.ToArray();
        Assert.Contains(Fitting.CleanHull, local);
        Assert.DoesNotContain(Fitting.FinePowder, local);
        Assert.Contains("portRoyal", career.WhereFitted(Fitting.FinePowder));
        Assert.DoesNotContain("baracoa", career.WhereFitted(Fitting.Hammocks));
        foreach (var fitting in Enum.GetValues<Fitting>()) Assert.NotEmpty(career.WhereFitted(fitting));

        var purse = career.Purse;
        var day = career.Day;
        Assert.False(career.FitShip(Fitting.FinePowder).Done);
        Assert.Equal(purse, career.Purse);
        Assert.Equal(day, career.Day);

        var cost = career.FittingCost(Fitting.CleanHull);
        var days = career.FittingDays(Fitting.CleanHull);
        Assert.True(career.FitShip(Fitting.CleanHull).Done);
        Assert.True(career.Fitted(Fitting.CleanHull));
        Assert.Equal(2000, career.Company.Chest);
        Assert.Equal(purse - cost, career.Purse, 7);
        Assert.Equal(day + days, career.Day, 7);
        Assert.False(career.FitShip(Fitting.CleanHull).Done);
        Assert.Equal(purse - cost, career.Purse, 7);
        Assert.Equal(day + days, career.Day, 7);

        var stranger = new Prize { Name = "Bird", Kind = "sloop", Ship = -1, Hull = 1, Sails = 1, Guns = 0 };
        Assert.False(career.FitShip(Fitting.Hammocks, stranger).Done);
        career.Company.Fortune = 0;
        Assert.False(career.FitShip(Fitting.Hammocks).Done);
        Assert.Equal(2000, career.Company.Chest);
        Assert.False(career.Fitted(Fitting.Hammocks));
        Assert.Equal(day + days, career.Day, 7);

        Assert.True(career.LeavePort().Done);
        Assert.Empty(career.FittingOffers);
        Assert.False(career.FitShip(Fitting.Hammocks).Done);
    }

    [Fact]
    public void Fittings_stay_with_the_hull_through_a_flag_change_and_save()
    {
        var career = Start();
        var prize = Prize(career);
        var original = career.State.Flagship;
        var unhoused = career.Flagship.Crew;

        Assert.True(career.FitShip(Fitting.CleanHull).Done);
        Assert.True(career.FitShip(Fitting.Hammocks, prize).Done);
        Assert.Equal(Fitting.Hammocks, Assert.Single(prize.Fittings));
        Assert.True(career.ShiftFlag(prize).Done);
        Assert.Equal(prize.Name, career.State.Flagship);
        Assert.True(career.Fitted(Fitting.Hammocks));
        Assert.True(career.BerthLimit > unhoused);
        Assert.Equal(career.CarryingCrewLimit(career.Player.Kind, career.State.Fittings) - (int)career.Player.Crew, career.Berths);
        Assert.Equal(career.Player.Crew / career.BerthLimit, career.Player.CrewShare);
        Assert.False(career.Fitted(Fitting.CleanHull));

        var former = Assert.Single(career.State.Prizes);
        Assert.Equal(original, former.Name);
        Assert.Equal(Fitting.CleanHull, Assert.Single(former.Fittings));

        var save = career.Save();
        var loaded = Career.Load(career.Rules, save, "Refit");
        Assert.Equal(save, loaded.Save());
        Assert.Equal(career.BerthLimit, loaded.BerthLimit);
        Assert.Equal(career.Player.CrewShare, loaded.Player.CrewShare);
        Assert.Equal(Fitting.CleanHull, Assert.Single(Assert.Single(loaded.State.Prizes).Fittings));

        career.State.Fittings.Add(Fitting.Hammocks);
        var error = Assert.Throws<DataFileException>(() => Career.Load(career.Rules, career.Save(), "Duplicate"));
        Assert.Contains("invalid fittings", error.Message);
    }

    [Fact]
    public void A_clean_hull_and_light_sails_change_the_ships_actual_handling()
    {
        var plain = Start();
        var refit = Start();
        Assert.True(refit.FitShip(Fitting.CleanHull).Done);
        Assert.True(refit.FitShip(Fitting.LightSails).Done);

        var (before, after) = (plain.Player, refit.Player);
        foreach (var ship in new[] { before, after })
        {
            ship.MoveTo(default, 90, 0);
            for (var i = 0; i < 60; i++) Move(ship, 1.0);
            ship.Sail = Sail.Reduced;
            Move(ship, 0.1);
        }
        Assert.True(after.Position.X > before.Position.X);
        Assert.True(after.Speed > before.Speed);
        Assert.True(after.SailSet < before.SailSet);
    }

    [Fact]
    public void Tortuga_sells_each_special_shot_and_the_unlock_stays_with_its_hull()
    {
        var career = Start();
        var prize = Prize(career);
        Assert.Equal(Fitting.ChainShot, career.MissingShotFitting(Shot.Chain));
        Assert.Equal(Fitting.GrapeShot, career.MissingShotFitting(Shot.Grape, prize));
        Assert.True(career.Player.CanLoad(Shot.Round));
        Assert.False(career.Player.CanLoad(Shot.Chain));
        Assert.False(career.Player.CanLoad(Shot.Grape));
        Assert.True(NewTarget().CanLoad(Shot.Chain));
        Assert.True(NewTarget().CanLoad(Shot.Grape));

        Assert.True(career.FitShip(Fitting.ChainShot).Done);
        Assert.True(career.FitShip(Fitting.GrapeShot, prize).Done);
        Assert.Null(career.MissingShotFitting(Shot.Chain));
        Assert.Null(career.MissingShotFitting(Shot.Grape, prize));
        Assert.True(career.Player.CanLoad(Shot.Chain));
        Assert.False(career.Player.CanLoad(Shot.Grape));

        Assert.True(career.ShiftFlag(prize).Done);
        Assert.Equal(Fitting.ChainShot, Assert.Single(Assert.Single(career.State.Prizes).Fittings));
        var restored = Career.Load(career.Rules, career.Save(), "Shot on two hulls");
        Assert.False(restored.Player.CanLoad(Shot.Chain));
        Assert.True(restored.Player.CanLoad(Shot.Grape));
        Assert.True(restored.LeavePort().Done);
        restored.Step(new Command.LoadShot(restored.Player.Id, Shot.Grape));
        Assert.Equal(Shot.Grape, restored.Player.Shot);
        restored.Step(new Command.LoadShot(restored.Player.Id, Shot.Chain));
        Assert.Equal(Shot.Grape, restored.Player.Shot);
        var former = Assert.Single(restored.State.Prizes);
        var hull = Assert.IsType<Ship>(restored.World.Find(former.Ship));
        Assert.True(hull.CanLoad(Shot.Chain));
        Assert.False(hull.CanLoad(Shot.Grape));
    }

    [Fact]
    public void A_save_with_special_shot_selected_before_it_required_a_fitting_recovers_round_shot()
    {
        var career = Start();
        var prize = Prize(career);
        Assert.True(career.LeavePort().Done);
        career.Step();
        var oldPrize = Assert.IsType<Ship>(career.World.Find(prize.Ship));
        career.Player.Prepare(Shot.Chain);
        oldPrize.Prepare(Shot.Grape);
        var restored = Career.Load(career.Rules, career.Save(), "Old ammunition rules");
        Assert.Equal(Shot.Round, restored.Player.Shot);
        Assert.Empty(restored.State.Fittings);
        Assert.False(restored.Player.CanLoad(Shot.Chain));
        var restoredPrize = Assert.IsType<Ship>(restored.World.Find(prize.Ship));
        Assert.Equal(Shot.Round, restoredPrize.Shot);
        Assert.False(restoredPrize.CanLoad(Shot.Grape));
    }

    [Fact]
    public void Copper_plating_tightens_the_turn_and_cotton_sails_raise_steady_speed()
    {
        var plain = Start();
        var plated = Start();
        var cotton = Start();
        Assert.True(NationTests.Call(plated, "portDePaix").Done);
        Assert.True(plated.FitShip(Fitting.CopperPlating).Done);
        Assert.True(NationTests.Call(cotton, "petitGoave").Done);
        Assert.True(cotton.FitShip(Fitting.CottonSails).Done);

        foreach (var hull in new[] { plain.Player, plated.Player, cotton.Player })
        {
            hull.MoveTo(default, 90, 0);
            for (var i = 0; i < 60; i++) Move(hull, 1);
        }
        Assert.Equal(plain.Player.Speed, plated.Player.Speed, 7);
        Assert.True(cotton.Player.Speed > plain.Player.Speed);
        Assert.True(cotton.SailingFactor > plain.SailingFactor);
        foreach (var hull in new[] { plain.Player, plated.Player })
        {
            hull.Helm = 1;
            Move(hull, .5);
        }
        Assert.True(plated.Player.Heading > plain.Player.Heading);
    }

    [Fact]
    public void Powder_extends_ball_flight_and_bronze_narrows_shot_error()
    {
        var profile = new CaptainProfile(Gender.Man, 0, Nation.France, Specialty.Gunnery);
        var fitted = new Career(GameData.Rules, 7, profile: profile);
        var plain = new Career(GameData.Rules, 7, profile: profile);
        fitted.Company.Fortune = 5000;
        Assert.True(NationTests.Call(fitted, "havana").Done);
        Assert.True(fitted.FitShip(Fitting.FinePowder).Done);
        Assert.True(fitted.FitShip(Fitting.BronzeCannon).Done);

        var tuning = GameData.Tuning.Gunnery with { FlightError = 0 };
        var target = NewTarget();
        target.MoveTo(new Vec2(1800, 0), 0, 0);
        Ball Example(Ship ship)
        {
            ship.MoveTo(default, 0, 0);
            ship.AimedShare = 1;
            ship.Prepare(Shot.Round);
            var battery = new Gunnery();
            Assert.True(battery.Fire(ship, target, tuning, new SimRandom(13), []));
            return Assert.Single(battery.Balls);
        }

        var basic = Example(plain.Player);
        var better = Example(fitted.Player);
        Assert.Equal(tuning.Shots[Shot.Round].Range, basic.Carries);
        Assert.Equal(fitted.Player.ShotRange(tuning, Shot.Round), better.Carries);
        Assert.True(better.Carries > basic.Carries);
        Assert.Equal(plain.Player.Effects.Aiming * fitted.Rules.Data.Fittings.Types[Fitting.BronzeCannon].Factor,
            fitted.Player.Effects.Aiming);
        var bearing = (target.Position - basic.Position).Bearing;
        Assert.True(Angles.Between(better.Velocity.Bearing, bearing) < Angles.Between(basic.Velocity.Bearing, bearing));
    }

    [Fact]
    public void Powder_hits_hulls_and_rigging_harder_and_frames_protect_the_hull()
    {
        var plain = Start();
        var fitted = Start();
        Assert.True(NationTests.Call(fitted, "havana").Done);
        fitted.Company.Fortune = 5000;
        Assert.True(fitted.FitShip(Fitting.FinePowder).Done);
        Assert.True(fitted.FitShip(Fitting.StrongFrames).Done);

        var (basic, improved) = (plain.Player, fitted.Player);
        var hull = ForcedHit(hull: 1);
        var rigging = ForcedHit(sails: 1);

        var basicHit = NewTarget();
        var strongerHit = NewTarget();
        Hit(basic, basicHit, hull);
        Hit(improved, strongerHit, hull);
        Assert.True(strongerHit.Hull < basicHit.Hull);

        basicHit = NewTarget();
        strongerHit = NewTarget();
        Hit(basic, basicHit, rigging);
        Hit(improved, strongerHit, rigging);
        Assert.True(strongerHit.Sails < basicHit.Sails);

        basic.Fit(hull: 1);
        improved.Fit(hull: 1);
        Hit(basicHit, basic, hull);
        Hit(basicHit, improved, hull);
        Assert.True(improved.Hull > basic.Hull);

        var before = basic.Hull;
        var after = improved.Hull;
        basic.Batter(0, .2);
        improved.Batter(0, .2);
        Assert.True(after - improved.Hull < before - basic.Hull);
    }

    [Fact]
    public void Swivels_boost_boarding_only_on_the_hull_they_are_fitted_to()
    {
        var career = Start();
        Assert.True(NationTests.Call(career, "portRoyal").Done);
        var prize = Prize(career);
        Assert.True(career.FitShip(Fitting.SwivelGuns, prize).Done);
        Assert.Equal(1, career.BoardingFactor);
        Assert.True(career.BoardingFactorFor(prize) > 1);
        Assert.True(career.ShiftFlag(prize).Done);
        Assert.True(career.BoardingFactor > 1);
        Assert.Equal(1, career.BoardingFactorFor(Assert.Single(career.State.Prizes)));
    }

    [Theory]
    [InlineData(Job.Navigator)]
    [InlineData(Job.MasterGunner)]
    [InlineData(Job.Boatswain)]
    [InlineData(Job.Surgeon)]
    public void Specialist_abilities_travel_with_the_officer(Job job)
    {
        var career = Start();
        var prize = Prize(career);
        var ordinary = ShipEffect(career, job);
        var officer = new Officer { Id = "test-specialist", Name = "J. Smith", Job = job, Skill = 2, Temperament = Disposition.Steady };
        career.State.Officers.Add(officer);
        // Exercising the command UI path also recalculates active effects immediately.
        Assert.True(career.Assign(prize, officer).Done);
        Assert.Equal(ordinary, ShipEffect(career, job), 7);

        Assert.True(career.Assign(prize, null).Done);
        var assisted = ShipEffect(career, job);
        Assert.True(assisted > ordinary);
        Assert.True(career.Assign(prize, officer).Done);
        Assert.Equal(ordinary, ShipEffect(career, job), 7);
    }

    private static double ShipEffect(Career career, Job job)
    {
        var ship = career.Player;
        switch (job)
        {
            case Job.Navigator: return ship.Pace(career.World.Tuning.Gunnery);
            case Job.MasterGunner:
                ship.Emptied();
                ship.Reload(career.World.Tuning.Gunnery, 0.5);
                return ship.Loaded;
            case Job.Boatswain: return career.BoardingFactor * ship.Effects.SailWork;
            case Job.Surgeon:
                double lost = 0;
                var shooter = NewTarget();
                var gunnery = ForcedHit(crew: 1);
                for (ulong seed = 1; seed <= 128; seed++)
                {
                    ship.Fit(crew: 40);
                    Hit(shooter, ship, gunnery, seed);
                    lost += 40 - ship.Crew;
                }
                ship.Fit(crew: 40);
                return -lost;
            default: throw new ArgumentOutOfRangeException(nameof(job));
        }
    }

    private static void Move(Ship ship, double seconds) =>
        ship.Move(GameData.Tuning.Sailing, GameData.Tuning.Gunnery, GameData.EmptySea, 270, 1, 1, 1, seconds);

    private static Ship NewTarget() => new(200, GameData.Ships["sloop"], new Vec2(100, 100), 90);

    private static void Hit(Ship by, Ship at, GunneryTuning tuning, ulong seed = 13) =>
        at.Take(new Ball(by, at, Shot.Round, by.Position, new Vec2(0, 100), 300), tuning, new SimRandom(seed));

    private static GunneryTuning ForcedHit(double hull = 0, double sails = 0, double crew = 0)
    {
        var tuning = GameData.Tuning.Gunnery;
        var shot = tuning.Shots[Shot.Round] with { Nothing = 0, Hull = hull, Sails = sails, Guns = 0, Crew = crew };
        return tuning with { Shots = new(tuning.Shots) { [Shot.Round] = shot } };
    }
}
