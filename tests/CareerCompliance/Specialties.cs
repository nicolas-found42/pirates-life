using OnTheAccount.Sim;

namespace CareerCompliance;

internal static partial class Probe
{
    private static IEnumerable<Observation> Specialties()
    {
        var untrained = Start(specialty: Specialty.None);
        var navigation = Start(specialty: Specialty.Navigation);
        yield return new("CAR-008.career.navigation-effect", null,
            new object[] { Math.Round(navigation.FlagshipModifiers.Sailing / untrained.FlagshipModifiers.Sailing, 2),
                navigation.Plot("barbados").Days < untrained.Plot("barbados").Days },
            "Compared identical flagship effects and the passage plotted from Tortuga to Barbados, using the actual route planner before the captain hires any officer.",
            new object[] { 1.12, true });

        var gunnery = Start();
        yield return new("CAR-009.career.gunnery-effect", null,
            new[] { Math.Round(gunnery.FlagshipModifiers.Aiming / untrained.FlagshipModifiers.Aiming, 2),
                Math.Round(gunnery.FlagshipModifiers.Reloading / untrained.FlagshipModifiers.Reloading, 2) },
            "Actual flagship aim and reload factors for matched Gunnery and untrained 1690 profiles, with equal fittings and difficulty.",
            new[] { 1.2, 1.18 });

        var medicine = Start(specialty: Specialty.Medicine);
        medicine.State.Wound = 6;
        untrained.State.Wound = 6;
        var medicineBefore = medicine.WoundDays;
        var neutralBefore = untrained.WoundDays;
        medicine.Pass(3);
        untrained.Pass(3);
        var withMedicine = Reopen(medicine);
        yield return new("CAR-010.career.recovery-and-deadline", null,
            new object[] { Math.Round(withMedicine.WoundRecoveryRate, 2), medicineBefore, neutralBefore,
                withMedicine.WoundDays, untrained.WoundDays, withMedicine.World.DayLimit == untrained.World.DayLimit },
            "Matched injuries tracked through three simulated days and saved. Medicine changes the recovery rate, while their career deadline stays equal.",
            new object[] { 1.33, 5, 6, 2, 3, true });

        var charm = Start(specialty: Specialty.Charm);
        yield return new("CAR-011.career.recruiting-and-buying", null,
            new object[] { Math.Round(charm.RecruitingAppeal / untrained.RecruitingAppeal, 1),
                charm.BuyPrice("tortuga", Good.Sugar) < untrained.BuyPrice("tortuga", Good.Sugar) },
            "Compare recruiting appeal and a real port buy quote for matched Charm and untrained profiles.",
            new object[] { 1.2, true });

        var age = Start();
        var initialAge = age.Age;
        age.World.Skip(new DateOnly(1691, 1, 1).DayNumber - age.Date.DayNumber);
        age.State.Calendar = (long)age.Day;
        age.State.Moved = age.Day;
        age = Reopen(age);
        yield return new("CAR-012.career.age-at-new-year", new[] { 18, 18 }, new[] { initialAge, age.Age },
            "Age at March embarkation and the following Jan 1 after a save/reopen. At that elapsed time the PC elapsed-whole-year formula remains 18.",
            new[] { 20, 21 });

        var cunning = Start(specialty: Specialty.Cunning);
        foreach (var c in new[] { untrained, cunning })
        {
            Done(c.LeavePort());
            c.State.Standing[Nation.England] = -60;
            var harbour = c.Rules.Chart.Map.Harbours["barbados"];
            c.Stand(harbour.Anchorage(), harbour.Seaward);
        }
        var ordinary = untrained.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None);
        var clever = cunning.PlanCover(ShoreCover.Merchant, ShoreWatch.Daylight, ShoreBribe.None);
        if (ordinary is null || clever is null) throw new InvalidOperationException("Failed to reach the matched cover approaches.");
        yield return new("CAR-007.career.cover-exposure", null, Math.Round(ordinary.Exposure - clever.Exposure, 2),
            "Sail to a closed English port at −60 standing, then ask the real cover planner for each captain's daylight merchant approach before paying or entering.",
            .08);
    }
}
