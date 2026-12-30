namespace OnTheAccount.Sim;

/// <summary>Your flag, how much people fear you, and whether they believe you.</summary>
public sealed partial class Career
{
    private RenownTuning Repute => Rules.Data.Renown;

    /// <summary>Ships that were fooled until you struck, and ships that have had their chance to give up.</summary>
    private readonly HashSet<int> surprised = [], hailed = [];

    /// <summary>True under a flag that no nation protects.</summary>
    public bool Outlawed => State.Flag.Kind is Colours.Black or Colours.Red;

    /// <summary>True under the flag of a nation that never gave you leave to fly it.</summary>
    public bool FalseColours => State.Flag.Kind == Colours.Nation && With(State.Flag.Nation).Rank == 0;

    private double FearAfter(double points)
    {
        var before = State.Renown.Fear;
        // The first stories do the most.
        return Math.Clamp(before + (points > 0 ? points * (1.2 - before / 100) : points), 0, 100);
    }

    private void SpreadFear(double points, string why)
    {
        var before = State.Renown.Fear;
        State.Renown.Fear = FearAfter(points);
        if (Math.Abs(points) >= 2) Note(LogKind.Name, $"{(points > 0 ? "They fear you more" : "They fear you less")}. {why}.", $"fear {before:0} to {State.Renown.Fear:0} of 100");
    }

    /// <summary>Projected Word after applying <paramref name="points"/> (positive gains scale by <c>1.3 − current / 100</c>).</summary>
    public double WordAfter(double points)
    {
        var before = State.Renown.Word;
        return Math.Clamp(before + (points > 0 ? points * (1.3 - before / 100) : points), 0, 100);
    }

    /// <summary>Projected Word delta from applying <paramref name="points"/> at the captain's current Word.</summary>
    public double WordDelta(double points) => WordAfter(points) - State.Renown.Word;

    private void GiveWord(double points, string why)
    {
        var before = State.Renown.Word;
        State.Renown.Word = WordAfter(points);
        if (Math.Abs(points) >= 1) Note(LogKind.Name, $"Your word is worth {(points > 0 ? "more" : "less")}. {why}.", $"word {before:0.#} to {State.Renown.Word:0.#} of 100");
    }

    private void FadeRenown()
    {
        static double Towards(double now, double goal, double step) => Math.Abs(now - goal) <= step ? goal : now + Math.Sign(goal - now) * step;
        var usual = new Renown();
        // Stories fade, and trust comes back slowly. A good name doesn't wear off by itself.
        if (State.Renown.Fear > usual.Fear) State.Renown.Fear = Towards(State.Renown.Fear, usual.Fear, Repute.FearFades / 30);
        if (State.Renown.Word < usual.Word) State.Renown.Word = Towards(State.Renown.Word, usual.Word, Repute.WordMends / 30);
    }

    // Colours

    /// <summary>What a flag would mean if you raised it now.</summary>
    public string Meaning(Ensign flag) => flag.Kind switch
    {
        Colours.Own => "You are what you are. Nobody is fooled, and nobody is warned.",
        Colours.Black => "Mercy to those who strike. No nation protects you, and pirates let you be.",
        Colours.Red => "No mercy. Weak crews lose heart, and strong ones fight harder.",
        _ => With(flag.Nation).Rank > 0 ? $"Your commission. Enemies of {The(flag.Nation)} will know you for one of its own."
            : $"False colours. Friends of {The(flag.Nation)} let you near, until somebody looks twice.",
    };

    public Reply Hoist(Ensign flag)
    {
        if (flag.Kind == Colours.Nation && !IsCrown(flag.Nation)) return Reply.No("Nobody would know that flag.");
        if (flag == State.Flag) return Reply.No("It is flying already.");
        if (World.Engagement is not null && flag.Kind == Colours.Nation && With(flag.Nation).Rank == 0) return Reply.No("They know who you are by now.");
        State.Flag = flag;

        // Whoever watched it go up knows what it is worth.
        foreach (var vessel in near.Values)
            if ((World.Find(vessel.Ship)!.Position - Player.Position).Length < Repute.SuspicionRange * World.Clearness * 0.75) vessel.Doubt = double.MaxValue;
        foreach (var captain in World.Captains) Impress(captain);
        return Reply.Yes(flag.Kind switch
        {
            Colours.Own => "Your own colours are up.",
            Colours.Black => "The black flag is up.",
            Colours.Red => "The red flag is up.",
            _ => $"You are flying the {Adjective(flag.Nation)} flag{(With(flag.Nation).Rank == 0 ? ", and have no right to" : "")}.",
        });
    }

    /// <summary>True while she takes you for what your flag says.</summary>
    public bool Fooled(Vessel vessel) => FalseColours && vessel.Doubt < vessel.Wits;

    /// <summary>How near she is to seeing through you, from 0 to 1.</summary>
    public double Suspicion(Vessel vessel) => !FalseColours ? 0 : Math.Clamp(vessel.Doubt / Math.Max(1e-6, vessel.Wits), 0, 1);

    /// <summary>Whether a ship would rather not meet you, going by your flag, your name and what her nation thinks.</summary>
    public bool Afraid(Vessel vessel)
    {
        if (vessel.Nation == Nation.Pirates || vessel.Id == State.Consort?.Vessel || Concerning(vessel) is { Kind: Errand.Escort }) return false;
        if (Outlawed) return true;
        if (State.Flag.Kind == Colours.Nation && AtWar(State.Flag.Nation, vessel.Nation)) return true;
        return !Fooled(vessel) && (State.Renown.Fear >= Repute.KnownAt || Hostile(vessel.Nation));
    }

    /// <summary>Lets every ship nearby have a good look at you.</summary>
    private void LookTwice(Vessel vessel, Ship ship, double seconds)
    {
        if (!FalseColours || vessel.Doubt >= vessel.Wits) return;
        var reach = Repute.SuspicionRange * World.Clearness;
        var gap = (ship.Position - Player.Position).Length;
        if (gap >= reach) return;
        var closeness = Math.Clamp(1 - (gap - 60) / Math.Max(1, reach - 60), 0, 1);
        var eyes = vessel.Trade == Trade.Merchant ? 1 : Repute.WarshipEyes;
        var bows = gap < 300 * World.Clearness && Angles.Between((ship.Position - Player.Position).Bearing, Player.Heading) < 25 ? Repute.BowsOn : 1;
        vessel.Doubt += Repute.Suspicion * closeness * closeness * eyes * bows * (1 + State.Renown.Fear / 100) * seconds * World.Flow * SpecialtyBonus(Specialty.Cunning, .75);
        if (vessel.Doubt < vessel.Wits) return;
        Note(LogKind.Battle, $"The {vessel.Name} has seen through your colours.");
        GiveWord(-Repute.Unmasked, "You were caught under a false flag");
        if (IsCrown(vessel.Nation)) Lower(vessel.Nation, Repute.Caught, $"You tried to pass the {vessel.Name} under false colours", quiet: true);
    }

    // Fear at work

    /// <summary>How strong people take you for, against what you really are.</summary>
    public double Dread => Repute.LeastDread + Repute.Dread * State.Renown.Fear / 100;

    private FlagTuning Flying => Repute.Flags[State.Flag.Kind];
    private double Outmatched(Ship ship) => Player.FightingCrew * Player.Morale / Math.Max(1, ship.FightingCrew * ship.Morale);

    /// <summary>Under the red flag a crew with any hope expects no quarter, and gives none.</summary>
    private bool Defiant(Ship ship) => RedDefiant(ship) ||
        VesselOf(ship) is { } vessel && RivalNeverStrikes(vessel);

    private bool RedDefiant(Ship ship) => State.Flag.Kind == Colours.Red && Outmatched(ship) < Repute.RedNeeds;

    private double Menace(Ship ship) => Dread * (Defiant(ship) ? 1 : Flying.Menace);

    /// <summary>Tells a captain what he is up against, as he sees it.</summary>
    private void Impress(Captain captain)
    {
        if (VesselOf(captain.Ship) is not { } vessel || captain.Foe is not null) return;
        // A hunter was sent because of who you are, so your name doesn't put her off.
        captain.RefusesQuarter = RivalNeverStrikes(vessel);
        var defiant = captain.RefusesQuarter || RedDefiant(captain.Ship);
        captain.Menace = vessel.Hunting ? 1 : Dread * (defiant ? 1 : Flying.Menace);
        captain.Yields = defiant ? 0 : Math.Min(1, Flying.Caught + Flying.CaughtWord * State.Renown.Word / 100);
    }

    /// <summary>Chance that a ship gives up when you call on her, before anybody fires. 0 for one with real hope.</summary>
    public double WouldStrike(Ship ship)
    {
        if (VesselOf(ship) is not { Hunting: false, Nation: not Nation.Pirates } || Defiant(ship)) return 0;
        var willing = Math.Min(1, Flying.Hail + Flying.HailWord * State.Renown.Word / 100);
        return willing * Math.Max(0, 1 - Rules.Tuning.Gunnery.YieldWhenOutnumbered / (Menace(ship) * Math.Max(0.01, Outmatched(ship))));
    }

    /// <summary>Each ship makes up her mind once, when you are near enough to shout.</summary>
    private void Hail()
    {
        if (World.Engagement is not { } fight) return;
        // Striking changes the ship's fate but leaves it in the engagement.
        for (var i = 0; i < fight.Opponents.Count; i++)
        {
            var ship = fight.Opponents[i];
            if (ship.Fate != Fate.Afloat || (ship.Position - Player.Position).Length > Repute.HailRange * World.Clearness || !hailed.Add(ship.Id)) continue;
            var chance = WouldStrike(ship);
            if (chance > 0 && luck.Chance(chance)) World.Strike(ship);
            else if (VesselOf(ship) is { } vessel)
            {
                if (Defiant(ship)) Note(LogKind.Battle, $"The {vessel.Name} defies your hail.");
                else if (chance > 0) Note(LogKind.Battle, $"The {vessel.Name} refuses your hail and stands to her guns.");
            }
        }
    }

    /// <summary>The first moments of an attack, when any trick is over.</summary>
    private void ShowYourself(Engagement fight)
    {
        hailed.Clear();
        surprised.Clear();
        if (FalseColours)
        {
            // She can believe the disguise and still be ready to fight the flag she sees.
            foreach (var ship in fight.Opponents)
                if (VesselOf(ship) is { } vessel && Fooled(vessel) && !AtWar(State.Flag.Nation, vessel.Nation))
                {
                    surprised.Add(ship.Id);
                    ship.Emptied(); // nobody had loaded for a friend
                }

            if (fight.StartedBy == Player)
            {
                var flag = State.Flag.Nation;
                State.Flag = new Ensign(Colours.Own);
                if (fight.WithGunfire)
                {
                    GiveWord(-Repute.FalseFire, $"You fired under {Adjective(flag)} colours");
                    Lower(flag, Repute.FlagAbused, "You fired under its flag");
                }
                else Note(LogKind.Battle, $"Down comes the {Adjective(flag)} flag, and your own goes up.");
            }
        }

        foreach (var captain in World.Captains.Where(c => fight.Opponents.Contains(c.Ship)))
        {
            Impress(captain);
            if (Defiant(captain.Ship)) captain.Ship.Morale = Math.Min(4, captain.Ship.Morale * Repute.Desperate);
        }
    }
}
