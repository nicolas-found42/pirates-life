namespace OnTheAccount.Sim;

/// <summary>Who is at war with whom, and what each nation makes of you.</summary>
public sealed partial class Career
{
    public static Nation[] Crowns { get; } = [Nation.England, Nation.France, Nation.Spain, Nation.Netherlands];

    private static bool IsCrown(Nation nation) => nation is Nation.England or Nation.France or Nation.Spain or Nation.Netherlands;

    public Service With(Nation nation) => State.Service[nation];

    // Relations

    public Pact? PactOf(Nation a, Nation b)
    {
        foreach (var pact in State.Pacts)
            if (pact.Between(a, b)) return pact;
        return null;
    }

    /// <summary>Pirates are at war with everyone, and the independent peoples with nobody else.</summary>
    public bool AtWar(Nation a, Nation b) => a != b && (a == Nation.Pirates || b == Nation.Pirates || PactOf(a, b)?.War == true);

    /// <summary>What the captain has been told, which may be old news.</summary>
    public bool ThoughtAtWar(Nation a, Nation b) => a != b && (a == Nation.Pirates || b == Nation.Pirates || PactOf(a, b)?.Heard == true);

    /// <summary>Nations at peace that share an enemy.</summary>
    public bool Allied(Nation a, Nation b) => Allied(a, b, AtWar);

    private static bool Allied(Nation a, Nation b, Func<Nation, Nation, bool> atWar) =>
        a != b && IsCrown(a) && IsCrown(b) && !atWar(a, b) && Crowns.Any(c => atWar(a, c) && atWar(b, c));

    /// <summary>The enemies and allies in the captain's latest news.</summary>
    public (Nation[] Foes, Nation[] Allies) ReportedRelations(Nation nation) =>
        (Crowns.Where(n => ThoughtAtWar(nation, n)).ToArray(), Crowns.Where(n => Allied(nation, n, ThoughtAtWar)).ToArray());

    /// <summary>The richest port a nation has here, where its orders arrive.</summary>
    public string Capital(Nation nation) => Homes(nation).MaxBy(k => Town(k).Purse * 100000 + Town(k).Population)!;

    private void DrawUpPacts()
    {
        var wars = FindEra(StartYear)?.Wars ?? Rules.Data.Wars;
        for (var i = 0; i < Crowns.Length; i++)
            for (var j = i + 1; j < Crowns.Length; j++)
            {
                var war = wars.Any(w => w.Contains(Crowns[i]) && w.Contains(Crowns[j]));
                State.Pacts.Add(new Pact { A = Crowns[i], B = Crowns[j], Crown = war, Heard = war });
            }

        foreach (var nation in Crowns) State.Service.TryAdd(nation, new Service());
    }

    /// <summary>Restores the state of diplomacy in saves made under older rules.</summary>
    private void CatchUpWithHistory()
    {
        if (State.Pacts.Count > 0)
        {
            // Older saves can have conflicting royal orders on the same route.
            var issued = Rules.Data.Diplomacy.History.Take(State.History);
            foreach (var pact in State.Pacts)
                if (issued.LastOrDefault(act => pact.Between(act.By, act.With)) is { } latest)
                    RetireCrownOrders(pact, latest);
            return;
        }

        // A career from before wars could change learns what has happened since it began.
        DrawUpPacts();
        foreach (var act in Rules.Data.Diplomacy.History)
        {
            if (act.Date > Date) break;
            State.History++;
            var pact = PactOf(act.By, act.With)!;
            (pact.Crown, pact.Heard) = (act.War, act.War);
        }
    }

    private void TendDiplomacy()
    {
        var tuning = Rules.Data.Diplomacy;
        while (State.History < tuning.History.Length && tuning.History[State.History] is var act && act.Date <= Date)
        {
            State.History++;
            RetireCrownOrders(PactOf(act.By, act.With)!);
            State.Decrees.Add(new Unsent(Day, new Decree(act.By, act.With, act.War)));
            Note(LogKind.Nation, $"Royal orders dated {act.Date:d MMM yyyy} were drawn up in Europe. Their terms take effect here on delivery.");
        }

        foreach (var pact in State.Pacts)
            if (pact.Local is { } local && pact.Until <= Day)
            {
                pact.Local = null;
                if (pact.Crown != local) Turned(pact, local ? "The governors' quarrel has blown over" : "The governors' truce has run out");
            }

        if (State.Calendar % 30 == 0)
            foreach (var pact in State.Pacts)
            {
                if (!luck.Chance(pact.War ? tuning.TruceChance : tuning.ReprisalChance * (Allied(pact.A, pact.B) ? 0.2 : 1)) || pact.Local is not null || State.Decrees.Any(d => pact.Between(d.Decree.By, d.Decree.With))) continue;
                var by = luck.Chance(0.5) ? pact.A : pact.B;
                Arrange(by, by == pact.A ? pact.B : pact.A, !pact.War);
            }

        foreach (var unsent in State.Decrees.Where(d => d.Due <= Day).ToArray())
            if (SendCourier(unsent.Decree)) State.Decrees.Remove(unsent);
    }

    /// <summary>New orders from Europe replace earlier royal orders for this pair of nations.</summary>
    private void RetireCrownOrders(Pact pact, CrownAct? keep = null)
    {
        bool Superseded(Decree decree) => decree.Local == 0 && pact.Between(decree.By, decree.With)
            && (keep is null || decree.By != keep.By || decree.War != keep.War);

        State.Decrees.RemoveAll(unsent => Superseded(unsent.Decree));
        foreach (var vessel in State.Vessels)
            if (vessel.Dispatch is { Decree: { } decree } dispatch && Superseded(decree))
                // Keep the voyage and any shipping report or contract tied to the ship.
                vessel.Dispatch = dispatch with { Purpose = Consignment.None, Decree = null };
    }

    /// <summary>Governors here agree something of their own, for a while.</summary>
    private void Arrange(Nation by, Nation with, bool war) =>
        State.Decrees.Add(new Unsent(Day, new Decree(by, with, war, Math.Round(luck.Range(Rules.Data.Diplomacy.LeastDays, Rules.Data.Diplomacy.MostDays)))));

    private bool SendCourier(Decree decree)
    {
        // Europe writes to its own governor. A governor who wants a truce writes to the other side.
        var to = Capital(decree.Local > 0 ? decree.With : decree.By);
        var ships = State.Vessels.Where(v => v.Trade == Trade.Warship && v.Nation == decree.By && Idle(v) && v.From != to).ToArray();
        var ship = decree.Local > 0 ? ships.FirstOrDefault(v => IsPort(v.From)) : ships.FirstOrDefault(v => !IsPort(v.From));
        if (ship is null) return false;
        SetOut(ship, to, new Dispatch(to, decree.War ? Consignment.War : Consignment.Peace, IsPort(ship.From) ? WriteReport(ship.From, ship.Name) : null, decree, Recipient: RulerOf(to)));
        if (State.InPort == ship.From) Note(LogKind.Nation, $"{DecreeTerms(decree)} aboard the {ship.Name}, bound for {PlaceName(to)}.");
        return true;
    }

    /// <summary>In port with no orders of her own.</summary>
    private bool Idle(Vessel vessel) => vessel is { Lying: true, Hunting: false, Dispatch: null, MinorHavenCall: null } && vessel.Id != State.Consort?.Vessel && !Promised(vessel);

    /// <summary>The courier is taken or lost, and the crown writes again.</summary>
    private void Astray(Decree decree)
    {
        var due = Day + Rules.Data.Diplomacy.RetryDays * luck.Range(0.7, 1.4);
        State.Decrees.Add(new Unsent(due, decree with { Lost = decree.Lost + 1 }));
        if (State.InPort is { } here && Town(here).Nation == decree.By)
            Note(LogKind.Nation, $"Word from {Of(decree.By)} is that their orders failed to arrive. Replacement terms can sail from {ReportDay(due):d MMM yyyy}.");
    }

    /// <summary>A declaration or a treaty is read out, and counts from now on.</summary>
    internal void Proclaim(Decree decree)
    {
        var pact = PactOf(decree.By, decree.With)!;
        var before = pact.War;
        if (decree.Local > 0) (pact.Local, pact.Until) = (decree.War, Day + decree.Local);
        else (pact.Crown, pact.Local) = (decree.War, null);
        if (pact.War == before)
        {
            if (State.InPort is { } here && (Town(here).Nation == pact.A || Town(here).Nation == pact.B))
            {
                (pact.HeardOn, pact.HeardUntil) = (Day, pact.Local is not null ? pact.Until : null);
                Note(LogKind.Nation, $"Delivered terms confirmed the current {(pact.War ? "war" : "peace")} between {Of(pact.A)} and {The(pact.B)}.");
            }
            return;
        }
        Turned(pact, decree.Local > 0 ? decree.War ? "Their governors have fallen out" : "Their governors have agreed a truce" : decree.War ? "War is declared" : "Peace is signed");
    }

    private void Turned(Pact pact, string why)
    {
        pact.Since = Day;
        foreach (var port in new[] { Capital(pact.A), Capital(pact.B) })
            Record(State.Ports[port], $"{why}: {Of(pact.A)} and {The(pact.B)} are at {(pact.War ? "war" : "peace")}");

        if (!pact.War)
        {
            // What was done under a commission is war, and a peace buries most of it.
            foreach (var (patron, victim) in new[] { (pact.A, pact.B), (pact.B, pact.A) })
            {
                var service = With(victim);
                if (With(patron).Rank == 0 || service.Lawful <= 0) continue;
                var back = Math.Min(service.Lawful * Rules.Data.Service.Forgiven, Math.Max(0, -State.Standing[victim]));
                service.Lawful = 0;
                Please(victim, back, $"Peace with {The(patron)}, and lawful prizes are forgiven", plain: true);
            }

            if (State.Divided is { } divided && pact.Between(divided.A, divided.B)) State.Divided = null;
        }

        AskForAChoice();

        if (State.InPort is { } here && (Town(here).Nation == pact.A || Town(here).Nation == pact.B)) HearOfWars(here);
    }

    /// <summary>What people in port say about the wars. The nations concerned know at once, and the rest after a while.</summary>
    private void HearOfWars(string key)
    {
        foreach (var pact in State.Pacts)
        {
            if (pact.Heard == pact.War || Town(key).Nation != pact.A && Town(key).Nation != pact.B && Day - pact.Since < Rules.Data.Diplomacy.NewsDays) continue;
            pact.Heard = pact.War;
            (pact.HeardOn, pact.HeardUntil) = (Day, pact.Local is not null ? pact.Until : null);
            pact.NewlyHeard = true;
            var until = pact.Local is not null ? $" The governors here arranged it, and it holds until {ReportDay(pact.Until):MMMM yyyy}." : "";
            Note(LogKind.Nation, $"{Of(pact.A)} and {The(pact.B)} are at {(pact.War ? "war" : "peace")}.{until}");
        }

        if (State.Divided is { } divided && PactOf(divided.A, divided.B)!.Heard && !divided.Told)
        {
            State.Divided = divided with { Told = true };
            Note(LogKind.Nation, $"{Of(divided.A)} and {The(divided.B)} both count on you, and they are at war. {LoyaltyReport(divided)}");
        }

        foreach (var hunter in State.Vessels.Where(v => v is { Hunting: true, Told: false } && Day >= v.SailsOn + 5))
        {
            hunter.Told = true;
            Note(LogKind.Nation, $"Word is that {The(hunter.Nation)} has sent the {hunter.Name}, {Sort(hunter)}, to find you.");
        }
    }

    public DateOnly ReportDay(double day) => OpeningDate(StartYear).AddDays((int)day);

    // Standing

    /// <summary>True when some crown's commission covers an attack on this nation, as far as you had heard.</summary>
    public bool Lawful(Nation target) => !Outlawed && Crowns.Any(c => With(c).Rank > 0 && c != target && (AtWar(c, target) || ThoughtAtWar(c, target)));

    /// <summary>A pardon binds you even if another crown has already sent you after one of these ships.</summary>
    public bool HasPardon(Nation nation) => IsCrown(nation) && With(nation).PardonUntil > Day;

    /// <summary>What attacking a ship would mean for your promises. Null when you have made none that matter.</summary>
    public string? Licence(Vessel vessel)
    {
        if (IsMendozaShip(vessel)) return $"{MendozaName} holds your sweetheart aboard";
        if (vessel.Nation == Nation.Pirates) return null;
        if (Concerning(vessel) is { Kind: Errand.Escort }) return "In your care";
        if (HasPardon(vessel.Nation)) return $"You promised {The(vessel.Nation)} to leave her alone";
        if (Wanted(vessel)) return "The one you were sent for";
        if (!Crowns.Any(c => With(c).Rank > 0)) return null;
        return IsCrown(vessel.Nation) && With(vessel.Nation).Rank > 0 ? $"{Of(vessel.Nation)} counts on you to protect her"
            : Lawful(vessel.Nation) ? "Your commission covers her" : Outlawed ? "No commission covers this flag" : "Your commission doesn't cover her";
    }

    /// <summary>The same for harm to one ship, which may be somebody you were asked to deal with.</summary>
    /// <param name="stale">Her enemies have thanked you for this already, on the same voyage.</param>
    private void Offend(Vessel vessel, double points, string why, bool stale = false) => Offend(vessel.Nation, points, why, wanted: Wanted(vessel), stale: stale);

    /// <summary>Lowers your name with a nation. Its enemies, its allies and whoever gave you a commission all have a view.</summary>
    private void Offend(Nation nation, double points, string why, bool rewardEnemies = true, bool wanted = false, bool stale = false)
    {
        if (!State.Standing.ContainsKey(nation)) return;
        var tuning = Rules.Data.Standing;
        var service = With(nation);
        var loss = points;
        var pardonBroken = false;
        if (rewardEnemies && HasPardon(nation))
        {
            pardonBroken = true;
            service.PardonUntil = 0;
            // Only the raid earns thanks from enemies or forgiveness when peace comes.
            loss += Rules.Data.Amends.Broken;
            GiveWord(-Rules.Data.Renown.PardonBroken, $"You promised to leave {Adjective(nation)} ships alone");
        }

        var lawful = rewardEnemies && (Lawful(nation) || wanted && !Outlawed);
        if (lawful) service.Lawful += points;
        List<string> pleased = [], figures = [], notes = [];
        if (rewardEnemies)
            foreach (var other in Crowns)
            {
                if (other == nation) continue;
                var sworn = With(other).Rank > 0;
                if (AtWar(other, nation))
                {
                    if (stale) continue;
                    if (!Outlawed)
                    {
                        var (was, now) = Raise(other, points * (sworn && lawful ? Rules.Data.Service.LawfulThanks : tuning.EnemyThanks), $"{why}, and {The(nation)} is the enemy");
                        if (now - was < 0.5) continue;
                        pleased.Add(Of(other));
                        figures.Add($"{Of(other)} {was:0} to {now:0}");
                    }
                    else if (sworn) Lower(other, points * tuning.EnemyThanks, "You hold its commission, and sail under a pirate's flag");
                }
                else if (sworn && !lawful) Lower(other, points * Rules.Data.Service.Breach, $"{why}, against your commission. {Of(nation)} is no enemy of {The(other)}");
                else if (Allied(other, nation)) Lower(other, points * tuning.AlliesMind, $"{Of(nation)} is its ally, and {LowerFirst(why)}");
            }

        var thanks = pleased.Count == 0 ? "" : $" {string.Join(pleased.Count == 2 ? " and " : ", ", pleased)} {(pleased.Count == 1 ? "thinks" : "think")} better of you.";
        Lower(nation, loss, why, friend: true, aside: thanks, figures: string.Join(", ", figures), baseOffense: points, pardonBroken: pardonBroken);
    }

    private double LowerDelta(Nation nation, double points, bool friend = true)
    {
        if (!IsCrown(nation)) return 0;
        var before = State.Standing[nation];
        var twice = friend ? Rules.Data.Standing.Betrayal : 1;
        var goodwill = Math.Min(Math.Max(0, before), points * twice);
        var now = Math.Max(-100, before - goodwill - (points - goodwill / twice));
        return now - before;
    }

    private double TransferPatronDelta(Nation previous, Nation crown, double capture)
    {
        if (!IsCrown(crown)) return 0;
        var before = State.Standing[crown];
        var now = before;
        var offence = capture * 3;
        var sworn = With(crown).Rank > 0;
        if (AtWar(crown, previous))
        {
            if (!Outlawed)
            {
                var enemy = offence * (sworn && Lawful(previous) ? Rules.Data.Service.LawfulThanks : Rules.Data.Standing.EnemyThanks);
                if (now > 0) enemy *= 1 - now / 150;
                now = Math.Min(100, now + enemy);
            }
            else if (sworn)
                now = Math.Max(-100, now - offence * Rules.Data.Standing.EnemyThanks);
        }
        now = Math.Min(100, now + capture * 1.25);
        return now - before;
    }

    /// <param name="friend">True for real harm, which counts double against as much goodwill as there was.</param>
    private void Lower(Nation nation, double points, string why, bool quiet = false, bool friend = false, string aside = "", string figures = "", double? baseOffense = null, bool pardonBroken = false)
    {
        if (!IsCrown(nation)) return;
        var (before, hostile) = (State.Standing[nation], Rules.Data.Standing.Hostile);
        var twice = friend ? Rules.Data.Standing.Betrayal : 1;
        var goodwill = Math.Min(Math.Max(0, before), points * twice);
        var now = Math.Max(-100, before - goodwill - (points - goodwill / twice));
        State.Standing[nation] = now;
        var service = With(nation);
        service.Why = $"Worse. {why}.";
        var shut = before > hostile && now <= hostile;
        var offensePrefix = baseOffense is { } basePts
            ? $"base −{basePts:0.##}{(pardonBroken ? $" + pardon breach −{Rules.Data.Amends.Broken:0}" : "")}; "
            : "";
        if (!quiet || shut)
        {
            if (now < before - 1e-6) RecordServiceNote(service, favorable: false, why, now - before);
            Note(LogKind.Nation, $"{Of(nation)}: worse. {why}.{(shut ? " Its ports are shut to you and its warships will hunt you." : "")}{aside}",
                $"{offensePrefix}{before:0} to {now:0} of 100{(figures == "" ? "" : $"; {figures}")}");
        }
        if (service.Rank == 0 || now > Rules.Data.Service.Revoked) return;
        Note(LogKind.Nation, $"{Of(nation)}: your commission as {Rules.Data.Service.Ranks[service.Rank - 1].Title} is revoked.");
        service.Rank = 0;
        if (State.Divided is { } divided && (divided.A == nation || divided.B == nation)) State.Divided = null;
        AskForAChoice();
        if (State.Consort is { } consort && State.Vessels.Find(v => v.Id == consort.Vessel)?.Nation == nation) Dismiss();
    }

    /// <param name="plain">Gives exactly the points named. Otherwise each point is harder to win than the last.</param>
    private void Please(Nation nation, double points, string why, bool plain = false)
    {
        if (!IsCrown(nation)) return;
        var (before, now) = Raise(nation, points, why, plain);
        if (now - before >= 0.5) Note(LogKind.Nation, $"{Of(nation)}: better. {why}.", $"{before:0} to {now:0} of 100");
    }

    private (double Before, double Now) Raise(Nation nation, double points, string why, bool plain = false)
    {
        var before = State.Standing[nation];
        if (!plain && before > 0) points *= 1 - before / 150;
        var now = Math.Min(100, before + points);
        State.Standing[nation] = now;
        if (NextRank(nation) is { } next && before < next.Standing && now >= next.Standing && WhyNoHonour(nation) is null)
            Note(LogKind.Nation, GovernorRecommendation(nation) is { } port
                ? $"Call at {PlaceName(port)}. {State.Ports[port].Governor} can make you {next.Title}."
                : $"A governor of {The(nation)} can make you {next.Title} when you find an open harbour.");
        if (now - before < 0.5) return (before, now);
        var service = With(nation);
        service.Why = $"Better. {why}.";
        RecordServiceNote(service, favorable: true, why, now - before);
        return (before, now);
    }

    private void FadeStanding()
    {
        var tuning = Rules.Data.Standing;
        var fade = tuning.FadePerMonth / 30;
        foreach (var nation in Crowns)
        {
            var now = State.Standing[nation];
            var kept = With(nation).Rank is > 0 and var rank ? Rules.Data.Service.Ranks[rank - 1].Standing * Rules.Data.Service.Kept : 0;
            if (now >= 0 && now <= kept) continue;
            State.Standing[nation] = now > 0 ? Math.Max(kept, now - fade) : Math.Min(0, now + fade);
            if (now <= tuning.Hostile && State.Standing[nation] > tuning.Hostile)
                Note(LogKind.Nation, $"{Of(nation)}: no longer hunting you. Time has cooled the quarrel.", $"{State.Standing[nation]:0} of 100");
        }
    }

    // Rank

    public RankData? RankOf(Nation nation) => IsCrown(nation) && With(nation).Rank is > 0 and var rank ? Rules.Data.Service.Ranks[rank - 1] : null;
    public RankData? NextRank(Nation nation) => IsCrown(nation) && With(nation).Rank < Rules.Data.Service.Ranks.Length ? Rules.Data.Service.Ranks[With(nation).Rank] : null;

    /// <summary>Your rank with whoever governs the port you are in.</summary>
    private RankData? RankHere => Here is { Haven: false } town ? RankOf(town.Nation) : null;

    /// <summary>Why a nation won't raise you now. Null when any of its governors will.</summary>
    public string? WhyNoHonour(Nation nation)
    {
        if (NextRank(nation) is not { } next) return "There is no higher rank out here.";
        var now = State.Standing[nation];
        if (now < next.Standing)
        {
            var shown = Math.Abs(now - Math.Truncate(now)) < 1e-9
                ? $"{now:0}"
                : $"{Math.Min(Math.Floor(now * 10) / 10, next.Standing - 0.1):0.#}";
            return $"{next.Title} at {next.Standing:0}. You stand at {shown}.";
        }
        return With(nation).Rank >= Rules.Data.Service.Capped && Rival(nation) is { } rival
            ? $"{Of(nation)} caps a {RankOf(rival)!.Title} of {The(rival)} at {Rules.Data.Service.Ranks[Rules.Data.Service.Capped - 1].Title} while they are at war." : null;
    }

    /// <summary>A nation at war with this one that already holds you high.</summary>
    private Nation? Rival(Nation nation) => Crowns.Where(c => AtWar(c, nation) && With(c).Rank >= Rules.Data.Service.Exclusive).Select(c => (Nation?)c).FirstOrDefault();

    /// <summary>What a letter of marque costs here. Crowns charge more for a captain who already serves others.</summary>
    public double LetterPrice(Nation nation) => With(nation).Rank > 0 ? 0
        : Rules.Data.Service.Letter[Math.Min(Rules.Data.Service.Letter.Length - 1, Crowns.Count(c => c != nation && With(c).Rank > 0))];

    /// <summary>The governor here raises you one step.</summary>
    public Reply AcceptHonour()
    {
        if (Here is not { Haven: false } town || !IsCrown(town.Nation)) return Reply.No("There is nobody here to grant it.");
        var nation = town.Nation;
        if (WhyNoHonour(nation) is { } why) return Reply.No(why);
        var price = LetterPrice(nation);
        if (price > Purse) return Reply.No($"The letter costs {price:0} pesos, and you have {Purse:0}.");
        Spend(price);
        var service = With(nation);
        if (service.HighestRank < service.Rank) service.HighestRank = service.Rank;
        service.Rank++;
        var first = service.Rank > service.HighestRank;
        var grantedAcres = AwardRankLand(service);
        var rank = RankOf(nation)!;
        if (first) RecordPromotionCeremony(nation, service.Rank, rank, HerePort.Governor, State.InPort!, grantedAcres);
        var landNote = grantedAcres > 0 ? $" Granted {grantedAcres} acres ({service.LandAcres:N0} acres total)." : "";
        Note(LogKind.Nation, $"{HerePort.Governor} makes you {rank.Title} of {The(nation)}. {rank.Benefit}.{landNote}", $"rank {service.Rank} of {Rules.Data.Service.Ranks.Length}");
        if (service.Rank == Rules.Data.Service.Exclusive)
            foreach (var enemy in Crowns.Where(c => AtWar(c, nation) && With(c).Rank > Rules.Data.Service.Capped))
                Reduce(enemy, $"You are {rank.Title} of {The(nation)}, its enemy");
        return Reply.Yes($"You are {rank.Title} of {The(nation)}. {rank.Benefit}.{landNote}");
    }

    private void Reduce(Nation nation, string why)
    {
        With(nation).Rank = Rules.Data.Service.Capped;
        Note(LogKind.Nation, $"{Of(nation)}: you are only {RankOf(nation)!.Title} now. {why}.");
    }

    /// <summary>Two nations at war both hold you high. They ask one question at a time, however many wars there are.</summary>
    private void AskForAChoice()
    {
        if (State.Divided is null && State.Pacts.Find(p => p.War && With(p.A).Rank >= Rules.Data.Service.Exclusive && With(p.B).Rank >= Rules.Data.Service.Exclusive) is { } pact)
            State.Divided = new Divided(pact.A, pact.B, Day + Rules.Data.Service.ChooseDays);
    }

    /// <summary>Chooses between two nations at war that both hold you high.</summary>
    public Reply DeclareFor(Nation nation)
    {
        if (State.Divided is not { } divided || divided.A != nation && divided.B != nation) return Reply.No("Nobody is asking you to choose.");
        if (Here?.Nation != nation) return Reply.No($"That has to be said to a governor of {The(nation)}.");
        var other = divided.A == nation ? divided.B : divided.A;
        State.Divided = null;
        Reduce(other, $"You declared for {The(nation)}");
        AskForAChoice();
        Please(nation, 5, "You chose its side when it mattered");
        return Reply.Yes($"{Of(nation)} will remember it.");
    }

    private void TendLoyalties()
    {
        if (State.Divided is not { } divided || Day < divided.Until) return;
        State.Divided = null;
        Reduce(State.Standing[divided.A] < State.Standing[divided.B] ? divided.A : divided.B, "You never chose between them");
        AskForAChoice();
    }

    // What the high ranks bring

    /// <summary>Why no warship will sail with you from here. Null when one will.</summary>
    public string? NoSupport => Here is not { } town || !IsCrown(town.Nation) || With(town.Nation).Rank < Rules.Data.Service.Exclusive ? "Only a Vice-Admiral may call on the fleet."
        : State.Consort is not null ? "A warship is with you already."
        : With(town.Nation).SupportAfter > Day ? $"The fleet can't spare another before {ReportDay(With(town.Nation).SupportAfter):MMMM yyyy}."
        : Spare(town.Nation) is null ? "Every warship is at sea." : null;

    /// <summary>The warship that would come, and the days she needs to get here.</summary>
    public (Vessel Ship, int Days)? Spare(Nation nation) => State.Vessels.Where(v => v.Trade == Trade.Warship && v.Nation == nation && Idle(v) && v.From != "")
        .Select(v => ((Vessel, int)?)(v, (int)Math.Ceiling((v.Position - Rules.Chart.Places[State.InPort!]).Length / 90))).MinBy(v => v!.Value.Item2);

    public Reply CallSupport()
    {
        if (NoSupport is { } why) return Reply.No(why);
        var (ship, days) = Spare(Here!.Nation)!.Value;
        var service = With(Here.Nation);
        State.Consort = new Consort(ship.Id, Day + days + Rules.Data.Service.SupportDays);
        service.SupportAfter = Day + days + Rules.Data.Service.SupportRest;
        (ship.From, ship.To, ship.Position) = (State.InPort!, State.InPort!, Player.Position);
        if (days > 0) Pass(days);
        Note(LogKind.Nation, $"The {ship.Name}, {Sort(ship)}, will sail with you until {ReportDay(State.Consort.Until):d MMMM yyyy}.");
        return Reply.Yes($"The {ship.Name} is at your orders{(days > 0 ? $", after {days} days' wait" : "")}.");
    }

    public Vessel? ConsortShip => State.Consort is { } consort ? State.Vessels.Find(v => v.Id == consort.Vessel) : null;

    /// <summary>Keeps her in company while her time lasts.</summary>
    private void KeepCompany()
    {
        if (State.Consort is not { } consort) return;
        if (ConsortShip is not { } ship) State.Consort = null;
        else if (Day >= consort.Until && World.Engagement is null) Dismiss();
        else
        {
            ship.Lying = false;
            if (ship.Ship >= 0) return;
            // A little way astern, so the two hulls don't start on top of each other.
            ship.Position = Rules.Chart.Clear(Player.Position - Vec2.FromBearing(Player.Heading, 70));
            if (ship.Way.Length == 0) ship.Way = [Player.Position];
        }
    }

    private void Dismiss()
    {
        if (ConsortShip is { } ship)
        {
            Note(LogKind.Nation, $"The {ship.Name} parts company and goes back to her station.");
            ship.To = Homes(ship.Nation).MinBy(h => (Rules.Chart.Places[h] - Player.Position).Length)!;
            (ship.Lying, ship.Along) = (false, 0);
            ship.Position = Rules.Chart.Clear(ship.Ship >= 0 ? World.Find(ship.Ship)!.Position : Player.Position);
            ship.Way = Rules.Chart.RouteFrom(ship.Position, ship.To);
            if (World.Captains.FirstOrDefault(c => c.Ship.Id == ship.Ship) is { } captain) (captain.Bound, captain.Behaviour) = (ship.To, Behaviour.Trader);
        }

        State.Consort = null;
    }

    /// <summary>Why you can't name the governor of a port. Null when you can.</summary>
    public string? NoNaming(string port) => Here is not { } town || !IsCrown(town.Nation) || With(town.Nation).Rank < Rules.Data.Service.Ranks.Length ? "Only a Lieutenant-Governor is asked."
        : !IsActivePort(port) ? "There is no operating harbour there in this era."
        : Town(port).Nation != town.Nation ? "It belongs to somebody else."
        : With(town.Nation).NameAfter > Day ? $"You have had your say until {ReportDay(With(town.Nation).NameAfter):MMMM yyyy}." : null;

    /// <summary>Has a governor of your choosing sent to a port. He travels like anyone else, and takes over when he gets there.</summary>
    public Reply NameGovernor(string port, Leaning leaning)
    {
        if (NoNaming(port) is { } why) return Reply.No(why);
        var nation = Here!.Nation;
        var ship = State.Vessels.Where(v => v.Nation == nation && v.Trade == Trade.Warship && Idle(v) && v.From != port && IsPort(v.From)).MinBy(v => (v.Position - Player.Position).Length);
        if (ship is null) return Reply.No("There is no ship to carry him. Ask again in a week or two.");
        With(nation).NameAfter = Day + Rules.Data.Service.NameDays;
        SetOut(ship, port, new Dispatch(port, Consignment.Governor, WriteReport(ship.From, ship.Name), null, leaning, Recipient: nation));
        Note(LogKind.Nation, $"Your choice for {PlaceName(port)} sails from {PlaceName(ship.From)} in the {ship.Name}.");
        return Reply.Yes($"The {ship.Name} sails for {PlaceName(port)} with your governor.");
    }
}
