using OnTheAccount.Sim;

internal sealed partial class Probe
{
    private void PursuitChecks()
    {
        var temperaments = Load<Dictionary<string, Temperament>>(dataDirectory, "temperaments.json");
        var boarding = Load<BoardingData>(dataDirectory, "boardings.json").Tuning;
        var chart = new Chart(Load<MapData>(dataDirectory, "map.json"));
        var rules = new CareerRules(careerData, tuning, weather, ships, temperaments, boarding, chart);
        CheckNamedPursuits(rules);
        var hullOnly = ForceDamage("hull") with { FlightError = 0 };
        CheckRescue(new CareerRules(careerData, tuning with { Gunnery = hullOnly }, weather, ships, temperaments, boarding, chart));
        CheckPractice(temperaments, boarding);
    }

    private void CheckNamedPursuits(CareerRules rules)
    {
        var starts = Enumerable.Range(1, 12).Select(seed => new Career(rules, (ulong)seed)).ToArray();
        var opening = starts.SelectMany(career => career.State.Rivals.Select(rival =>
            (Rival: rival, Vessel: career.RivalShip(rival) ?? throw new InvalidOperationException("Rival missing her first hull")))).ToArray();
        Require(opening.Length >= 100, "Too few rival opening hulls");
        var fullGuns = opening.All(pair => pair.Vessel.Guns == ships[pair.Vessel.Kind].Guns);
        Observe("NAV-108", "first-bearer-full-battery", null, fullGuns,
            $"Twelve new careers produce {opening.Length} first bearers. Verify their actual fitted guns against hull capacity; first-bearer guns are computed by different hull and nation distributions in the original.",
            true);
        var shares = opening.Select(pair => pair.Vessel.Crew / ships[pair.Vessel.Kind].Crew).ToArray();
        Observe("NAV-108", "first-bearer-light-complement", false,
            shares.Min() < .70 && shares.All(share => share is >= .59 and <= .83),
            "NAV-108 original rival crew occupies the upper quarter of rated capacity. OTA compares actual first-bearer crew in twelve seeded careers.",
            true);
        Observe("NAV-109", "rich-rivals-initial-gold-aboard", false,
            opening.Any(pair => pair.Rival.Fortune >= 100) && opening.All(pair => pair.Vessel.Gold == 0),
            "NAV-109 original floor(fortune/10) ensures positive shipboard cash for a wealthy rival. Opens fresh OTA careers before voyages, observing treasury and vessel cash separately.",
            true);

        var pay = new Career(rules, 23);
        Require(pay.OpenAccount().Done, "Paymaster fixture failed to open the account");
        CallPort(pay, "petitGoave");
        Require(pay.Pursue(Subscriber.Paymaster, "witness").Done && pay.Pursue(Subscriber.Paymaster, "proof").Done,
            "Paymaster fixture could not establish its leads");
        var port = pay.AccountDestination(Subscriber.Paymaster) ?? throw new InvalidOperationException("Paymaster route missing");
        CallPort(pay, port);
        foreach (var hull in pay.State.Vessels.Where(v => v.From == port && v.Lying && v.Trade == Trade.Warship))
            hull.Dispatch = new Dispatch(port, Consignment.Supplies, null);
        Require(pay.Pursue(Subscriber.Paymaster, "dispatch").Done, "Paymaster did not sail");
        var vessel = pay.PayShip ?? throw new InvalidOperationException("Paymaster vessel missing");
        Observe("NAV-111", "chartered-paymaster", null,
            new { vessel.Kind, vessel.Gold, vessel.Guns, vessel.Crew },
            "Follows the public account leads and dispatch while local warships already have consignments. Evaluates the live French charter, without equating named characters across the two stories.",
            new { Kind = "sloop_of_war", Gold = 0d, Guns = 16, Crew = 65d });
    }

    private void CheckRescue(CareerRules rules)
    {
        var career = new Career(rules, 29);
        career.State.Peace = double.MaxValue;
        var contact = careerData.Partners.Single(profile => profile.Id == "reid");
        CallPort(career, contact.Port);
        career.State.Ports[contact.Port].Visits = 2;
        career.Company.Fortune = 6500;
        Choose("meet");
        Choose(contact.Preference == Confidence.Kept ? "private" : "public");
        Choose("gift");
        CallPort(career, contact.Correspondent);
        career.Company.Cargo[contact.FavourGood] = contact.FavourTons;
        Choose("favour");
        CallPort(career, contact.Port);
        if (career.PartnerChoices(contact).Any(choice => choice is { Key: "invitation", Closed: null })) Choose("invitation");
        Choose("court");
        Require(career.TriggerKidnapping(contact).Done, "Kidnapping did not trigger");
        var vessel = career.MendozaVessel ?? throw new InvalidOperationException("Mendoza did not spawn");
        Observe("NAV-110", "mendoza-gold", 2000d, vessel.Gold,
            "NAV-110 PC kidnapper loads 2,000 gold. OTA uses the actual courtship and kidnapping actions and inspects the spawned vessel before departure.", 2400d, unit: "pesos");
        Observe("NAV-110", "mendoza-interception-loadout", null,
            $"{vessel.Nation}/{vessel.Kind}/{vessel.Temper}/{vessel.Crew}/{vessel.Guns}",
            "Freshly spawned La Venganza, measured before NPC damage or capture. Original generator rolls armament instead of sharing this exact loadout.",
            "Spain/fast_galleon/hunter/136/24");

        Require(career.LeavePort().Done, "Rescue fixture could not leave port");
        career.Stand(vessel.Position + new Vec2(-95, 0), 0);
        career.Step(new Command.HoldWind(0, 0), new Command.CutClock(true), new Command.SetHour(.2));
        var enemy = career.World.Find(vessel.Ship) ?? throw new InvalidOperationException("Mendoza did not appear at sea");
        var playerAt = career.Player.Position;
        var enemyAt = playerAt + new Vec2(95, 0);
        enemy.MoveTo(enemyAt, 0, 0);
        enemy.Fit(hull: .005);
        career.Player.MoveTo(playerAt, 0, 0);
        career.Player.Fit(guns: 2);
        career.Player.Effects = career.Player.Effects with { Aiming = 1_000 };
        var chest = career.Company.Chest;
        career.Step(new Command.Engage(enemy.Id, false));
        career.Step(new Command.Fire(enemy.Id));
        var fired = career.World.Events.OfType<WorldEvent.CannonDischarged>().Any(fire => fire.By == career.Player);
        for (var tick = 0; tick < 180 && enemy.Fate != Fate.Sunk; tick++)
        {
            career.Player.MoveTo(playerAt, 0, 0);
            enemy.MoveTo(enemyAt, 0, 0);
            career.Step();
        }
        Observe("NAV-125", "lethal-gunfire-sinks-mendoza", false, fired && enemy.Fate == Fate.Sunk,
            "NAV-125 PC gunfire caps story target damage at 99. OTA fires a real round at the weakened named hull, selecting the hull damage branch and removing flight jitter.",
            true);
        Observe("NAV-125", "rescue-after-ship-loss", null,
            career.WasPartnerRescued(contact) && career.ActiveKidnapping is null
                && Math.Abs(career.Company.Chest - chest - 1_500) < .001
                && career.Ceremonies.Any(record => record.Kind == CeremonyKind.Rescue && record.Lines.Any(line => line.Contains("drifting spar"))),
            "One actual lethal, player-fired round opens the spar rescue and credits exactly 1,500 pesos.", true);

        void Choose(string choice) => Require(career.ChoosePartner(contact, choice).Done, $"Courtship step {choice} failed");
    }

    private void CheckPractice(Dictionary<string, Temperament> temperaments, BoardingTuning boarding)
    {
        Duel Launch(ulong seed) => new(tuning, ships["sloop"], ships["merchantman"], temperaments["proud"], boarding, seed);
        var starts = Enumerable.Range(1, 48).Select(seed => Launch((ulong)seed)).ToArray();
        var positions = starts.Select(duel => duel.Hers.Position - duel.Mine.Position).ToArray();
        Observe("NAV-117", "seeded-duel-starts", null,
            positions.All(gap => gap.Length is >= 158 and <= 222)
                && positions.Select(gap => Math.Floor(gap.Bearing / 30)).Distinct().Count() >= 10
                && starts.All(duel => duel.World.Tuning.Wind.GustBoost == 0 && duel.World.Engagement is not null),
            "Exercise the actual Duel constructor used by the prototype. Measure 48 seeds after its two setup ticks, allowing 2 m drift, and check that bearings vary. Original retail access is unverified.",
            true);
        var replay = Launch(1);
        Observe("NAV-117", "same-seed-opening", null,
            replay.Mine.Position == starts[0].Mine.Position && replay.Hers.Position == starts[0].Hers.Position
                && replay.Mine.Speed == starts[0].Mine.Speed && replay.Hers.Speed == starts[0].Hers.Speed,
            "Reconstruct the actual practice simulation under the same seed; compares ship states only and does not claim a retail replay control.", true);

        var duel = Launch(7);
        duel.Mine.Fit(crew: 30);
        duel.Hers.Fit(crew: 30);
        (duel.Mine.Morale, duel.Hers.Morale) = (4, 4);
        duel.Mine.MoveTo(default, 0, 0);
        duel.Hers.MoveTo(new(1, 0), 0, 0);
        duel.Step(new Command.HoldWind(90, 0));
        var choices = duel.Boarding?.Now?.Choices.Count ?? 0;
        var interactive = choices is > 0 and <= 4 && duel.Report is null;
        var elapsed = duel.Seconds;
        duel.Step();
        var held = Math.Abs(duel.Seconds - elapsed) < .0001;
        if (duel.Boarding is { } deck)
            for (var turn = 0; turn < 30 && duel.Report is null && deck.Now is { } now; turn++)
                duel.Choose(now.Choices.First(choice => choice.Chance > 0).Key);
        Observe("NAV-118", "tie-opens-interactive-deck", false, interactive && held && duel.Report is not null,
            "NAV-118 original simulator settles equal crew×morale immediately as capture. Equal crews in the real Duel collide, pause time while choices are open, and reach a report through deck decisions.",
            true);
    }

    private static void CallPort(Career career, string port)
    {
        if (career.State.InPort == port) return;
        if (career.State.InPort is not null) Require(career.LeavePort().Done, "Could not leave port");
        career.Player.MoveTo(career.Rules.Chart.Places[port], 0, 0);
        Require(career.EnterPort().Done, $"Could not enter {port}");
    }
}
