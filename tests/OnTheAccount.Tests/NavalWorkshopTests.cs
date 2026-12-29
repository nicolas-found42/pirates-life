using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed partial class NavalAuditTests
{
    [Fact]
    public void Powder_range_and_impact_and_bronze_spread_match_yard_values()
    {
        var type = GameData.Ships["sloop"];
        var powder = GameData.Rules.Data.Fittings.Types[Fitting.FinePowder].Factor;
        var bronze = GameData.Rules.Data.Fittings.Types[Fitting.BronzeCannon].Factor;
        foreach (var shot in Enum.GetValues<Shot>())
        {
            var data = Guns.Shots[shot];
            var tuning = Guns with { FlightError = 0 };
            Ball Fly(double range, double modifier)
            {
                var firer = new Ship(0, type, default, 0) { Effects = ShipEffects.Ordinary with { Powder = modifier, Range = modifier } };
                var target = new Ship(1, type, new(range, 0), 0);
                firer.Fit(guns: 2);
                firer.Prepare(shot);
                var gunnery = new Gunnery();
                Assert.True(gunnery.Fire(firer, target, tuning, new SimRandom(13), []));
                return Assert.Single(gunnery.Balls);
            }
            Assert.Equal(Math.Min(Guns.LeastRange, data.Range), Fly(8, 1).Carries, 6);
            Assert.Equal(Math.Min(Guns.LeastRange, data.Range * powder), Fly(8, powder).Carries, 6);
            var normalLimit = Fly(600, 1).Carries;
            var powderLimit = Fly(600, powder).Carries;
            Assert.Equal(data.Range, normalLimit, 6);
            Assert.Equal(data.Range * powder, powderLimit, 6);

            var harmData = data with { Nothing = 0, Guns = 0, Hull = shot == Shot.Round ? 1 : 0,
                Sails = shot == Shot.Chain ? 1 : 0, Crew = shot == Shot.Grape ? 1 : 0 };
            var forced = tuning with { Shots = new(tuning.Shots) { [shot] = harmData } };
            double Harm(double modifier)
            {
                var ball = Fly(60, modifier);
                var target = new Ship(1, type, new(60, 0), 0);
                target.Take(ball, forced, new SimRandom(13));
                return shot == Shot.Grape ? type.Crew - target.Crew : 1 - (shot == Shot.Chain ? target.Sails : target.Hull);
            }
            var plain = Harm(1);
            var enhanced = Harm(powder);
            Assert.True(plain > 0);
            Assert.Equal(plain * (shot == Shot.Grape ? 1 : powder), enhanced, 6);
            Report.WriteLine($"{shot}: {normalLimit:F0} → {powderLimit:F0} m, at 60 m damage {plain:F4} → {enhanced:F4}");
        }

        foreach (var (name, bonus) in new[] { ("ordinary", 1d), ("bronze", bronze), ("bronze + Gunnery", bronze * 1.2) })
        {
            var plain = new Ship(0, type, default, 0) { Effects = ShipEffects.Ordinary with { Aiming = bonus } };
            var target = new Ship(1, type, new(160, 0), 0);
            var spreads = new List<double>();
            plain.Fit(guns: 2);
            for (ulong seed = 1; seed <= 96; seed++)
            {
                plain.Prepare(Shot.Round);
                var gunnery = new Gunnery();
                Assert.True(gunnery.Fire(plain, target, Guns, new SimRandom(seed), []));
                spreads.Add(Math.Abs(Angles.Wrap180(Assert.Single(gunnery.Balls).Velocity.Bearing - 90)));
            }
            Assert.InRange(spreads.Max(), .8 * Guns.Spread / bonus, Guns.Spread / bonus + .0001);
            Report.WriteLine($"{name} nominal aim {Guns.AimHelp * bonus:F2}°, sampled maximum spread error {spreads.Max():F3}°");
        }
    }

    [Fact]
    public void Strong_frames_keep_crew_protection_and_armour_separate()
    {
        var type = GameData.Ships["sloop"];
        var source = new Ship(0, type, default, 0);
        var factor = GameData.Rules.Data.Fittings.Types[Fitting.StrongFrames].Factor;
        foreach (var kind in new[] { "hull", "crew" })
        {
            var forced = Guns with { Shots = new(Guns.Shots)
            {
                [Shot.Round] = Guns.Shots[Shot.Round] with { Nothing = 0, Sails = 0, Guns = 0,
                    Hull = kind == "hull" ? 1 : 0, Crew = kind == "crew" ? 1 : 0 },
            } };
            double Impact(double guard)
            {
                double harm = 0;
                for (ulong seed = 1; seed <= 96; seed++)
                {
                    var target = new Ship(1, type, new(60, 0), 0) { Effects = ShipEffects.Ordinary with { HullGuard = guard } };
                    target.Take(new Ball(source, target, Shot.Round, source.Position, new(50, 0), 60), forced, new SimRandom(seed));
                    harm += kind == "hull" ? 1 - target.Hull : type.Crew - target.Crew;
                }
                return harm;
            }
            Assert.Equal(Impact(1) / (kind == "hull" ? factor : 1), Impact(factor), 8);
            Report.WriteLine($"96 matched {kind} strikes, bare total {Impact(1):F3}, frames {Impact(factor):F3}");
        }
    }
}
