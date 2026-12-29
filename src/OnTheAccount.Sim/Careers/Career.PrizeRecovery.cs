namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private readonly Queue<(string Name, Vec2 Position, int Men)> rescues = [];
    private const double BoatReach = 120;

    /// <summary>Reach the struck hull before it is out of sight. Taking her does not end an exchange with a second opponent.</summary>
    private void SecureStruckShips()
    {
        if (World.Engagement is not { } fight) return;
        for (var i = fight.Opponents.Count - 1; i >= 0; i--)
        {
            var ship = fight.Opponents[i];
            if (ship.Fate != Fate.Struck || VesselOf(ship) is not { } vessel ||
                (ship.Position - Player.Position).Length > Rules.Tuning.Engagement.TakeRange) continue;
            fight.Leave(ship);
            struck.Enqueue(ship);
            Note(LogKind.Battle, $"You put a boat across to the {vessel.Name}. She is secured.");
        }
        if (fight.Opponents.Count > 0) return;
        World.EndEngagement();
        Ended(fight);
    }

    // Special ammunition is a fitting, even on an NPC hull. Only report hardware
    // the captured hull can actually use. Captain skill is never carried over.
    private static IReadOnlyList<Fitting> ShipFittings(Captain? captain)
    {
        List<Fitting> fitted = [];
        if (captain is { HasChain: true }) fitted.Add(Fitting.ChainShot);
        if (captain is { HasGrape: true }) fitted.Add(Fitting.GrapeShot);
        return fitted;
    }

    public int PrizeGunTransfer => Spoils is { } spoils ? Math.Min(spoils.Ship.Guns, Flagship.Guns - Player.Guns) : 0;

    public Reply TakePrizeGuns()
    {
        if (Spoils is not { } spoils) return Reply.No("There is no prize.");
        var guns = PrizeGunTransfer;
        if (guns <= 0) return Reply.No("There are no guns to move into open mounts.");
        spoils.Ship.Fit(guns: spoils.Ship.Guns - guns);
        spoils.Vessel.Guns = spoils.Ship.Guns;
        Player.Fit(guns: Player.Guns + guns);
        return Reply.Yes($"{guns} guns moved. {Player.Guns} mounted aboard your flagship and {spoils.Ship.Guns} left on the prize.");
    }

    private void NoteSurvivors(Ship ship, Vessel vessel)
    {
        // The tally only uses people still aboard at the sinking. Sailors already
        // thrown overboard by gunfire have been removed from this crew count.
        var men = Math.Min(12, (int)Math.Floor(ship.Crew / 4));
        if (men > 0 && (ship.Position - Player.Position).Length <= BoatReach)
            rescues.Enqueue((vessel.Name, ship.Position, men));
    }

    private void OfferSurvivors()
    {
        while (rescues.TryDequeue(out var wreck))
        {
            if ((wreck.Position - Player.Position).Length > BoatReach) continue;
            var room = Math.Min(wreck.Men, Berths);
            if (room == 0)
            {
                Note(LogKind.Battle, $"Boats are clear of the {wreck.Name}, but you have no room for her people.");
                continue;
            }
            Scene = new Decision("Boats from the wreck", new("Boats from the wreck",
                $"{wreck.Men} of the {wreck.Name}'s people got into boats. You have room to sign {room}.",
                [new("sign", $"Sign {room}", "They share the next division."),
                 new("pass", "Leave the boats", "They can make for land on their own.")]),
                key => (null, key == "sign" ? () =>
                {
                    var joined = Math.Min(room, Berths);
                    Player.Fit(crew: Player.Crew + joined);
                    CountShares();
                    Note(LogKind.Battle, $"{joined} hands came over from the {wreck.Name}'s boats.");
                } : null));
            return;
        }
    }
}
