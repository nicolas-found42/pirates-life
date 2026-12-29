using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

public sealed class CaptainEffectsTests
{
    private static Career With(Specialty specialty = Specialty.None, Difficulty difficulty = Difficulty.AbleSeaman) =>
        new(GameData.Rules, 7, profile: new(Gender.Woman, 1, Nation.France, specialty), difficulty: difficulty);

    [Fact]
    public void Gunnery_reload_and_aim_modifiers_survive_opening_a_save()
    {
        var trained = With(Specialty.Gunnery);
        var restored = Career.Load(GameData.Rules, trained.Save(), "Gunnery captain");
        var ordinary = With();
        Assert.Equal(1, ordinary.Player.Effects.Reloading);
        Assert.Equal(1, ordinary.Player.Effects.Aiming);
        Assert.Equal(1.18, restored.Player.Effects.Reloading);
        Assert.Equal(1.2, restored.Player.Effects.Aiming);
        foreach (var crew in new[] { restored, ordinary })
        {
            crew.Player.Emptied();
            crew.Player.Reload(crew.World.Tuning.Gunnery, 1);
        }
        Assert.True(restored.Player.Save().Loading > ordinary.Player.Save().Loading);
    }

    [Fact]
    public void Navigation_changes_sailing_and_the_estimate_for_a_passage()
    {
        var trained = With(Specialty.Navigation);
        var ordinary = With();
        Assert.Equal(1.12 * ordinary.Player.Effects.Sailing, trained.Player.Effects.Sailing);
        Assert.True(trained.PassageDays("santiago") < ordinary.PassageDays("santiago"));
    }

    [Fact]
    public void Medicine_saves_hands_and_reduces_recovery_time_without_an_officer()
    {
        var trained = With(Specialty.Medicine);
        var ordinary = With();
        foreach (var crew in new[] { trained, ordinary })
        {
            crew.State.Wound = 30;
            crew.BoardingLosses(12, "holding the deck");
        }
        Assert.True(trained.Men > ordinary.Men);
        Assert.True(trained.WoundDays < ordinary.WoundDays);
    }

    [Fact]
    public void Charm_affects_real_purchases_without_buyback_profit_even_with_treaty_and_rank()
    {
        var trained = With(Specialty.Charm);
        var ordinary = With();
        foreach (var crew in new[] { trained, ordinary })
        {
            Assert.True(NationTests.Call(crew, "portRoyal").Done);
            crew.State.Ports["portRoyal"].TreatyUntil = 365;
            crew.With(Nation.England).Rank = GameData.Rules.Data.Service.Ranks.Length;
            crew.Company.Fortune = 2000;
        }
        Assert.True(trained.Willing > ordinary.Willing);
        var before = trained.Purse;
        var price = trained.Ask(Good.Provisions).Buy;
        Assert.True(price < ordinary.Ask(Good.Provisions).Buy);
        Assert.True(trained.Buy(Good.Provisions, 1).Done);
        Assert.Equal(price, before - trained.Purse, precision: 9);
        Assert.True(trained.Sell(Good.Provisions, 1).Done);
        Assert.True(trained.Purse < before);
    }

    [Fact]
    public void Cunning_improves_disguises_and_reveals_more_of_a_field_clue()
    {
        var trained = With(Specialty.Cunning);
        var ordinary = With();
        foreach (var crew in new[] { trained, ordinary })
        {
            crew.State.Standing[Nation.Spain] = -100;
            Assert.False(NationTests.Call(crew, "baracoa").Done);
        }
        Assert.True(DisguiseRisk(trained) < DisguiseRisk(ordinary));
        var expedition = trained.State.Treasures[0];
        Assert.StartsWith(ordinary.ExpeditionClue(ordinary.State.Treasures[0]), trained.ExpeditionClue(expedition));
        Assert.Contains("You recognise", trained.ExpeditionClue(expedition));
    }

    [Fact]
    public void All_four_difficulties_change_enemy_combat_and_the_preview_for_a_disguise()
    {
        var career = With();
        career.State.Standing[Nation.Spain] = -100;
        Assert.False(NationTests.Call(career, "baracoa").Done);
        var lastRisk = 0.0;
        var lastAccuracy = 0.0;
        foreach (var difficulty in Enum.GetValues<Difficulty>())
        {
            Assert.True(career.ChangeDifficulty(difficulty).Done);
            Assert.True(career.World.EnemyAccuracy > lastAccuracy);
            Assert.Equal(career.World.EnemyAccuracy, career.World.EnemyReloading);
            Assert.True(DisguiseRisk(career) > lastRisk);
            lastAccuracy = career.World.EnemyAccuracy;
            lastRisk = DisguiseRisk(career);
        }
        var restored = Career.Load(GameData.Rules, career.Save(), "Terror captain");
        Assert.Equal(Difficulty.Terror, restored.State.Difficulty);
        Assert.Equal(lastAccuracy, restored.World.EnemyAccuracy);
    }

    [Fact]
    public void Enemy_accuracy_applies_to_enemy_rounds_and_leaves_stray_allied_rounds_alone()
    {
        var alliedHits = HitsBy(ally: true, enemyAccuracy: 1);
        Assert.True(alliedHits > 0);
        Assert.Equal(alliedHits, HitsBy(ally: true, enemyAccuracy: 0));
        Assert.True(HitsBy(ally: false, enemyAccuracy: 1) > 0);
        Assert.Equal(0, HitsBy(ally: false, enemyAccuracy: 0));

        static int HitsBy(bool ally, double enemyAccuracy)
        {
            var guns = GameData.Tuning.Gunnery with
            {
                EnemyLuck = 1, ComingDown = 10, Spread = 0, UnaimedSpread = 0, FlightError = 0,
            };
            var hits = 0;
            for (ulong seed = 1; seed <= 16; seed++)
            {
                var world = new World(GameData.Tuning with { Gunnery = guns }, GameData.EmptySea, seed)
                {
                    EnemyAccuracy = enemyAccuracy,
                };
                var flagship = world.AddShip(GameData.Ships["sloop"], default, 90);
                var opponent = world.AddShip(GameData.Ships["sloop"], new Vec2(-60, 0), 0);
                var friendly = world.AddShip(GameData.Ships["sloop"], new Vec2(60, 0), 0);
                world.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.Engage(opponent.Id, false));
                Assert.True(world.Engagement!.Help(friendly));

                var (shooter, target) = ally ? (friendly, opponent) : (opponent, friendly);
                shooter.Prepare(Shot.Round);
                Assert.True(world.Fire(shooter, target));
                Assert.NotEmpty(world.Balls);
                for (var tick = 0; tick < 5 * World.TicksPerSecond && world.Balls.Count > 0; tick++)
                {
                    world.Step();
                    hits += world.Events.OfType<WorldEvent.BallHit>().Count(hit => hit.Ship == flagship);
                }
                Assert.Empty(world.Balls);
            }

            return hits;
        }
    }

    private static double DisguiseRisk(Career career) =>
        career.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None)!.Exposure;
}
