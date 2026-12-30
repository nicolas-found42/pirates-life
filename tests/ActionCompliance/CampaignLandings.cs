using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private const string Landing = "Career campaign at Baracoa using the real harbour, assault and settlement APIs; PC comparison from 86862d1 ACN siege rows.";

    private static void CampaignLandings()
    {
        var small = AtTown(20);
        var large = AtTown(100);
        foreach (var c in new[] { small, large }) c.Player.Fit(crew: c.Flagship.MinCrew + 17);
        var largeBelow = large.BeginAssault(Target).Done;
        large.Player.Fit(crew: large.Flagship.MinCrew + 18);
        var largeAt = large.BeginAssault(Target).Done;
        Measure(2, "landing.eligibility-scaling", new[] { small.BeginAssault(Target).Done, largeBelow, largeAt },
            new[] { true, false, false }, new[] { false, false, true }, Landing + " PC tier fixtures are 1 and 5; current probes have 25 and 26 total sloop crew.");
        large.Choose("leave");

        var garrison = AtTown(100);
        var flagshipHands = garrison.AssaultAt(Target)!.LandableCrew;
        var prizeShip = garrison.World.AddShip(garrison.Flagship, garrison.Player.Position + new Vec2(40, 0), 0, garrison.Player.Kind);
        var prize = new Prize
        {
            Name = "Compliance Prize", Kind = prizeShip.Kind, Hull = 1, Sails = 1, Guns = prizeShip.Guns,
            Ship = prizeShip.Id, Crew = prizeShip.Crew,
        };
        garrison.State.Prizes.Add(prize);
        prizeShip.Fit(crew: garrison.Flagship.MinCrew);
        var minimum = garrison.AssaultAt(Target)!.LandableCrew - flagshipHands;
        prizeShip.Fit(crew: garrison.Flagship.MinCrew + 12);
        var sends = garrison.AssaultAt(Target)!.LandableCrew - flagshipHands;
        prize.Order = FleetOrder.Withdraw;
        Control(2, "landing.prize-spare-hands", new[] { minimum, sends, garrison.AssaultAt(Target)!.LandableCrew - flagshipHands },
            new[] { 0, 12, 0 }, Landing);

        var battery = AtTown(60, 36);
        var works = battery.State.Ports[Target];
        var price = battery.AssaultAt(Target)!.PlansPrice;
        var purse = battery.Purse;
        Require(battery.BuyAssaultPlans(Target));
        Control(7, "plans.quoted-charge-and-single-purchase", new[] { price == 324, purse - battery.Purse == price, !battery.BuyAssaultPlans(Target).Done },
            new[] { true, true, true }, Landing);
        works.Fort = 100;
        works.Garrison = 1_500;
        var upper = battery.AssaultAt(Target)!.PlansPrice;
        works.Fort = 0;
        works.Garrison = 0;
        Control(7, "plans.quote-clamps", new[] { battery.AssaultAt(Target)!.PlansPrice, upper }, new[] { 150, 1200 }, Landing);
        battery = AtTown(60, 36);
        Require(battery.BeginAssault(Target));
        Measure(6, "landing.live-fort-starts-bombardment", battery.Bombarding == Target && battery.World.Engagement is not null && battery.Scene is null,
            false, true, Landing);
        var unplanned = AtTown(45);
        Require(unplanned.BeginAssault(Target));
        var wall = unplanned.Scene!.Now!.Choices.First().Key;
        var odds = Chance(unplanned.Scene, wall);
        unplanned.Choose("leave");
        Require(unplanned.BuyAssaultPlans(Target));
        Require(unplanned.BeginAssault(Target));
        Control(7, "plans.improve-assault-odds", Chance(unplanned.Scene!, wall) > odds, true, Landing);

        var campaign = AtTown(100);
        Require(campaign.BeginAssault(Target));
        Measure(31, "campaign.hundred-defenders-enters-formation-grid",
            campaign.Scene!.Now!.Heading != "Take the walls", true, false,
            Landing + " 100 original defenders trigger the PC tactical entry; observed current entry is wall assignment.");
        var walls = campaign.Scene!.Now!.Choices.Take(3).Select(c => c.Key).ToArray();
        campaign.Choose(walls[0]);
        var stores = campaign.Scene!.Now!.Choices.Take(3).Select(c => c.Key).ToArray();
        campaign.Choose(stores[1]);
        Control(8, "assignment.wall-and-treasury-shares", walls.Concat(stores).ToArray(),
            new[] { "walls-13", "walls-19", "walls-26", "treasury-5", "treasury-10", "treasury-14" }, Landing);
        Control(8, "assignment.remaining-retreat-and-no-commit-before-launch",
            campaign.Scene!.Now!.Story.Contains("9 guarding the retreat", StringComparison.Ordinal) && campaign.State.Ports[Target].AssaultUntil == 0,
            true, Landing);
        campaign.Choose("land");
        var crew = campaign.Player.Crew;
        var day = campaign.Day;
        campaign.Choose("withdraw");
        campaign.Choose("return");
        Control(23, "landing.withdrawal-survivors-without-arrest", campaign.Player.Crew > 0 && campaign.Player.Crew < crew &&
            campaign.ArrestAshore is null && campaign.Scene is null && campaign.Day == day + 1, true, Landing);
        Control(21, "landing.withdrawal-lock-days", campaign.AssaultAt(Target)!.DaysUntilSafeToRaid, 89, Landing);

        var reactions = new Dictionary<string, (string High, string Low)>
        {
            ["A relief column"] = ("hold", "cover"),
            ["The street is blocked"] = ("rush", "flank"),
            ["A white cloth at the gate"] = ("accept", "press"),
        };
        var opened = new Dictionary<string, bool>();
        for (ulong seed = 1; seed <= 40 && opened.Count < reactions.Count; seed++)
        {
            var example = AtTown(36, seed: seed);
            Land(example);
            var scene = example.Scene!;
            var title = scene.Now!.Heading;
            var (high, low) = reactions[title];
            opened.TryAdd(title, Chance(scene, high) > Chance(scene, low));
        }
        if (opened.Count != reactions.Count)
            throw new InvalidOperationException("Three seeded landing reactions were not observed.");
        Control(9, "reaction.hold-has-better-assault-odds", opened["A relief column"], true, Landing);
        Control(10, "reaction.rush-has-better-assault-odds", opened["The street is blocked"], true, Landing);
        Control(11, "reaction.accept-has-better-assault-odds", opened["A white cloth at the gate"], true, Landing);
        Settlement();
        var remaining = AtTown(8);
        Land(remaining, high: true);
        var reaction = remaining.Scene!.Now!.Choices.Where(c => c.Chance is not null).MaxBy(c => c.Chance)!;
        remaining.Choose(reaction.Key);
        if (remaining.Scene.Now!.Heading != "Set terms")
            throw new InvalidOperationException("Seeded eight-defender victory fixture no longer wins.");
        remaining.Choose("ransom");
        Control(20, "settlement.defenders-actually-removed",
            remaining.State.Ports[Target].Garrison, 3, Landing + " Seed 7, eight defenders, 26 to the walls and a successful barricade rush.");
    }

    private static void Land(Career career, bool high = false)
    {
        Require(career.BeginAssault(Target));
        var walls = career.Scene!.Now!.Choices.Where(c => c.Key.StartsWith("walls-", StringComparison.Ordinal)).ToArray();
        career.Choose(high ? walls[^1].Key : walls[0].Key);
        var treasury = career.Scene!.Now!.Choices.Where(c => c.Key.StartsWith("treasury-", StringComparison.Ordinal)).ToArray();
        career.Choose(high ? treasury[^1].Key : treasury[0].Key);
        career.Choose("land");
    }

    private static void Settlement()
    {
        var ransom = AtTown(hostile: true);
        var town = ransom.State.Ports[Target];
        town.Purse = 1003;
        town.Wealth = 3000;
        var before = ransom.Day;
        var chest = ransom.Company.Chest;
        var passive = AtTown(hostile: true);
        var passiveTown = passive.State.Ports[Target];
        passiveTown.Purse = town.Purse;
        passiveTown.Wealth = town.Wealth;
        passive.Pass(3);
        var word = ransom.State.Renown.Word;
        Land(ransom);
        Control(11, "reaction.empty-town-surrenders", ransom.Scene!.Now!.Heading == "A white cloth at the gate" &&
            Chance(ransom.Scene, "accept") == 1, true, Landing);
        ransom.Choose("accept");
        ransom.Choose("ransom");
        var payment = ransom.Company.Chest - chest;
        Measure(13, "settlement.ransom-rounded-to-hundreds", payment % 100 == 0, true, false, Landing);
        Control(13, "settlement.low-purse-survivor-payment", payment, 451, Landing);
        Control(17, "settlement.ransom-cash-stores-and-word", Math.Abs(town.Stores[Good.Sugar] - passiveTown.Stores[Good.Sugar]) < 1e-8 &&
            town.Purse < passiveTown.Purse && town.Wealth < passiveTown.Wealth && ransom.State.Renown.Word > word && town.RaidUntil.Count == 0, true, Landing);
        Control(21, "settlement.ransom-reopens-exactly-at-deadline", town.AssaultUntil - before, 90, Landing);
        ransom.Pass(town.AssaultUntil - ransom.Day - .01);
        var blockedBefore = ransom.AssaultAt(Target)!.EntryBlocked is not null;
        ransom.Pass(town.AssaultUntil - ransom.Day);
        Control(21, "settlement.deadline-boundary", new[] { blockedBefore, ransom.AssaultAt(Target)!.EntryBlocked is not null },
            new[] { true, false }, Landing);
        Control(24, "settlement.hostile-ransom-does-not-open-services", !ransom.EnterPort().Done && ransom.PlanCover(ShoreCover.Fisherman, ShoreWatch.Night, ShoreBribe.None) is not null,
            true, Landing);

        var plunder = AtTown();
        town = plunder.State.Ports[Target];
        town.Stores[Good.Sugar] = 120;
        var wealth = town.Wealth;
        var cargo = plunder.Company.Cargo[Good.Sugar];
        chest = plunder.Company.Chest;
        before = plunder.Day;
        Land(plunder);
        plunder.Choose("press");
        plunder.Choose("plunder");
        Measure(18, "settlement.stores-loaded", plunder.Company.Cargo[Good.Sugar] > cargo, false, true, Landing);
        Control(18, "settlement.trade-disruption", town.RaidUntil[Good.Sugar] - before, 25, Landing);
        var noSackDamage = AtTown();
        var comparable = noSackDamage.State.Ports[Target];
        var sackCash = plunder.Company.Chest - chest;
        comparable.Wealth = wealth - sackCash;
        comparable.Purse -= sackCash;
        comparable.Stores[Good.Sugar] = 120 - (plunder.Company.Cargo[Good.Sugar] - cargo);
        noSackDamage.Pass(3);
        Control(19, "settlement.wealth-penalty-beyond-payment", town.Wealth < comparable.Wealth * .85, true,
            Landing + " Three-day passive control includes the same cash debit and sugar removal but skips the two-step sack penalty.");

        var occupation = AtTown();
        Land(occupation);
        occupation.Choose("accept");
        var replacement = occupation.Scene!.Now!.Choices.Single(c => c.Key == "ruler-France");
        chest = occupation.Company.Chest;
        var old = occupation.State.Standing[Nation.Spain];
        var incoming = occupation.State.Standing[Nation.France];
        before = occupation.Day;
        occupation.Choose(replacement.Key);
        Measure(12, "settlement.change-ruler-pays-cash", occupation.Company.Chest > chest, true, false, Landing);
        Control(15, "settlement.changes-to-eligible-crown", occupation.RulerOf(Target).ToString(), "France", Landing);
        Control(16, "settlement.standing-moves-in-opposite-directions", occupation.State.Standing[Nation.Spain] < old &&
            occupation.State.Standing[Nation.France] > incoming, true, Landing);
        Control(22, "settlement.transfer-lock-days", occupation.State.Ports[Target].AssaultUntil - before, 90, Landing);
        var boundaries = new[] { 101, 149, 150 }.Select(hands => new LandingResult(new(hands - 3, 1, 2), 0, 0, true).Decisive(100)).ToArray();
        Measure(14, "settlement.original-garrison-occupation-boundary", boundaries,
            new[] { true, true, true }, new[] { false, false, true }, Landing + " PC requires strictly more than 100 returning hands; current measurement invokes the decision used by the real settlement.");
    }
}
