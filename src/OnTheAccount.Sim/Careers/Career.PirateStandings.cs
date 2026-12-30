namespace OnTheAccount.Sim;

/// <summary>Live ranking row in the Top Ten Pirates standings (player + 9 competing captains).</summary>
public sealed record PirateStanding(
    int Rank,
    string Name,
    string Ship,
    bool IsPlayer,
    string? RivalId,
    double Notoriety,
    double Gold,
    int Prizes,
    int CitiesSacked,
    int RanksHeld,
    int TreasuresFound,
    int Romances,
    RivalStatus? Status,
    bool Defeated)
{
    public double? CareerPlunder { get; init; }
    public int Showmanship { get; init; }
}

/// <summary>One of the nine named historical rival slots tracked in the pirate-defeat progress log.</summary>
public sealed record RivalProgressSlot(
    int Slot,
    string Id,
    string Name,
    string Ship,
    int ArrivesYear,
    string HistoricalEra,
    bool Defeated,
    string StatusText,
    int? TopTenRank)
{
    public bool StillReachable { get; init; }
    public bool EarnedFameCredit { get; init; }
}

/// <summary>
/// Stage 14 pirate competition: Live Top Ten pirate standings (RIVAL-01), full classic nine historical
/// roster (RIVAL-02), nine-rival defeat progress tracker (RIVAL-03), estimated rival gold aboard (RIVAL-04),
/// and separate reported travel destination vs last sighting (RIVAL-05).
/// </summary>
public sealed partial class Career
{
    private static readonly string[] ClassicNineOrder =
        ["morgan", "teach", "kidd", "lafitte", "roberts", "lolonnais", "brasiliano", "rackham", "bonnet"];

    public bool IsRivalDefeated(Rival rival) =>
        SettledRival(rival) || State.Fame.SettledCaptains.Contains(rival.ProfileKey ?? rival.Id);

    /// <summary>Rounded tavern estimate of the gold currently carried aboard a rival's ship (excluding shore-banked fortune).</summary>
    public int EstimateRivalGold(Rival rival)
    {
        var aboard = RivalShip(rival)?.Gold ?? 0;
        return aboard < 1 ? 0 : Math.Max(50, (int)Math.Round(aboard / 50.0) * 50);
    }

    /// <summary>Reported travel destination of an active rival ship, separate from its last sighted spot.</summary>
    public string? RivalReportedDestination(Rival rival)
    {
        if (RivalIntel(rival) is { ReportedStatus: RivalStatus.Active, ReportedDestination: { } known } &&
            Rules.Chart.Places.ContainsKey(known))
            return known;
        return null;
    }

    /// <summary>Reported departure port of an active rival ship on a known leg.</summary>
    public string? RivalReportedOrigin(Rival rival)
    {
        if (RivalIntel(rival) is { ReportedStatus: RivalStatus.Active, ReportedOrigin: { } known } &&
            Rules.Chart.Places.ContainsKey(known))
            return known;
        return null;
    }

    /// <summary>Live Top Ten pirate standings comparing the player against nine competing captains.</summary>
    public IReadOnlyList<PirateStanding> TopTenPirates()
    {
        var entries = new List<PirateStanding>();

        // Player row
        var playerGold = Company.Fortune + UndividedGold;
        var playerRanks = State.Service.Values.Sum(s => s.Rank);
        var playerTreasures = State.Treasures.Count(t => t.Solved) + State.RivalCaches.Count(c => c.Hunt.Solved);
        var playerRomances = State.Partners.Count(p => Bond(p) >= 0.6);
        var playerNotoriety = PirateNotoriety(playerGold, State.Deeds.Prizes, State.Deeds.CitiesSacked, playerRanks, playerTreasures, playerRomances, 5);
        entries.Add(new PirateStanding(0, State.Captain, State.Flagship, true, null, playerNotoriety,
            playerGold, State.Deeds.Prizes, State.Deeds.CitiesSacked, playerRanks, playerTreasures, playerRomances, null, false) { CareerPlunder = State.Deeds.Plunder, Showmanship = 5 });

        // Select nine competing captains: prioritize active living rivals, then classic nine historical captains.
        var rivalsById = State.Rivals.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First());
        var active = State.Rivals
            .Where(r => r.Status == RivalStatus.Active)
            .OrderByDescending(r => Profile(r).ClassicNine)
            .ThenByDescending(r => Profile(r).History)
            .ThenByDescending(r => RivalScore(r))
            .ThenBy(r => r.Id, StringComparer.Ordinal)
            .ToList();

        var selected = new List<PirateStanding>();
        var takenIds = new HashSet<string>();

        void AddRival(Rival rival)
        {
            var profile = Profile(rival);
            var gold = rival.Fortune + (RivalShip(rival)?.Gold ?? 0);
            var ranks = rival.Patron is not null ? 2 : 0;
            var treasures = State.RivalCaches.Any(c => c.Rival == rival.Id && !c.Hunt.Solved) ? 1 : 0;
            var romances = profile.Showmanship >= 7 ? 1 : 0;
            var notoriety = PirateNotoriety(gold, rival.Prizes, rival.CitiesSacked, ranks, treasures, romances, profile.Showmanship);
            selected.Add(new PirateStanding(0, profile.Name, profile.Ship, false, rival.Id, notoriety,
                gold, rival.Prizes, rival.CitiesSacked, ranks, treasures, romances, rival.Status, IsRivalDefeated(rival))
                { Showmanship = profile.Showmanship });
            takenIds.Add(rival.Id);
        }

        foreach (var r in active)
        {
            if (selected.Count >= 9) break;
            AddRival(r);
        }
        // Fill remaining slots from settled/retired rivals so standings always hold 9 opponents.
        if (selected.Count < 9)
        {
            foreach (var r in State.Rivals.Where(r => !takenIds.Contains(r.Id))
                .OrderByDescending(r => Profile(r).ClassicNine)
                .ThenByDescending(r => RivalScore(r)))
            {
                if (selected.Count >= 9) break;
                AddRival(r);
            }
        }
        // Fallback to classic nine cast profiles if fewer than 9 rivals exist in State.
        if (selected.Count < 9)
        {
            foreach (var id in ClassicNineOrder)
            {
                if (selected.Count >= 9) break;
                if (takenIds.Contains(id) || !RivalRules.Cast.TryGetValue(id, out var p)) continue;
                var notoriety = PirateNotoriety(p.Fortune, 1, 0, p.Patron is not null ? 2 : 0, 1, p.Showmanship >= 7 ? 1 : 0, p.Showmanship);
                selected.Add(new PirateStanding(0, p.Name, p.Ship, false, id, notoriety,
                    p.Fortune, 1, 0, p.Patron is not null ? 2 : 0, 1, p.Showmanship >= 7 ? 1 : 0, null, false) { Showmanship = p.Showmanship });
                takenIds.Add(id);
            }
        }

        entries.AddRange(selected.Take(9));
        var ordered = entries
            .OrderByDescending(e => e.Notoriety)
            .ThenByDescending(e => e.Gold)
            .ThenBy(e => e.Name, StringComparer.Ordinal)
            .Select((e, i) => e with { Rank = i + 1 })
            .ToArray();
        return ordered;
    }

    public int PlayerPirateRank => TopTenPirates().First(e => e.IsPlayer).Rank;

    public int? RivalNotorietyRank(Rival rival) =>
        TopTenPirates().FirstOrDefault(e => e.RivalId == rival.Id)?.Rank;

    /// <summary>Individual progress slots for all nine classic historical pirates (RIVAL-03).</summary>
    public IReadOnlyList<RivalProgressSlot> NineRivalsProgress()
    {
        var standings = TopTenPirates().Where(e => e.RivalId is not null).ToDictionary(e => e.RivalId!, e => e.Rank);
        var slots = new List<RivalProgressSlot>(9);
        for (var i = 0; i < ClassicNineOrder.Length; i++)
        {
            var id = ClassicNineOrder[i];
            if (!RivalRules.Cast.TryGetValue(id, out var profile)) continue;
            var live = State.Rivals.FirstOrDefault(r => r.Id == id);
            var defeated = live is not null && IsRivalDefeated(live) || State.Fame.SettledCaptains.Contains(id);
            var status = defeated
                ? RivalSettlementHistory(id, live)
                : Retired && live is null ? "Had yet to sail at retirement"
                : live is null ? Date.Year < RivalArrivalYear(profile) ? $"Expected from {RivalArrivalYear(profile)}" : "Due to arrive · awaiting a ship"
                : live.Status switch
                {
                    RivalStatus.Active when Retired => "Still active at retirement",
                    RivalStatus.Active => RivalIntel(live) is { ReportedStatus: RivalStatus.Active } ? "Active · see the dossier for the last report" : "Active · ask at a tavern or haven",
                    RivalStatus.Captured => "Captured by another captain",
                    RivalStatus.Lost => "Lost at sea",
                    RivalStatus.Retired => "Retired",
                    _ => live.Status.ToString(),
                };
            slots.Add(new RivalProgressSlot(i + 1, id, profile.Name, profile.Ship, RivalArrivalYear(profile),
                profile.HistoricalEra, defeated, status, standings.TryGetValue(id, out var rank) ? rank : null)
            {
                StillReachable = !Retired && !defeated && (live is { Status: RivalStatus.Active } || live is null && RivalArrivalYear(profile) <= LastDayFor(StartYear).Year),
                EarnedFameCredit = State.Fame.SettledCaptains.Contains(id),
            });
        }
        return slots;
    }

    public int PiratesDefeatedCount => NineRivalsProgress().Count(s => s.Defeated);

    private double RivalScore(Rival rival)
    {
        var profile = Profile(rival);
        var gold = rival.Fortune + (RivalShip(rival)?.Gold ?? 0);
        return PirateNotoriety(gold, rival.Prizes, rival.CitiesSacked, rival.Patron is not null ? 2 : 0,
            State.RivalCaches.Any(c => c.Rival == rival.Id && !c.Hunt.Solved) ? 1 : 0,
            profile.Showmanship >= 7 ? 1 : 0, profile.Showmanship);
    }

    private static double PirateNotoriety(double gold, int prizes, int cities, int ranks, int treasures, int romances, int showmanship) =>
        gold / 120.0 + prizes * 18.0 + cities * 45.0 + ranks * 15.0 + treasures * 35.0 + romances * 20.0 + showmanship * 4.0;
}
