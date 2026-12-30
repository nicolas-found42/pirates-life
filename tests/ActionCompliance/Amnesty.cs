using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

internal static partial class Program
{
    // These are current-design requirements. The PC abbot is not an independent
    // source for the seaborne service or its price.
    private static void Amnesty()
    {
        const Nation crown = Nation.Spain;
        foreach (var (scenario, standing, hotPort, letter, voyage, cash) in new (string, int, string?, bool, bool, int)[]
        {
            ("nearest", 0, "veracruz", true, true, 1000),
            ("farther", 0, "santiago", false, true, 1000),
            ("clear", 0, null, false, false, 1000),
            ("negative", -1, null, true, true, 1000),
            ("unfunded", 0, "santiago", false, false, 219),
        })
        {
            void Check(string key, object actual, object design, string detail) =>
                Results.Add(new($"WLD-101.amnesty.{scenario}.{key}", null, actual,
                    $"San Timon, seed 7, standing {standing}, {cash} pesos, heat in {hotPort ?? "no Spanish port"}. {detail}",
                    design, 0, true));

            var c = WorldCareer();
            var mission = c.Settlements.First(s => s.Kind == SettlementKind.Mission);
            VisitMinor(c, mission);
            c.Company.Chest = cash;
            c.Company.Fortune = 0;
            c.State.Standing[crown] = standing;
            foreach (var port in c.ActivePorts.Where(p => c.RulerOf(p) == crown))
                c.State.Ports[port].Heat = port == hotPort ? 25 : 0;
            Check("letter", c.CannotAbbotIntercede(crown) is null, letter, "The immediate letter is local.");
            Check("eligible", c.CannotDispatchAmnestyPriest(crown) is null, voyage, "Attempt the voyage separately.");
            var paid = c.DispatchAmnestyPriest(crown).Done;
            var ships = c.State.Vessels.Where(v => v.Dispatch is { Purpose: Consignment.Amnesty, Recipient: crown }).ToArray();
            Check("order", new { paid, balance = c.Purse, ships = ships.Length },
                new { paid = voyage, balance = voyage ? 780 : cash, ships = voyage ? 1 : 0 }, "Charge once at dispatch.");
            if (!voyage) continue;

            var vessel = ships.Single();
            Require(c.LeaveSettlement());
            var restored = Career.Load(GameData.Rules, c.Save(), "amnesty-retry");
            VisitMinor(restored, restored.Settlements.Single(site => site.Mark == mission.Mark));
            Check("duplicate", !restored.DispatchAmnestyPriest(crown).Done && restored.Purse == 780 &&
                restored.State.Vessels.Count(v => v.Dispatch?.Purpose == Consignment.Amnesty) == 1,
                true, "Return after saving with a priest already dispatched.");
            var lost = Career.Load(GameData.Rules, c.Save(), "amnesty-loss");
            var priest = lost.State.Vessels.Single(v => v.Id == vessel.Id);
            if (priest.Lying) lost.Pass(priest.SailsOn - lost.Day + .4);
            if (priest.Lying) throw new InvalidOperationException("The priest never set sail.");
            // The initial -1 can fade to neutral before departure. Establish a
            // fresh grievance immediately before loss, with no intervening days.
            lost.State.Standing[crown] = -45;
            lost.State.Ports["santiago"].Heat = 25;
            lost.Lose(priest, byPlayer: true);
            Check("loss", lost.State.Standing[crown] < 0 && lost.State.Ports["santiago"].Heat == 25,
                true, "With standing reset to -45 and Santiago heat to 25 just before loss, neither is cleared.");
            ArriveDispatch(c, vessel);
            Check("arrival", c.State.Standing[crown] >= 0 && c.State.Ports["veracruz"].Heat == 0 &&
                c.State.Ports["santiago"].Heat == 0, true, "Advance the same ship past the final waypoint and tick the simulation.");
        }
    }
}
