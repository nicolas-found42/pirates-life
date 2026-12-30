namespace OnTheAccount.Sim;

/// <summary>What the crew eats, hopes for and does about it.</summary>
public sealed partial class Career
{
    /// <summary>Everyone who sails with you, prize crews included.</summary>
    public double Men => Player.Crew + State.Prizes.Sum(PrizeCrew);

    // Independent captains feed their own crews, but those hands are still owed their shares.
    private double AllHands => Men + State.Cruises.Sum(c => PrizeCrew(c.Prize)) + State.Hideout.Guards.Sum(PrizeCrew);

    public const double TonsPerReserve = .5;

    /// <summary>Places still free aboard the flagship, including spare space in her hold.</summary>
    public int Berths
    {
        get
        {
            var remaining = CarryingCrewLimit(Player.Kind, State.Fittings) - Player.Crew;
            var space = Math.Max(0, BerthLimit - Player.Crew) + Room / TonsPerReserve;
            return Math.Max(0, (int)Math.Floor(Math.Min(remaining, space) + 1e-9));
        }
    }

    public double ReserveCrew => Math.Max(0, Player.Crew - BerthLimit);

    private static double ReserveSpace(double crew, int rating) => Math.Max(0, crew - rating) * TonsPerReserve;

    /// <summary>Fighting berths and reserve places if there is room for them. Reserves may take up to half the hold.</summary>
    public int CarryingCrewLimit(string kind, List<Fitting> fittings) =>
        Capacity(kind, fittings) + (int)Math.Floor(Rules.Ships[kind].Hold / (2 * TonsPerReserve));

    public double PrizeFightingCrew(Prize prize) => Math.Min(PrizeCrew(prize), Capacity(prize.Kind, prize.Fittings));

    public double PrizeReserveCrew(Prize prize) => Math.Max(0, PrizeCrew(prize) - Capacity(prize.Kind, prize.Fittings));

    private double PrizeHold(Prize prize) => Rules.Ships[prize.Kind].Hold -
        ReserveSpace(PrizeCrew(prize), Capacity(prize.Kind, prize.Fittings));

    public double Hold => Flagship.Hold - ReserveSpace(Player.Crew, BerthLimit) + State.Prizes.Sum(PrizeHold);
    public double Laden => Company.Cargo.Values.Sum();
    public double Room => Math.Max(0, Hold - Laden);

    public double MonthsOut => (Day - Company.Began) / 30.4;

    public const double LowFoodMonths = 1.5;

    public double MonthlyRations => Men / Rules.Data.Crew.MenPerTon;
    public double MonthlySpoilageSaved => MonthlyRations * (Aboard(Job.Cooper)?.Skill ?? 0) * OfficerRules.CooperSavingPerSkill;
    public bool DesertionWarning => Company.Morale < Rules.Data.Crew.DesertBelow && Player.Crew > Flagship.MinCrew;
    public bool LowFoodWarning => MonthsOfFood + 1e-9 < LowFoodMonths;
    public bool FoodUnderOneMonth => MonthsOfFood + 1e-9 < 1;
    public int MoraleTrend => MoraleTarget - Company.Morale > 4 ? 1 : MoraleTarget - Company.Morale < -4 ? -1 : 0;

    /// <summary>Formats a morale score (0–100) without rounding across a mood or warning threshold.</summary>
    public string FormatMorale(double value)
    {
        double[] lines = [10, 25, 45, 75, Rules.Data.Crew.MutinyBelow, Rules.Data.Crew.DesertBelow];
        return FormatThresholdSafe(value, lines, 0);
    }

    /// <summary>Months of provisions formatted so a low-food warning never displays as at or above the 1.5-month threshold.</summary>
    public string FoodMonthsText => FormatFoodMonths(MonthsOfFood, LowFoodWarning);

    /// <summary>Days of provisions formatted conservatively so a low-food warning never rounds past the 1.5-month cutoff.</summary>
    public string FoodDaysText => FormatFoodDays(MonthsOfFood * 30.4);

    /// <summary>Morale gauge text shared by the Crew ledger.</summary>
    public string MoraleSummary(bool figures)
    {
        var trendText = MoraleTrend > 0 ? ", and rising ▲" : MoraleTrend < 0 ? ", and falling ▼" : ", and steady";
        return $"{Mood}{trendText}{(figures ? $" ({FormatMorale(Company.Morale)}, heading for {FormatMorale(MoraleTarget)})" : "")}";
    }

    /// <summary>Provisions line shared by the Crew ledger.</summary>
    public string ProvisionsSummary()
    {
        var months = FoodMonthsText;
        var unit = months == "1" ? "month" : "months";
        var draw = EatenAMonth.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        var weight = draw == "1" ? "ton" : "tons";
        return $"{Men:0} men draw {draw} {weight} a month from the stores. There is enough for {months} {unit}{(LowFoodWarning ? $" (low — below {LowFoodMonths:0.#} months)" : "")}.";
    }

    /// <summary>Departure low-food warning line for the Port sheet, or null when stores meet the 1.5-month threshold.</summary>
    public string? PortLowFoodWarning => !LowFoodWarning ? null
        : $"There is food for only {FoodDaysText} {(FoodDaysText == "1" ? "day" : "days")} (below {LowFoodMonths:0.#} months).";

    /// <summary>Food readout shared by the sailing HUD using the same <see cref="LowFoodWarning"/> threshold as port and papers.</summary>
    public string HudFoodSummary()
    {
        var duration = FoodUnderOneMonth
            ? $"{FoodDaysText} {(FoodDaysText == "1" ? "day" : "days")}"
            : $"{FoodMonthsText} {(FoodMonthsText == "1" ? "month" : "months")}";
        return $"Food for {duration}{(LowFoodWarning ? "  ·  low!" : "")}";
    }

    /// <summary>Crew and mood readout shared by the sailing HUD.</summary>
    public string HudCrewSummary(bool figures)
    {
        var line = $"{Men:0} men, {Mood.ToString().ToLowerInvariant()}{(figures ? $" ({FormatMorale(Company.Morale)} → {FormatMorale(MoraleTarget)})" : "")}";
        if (ReserveCrew > 0) line += $"\n{Player.FightingCrew:0} on deck, {ReserveCrew:0} in reserve";
        return line;
    }

    private static string FormatThresholdSafe(double value, double[] lines, int baseDecimals)
    {
        var upper = double.PositiveInfinity;
        var lower = double.NegativeInfinity;
        foreach (var line in lines)
        {
            if (value < line && line < upper) upper = line;
            if (value >= line && line > lower) lower = line;
        }

        for (var decimals = baseDecimals; decimals <= 2; decimals++)
        {
            var rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
            if (rounded == 0) rounded = 0;
            if (rounded < lower || rounded >= upper) continue;
            return decimals switch
            {
                0 => rounded.ToString("0", System.Globalization.CultureInfo.InvariantCulture),
                1 => rounded.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture),
                _ => rounded.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            };
        }

        return double.IsFinite(upper)
            ? $"<{upper.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}"
            : $">{lower.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}";
    }

    private static string FormatFoodMonths(double months, bool lowFood)
    {
        if (!lowFood)
        {
            var normal = Math.Round(months, 1, MidpointRounding.AwayFromZero);
            if (normal == 0) normal = 0;
            return normal.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        }

        if (months <= 1e-9) return "0";
        for (var decimals = 1; decimals <= 2; decimals++)
        {
            var rounded = Math.Round(months, decimals, MidpointRounding.AwayFromZero);
            if (rounded == 0) continue;
            if (rounded < LowFoodMonths)
                return rounded.ToString(decimals == 1 ? "0.#" : "0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        return months < 0.01 ? "<0.01" : $"<{LowFoodMonths.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}";
    }

    private static string FormatFoodDays(double days)
    {
        if (days <= 1e-9) return "0";
        if (days + 1e-9 < 1) return "<1";
        return Math.Floor(days + 1e-9).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
    }

    public string? HungerStatus => Company.Hungry <= 0 ? null
        : Company.Hungry > 30
            ? $"Starvation · {Company.Hungry:0} hungry days. Losing hands each unfed day (minimum crew {Flagship.MinCrew} protected). A fed day eases hunger by 1; a day ashore eases it by 3."
            : $"Hunger · {Company.Hungry:0} of 30 hungry days before daily losses begin (minimum crew {Flagship.MinCrew} protected). A fed day eases hunger by 1; a day ashore eases it by 3.";

    public string SpecialistEffect(Officer officer) => officer.Job switch
    {
        Job.Carpenter => $"+{OfficerRules.HullPatchPerSkill * officer.Skill * 100:0.#} hull points per day at sea, up to 90%. Flagship only, outside battle.",
        Job.Sailmaker => $"+{OfficerRules.SailPatchPerSkill * officer.Skill * 100:0.#} sail points per day at sea, up to 90%. Flagship only, outside battle.",
        Job.Cooper => $"{OfficerRules.CooperSavingPerSkill * officer.Skill:P0} monthly ration savings from packing the stores.",
        Job.Quartermaster => $"+{4 + 2 * officer.Skill} to the crew's target morale. No separate reduction if sailors already decide to desert.",
        Job.Navigator => $"+{FittingRules.Navigator * officer.Skill:P1} flagship sailing speed and storm warnings up to {1 + officer.Skill * 0.25:0.##}× lookout range. Flagship only.",
        Job.MasterGunner => $"+{FittingRules.Gunner * officer.Skill:P0} gunnery reloading speed aboard the flagship.",
        Job.Boatswain => $"+{FittingRules.Boarding * officer.Skill:P0} boarding strength and +{FittingRules.Boatswain * officer.Skill:P0} sail work aboard the flagship.",
        Job.Cook => $"+{OfficerRules.CookMoralePerSkill * officer.Skill:0} target morale while the flagship is fed at sea (lost when provisions run out).",
        Job.Surgeon => $"{1 - 1 / (1 + FittingRules.Surgeon * officer.Skill):P0} fewer casualties and 1.5× faster wound recovery aboard the flagship.",
        _ => "",
    };

    /// <summary>Monthly draw on shared stores, including spoilage prevented by a cooper.</summary>
    public double EatenAMonth => MonthlyRations *
        (1 - (Aboard(Job.Cooper)?.Skill ?? 0) * OfficerRules.CooperSavingPerSkill);
    public double MonthsOfFood => Company.Cargo[Good.Provisions] / Math.Max(0.01, EatenAMonth);

    /// <summary>Pesos each man has coming so far, and what he thinks he should have.</summary>
    public double EachHas => UndividedGold / Math.Max(1, Company.Shares);
    public double EachExpects => ExpectedAfter(MonthsOut);
    public double ExpectedAfter(double months) => Rules.Data.Crew.Expects * Math.Pow(Math.Max(0, months), Rules.Data.Crew.Rising);

    public Mood Mood => Company.Morale switch { < 10 => Mood.Mutinous, < 25 => Mood.Unhappy, < 45 => Mood.Restless, < 75 => Mood.Content, _ => Mood.Eager };

    /// <summary>Everything that pulls morale up or down, biggest first.</summary>
    public IReadOnlyList<(double Points, string Why)> MoraleCauses
    {
        get
        {
            var crew = Rules.Data.Crew;
            var (has, expects) = (EachHas, EachExpects);
            var gold = Math.Clamp((has - expects) / Math.Max(expects, 60), -1, 1) * crew.GoldSwing;
            List<(double, string)> causes =
            [
                (gold, gold >= 0 ? $"Each man has {has:0} pesos coming and hoped for {expects:0}" : $"Each man has only {has:0} pesos coming and expects {expects:0}"),
                (Company.Pride, "They are proud of their victories"),
                (-Company.Grief, "They mourn lost shipmates"),
                (-Math.Min(crew.MostHunger, Company.Hungry * crew.Hunger), "They are hungry"),
            ];
            var instrument = Tier(Gear.Instrument);
            if (instrument > 0 && gold < 0)
                causes.Add((-gold * instrument * 0.15, instrument == 1
                    ? "The fiddle keeps spirits up between prizes"
                    : "The concertina keeps spirits up between prizes"));
            if (Aboard(Job.Quartermaster) is { } officer)
                causes.Add((4 + 2 * officer.Skill, $"{officer.Name} keeps an honest tally of the shares"));
            if (AtSea && Aboard(Job.Cook) is { } cook && Company.Hungry == 0 && Company.Cargo[Good.Provisions] > 0)
                causes.Add((cook.Skill * OfficerRules.CookMoralePerSkill, $"{cook.Name} gives the crew a good meal"));
            return [.. causes.Where(c => Math.Abs(c.Item1) >= 0.5).OrderByDescending(c => Math.Abs(c.Item1))];
        }
    }

    /// <summary>Where morale is heading.</summary>
    public double MoraleTarget => Math.Clamp(Rules.Data.Crew.Content + MoraleCauses.Sum(c => c.Points), 0, 100);

    private void TendCrew()
    {
        var crew = Rules.Data.Crew;
        var needed = EatenAMonth / 30.4;
        var eaten = Math.Min(needed, Company.Cargo[Good.Provisions]);
        Company.Cargo[Good.Provisions] -= eaten;
        Gone(Good.Provisions, eaten);
        if (State.InPort is not null || VisitingHideout || VisitingSettlement is not null) Company.Hungry = Math.Max(0, Company.Hungry - 3); // they eat ashore
        else if (eaten < needed * 0.99)
        {
            if (Company.Hungry == 0) Note(LogKind.Crew, "The provisions are gone. The men are going hungry.");
            Company.Hungry++;
            if (Company.Hungry > 30 && Player.Crew > Flagship.MinCrew)
            {
                var dead = Math.Min(Player.Crew - Flagship.MinCrew, Math.Ceiling(Player.Crew * crew.StarveShare));
                Player.Fit(crew: Player.Crew - dead);
                if ((int)Company.Hungry % 10 == 1) Note(LogKind.Crew, "Men are dying of hunger.");
                Mourn(dead);
            }
        }
        else Company.Hungry = Math.Max(0, Company.Hungry - 1);

        Company.Repute += (1 - Company.Repute) / 700; // stories fade in a couple of years
        Company.Pride *= Math.Exp(-1 / crew.FadeDays);
        Company.Grief *= Math.Exp(-1 / crew.FadeDays);
        var ease = 1 - Math.Exp(-2 / crew.SettleDays);
        Company.Morale = Math.Clamp(Company.Morale + (MoraleTarget - Company.Morale) * ease, 0, 100);
        SetSpirits();
        TellMood();
        if (Company.Morale < crew.MutinyBelow && AtSea && World.Engagement is null) Scene = Mutiny();
    }

    /// <summary>Crew morale runs from 0 to 100 and a ship's from 1 to 4, as in 2004. A content crew fights at its best.</summary>
    private void SetSpirits()
    {
        Player.Morale = Math.Clamp(1 + 3 * (Company.Morale - 10) / 50, 1, 4);
        Player.AimedShare = 1;
    }

    /// <summary>Says when the mood of the crew changes, and why. A little past the line, so it doesn't flicker.</summary>
    private void TellMood()
    {
        var mood = Mood;
        if (mood == Company.Told) return;
        double[] lines = [10, 25, 45, 75];
        if (lines.Any(l => Math.Abs(Company.Morale - l) < 1.5)) return;
        var worse = mood < Company.Told;
        Company.Told = mood;
        var why = MoraleCauses.FirstOrDefault(c => worse ? c.Points < 0 : c.Points > 0).Why;
        Note(LogKind.Crew, $"Crew: {(worse ? "worse" : "better")}, now {mood.ToString().ToLowerInvariant()}.{(why is null ? "" : $" {why}.")}", $"morale {FormatMorale(Company.Morale)}, heading for {FormatMorale(MoraleTarget)}");
    }

    private void Cheer(double points) => Company.Pride = Math.Min(Rules.Data.Crew.MostVictory, Company.Pride + points);

    /// <summary>Men killed. Their shares still have to be paid, and the rest feel it at once and for a good while after.</summary>
    private void Mourn(double men)
    {
        if (men <= 0) return;
        OfficersInDanger(Math.Min(1, men / Math.Max(1, men + Player.Crew)));
        var hurt = Rules.Data.Crew.LostCrew * men / Math.Max(10, Company.Shares);
        Company.Grief = Math.Min(Rules.Data.Crew.MostLoss, Company.Grief + hurt);
        Company.Morale = Math.Max(0, Company.Morale - hurt * 0.25);
    }

    internal void LoseMen(double men, string how)
    {
        if (men <= 0) return;
        Player.Fit(crew: Math.Max(1, Player.Crew - men));
        Mourn(men);
        Note(LogKind.Crew, $"You lost {men:0} men {how}. {Player.Crew:0} are left.");
    }

    // Headcounts also change when men board, volunteer or take over a prize mid-fight.
    // Only hits belong here. Settle once per ship so loyalty doesn't depend on the number of balls.
    private double flagshipGunDeaths;
    private readonly Dictionary<Prize, double> prizeGunDeaths = [];

    private void RecordGunfire(WorldEvent.BallHit hit)
    {
        if (hit.Ship == Player) flagshipGunDeaths += hit.Killed;
        else if ((PrizeOf(hit.Ship) ?? AwayPrize(hit.Ship)) is { } prize)
            prizeGunDeaths[prize] = prizeGunDeaths.GetValueOrDefault(prize) + hit.Killed;
    }

    private void MournGunfire(Prize prize, double dead)
    {
        Mourn(dead);
        Note(LogKind.Crew, $"The {prize.Name} lost {dead:0} {(dead == 1 ? "man" : "men")} to gunfire.");
    }

    /// <summary>Counts men lost to gunfire during a fight, once it is over.</summary>
    private void CountTheDead()
    {
        if (flagshipGunDeaths > 0)
        {
            Mourn(flagshipGunDeaths);
            Note(LogKind.Crew, $"Her guns cost you {flagshipGunDeaths:0} {(flagshipGunDeaths == 1 ? "man" : "men")}. {Player.Crew:0} are left.");
            flagshipGunDeaths = 0;
        }
        foreach (var (prize, dead) in prizeGunDeaths) MournGunfire(prize, dead);
        prizeGunDeaths.Clear();
    }

    private void CountShares() => Company.Shares = Math.Max(Company.Shares, AllHands);

    private void NewVoyage(double morale)
    {
        (Company.Began, Company.Morale, Company.Pride, Company.Grief, Company.Hungry) = (Day, morale, 0, 0, 0);
        Company.Shares = AllHands;
        Company.Told = Mood;
        SetSpirits();
    }

    private Decision Mutiny()
    {
        var why = MoraleCauses.FirstOrDefault(c => c.Points < 0).Why ?? "They have had enough";
        var face = Math.Clamp(0.25 + 0.03 * Company.Pride, 0.1, 0.7);
        var pay = Math.Round(Company.Chest * 0.6);
        var leader = State.Officers.Where(o => IsAboard(o) && HasOfficerWarning(o)).MinBy(o => o.Loyalty);
        var theft = leader is null ? null : State.Prizes.Where(p => p.Captain is null).MaxBy(p => Rules.Ships[p.Kind].Price);
        var threat = leader is null ? "" : $" {leader.Name} leads them." + (theft is null
            ? " No uncommanded prize lies ready for them, so they threaten to leave in boats."
            : $" They mean to sail away in the {theft.Name}.");
        var canPay = pay >= Men * 5 && pay <= Company.Chest;

        void Settled(double morale, string text)
        {
            Company.Morale = morale;
            Company.Told = Mood;
            SetSpirits();
            Note(LogKind.Crew, text);
        }

        void Leave(string how)
        {
            var gone = Math.Floor(Math.Min(Player.Crew * 0.5, Player.Crew - Flagship.MinCrew));
            var took = Math.Round(Company.Chest * 0.5);
            Player.Fit(crew: Player.Crew - Math.Max(0, gone));
            Company.Chest -= took;
            if (theft is not null)
            {
                Stow(theft);
                State.Prizes.Remove(theft);
                TrimCargo();
            }
            if (leader is not null) LoseOfficer(leader, "left with the mutineers");
            Settled(38, $"{how} {Math.Max(0, gone):0} men took {(theft is null ? "the boats" : $"the {theft.Name}")} and {took:0} pesos.");
        }

        var halfChest = Math.Round(Company.Chest * 0.5);
        var who = leader is null ? "up to half the flagship hands" : $"{leader.Name} and up to half the flagship hands";
        var leaveRisk = theft is null
            ? $"{who} take the boats and half the chest ({halfChest:N0} pesos)."
            : $"{who} take the {theft.Name} and half the chest ({halfChest:N0} pesos).";

        return new Decision("The crew comes aft", new SceneStep("Mutiny", $"They are all on deck, and they are armed. {why}.{threat} Somebody has to say something.",
        [
            new("pay", $"Pay them {pay:0} pesos now", "60% of the chest, shared out on the spot. Keeps your ships and officers.", Closed: !canPay ? $"There isn't enough in the chest to stop a mutiny (60% of the chest must cover at least {Math.Ceiling(Men * 5):N0} pesos, 5 per hand)." : null),
            new("face", "Face them down", $"If it fails, {leaveRisk}", face, "Better after victories."),
            new("go", "Let them go", char.ToUpperInvariant(leaveRisk[0]) + leaveRisk[1..]),
        ]), choice => (null, choice switch
        {
            "pay" => () =>
            {
                Company.Chest -= pay;
                if (leader is not null) ChangeLoyalty(leader, Math.Max(0, Rules.Data.Officers.ReassuredAt - leader.Loyalty));
                Settled(45, $"You shared out {pay:0} pesos on the capstan head, and the crew went back to work.");
            },
            "face" when luck.Chance(face) => () => Settled(32, "You faced them down. Nobody wanted to be the first, and they went back to work."),
            "face" => () => Leave("They laughed at you."),
            _ => () => Leave("You let them go."),
        }));
    }
}
