using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private const string Audit242To248 = "On The Account deterministic Action audit probes for #242-#248; PC expectations from 86862d1 ACN siege and land battle rows.";

    private static void ActionAudit242To248()
    {
        // ACN-047: Artillery formation absent; longest drill range is 3 (PC type 4 range field 8).
        var allied = new TownDrill(90, 60, 1, ally: true);
        var allRoleNames = Enum.GetNames<DrillRole>();
        var hasArtillery = allRoleNames.Any(name => name.Contains("Artillery", StringComparison.OrdinalIgnoreCase));
        var maxRange = allied.Units.Max(u => u.Range);
        Measure(47, "roster.artillery-available", hasArtillery, true, false,
            Audit242To248 + " Proves feature availability before comparing range; PC data defines type 4 artillery with range 8.");
        Measure(47, "roster.max-ranged-reach", maxRange, 8, 3, Audit242To248);

        // ACN-049: Grenadoes formation absent (PC type 6 grenade unit).
        var hasGrenadoes = allRoleNames.Any(name => name.Contains("Grenad", StringComparison.OrdinalIgnoreCase));
        Measure(49, "roster.grenadoes-available", hasGrenadoes, true, false,
            Audit242To248 + " Proves feature availability; PC data defines type 6 grenadoes.");

        // ACN-050: Allied reinforcement offers ranged Guides (range 2) with no separate melee-only allied scout formation.
        var alliedRoles = allied.Units.Where(u => u.Friendly).Select(u => u.Role).ToArray();
        var guides = allied.Units.Single(u => u.Role == DrillRole.Guides);
        var hasSeparateMeleeScout = alliedRoles.Any(r => r == DrillRole.Guides && guides.Range == 1)
            || allRoleNames.Any(name => name.Contains("Scout", StringComparison.OrdinalIgnoreCase));
        Measure(50, "roster.melee-only-allied-scout-available", hasSeparateMeleeScout, true, false,
            Audit242To248 + " PC type 7 scouts are melee-only (range 0); On the Account allied guides fire at range 2.");
        Control(50, "roster.guides-range-and-count", new[] { guides.Range, guides.Hands }, new[] { 2, 6 }, Audit242To248);

        // ACN-056: Flat tabletop board has no elevation terrain or height advantage modifier.
        var hasElevation = Enum.GetNames<DrillGround>().Any(name =>
            name.Contains("Hill", StringComparison.OrdinalIgnoreCase)
            || name.Contains("High", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Slope", StringComparison.OrdinalIgnoreCase));
        var flat = new TownDrill(90, 90, 1, false);
        var vet = flat.Units.Single(u => u.Role == DrillRole.Veterans);
        var watch = flat.Units.Single(u => u.Role == DrillRole.Watch);
        (vet.At, watch.At, watch.Hands) = (new(1, 0), new(2, 0), 60);
        var northRoad = flat.AttackPreview(vet, watch);
        (vet.At, watch.At) = (new(4, 1), new(5, 1));
        var gateRoad = flat.AttackPreview(vet, watch);
        Measure(56, "terrain.elevation-modifier-available", hasElevation || northRoad.Loss != gateRoad.Loss || northRoad.Shock != gateRoad.Shock,
            true, false, Audit242To248 + " PC adds floor(height_diff/100) to higher side melee; drill board is flat across road squares.");

        // ACN-065: Drill has no difficulty parameter or easiest-setting melee protection override.
        var easyCareer = new Career(GameData.Rules, 7, difficulty: Difficulty.Landsman);
        var stdCareer = new Career(GameData.Rules, 7, difficulty: Difficulty.AbleSeaman);
        foreach (var c in new[] { easyCareer, stdCareer })
        {
            c.State.Peace = double.MaxValue;
            AtHarbour(c, Target);
            c.State.Ports[Target].Garrison = 40;
            c.State.Ports[Target].Fort = 0;
        }
        var easyBrief = easyCareer.AssaultAt(Target)!;
        var stdBrief = stdCareer.AssaultAt(Target)!;
        var easyDrill = new TownDrill(easyBrief.LandableCrew, easyBrief.Garrison, easyBrief.Readiness, false);
        var stdDrill = new TownDrill(stdBrief.LandableCrew, stdBrief.Garrison, stdBrief.Readiness, false);
        static int[] ResolveFavourableMelee(TownDrill d)
        {
            var attacker = d.Units.Single(u => u.Role == DrillRole.Veterans);
            var defender = d.Units.Single(u => u.Role == DrillRole.Watch);
            (attacker.At, defender.At, defender.Hands) = (new(4, 1), new(5, 1), 12);
            d.OrderAttack(attacker, defender);
            return [defender.Hands, defender.Morale, d.Casualties, d.Orders];
        }
        var easyOutcome = ResolveFavourableMelee(easyDrill);
        var stdOutcome = ResolveFavourableMelee(stdDrill);
        var takesDifficulty = typeof(TownDrill).GetConstructors().Any(ctor =>
            ctor.GetParameters().Any(p => p.ParameterType == typeof(Difficulty)));
        Measure(65, "contact.easiest-difficulty-protection-available", takesDifficulty || !easyOutcome.SequenceEqual(stdOutcome),
            true, false, Audit242To248 + " PC difficulty 0 prevents attacker defeat when adjusted attack >= defence; TownDrill has no difficulty input.");

        // ACN-154: Special defence roster override absent; defending formations remain Militia, Watch and Horse across ports.
        var regionalRosters = new[] { "baracoa", "veracruz", "havana", "portRoyal" }
            .Where(port => stdCareer.State.Ports.ContainsKey(port))
            .Select(port =>
            {
                var d = new TownDrill(90, stdCareer.State.Ports[port].Garrison, 1, ally: true);
                return d.Units.Where(u => !u.Friendly).Select(u => u.Role.ToString()).ToArray();
            }).ToArray();
        var switchesToLocalUnits = regionalRosters.Any(r => !r.SequenceEqual(["Militia", "Watch", "Horse"]));
        Measure(154, "roster.special-town-local-defence-available", switchesToLocalUnits, true, false,
            Audit242To248 + " PC town index 44 switches defenders to native scouts/archers; On the Account defends with Militia, Watch and Horse everywhere.");

        // Additional #244/#248 regression controls: exact transfer standing preview/settlement + two-way cavalry pursuit.
        var transfer = AtTown(0, 0);
        Land(transfer);
        transfer.Choose("accept");
        var franceBefore = transfer.State.Standing[Nation.France];
        var spainBefore = transfer.State.Standing[Nation.Spain];
        var quoteDetail = Choice(transfer.Scene!, "ruler-France").Detail;
        var threeDayFade = 3 * (transfer.Rules.Data.Standing.FadePerMonth / 30.0);
        transfer.Choose("ruler-France");
        var franceDelta = Math.Round(transfer.State.Standing[Nation.France] - franceBefore + threeDayFade, 1);
        var spainDelta = Math.Round(transfer.State.Standing[Nation.Spain] - spainBefore - threeDayFade, 1);
        Control(16, "settlement.transfer-standing-matches-preview",
            quoteDetail.Contains($"+{franceDelta:0.#}", StringComparison.Ordinal) &&
            quoteDetail.Contains($"{spainDelta:0.#}", StringComparison.Ordinal) &&
            transfer.Scene is null,
            true, Audit242To248);

        var eastPursuit = new TownDrill(90, 30, 1, false);
        foreach (var u in eastPursuit.Units.Where(u => !u.Friendly && u.Role != DrillRole.Horse)) u.Morale = 0;
        var horse = eastPursuit.Units.Single(u => u.Role == DrillRole.Horse);
        var runner = eastPursuit.Units.Single(u => u.Role == DrillRole.Veterans);
        foreach (var u in eastPursuit.Units.Where(u => u.Friendly && u != runner)) u.Morale = 0;
        runner.At = new(6, 0);
        horse.At = new(1, 0);
        horse.Facing = -1;
        eastPursuit.Scout(runner);
        Control(46, "orders.horse-pursues-east-as-well-as-west", horse.At.X > 1 && horse.Facing == 1, true, Audit242To248);
    }
}
