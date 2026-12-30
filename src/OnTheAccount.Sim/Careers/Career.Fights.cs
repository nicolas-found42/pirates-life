namespace OnTheAccount.Sim;

/// <summary>What a captured ship offers, until you decide what becomes of her.</summary>
public sealed class Spoils
{
    internal Spoils(Vessel vessel, Ship ship, double gold, int volunteers, double held, IReadOnlyList<Fitting> fittings)
    {
        (Vessel, Ship, Gold, Volunteers, Held) = (vessel, ship, gold, volunteers, held);
        Fittings = fittings;
    }

    internal Vessel Vessel { get; }
    public Ship Ship { get; }
    public string Name => Vessel.Name;
    public Nation Nation => Vessel.Nation;
    public bool RivalPrize { get; init; }
    public string? Outcome { get; init; }
    public IReadOnlyList<Fitting> Fittings { get; }

    /// <summary>Pesos found aboard, already in the chest.</summary>
    public double Gold { get; }

    /// <summary>Her men who would sail with you, and how many have been taken on.</summary>
    public int Volunteers { get; internal set; }
    public IReadOnlyDictionary<Good, double> Cargo => Vessel.Cargo;

    /// <summary>Pesos that the terms leave with her people. 0 when there were no terms, or you have broken them.</summary>
    public double Held { get; internal set; }
}

public enum PrizeFate { Keep, Sink, LetGo, NoQuarter }

/// <summary>Crew and slot forecast for deciding whether a captured hull can be kept.</summary>
public sealed record PrizeKeepForecast(
    int PrizeMinCrew,
    int FlagshipMinCrew,
    int CurrentCrew,
    int MissingHands,
    int TakeableVolunteers,
    bool VolunteersCloseGap,
    bool FleetFull,
    bool CanKeepAfterVolunteers,
    string Summary);

/// <summary>Everything a fight leads to: boardings, prizes, a changed name with each nation, and defeat.</summary>
public sealed partial class Career
{
    private Ship? grappled, foe;
    private (int VesselId, string Outcome)? pendingSpoilsOutcome;
    private readonly Queue<Ship> struck = [];

    /// <summary>The ship actually engaged in the current boarding, repel or rival face-off scene.</summary>
    public Ship? SceneOpponent => facingRival?.Ship ?? (Scene is Boarding or Repel ? grappled : null);

    public ConfrontationBrief ConfrontationSummary(IScene scene)
    {
        var (portraitKey, caption) = ResolvePortrait(scene);
        List<string> gear = [];
        var sword = Tier(Gear.Sword);
        var pistol = Tier(Gear.Pistol);
        var jacket = Tier(Gear.Jacket);
        var armor = Tier(Gear.Armor);
        if (sword > 0) gear.Add($"{GearName(Gear.Sword, sword)} (+{sword * 5}% Strike)");
        if (pistol > 0) gear.Add($"{GearName(Gear.Pistol, pistol)} (+{pistol * 7}% opening Strike)");
        if (jacket > 0) gear.Add($"{GearName(Gear.Jacket, jacket)} (+{jacket * 4}% switch to Strike)");
        if (armor > 0) gear.Add($"{GearName(Gear.Armor, armor)} ({armor * 25}% wound ward)");
        var hasUpgraded = gear.Count > 0;
        var kit = hasUpgraded
            ? $"Captain {State.Captain} · Kit: {string.Join(" · ", gear)} · Boarding order: {DeckPreparation}"
            : $"Captain {State.Captain} · Basic sea rig (no personal combat gear) · Boarding order: {DeckPreparation}";
        var (venue, light) = scene switch
        {
            Boarding b => (b.Venue, b.Light),
            Repel r => (r.Venue, r.Light),
            FaceOff f when SceneOpponent is { } opp && VesselOf(opp) is { } v => ($"Quarterdeck of the {v.Name} ({opp.Class.Name})", ConfrontationLight(fooled: false)),
            FaceOff f => ($"Face-off with {f.Opponent}", null),
            _ => (null, null),
        };
        return new ConfrontationBrief(portraitKey, caption, kit, hasUpgraded, venue, light);
    }

    private (string? Key, string Caption) ResolvePortrait(IScene scene)
    {
        if (FacingSubscriber is { } subscriber)
        {
            var key = subscriber switch
            {
                Subscriber.Insurer => "merchant",
                Subscriber.Silver => "captain_proud",
                Subscriber.Banker => "captain_cautious",
                Subscriber.Paymaster => "captain_wily",
                _ => "captain_ruthless",
            };
            return (key, $"Opponent portrait · {scene.Title}");
        }

        if (scene is FaceOff { Practice: true } practice)
            return ("captain_cautious", $"Opponent portrait · {practice.Opponent}");

        switch (scene.Title)
        {
            case "Taken prisoner": return ("jailer", "Portrait · Harbour jailer");
            case "The crew comes aft": return ("quartermaster", "Portrait · Your quartermaster");
            case "Marooned": return (null, "No opponent portrait · Castaway scene");
            case "Taking the town": return (null, "No opponent portrait · Town assault command");
        }

        if (SceneOpponent is { } opponent && VesselOf(opponent) is { } vessel)
        {
            var key = vessel.Temper switch
            {
                "hunter" => "captain_ruthless",
                "proud" or "cautious" or "steady" or "wily" => $"captain_{vessel.Temper}",
                _ => "captain_steady",
            };
            var who = RivalOf(vessel) is { } rival ? $"{Profile(rival).Name} ({vessel.Name})" : $"Captain of the {vessel.Name}";
            return (key, $"Opponent portrait · {who}");
        }

        return (null, "No opponent portrait available · Showing encounter ledger");
    }

    private string ConfrontationLight(bool fooled)
    {
        var darkness = World.Weather?.Darkness ?? 0;
        var fury = World.Weather?.Fury(Player.Position) ?? 0;
        if (fooled) return "False colours";
        if (fury > 0.5) return darkness > 0.6 ? "Night storm" : "Storm squall";
        if (darkness > 0.6) return "Night";
        if (darkness > 0.05) return "Dusk";
        return "Daylight";
    }

    /// <summary>Acts on what happened at sea during the latest tick.</summary>
    private void FollowUp()
    {
        TendBattery();
        if (World.Engagement is { } fight && FirstAfloat(fight.Opponents) is { } enemy) foe = enemy;
        State.GrappleRest = Math.Max(0, State.GrappleRest - World.TickSeconds);
        // Resolve the whole volley before choosing a rescue ship. Defeat can otherwise bring
        // a sunken prize or a detached command back to life when it clears the sea.
        var events = World.Events.ToArray();
        foreach (var happened in events)
        {
            if (happened is WorldEvent.BallHit { Killed: > 0 } hit) RecordGunfire(hit);
            else if (happened is WorldEvent.ShipSunk e && e.Ship != Player && !e.Ship.IsBattery) Sunk(e.Ship, e.WasOpponent);
        }
        if (Player.Fate == Fate.Sunk)
        {
            Defeated(foe, sunk: true);
            return;
        }

        foreach (var happened in events)
        {
            switch (happened)
            {
                case WorldEvent.EngagementStarted e: Begun(e.Engagement); break;
                case WorldEvent.ReachedShelter e when VesselOf(e.Ship) is { } vessel:
                    vessel.To = NearestHarbour(e.Anchorage);
                    Note(LogKind.Battle, $"The {vessel.Name} has reached the guns of {PlaceName(vessel.To)}. She is out of reach.");
                    Arrive(vessel);
                    break;
                case WorldEvent.ShipStruck e when VesselOf(e.Ship) is { } vessel: Note(LogKind.Battle, $"The {vessel.Name} strikes her colours."); break;
                case WorldEvent.EngagementEnded e: Ended(e.Engagement); break;
                case WorldEvent.ShipsTouched e:
                    if (!FleetContact(e.One, e.Other) && (e.One == Player || e.Other == Player))
                        Touched(e.One == Player ? e.Other : e.One);
                    break;
            }

            if (!AtSea) return;
        }

        SecureStruckShips();
        if (Spoils is null && Scene is null && struck.TryDequeue(out var next)) TrySpoils(next);
        if (Spoils is null && Scene is null && World.Engagement is null) OfferSurvivors();
    }

    private static Ship? FirstAfloat(IReadOnlyList<Ship> ships)
    {
        for (var i = 0; i < ships.Count; i++)
            if (ships[i].Fate == Fate.Afloat) return ships[i];
        return null;
    }

    private void Begun(Engagement fight)
    {
        ShowYourself(fight);
        JoinFleet(fight);
        foreach (var ship in fight.Opponents)
        {
            if (VesselOf(ship) is not { } vessel) continue;
            var place = Nearest(ship.Position);
            if (fight.StartedBy == Player)
            {
                RivalWasAttacked(vessel);
                Note(LogKind.Battle, $"You go after the {vessel.Name}, {Sort(vessel)}, off {place}.");
                if (ConsortShip is { } ally && (ally == vessel || ally.Nation == vessel.Nation && IsCrown(ally.Nation))) Dismiss();
                Offend(vessel, Rules.Data.Standing.Attack, $"You attacked the {vessel.Name} off {place}", stale: vessel.Harried);
                vessel.Harried = true;
            }
            else Note(LogKind.Battle, $"The {vessel.Name}, {Sort(vessel)}, is coming for you off {place}.");
        }
    }

    /// <summary>Ships near a fight join it, or keep out of its way.</summary>
    private void TakeSides(Engagement fight)
    {
        var foe = FirstAfloat(fight.Opponents);
        if (foe is null) return;
        var defender = foe.IsBattery && Bombarding is { } port ? RulerOf(port) : VesselOf(foe)?.Nation;
        if (defender is not { } enemy) return;
        var convoy = VesselOf(foe) is { } targetVessel && IsSilverConvoyShip(targetVessel);
        IEnumerable<Vessel> candidates = convoy ? near.Values.OrderBy(v => IsSilverConvoyShip(v) ? 0 : 1) : near.Values;
        foreach (var vessel in candidates)
        {
            var ship = World.Find(vessel.Ship)!;
            var gap = (ship.Position - Player.Position).Length;
            if (ship.Fate != Fate.Afloat || ReturningCharter(vessel) || gap > Rules.Data.Meeting.HelpRange * World.Clearness ||
                fight.Opponents.Contains(ship) || fight.Allies.Contains(ship)) continue;
            var captain = FindCaptain(ship.Id) ?? throw new InvalidOperationException("A traffic ship has no captain.");
            if (vessel.Id != State.Consort?.Vessel && vessel.Trade != Trade.Merchant && vessel.Nation == enemy && vessel.Nation != Nation.Pirates && fight.Opponents.Count(o => o.Fate == Fate.Afloat) < 2)
            {
                World.Join(captain, Player);
                Impress(captain);
                Note(LogKind.Battle, $"The {vessel.Name} answers the {NameOf(foe)}'s call for help.");
            }
            else if (vessel.Id == State.Consort?.Vessel && fight.Allies.Count < Engagement.MostAllies ||
                     vessel.Trade == Trade.Warship && AtWar(vessel.Nation, enemy) && State.Standing[vessel.Nation] >= 5 && !Outlawed && fight.Allies.Count == 0)
            {
                World.Join(captain, foe);
                Note(LogKind.Battle, $"The {Adjective(vessel.Nation)} {vessel.Name} joins in on your side.");
            }
            else if (vessel.Trade == Trade.Merchant) captain.Avoid(3);
        }
    }

    private void Sunk(Ship ship, bool wasOpponent)
    {
        State.Wrecks.Add(new Wreck(ship.Id, World.Tick));
        // The sinking itself only accounts for those still aboard after the volley.
        if ((PrizeOf(ship) ?? AwayPrize(ship)) is { } lost && prizeGunDeaths.Remove(lost, out var dead))
            MournGunfire(lost, dead);
        if (PrizeOf(ship) is { } prize)
        {
            World.Engagement?.Leave(ship);
            Mourn(ship.Crew);
            Note(LogKind.Battle, $"The {prize.Name} has gone down with {ship.Crew:0} of your men.");
            if (Skipper(prize) is { } captain) LoseOfficer(captain, $"lost with the {prize.Name}");
            State.Prizes.Remove(prize);
            TrimCargo();
            return;
        }
        if (TryCruiseSunk(ship)) return;
        if (VesselOf(ship) is not { } vessel) return;
        Note(LogKind.Battle, IsMendozaShip(vessel)
            ? $"The {vessel.Name} has gone down off {Nearest(ship.Position)}. Look for survivors in the water."
            : $"The {vessel.Name} has gone down off {Nearest(ship.Position)}, with everything she carried.");
        if (wasOpponent)
        {
            NoteSurvivors(ship, vessel);
            State.Deeds.Sunk++;
            Offend(vessel, Rules.Data.Standing.Sink, $"You sank the {vessel.Name}", stale: vessel.Spared);
            Alarm(vessel.Nation, ship.Position);
            if (!vessel.Spared) SpreadFear(Repute.Sunk * (vessel.Trade == Trade.Merchant ? 1 : 2), $"You sank the {vessel.Name}");
            Cheer(Rules.Data.Crew.Victory * 0.4);
        }

        var witness = wasOpponent || (ship.Position - Player.Position).Length < Sight;
        if (witness && RivalOf(vessel) is { } rival)
        {
            EndRival(rival, RivalStatus.Lost, $"{Profile(rival).Name} went down with the {vessel.Name} off {Nearest(ship.Position)}.");
            ReportRival(rival, ship.Position, "You saw the ship go down");
        }
        Strand(vessel);
        Lose(vessel, wasOpponent);
    }

    private void Ended(Engagement fight)
    {
        EndBombardment(fight);
        EndFleetBattle(fight);
        CountTheDead();
        foreach (var ship in fight.Opponents)
        {
            if (VesselOf(ship) is not { } vessel || ship.Fate == Fate.Sunk) continue;
            if (ship.Fate == Fate.Struck && (ship.Position - Player.Position).Length <= Rules.Tuning.Engagement.TakeRange * 2) struck.Enqueue(ship);
            else if (ship.Fate == Fate.Struck)
            {
                ship.Fate = Fate.Afloat;
                Note(LogKind.Battle, $"Nobody went to take the {vessel.Name}, and she slips away.");
            }
            else if (Player.Fate == Fate.Afloat)
            {
                // Whoever lost you goes looking for easier game, and others take a while to pick up the scent.
                if (fight.StartedBy != Player) State.Peace = Math.Max(State.Peace, Day + Rules.Data.Meeting.QuietDays);
                Note(LogKind.Battle, World.Clearness < 0.7 ? $"You have lost sight of the {vessel.Name}." : $"The {vessel.Name} has dropped out of sight.");
            }
        }
    }

    // Hulls touching

    private void Touched(Ship other)
    {
        if (State.GrappleRest > 0 || other.Fate != Fate.Afloat || World.Engagement?.Opponents.Contains(other) != true || VesselOf(other) is not { } vessel) return;
        grappled = other;
        var odds = Outmatched(other) * (vessel.Hunting ? 1 : Menace(other));
        var yields = Defiant(other) ? 0 : Math.Min(1, Flying.Caught + Flying.CaughtWord * State.Renown.Word / 100);
        if (luck.NextDouble() < yields * (1 - Rules.Tuning.Gunnery.YieldWhenOutnumbered / Math.Max(0.01, odds)))
        {
            Note(LogKind.Battle, $"The {vessel.Name} gives up as you come alongside: {other.FightingCrew:0} men on deck against your {Player.FightingCrew:0}.");
            pendingSpoilsOutcome = (vessel.Id, "Surrendered as you came alongside (100% prize · no boarding casualties).");
            Take(other);
            return;
        }

        var fooled = surprised.Remove(other.Id);
        var darkness = World.Weather?.Darkness ?? 0;
        var fury = World.Weather?.Fury(Player.Position) ?? 0;
        var hidden = fooled || darkness > 0.6 || fury > 0.5;
        var light = ConfrontationLight(fooled);
        var coverPhrase = fooled ? " before they have understood"
            : fury > 0.5 ? " through the storm squall"
            : darkness > 0.6 ? " in the dark"
            : darkness > 0.05 ? " at dusk"
            : "";
        var venue = $"Deck of the {vessel.Name} ({other.Class.Name})";
        var theirs = Aboard(other);
        var yours = Aboard(Player);
        var named = KnownNamedCaptain(vessel);
        if (World.Captains.First(c => c.Ship == other).Goal == Goal.Board)
        {
            Scene = new Repel(vessel.Name, yours, theirs, Rules.Boarding, luck.NextULong(), named, venue, light);
            return;
        }

        Scene = new Boarding(new BoardingSituation
        {
            Name = $"Alongside the {vessel.Name}",
            Story = $"The hulls grind together{coverPhrase} alongside the {other.Class.Name.ToLowerInvariant()} ({other.Broadside} broadside guns).{(named is not null ? $" {named} commands her." : "")} You have {Player.FightingCrew:0} men on deck, and {other.FightingCrew:0} wait at her rail."
                + (ReserveCrew > 0 ? $" {ReserveCrew:0} of your hands stay below." : "")
                + (other.Hull < 0.5 ? " Her side is beaten in, and she will be hard to defend." : "")
                + (WoundDays > 0 ? $" You are wounded. {BoardingLeader?.Name ?? "A senior hand"} leads in your place." : ""),
            Yours = yours, Theirs = theirs, Preparation = DeckPreparation, Hidden = hidden, Suspicion = fooled ? Repute.LastLook : hidden ? 0.45 : 1,
            Fear = Math.Clamp(0.2 + State.Renown.Fear / 100, 0, 1), Trust = State.Flag.Kind == Colours.Red ? 0 : State.Renown.Word / 100, CanSheerOff = true,
            Venue = venue, HullClass = other.Class.Name, Light = light,
        }, Rules.Boarding, luck.NextULong());
    }

    /// <summary>Returns the known named captain of a vessel when identified by intel or story, else null.</summary>
    public string? KnownNamedCaptain(Vessel vessel)
    {
        if (IsMendozaShip(vessel)) return "Colonel Mendoza";
        if (vessel == PayShip && Book.Hunts.GetValueOrDefault(Subscriber.Paymaster) is { Witness: true })
            return SubscriberName(Subscriber.Paymaster);
        if (RivalOf(vessel) is { } rival && RivalIntel(rival) is not null)
            return Profile(rival).Name;
        return null;
    }

    private BoardingSide Aboard(Ship ship) => new()
    {
        // A good crew of 4 counts in full, and a merchant's 1 fights a good deal worse.
        Crew = Math.Clamp((int)ship.FightingCrew, 1, 500), Morale = 0.5 + ship.Morale / 8, Officers = ship == Player ? BoardingStrength : 1 + DifficultyPressure * 2,
        Condition = 0.7 + 0.3 * ship.Hull, Guns = Math.Min(60, ship.Broadside),
    };

    /// <summary>Makes a choice in the scene that is open.</summary>
    public void Choose(string choice)
    {
        if (Scene is null) return;
        var scene = Scene;
        scene.Choose(choice);
        if (scene.Now is not null) return;
        Scene = null;
        if (FinishSubscriberFaceOff(scene) || FinishRivalFaceOff(scene) || FinishFencingPractice(scene)) return;
        switch (scene)
        {
            case Boarding boarding: Settle(boarding.Result!); break;
            case Repel repel: Settle(repel.Result!); break;
            case Decision decision: decision.Finish(); break;
        }
    }

    private void Settle(BoardingResult result)
    {
        var other = grappled!;
        other.Fit(crew: Math.Max(1, other.Crew - result.TheirLosses));
        BoardingLosses(result.YourLosses, result.Won ? "taking her" : "in the boarding");
        if (result.Won)
        {
            pendingSpoilsOutcome = (VesselOf(other)?.Id ?? -1, result.End switch
            {
                BoardingEnd.Yielded => "Surrendered on demand (100% prize · no boarding casualties).",
                BoardingEnd.CapturedOnTerms => $"Surrendered on terms ({result.Prize}% prize · {result.YourLosses} yours lost, {result.TheirLosses} defenders lost).",
                _ => $"Captured by boarding ({result.Prize}% prize · {result.YourLosses} yours lost, {result.TheirLosses} defenders lost).",
            });
            Take(other, result.End == BoardingEnd.CapturedOnTerms ? result.Prize / 100.0 : 1);
        }
        else if (result.End == BoardingEnd.ShipLost) Defeated(other, sunk: false);
        else Part(other, "You cut free and drift apart.");
    }

    private void Settle(RepelResult result)
    {
        var other = grappled!;
        other.Fit(crew: Math.Max(1, other.Crew - result.TheirLosses));
        BoardingLosses(result.YourLosses, "holding your deck");
        switch (result.End)
        {
            case RepelEnd.TookHer:
                pendingSpoilsOutcome = (VesselOf(other)?.Id ?? -1, $"Counter-boarded and captured (100% prize · {result.YourLosses} yours lost, {result.TheirLosses} boarders lost).");
                Take(other);
                break;
            case RepelEnd.ShipLost or RepelEnd.GaveUp: Defeated(other, sunk: false); break;
            default: Part(other, result.End == RepelEnd.CutFree ? "You cut the grapples and drift apart." : $"They have had enough, and the {NameOf(other)} sheers off."); break;
        }
    }

    /// <summary>Sets the ships clear of each other, with time to choose what to do next.</summary>
    private void Part(Ship other, string text)
    {
        Note(LogKind.Battle, text);
        State.GrappleRest = Rules.Data.Meeting.GrappleRest;
        var away = (Player.Position - other.Position).Length < 1 ? Player.Heading + 90 : (Player.Position - other.Position).Bearing;
        for (var i = 0; i < 5; i++)
        {
            var spot = Player.Position + Vec2.FromBearing(away, 8);
            if (!Rules.Chart.Outside(spot) && Rules.Chart.FromShore(spot) > Player.Class.Length * 0.6) Player.MoveTo(spot, Player.Heading, Player.Speed);
            spot = other.Position + Vec2.FromBearing(away + 180, 8);
            if (!Rules.Chart.Outside(spot) && Rules.Chart.FromShore(spot) > other.Class.Length * 0.6) other.MoveTo(spot, other.Heading, other.Speed);
        }
    }

    // Prizes

    /// <param name="share">Share of what is aboard that is yours by the terms agreed.</param>
    internal void Take(Ship ship, double share = 1)
    {
        ship.Fate = Fate.Struck;
        World.Engagement?.Leave(ship);
        if (World.Engagement is { Opponents.Count: 0 } fight)
        {
            World.EndEngagement();
            Ended(fight);
        }

        TrySpoils(ship, share);
    }

    private void TrySpoils(Ship ship, double share = 1)
    {
        if (!FacePaymaster(ship) && !OpenRivalFaceOff(ship, share)) OpenSpoils(ship, share);
    }

    private void OpenSpoils(Ship ship, double share = 1, bool rivalPrize = false)
    {
        if (VesselOf(ship) is not { } vessel) return;
        if (CaptureFugitive(vessel)) return;
        if (IsAccountHunter(vessel)) ReleaseSubscriberShip(vessel);
        SpokeToPrizeCrew(vessel);
        if (vessel.Dispatch?.Letter is { } letter) Keep(State.Notebook, letter);
        var gold = Math.Round(vessel.Gold * share);
        var kept = Math.Round(vessel.Gold) - gold;
        vessel.Gold = 0;
        Company.Chest += gold;
        State.Deeds.Prizes++;
        State.Deeds.Plunder += gold;
        var place = Nearest(ship.Position);
        var role = vessel.Dispatch is { Purpose: not Consignment.None } || IsSilverConvoyShip(vessel)
            ? $" ({Purpose(vessel)})"
            : "";
        Note(LogKind.Battle, $"You have taken the {vessel.Name}{role} off {place}: {gold:0} pesos and {vessel.Laden:0} tons of cargo."
            + (kept > 0 ? $" {kept:0} pesos remain aboard under terms." : ""));
        Offend(vessel, Rules.Data.Standing.Capture, $"You took the {vessel.Name} off {place}", stale: vessel.Spared);
        RescueFromMendoza(vessel, byPlayer: true);
        if (Concerning(vessel) is { Kind: Errand.Escort } promise) Fail(promise, $"You took the {vessel.Name} yourself", 3);
        Alarm(vessel.Nation, ship.Position);
        if (!vessel.Spared) SpreadFear(Repute.Taken * (vessel.Trade == Trade.Merchant ? 1 : 2), $"You took the {vessel.Name}");
        Cheer(Rules.Data.Crew.Victory * Math.Clamp((gold + Worth(vessel.Cargo)) / 1500, 0.4, 1.5));
        var keen = luck.Range(0.1, 0.35) * Company.Repute * (0.5 + Company.Morale / 100);
        var outcome = pendingSpoilsOutcome is { } pending && pending.VesselId == vessel.Id ? pending.Outcome : null;
        pendingSpoilsOutcome = null;
        var fittings = ShipFittings(FindCaptain(ship.Id));
        Spoils = new Spoils(vessel, ship, gold, (int)Math.Min(ship.Crew - 1, Math.Floor(ship.Crew * Math.Min(0.6, keen))), kept, fittings)
        {
            RivalPrize = rivalPrize || RivalOf(vessel) is not null,
            Outcome = outcome,
        };
    }

    private double Worth(IReadOnlyDictionary<Good, double> cargo) => cargo.Sum(c => c.Value * Rules.Data.Goods[c.Key].Price);

    /// <summary>Moves cargo between the prize and your hold. Tons below 0 put it back.</summary>
    public Reply TakeCargo(Good good, double tons)
    {
        if (Spoils is not { } spoils) return Reply.No("There is no prize.");
        if (!Enum.IsDefined(good) || !double.IsFinite(tons)) return Reply.No("Choose a valid cargo amount.");
        var hers = spoils.Vessel.Cargo;
        if (tons < 0)
        {
            // A released hull can be captured again with everything left aboard.
            var space = spoils.Ship.Class.Hold - spoils.Vessel.Laden;
            if (space < 1e-9) return Reply.No($"The {spoils.Name}'s hold is full.");
            tons = -Math.Min(-tons, Math.Min(Company.Cargo[good], space));
        }
        else tons = Math.Min(tons, Math.Min(hers.GetValueOrDefault(good), Room));
        if (Math.Abs(tons) < 1e-9) return Reply.No(Room < 0.01 && tons >= 0 ? $"Your hold is full. Leave something behind, or keep the {spoils.Name}." : "There is none.");
        var left = hers.GetValueOrDefault(good) - tons;
        hers[good] = left < 1e-9 ? 0 : left;
        Company.Cargo[good] = Math.Max(0, Company.Cargo[good] + tons);
        return Reply.Yes($"{Math.Abs(tons):0.##} tons moved.");
    }

    /// <summary>Transfers prize goods into free hold, highest base value first, without exceeding hold space.</summary>
    public Reply TakeAllPrizeCargo()
    {
        if (Spoils is not { } spoils) return Reply.No("There is no prize.");
        if (Room < 1e-9) return Reply.No($"Your hold is full. Leave something behind, or keep the {spoils.Name}.");
        var hers = spoils.Vessel.Cargo;
        var ordered = Goods.Where(g => g != Good.Provisions).OrderByDescending(g => Rules.Data.Goods[g].Price).Append(Good.Provisions);
        var moved = 0.0;
        foreach (var good in ordered)
        {
            if (Room < 1e-9) break;
            var available = hers.GetValueOrDefault(good);
            if (available < 1e-9) continue;
            var take = Math.Min(available, Room);
            if (take < 1e-9) continue;
            var left = available - take;
            hers[good] = left < 1e-9 ? 0 : left;
            Company.Cargo[good] += take;
            moved += take;
        }
        if (moved < 1e-9) return Reply.No("There is no cargo left aboard her.");
        var remaining = hers.Values.Sum();
        return Reply.Yes(remaining >= .01
            ? $"Took {moved:0.##} tons into your hold. {remaining:0.##} tons remain aboard the {spoils.Name}."
            : $"Cleared all {moved:0.##} tons from the {spoils.Name} into your hold.");
    }

    /// <summary>Pure summary of what stays with the prize if declined and any cargo that would be jettisoned if overloaded.</summary>
    public string PrizeDeclineSummary()
    {
        if (Spoils is not { } spoils) return "";
        var goods = Goods
            .Where(g => spoils.Cargo.GetValueOrDefault(g) >= .01)
            .Select(g => $"{spoils.Cargo[g]:0.##} t {Rules.Data.Goods[g].Name.ToLowerInvariant()}")
            .ToList();
        if (spoils.Ship.Guns > 0)
            goods.Add($"{spoils.Ship.Guns} {(spoils.Ship.Guns == 1 ? "gun" : "guns")}");
        var left = goods.Count == 0
            ? "If declined, her hold and mounts are clear."
            : $"If declined, left with the hull: {string.Join(", ", goods)}.";
        return left + PrizeDeclineWarning();
    }

    private string DescribeExcess(IReadOnlyList<(Good Good, double Tons)> cargo)
    {
        static string Amount(double tons) => tons < .01 ? "<0.01" : tons.ToString("0.##");
        return string.Join(", ", cargo.Select(s => $"{Amount(s.Tons)} t {Rules.Data.Goods[s.Good].Name.ToLowerInvariant()}"));
    }

    private string PrizeDeclineWarning() => CargoToShed(Laden - Hold) is { Count: > 0 } shed
        ? $" Your fleet will jettison {DescribeExcess(shed)} (provisions last)."
        : "";

    /// <summary>Pure preview of what keeping the prize needs in crew and fleet slots, including volunteers.</summary>
    public PrizeKeepForecast? QuotePrizeKeep()
    {
        if (Spoils is not { } spoils) return null;
        var prizeMin = spoils.Ship.Class.MinCrew;
        var flagMin = Flagship.MinCrew;
        var current = (int)Math.Floor(Player.Crew);
        var missing = Math.Max(0, prizeMin + flagMin - current);
        var takeable = Math.Min(Berths, spoils.Volunteers);
        var closesGap = missing > 0 && takeable >= missing;
        var fleetFull = FleetCount >= FleetCapacity;
        var canKeepAfter = !fleetFull && (missing == 0 || closesGap);
        string summary;
        if (missing > 0)
        {
            var head = $"Missing {missing} {(missing == 1 ? "hand" : "hands")} to keep her ({prizeMin} for the {spoils.Name} and {flagMin} for your flagship; {current} aboard).";
            var tail = closesGap && !fleetFull
                ? $" Accepting {takeable} willing {(takeable == 1 ? "hand" : "hands")} makes keeping her possible."
                : closesGap
                    ? $" Accepting {takeable} willing {(takeable == 1 ? "hand" : "hands")} closes the crew shortfall, but all {FleetCapacity} command slots are full."
                    : takeable > 0
                        ? $" Taking all {takeable} willing {(takeable == 1 ? "hand" : "hands")} still leaves you {missing - takeable} short."
                        : " No available volunteers can close the shortfall.";
            summary = head + tail;
        }
        else if (fleetFull)
        {
            summary = $"All {FleetCapacity} command slots are full (1 flagship, {State.Prizes.Count} alongside, {State.Cruises.Count} away, {HideoutGuards.Count()} guarding the hideout).";
        }
        else
        {
            summary = $"Ready to keep: {prizeMin} hands sail her regardless of damage ({flagMin} minimum stay on the flagship; {FleetCount} of {FleetCapacity} slots used).";
        }
        return new(prizeMin, flagMin, current, missing, takeable, closesGap, fleetFull, canKeepAfter, summary);
    }

    /// <summary>Pure preview of survivors and standing, word, fear or hideout effects for each capture fate.</summary>
    public string PrizeFatePreview(PrizeFate fate)
    {
        if (Spoils is not { } spoils) return "";
        var preview = fate switch
        {
            PrizeFate.Keep => $"{spoils.Ship.Class.MinCrew} of your men sail her in your wake, remaining cargo and all, until you sell her or make her your flagship.",
            PrizeFate.Sink => spoils.Held > 0
                ? "Her people go ashore in the boats (survivors spared). Remaining cargo and guns go down with her; keeping your terms raises your Word, with no extra standing, fear or hideout change."
                : "Her people go ashore in the boats (survivors spared). Remaining cargo and guns go down with her; no extra standing, word, fear or hideout change.",
            PrizeFate.LetGo => !spoils.Vessel.Spared
                ? $"Her surviving crew sails her away. {Of(spoils.Nation)} standing improves slightly and your Word rises."
                    + (HomeCove is { } cove ? $" Released prisoners add 10 hideout exposure at {cove.Name} (scaled by secrecy)." : "")
                : "Her surviving crew sails her away again. No repeat standing, word or hideout exposure change.",
            PrizeFate.NoQuarter => $"No survivors from the surrendered crew. Fear rises sharply, Word falls, and {Of(spoils.Nation)} standing drops further. Nobody survives to expose a hideout.",
            _ => "",
        };
        return fate is PrizeFate.LetGo or PrizeFate.Sink or PrizeFate.NoQuarter ? preview + PrizeDeclineWarning() : preview;
    }

    /// <summary>Takes what you agreed to leave them.</summary>
    public Reply BreakTerms()
    {
        if (Spoils is not { Held: > 0 } spoils) return Reply.No("There are no terms to break.");
        var taken = spoils.Held;
        spoils.Held = 0;
        Company.Chest += taken;
        State.Deeds.Plunder += taken;
        GiveWord(-Repute.TermsBroken, $"You gave the {spoils.Name} terms, and then emptied their chests");
        return Reply.Yes($"{taken:0} pesos more, and nobody looks you in the eye.");
    }

    public Reply TakeMen(int men)
    {
        if (Spoils is not { } spoils) return Reply.No("There is no prize.");
        men = Math.Min(men, Math.Min(spoils.Volunteers, Berths));
        if (men <= 0) return Reply.No(spoils.Volunteers == 0 ? "Nobody aboard her wants to join you." : "Your ship has no room for more men.");
        spoils.Volunteers -= men;
        // A released vessel keeps only the hands who actually stayed aboard her.
        spoils.Ship.Fit(crew: spoils.Ship.Crew - men);
        spoils.Vessel.Crew = spoils.Ship.Crew;
        Player.Fit(crew: Player.Crew + men);
        CountShares();
        return Reply.Yes($"{men} men join you.");
    }

    /// <summary>Why the prize can't be kept. Null when she can.</summary>
    public string? CannotKeep => QuotePrizeKeep() is not { } forecast ? "There is no prize."
        : forecast.MissingHands > 0 ? forecast.Summary
        : forecast.FleetFull ? "You already command six ships, counting cruises and hideout guards." : null;

    public Reply DecidePrize(PrizeFate fate)
    {
        if (Spoils is not { } spoils) return Reply.No("There is no prize.");
        if (!Enum.IsDefined(fate)) return Reply.No("Choose a valid fate for the prize.");
        if (fate == PrizeFate.Keep && CannotKeep is { } why) return Reply.No(why);
        if (fate == PrizeFate.NoQuarter && State.Flag.Kind != Colours.Red) return Reply.No("No quarter belongs only to the red flag.");
        var (vessel, ship) = (spoils.Vessel, spoils.Ship);
        Spoils = null;
        if (spoils.Held > 0 && fate != PrizeFate.NoQuarter) GiveWord(Repute.TermsKept, $"You kept your terms with the {vessel.Name}");
        var loss = "";
        if (fate != PrizeFate.Keep && TrimCargo() is { Count: > 0 } shed)
        {
            var notice = $"Jettisoned {DescribeExcess(shed)} from your fleet.";
            Note(LogKind.Sea, notice);
            loss = " " + notice;
        }
        if (fate == PrizeFate.LetGo)
        {
            if (vessel.Dispatch?.Purpose is Consignment.Payroll or Consignment.Treasure) vessel.Gold = spoils.Held;
            ship.Fate = Fate.Afloat;
            Note(LogKind.Sea, $"You let the {vessel.Name} go on her way.");
            // It is a good story once.
            if (!vessel.Spared)
            {
                ExposeHideout(10, $"Released prisoners from the {vessel.Name} talked about the cove.");
                Please(vessel.Nation, Rules.Data.Standing.Capture * 0.5, $"You spared the {vessel.Name} and her people");
                GiveWord(Repute.Spared, $"The people of the {vessel.Name} tell how you let them go");
            }

            vessel.Spared = true;
            vessel.Doubt = double.MaxValue;
            // Surrender satisfies a hunt. A released ship can still deliver her cargo and orders.
            if (Concerning(vessel) is { Kind: Errand.Hunt } wanted) Finish(wanted, $"The {vessel.Name} struck to you, and carries nothing worth having");
            World.Captains.First(c => c.Ship == ship).Avoid(20);
            return Reply.Yes("She makes sail." + loss);
        }

        if (fate == PrizeFate.Keep)
        {
            foreach (var (good, tons) in vessel.Cargo) Company.Cargo[good] += tons;
            Player.Fit(crew: Player.Crew - ship.Class.MinCrew);
            State.Prizes.Add(new Prize
            {
                Name = vessel.Name, Kind = vessel.Kind, Hull = ship.Hull, Sails = ship.Sails, Guns = ship.Guns,
                Ship = -1, Fittings = [.. spoils.Fittings],
            });
            Note(LogKind.Sea, $"{ship.Class.MinCrew} of your men take over the {vessel.Name}. Give an officer command in port to keep her at division.");
        }
        else if (fate == PrizeFate.NoQuarter)
        {
            Note(LogKind.Battle, $"You give no quarter. Nobody from the {vessel.Name} will tell of it, and everybody will hear.");
            SpreadFear(Repute.NoQuarter, $"You killed the people of the {vessel.Name} after they gave up");
            GiveWord(-Repute.Butchery, $"You killed the people of the {vessel.Name} after they gave up");
            Lower(vessel.Nation, Rules.Data.Standing.Sink, $"You murdered the people of the {vessel.Name}");
        }
        else Note(LogKind.Sea, $"You open the {vessel.Name}'s seams and put her people ashore in the boats.");

        Lose(vessel, byPlayer: true);
        World.Remove(ship);
        return Reply.Yes(fate == PrizeFate.Keep ? "She is yours." : "She settles and is gone." + loss);
    }

    // Defeat

    /// <summary>Your ship is gone. With a prize left you shift your flag to her. Without one you are taken, or left on a beach.</summary>
    internal void Defeated(Ship? by, bool sunk)
    {
        var enemy = by is null ? null : VesselOf(by);
        var name = State.Flagship;
        var where = Nearest(Player.Position);
        var why = enemy is null ? $"The {name} went down off {where}."
            : sunk ? $"The {enemy.Name}'s guns sank the {name} off {where}."
            : $"The men of the {enemy.Name} took the {name} off {where}.";
        State.Deeds.Losses++;
        struck.Clear();
        rescues.Clear();
        if (enemy is not null && by is not null) by.Fate = by.Fate == Fate.Sunk ? Fate.Sunk : Fate.Afloat;
        var lost = Company.Chest;
        var equipment = EquipmentManifest();

        if (State.Prizes.Count > 0)
        {
            // The best of your prizes picks you up, with those who could swim.
            var next = State.Prizes.MaxBy(p => Rules.Ships[p.Kind].Crew)!;
            var prizeHands = PrizeCrew(next);
            var rescued = Math.Min(Math.Max(0, CarryingCrewLimit(next.Kind, next.Fittings) - prizeHands), Math.Floor(Player.Crew * 0.4));
            var saved = prizeHands + rescued;
            var missing = Player.Crew - rescued;
            var cargoBefore = Company.Cargo.Values.Sum();
            var stripped = State.Fittings.ToArray();
            Mourn(missing);
            var at = Player.Position;
            ClearTheSea();
            State.Prizes.Remove(next);
            State.Fittings = [.. next.Fittings];
            var ship = World.AddShip(Rules.Ships[next.Kind], at, Player.Heading, next.Kind);
            World.TakeCommand(ship, keepOld: false);
            ship.Fit(next.Hull, next.Sails, saved, next.Guns);
            State.Flagship = next.Name;
            EquipFleet();
            Company.Chest = Math.Floor(lost * 0.5);
            TrimCargo();
            SetSpirits();
            State.Peace = Math.Max(State.Peace, Day + Rules.Data.Meeting.QuietDays);
            var nextVoyage = $"The {next.Name} was your largest prize by crew space. Her {prizeHands:0} hands brought {rescued:0} survivors aboard, for {saved:0} hands in all. "
                + $"You kept {Company.Chest:0} pesos in the chest. {ReportEquipment(equipment, [])}";
            List<string> gone = [$"{name}, your former flagship", $"{missing:0} hands from the {name}", $"{lost - Company.Chest:0} pesos of undivided plunder"];
            var lostCargo = cargoBefore - Company.Cargo.Values.Sum();
            if (lostCargo > .005) gone.Add($"{lostCargo:0.#} t of cargo and stores");
            if (stripped.Length > 0) gone.Add($"Former flagship fittings — {string.Join(", ", stripped.Select(FittingName))}");
            Note(LogKind.Battle, $"{why} {nextVoyage}");
            Loss = new LossReport($"You have lost the {name}", why, gone, 0, nextVoyage);
            return;
        }

        var taken = enemy is not null && enemy.Nation != Nation.Pirates && !sunk;
        Note(LogKind.Battle, why);
        Scene = Captivity(why, name, taken ? enemy!.Nation : null, lost, equipment, LoseGear(divided: false));
    }

    private Decision Captivity(string why, string ship, Nation? captor, double lost, string[] equipment, string[] lostGear)
    {
        var tuning = Rules.Data.Loss;
        var ransom = Math.Round(tuning.Ransom + SpendableFortune * tuning.RansomShare);
        var (days, tries) = (0.0, 0);
        var gear = Tier(captor is null ? Gear.Signal : Gear.Lockpicks);
        var tryDays = Math.Ceiling(tuning.TryDays * (1 - .20 * gear));
        var signal = gear switch { 1 => "Flash your signal mirror", 2 => "Raise your signal flare", _ => "Keep a fire burning" };
        var escape = gear > 0 ? "Open the cell lock" : "Try to escape";
        double EscapeChance() => Math.Clamp(tuning.EscapeChance + tries * .25 + gear * .13 - DifficultyPressure, 0, .95);
        var help = State.Officers.Where(o => o.Loyalty >= 75 && IsAboard(o)).MaxBy(o => o.Loyalty);
        var red = State.Flag.Kind == Colours.Red;

        double Elapsed(double time) => help is null ? time : time - Math.Floor(time / 3);
        double Additional(double time) => Elapsed(days + time) - Elapsed(days);

        void Home(string how)
        {
            if (help is not null)
            {
                var saved = days - Elapsed(days);
                days -= saved;
                how += $" {help.Name} found you and saved you {saved:0} days.";
            }
            var laden = Company.Cargo.Values.Sum();
            var fittingsLost = State.Fittings.Select(FittingName).ToArray();
            List<string> gone = [$"The {ship}, her {Player.Guns} guns and {Player.Crew:0} hands",
                $"{lost:0} pesos taken from the company chest"];
            if (laden >= 1) gone.Add($"{laden:0} tons of cargo");
            if (fittingsLost.Length > 0) gone.Add($"Ship fittings — {string.Join(", ", fittingsLost)}");
            gone.AddRange(lostGear);
            var before = Day;
            StartAgain(captor, days, lost, help is not null);
            var actualDays = (int)Math.Round(Day - before);
            var seaChest = ReportEquipment(equipment, lostGear);
            var stashNote = State.CrewStash is { } stash
                ? $" At {PlaceName(stash.Port)}, choose Reunite with crew’s saved property to claim {stash.Gold:0} pesos, {stash.Cargo.Values.Sum():0.#} t of cargo, {stash.Fittings.Count} fittings"
                    + (stash.Prize is { } tender ? $" and the tender {tender.Name}." : ".")
                : "";
            var officersNote = State.Officers.Count > 0
                ? $" Remaining officers — {string.Join(", ", State.Officers.Select(o => $"{o.Name} ({Duty(o.Job).ToLowerInvariant()})"))}."
                : "";
            var next = $"{how} On {Date:d MMMM yyyy}, you are at {PlaceName(State.InPort!)} with the {State.Flagship}, "
                + $"{Player.Crew:0} hands and {Company.Cargo[Good.Provisions]:0.#} t of provisions.{stashNote}{officersNote}";
            if (seaChest.Length != 0) next += $" {seaChest}";
            Note(LogKind.Sea, $"After {actualDays:0} days. {next}");
            Loss = new LossReport(captor is null ? "Marooned" : $"A prisoner of {Of(captor.Value)}", why, gone, actualDays, next);
        }

        SceneStep Face(string story)
        {
            if (lostGear.Length > 0) story += $" Lost before this chance to escape: {string.Join(", ", lostGear)}.";
            if (gear > 0) story += $" You still have your {GearName(captor is null ? Gear.Signal : Gear.Lockpicks, gear).ToLowerInvariant()}.";
            if (help is not null) story += $" {help.Name} is looking for you. Their help cuts a third off the waiting time.";
            if (tries > 0)
            {
                var pendingDate = ReportDay(Math.Min(World.DayLimit, Day + Elapsed(days)));
                story += $" {Elapsed(days):0} days have passed ({pendingDate:d MMMM yyyy}). {(captor is not null ? $"Your wounds need about {WoundDays} more {(WoundDays == 1 ? "day" : "days")} to heal. " : "")}Your next chance is now {EscapeChance():P0}.";
            }
            var chance = EscapeChance();
            var last = days + tryDays >= tuning.MostDays;
            var ransomLate = days + tuning.RansomDays >= tuning.MostDays;
            var ransomShortfall = ProtectedSavings >= 1
                ? $"Your spendable fortune is only {SpendableFortune:0} pesos (protected savings cannot pay ransom)."
                : $"Your spendable fortune is only {SpendableFortune:0} pesos.";
            var nominalWait = help is not null ? $" (from {tuning.MostDays - days:0} nominal days)" : "";
            var workings = $"Base {tuning.EscapeChance:P0}"
                + (tries > 0 ? $" · Prior tries +{tries * .25:P0}" : "")
                + (gear > 0 ? $" · {(captor is null ? "Signal" : "Lockpicks")} +{gear * .13:P0}" : "")
                + (DifficultyPressure != 0 ? $" · Difficulty {-DifficultyPressure:+0%;-0%;0%}" : "")
                + $" · Cap 95% · {tryDays:0} nominal days/try (max {tuning.MostDays:0} d)";
            return captor is { } nation
                ? new SceneStep($"In irons at {PlaceName(Homes(nation)[0])}", story,
                [
                    new("ransom", $"Pay {ransom:0} pesos", $"They let you go after {Additional(tuning.RansomDays):0} more days. You have {SpendableFortune:0} spendable pesos.", Closed: red ? "You sailed under the red flag. They won't take your money." : ransomLate ? "They will release you sooner than a ransom letter would arrive." : SpendableFortune < ransom ? ransomShortfall : null),
                    new("escape", escape, $"{Additional(tryDays):0} days · {chance:P0} chance. Each try adds +25% up to 95%.", chance, workings, last ? "They have moved you to the deepest cell. It won't be long now." : null),
                    new("wait", "Wait it out", $"They tire of feeding you within {Additional(tuning.MostDays - days):0} days{nominalWait}."),
                ])
                : new SceneStep("Cast up on a beach", story,
                [
                    new("fire", signal, $"{Additional(tryDays):0} days · {chance:P0} chance a friendly ship notices.", chance, workings, last ? "A ship is due to put in for water soon." : null),
                    new("boat", "Build a boat", $"Sure to work, but it takes {Additional(tuning.TryDays * 2):0} days with these tools.", Closed: days + tuning.TryDays * 2 > tuning.MostDays ? "You are too weak for it now." : null),
                    new("wait", "Wait for a passing ship", $"Somebody has to put in for water within {Additional(tuning.MostDays - days):0} days{nominalWait}."),
                ]);
        }

        return new Decision(captor is null ? "Marooned" : "Taken prisoner", Face(captor is null
            ? $"{why} You crawl out of the surf."
            : $"{why} They have your ship, the chest and you."), choice =>
        {
            switch (choice)
            {
                case "ransom":
                    days += tuning.RansomDays;
                    Company.Fortune -= ransom;
                    return (null, () => Home($"You paid {ransom:0} pesos and walked out of the gate."));
                case "boat":
                    days += tuning.TryDays * 2;
                    return (null, () => Home("Your boat leaked the whole way, but it got you there."));
                case "wait":
                    days = tuning.MostDays;
                    return (null, () => Home(captor is null ? "A turtling sloop took you off in the end." : "They opened the door one morning and told you to go."));
            }

            var worked = luck.Chance(EscapeChance());
            days += tryDays;
            tries++;
            if (worked)
            {
                var how = captor is null
                    ? (gear > 0 ? "A fishing boat spotted your signal." : "A fishing boat saw your smoke.")
                    : (gear > 0 ? "You opened the lock and slipped away on a moonless night." : "You went over the wall on a moonless night.");
                return (null, () => Home(how));
            }
            if (captor is not null) WoundCaptain("trying to escape");
            return (Face(captor is null ? "A sail passed far out and never turned." : "They caught you at the water gate. You start to learn the new guard's habits."), null);
        });
    }

    /// <summary>A small ship and a few men, in the nearest place that will have you. The world has moved on meanwhile.</summary>
    private void StartAgain(Nation? captor, double days, double lostChest, bool loyalOfficer)
    {
        var start = Rules.Data.Start;
        var fittingsBefore = State.Fittings.ToList();
        var cargoBefore = Company.Cargo.ToDictionary(c => c.Key, c => c.Value);
        var prizesBefore = State.Prizes.ToList();
        var moraleBefore = Company.Morale;

        ClearTheSea();
        State.Prizes.Clear();
        State.Fittings.Clear();
        Company.Chest = 0;
        foreach (var good in Goods) Company.Cargo[good] = 0;
        if (captor is { } nation && State.Standing[nation] <= Rules.Data.Standing.Hostile)
        {
            State.Standing[nation] = Rules.Data.Standing.Hostile + 10;
            Note(LogKind.Nation, $"{Of(nation)}: better. You have served your time.", $"now {State.Standing[nation]:0} of 100");
        }

        var port = Rules.Data.Towns.Keys.Where(k => Refusal(k) is null).MinBy(k => (Rules.Chart.Places[k] - Player.Position).Length)!;
        if (captor is not null)
            StashCrewProperty(port, lostChest, fittingsBefore, cargoBefore, prizesBefore, loyalOfficer, moraleBefore);
        else
            State.CrewStash = null;
        var harbour = Rules.Chart.Map.Harbours[port];
        var ship = World.AddShip(Rules.Ships[start.Ship], harbour.Anchorage(), harbour.Seaward, start.Ship);
        World.TakeCommand(ship, keepOld: false);
        ship.Fit(crew: 1);
        EquipFleet();
        State.InPort = port;
        Pass(days);
        ship.Fit(crew: Rules.Data.Loss.Crew);
        State.Flagship = NewName();
        Company.Cargo[Good.Provisions] = start.Provisions;
        Company.Repute = Math.Max(0.9, Company.Repute);
        NewVoyage(Rules.Data.Crew.Content + 15);
        State.Peace = Day + start.Grace;
        State.Ports[port].Charity = false;
    }

    private string NewName()
    {
        string[] names = ["Second Chance", "Patience", "Penance", "Lazarus", "Tomorrow", "Good Hope"];
        return names[Math.Min(names.Length - 1, Math.Max(0, State.Deeds.Losses - 1) % names.Length)];
    }
}

/// <summary>What a defeat cost and why, for the display to show once.</summary>
/// <param name="Next">Where you are now. Null when you are still at sea.</param>
public sealed record LossReport(string Title, string Why, IReadOnlyList<string> Lost, int Days, string? Next);

/// <summary>Distinguishable opponent portrait, captain combat kit, venue and light for a confrontation scene.</summary>
public sealed record ConfrontationBrief(string? PortraitKey, string PortraitCaption, string KitSummary, bool HasUpgradedKit, string? Venue, string? Light);
