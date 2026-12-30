using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    private const string Warrant = "Synthetic campaign warrant, witnessed at generated hiding port and settled through Career; PC evidence from 86862d1 ACN fugitive rows.";

    private static (Career Career, Fugitive Case) OpenWarrant(ulong seed)
    {
        var career = new Career(GameData.Rules, seed);
        career.State.Peace = double.MaxValue;
        var lead = career.FugitiveLeads.Single();
        Require(career.OpenFugitiveCase(lead.Id));
        var record = career.FugitiveCasesKnown.Single();
        Enter(career, career.FugitiveHidingPort(record));
        return (career, record);
    }

    private static void Enter(Career career, string port)
    {
        AtHarbour(career, port);
        Require(career.EnterPort());
    }

    private static void QuestionWitnesses(Career career, Fugitive record)
    {
        foreach (var witness in Enum.GetValues<FugitiveWitness>())
            Require(career.QuestionFugitiveWitness(record, witness));
    }

    private static (FugitiveWitness Witness, FugitiveExit First, FugitiveExit Second) Corroborate(Career career, Fugitive record)
    {
        var confirming = career.FugitiveClues(record).GroupBy(clue => clue.Place).Single(claims => claims.Count() >= 2);
        var names = Enum.GetValues<FugitiveExit>().Where(exit =>
            confirming.Any(clue => clue.Testimony.Contains(Career.ExitName(exit), StringComparison.OrdinalIgnoreCase))).ToArray();
        if (names.Length != 2) throw new InvalidOperationException("Corroborating witnesses did not suggest two exits.");
        return (confirming.First().Witness, names[0], names[1]);
    }

    private static (Career Career, Fugitive Case) CatchFugitive(ulong seed)
    {
        var (career, record) = OpenWarrant(seed);
        QuestionWitnesses(career, record);
        var (witness, first, second) = Corroborate(career, record);
        Require(career.SearchForFugitive(record, witness, first, second));
        if (record.Status != FugitiveStatus.Caught) throw new InvalidOperationException("Corroborated stakeout did not catch its fugitive.");
        return (career, record);
    }

    private static void Fugitives()
    {
        var varying = Enumerable.Range(1, 60).Select(seed => OpenWarrant((ulong)seed)).ToArray();
        var selected = varying.First(entry => entry.Case.PaidWitness is not null &&
            entry.Career.FugitiveHidingPort(entry.Case) != entry.Career.FugitivePort(entry.Case));
        var (investigator, fugitive) = selected;
        var early = investigator.SearchForFugitive(fugitive, FugitiveWitness.Lamplighter, FugitiveExit.FishSteps, FugitiveExit.MarketArch).Done;
        QuestionWitnesses(investigator, fugitive);
        var hearsay = investigator.FugitiveClues(fugitive).ToArray();
        Measure(156, "warrant.multiple-conflicting-witness-reports",
            !early && hearsay.Length == 3 && hearsay.Select(clue => clue.Place).Distinct().Count() == 2, false, true, Warrant);
        var seedOfSelected = (ulong)(Array.IndexOf(varying, selected) + 1);
        var (trust, a, b) = Corroborate(investigator, fugitive);
        investigator.Player.Fit(crew: investigator.Flagship.MinCrew + 3);
        var shortHanded = investigator.SearchForFugitive(fugitive, trust, a, b).Done;
        investigator.Player.Fit(crew: investigator.Flagship.MinCrew + 4);
        var duplicate = investigator.SearchForFugitive(fugitive, trust, a, a).Done;
        var chest = investigator.Company.Chest;
        Require(investigator.SearchForFugitive(fugitive, trust, a, b));
        Control(157, "warrant.exit-and-spare-hands-gates", !shortHanded && !duplicate && fugitive.Status == FugitiveStatus.Caught
            && investigator.Scene is null, true, Warrant);
        Measure(159, "warrant.bounty-credited-on-apprehension", investigator.Company.Chest > chest, true, false, Warrant);
        var earlyPay = investigator.ResolveFugitive(fugitive, "hand-in").Done;
        Enter(investigator, investigator.FugitivePort(fugitive));
        var atIssuer = investigator.Company.Chest;
        Require(investigator.ResolveFugitive(fugitive, "hand-in"));
        Control(159, "warrant.bounty-delivery-issuer-once", !earlyPay && investigator.Company.Chest - atIssuer == investigator.FugitiveBounty(fugitive)
            && !investigator.ResolveFugitive(fugitive, "hand-in").Done, true, Warrant);

        var (runner, fleeing) = OpenWarrant(seedOfSelected);
        QuestionWitnesses(runner, fleeing);
        (_, a, b) = Corroborate(runner, fleeing);
        Require(runner.SearchForFugitive(fleeing, fleeing.PaidWitness!.Value, a, b));
        var getaway = runner.FugitivePursuits.Single();
        Measure(158, "warrant.wrong-testimony-spawns-pursuit", getaway is { Kind: "sloop", Guns: 2, Sails: .76 } &&
            getaway.Crew == runner.Flagship.MinCrew + 5, false, true, Warrant);
        runner.Pass(240);
        Control(158, "warrant.pursuit-ends-at-refuge", runner.FugitivePursuit is null && fleeing.Status == FugitiveStatus.Escaped &&
            runner.State.Vessels.All(v => v.Id != getaway.Id), true, Warrant);
        var continued = OpenWarrant(seedOfSelected);
        QuestionWitnesses(continued.Career, continued.Case);
        var (realWitness, one, two) = Corroborate(continued.Career, continued.Case);
        var otherExits = Enum.GetValues<FugitiveExit>().Where(exit => exit != one && exit != two).ToArray();
        Require(continued.Career.SearchForFugitive(continued.Case, realWitness, otherExits[0], otherExits[1]));
        var boat = continued.Career.FugitivePursuits.Single();
        Require(continued.Career.LeavePort());
        MakeNearby(continued.Career, boat, boat.Position + new Vec2(-65, 0));
        continued.Career.Take(continued.Career.World.Find(boat.Ship)!);
        Control(158, "warrant.missed-exit-can-be-recovered-at-sea", continued.Case.Status == FugitiveStatus.Caught &&
            continued.Career.FugitivePursuit is null, true, Warrant);

        var (pardoner, released) = CatchFugitive(seedOfSelected);
        var credit = pardoner.FugitiveSupplyCredit(released);
        var word = pardoner.State.Renown.Word;
        var supplies = pardoner.Company.Cargo[Good.Provisions];
        var store = pardoner.State.Ports[pardoner.State.InPort!];
        store.Stores[Good.Provisions] = 5;
        Require(pardoner.ResolveFugitive(released, "release"));
        Require(pardoner.ResolveFugitive(released, "favour"));
        Control(160, "warrant.moved-credit-limited-by-stock-once", credit == 12 && pardoner.State.Renown.Word > word &&
            pardoner.Company.Cargo[Good.Provisions] - supplies == 5 && store.Stores[Good.Provisions] == 0 &&
            !pardoner.ResolveFugitive(released, "favour").Done, true, Warrant);

        var (recruiter, recruited) = CatchFugitive(seedOfSelected);
        Require(recruiter.ResolveFugitive(recruited, "recruit"));
        Measure(161, "warrant.recruit-suspect-to-designated-role", recruiter.State.Officers.Any(o => o.Id == recruited.Id &&
            o.Job == recruiter.Rules.Data.Officers.Roster[recruited.Id].Job) && !recruiter.ResolveFugitive(recruited, "recruit").Done,
            false, true, Warrant);
        Captivity();
    }

    private static void MakeNearby(Career career, Vessel vessel, Vec2 at, string? destination = null)
    {
        career.Player.MoveTo(career.Rules.Chart.Clear(at), 90, 0);
        var shipPosition = career.Rules.Chart.Clear(career.Player.Position + new Vec2(65, 0));
        if (vessel.Ship >= 0)
            career.World.Find(vessel.Ship)!.MoveTo(shipPosition, 90, 0);
        else
        {
            vessel.Lying = false;
            vessel.To = destination ?? vessel.To;
            vessel.Position = shipPosition;
            vessel.Way = career.Rules.Chart.RouteFrom(shipPosition, vessel.To);
            vessel.Along = 0;
        }
        career.State.UntilLooked = 0;
        career.Step();
        if (career.World.Find(vessel.Ship) is not { } actual)
            throw new InvalidOperationException("The synthetic vessel did not appear in the playable world.");
        actual.MoveTo(shipPosition, 90, 0);
    }

    private static Career Prison(ulong seed)
    {
        var career = new Career(GameData.Rules, seed);
        career.Pass(10);
        Require(career.LeavePort());
        career.State.Standing[Nation.Spain] = -60;
        var captor = career.State.Vessels.First(v => v is { Trade: Trade.Warship, Nation: Nation.Spain });
        MakeNearby(career, captor, new Vec2(300, -300), "santiago");
        career.Defeated(career.World.Find(captor.Ship), sunk: false);
        if (career.Scene?.Title != "Taken prisoner")
            throw new InvalidOperationException("A crown captor did not enter the prison scene.");
        return career;
    }

    private static void Captivity()
    {
        var retryImproves = false;
        var witnessAfterEscape = false;
        for (ulong seed = 1; seed <= 16 && (!retryImproves || !witnessAfterEscape); seed++)
        {
            var prison = Prison(seed);
            var before = prison.Day;
            var odds = Chance(prison.Scene!, "escape");
            prison.Choose("escape");
            if (prison.Scene is null)
                witnessAfterEscape |= prison.State.InPort is not null && prison.Player.Crew >= prison.Flagship.MinCrew;
            else
            {
                retryImproves |= Math.Abs(Chance(prison.Scene, "escape") - Math.Min(.95, odds + .25)) < 1e-8;
                while (prison.Scene is { } scene && prison.Day - before < 240)
                    prison.Choose(Choice(scene, "escape").Closed is null ? "escape" : "wait");
            }
            if (prison.Day - before > 240 || prison.Scene is not null)
                throw new InvalidOperationException("Seeded imprisonment exceeded the expected return time.");
        }
        Control(118, "prison.learning-and-return-to-career", new[] { retryImproves, witnessAfterEscape }, new[] { true, true },
            "Crown warship loss reaches real Career prison loop; compare seeded first-attempt success and retry odds after failure.");
    }
}
