namespace OnTheAccount.Sim;

/// <summary>Being hunted, and the ways back from it.</summary>
public sealed partial class Career
{
    public bool Hostile(Nation nation) => State.Standing.TryGetValue(nation, out var standing) && standing <= Rules.Data.Standing.Hostile;

    /// <summary>What a nation has promised for you.</summary>
    public double Bounty(Nation nation) => Hostile(nation) ? Math.Round(-State.Standing[nation] * Rules.Data.Hunters.Bounty / 100) * 100 : 0;

    /// <summary>News of what you did reaches the nearest port that cares.</summary>
    private void Alarm(Nation nation, Vec2 at, double share = 1)
    {
        if (!IsCrown(nation)) return;
        var tuning = Rules.Data.Hunters;
        With(nation).Seen = new Sighting(at, Day);
        var port = Homes(nation).MinBy(h => (Rules.Chart.Places[h] - at).Length)!;
        if ((Rules.Chart.Places[port] - at).Length > tuning.Concern)
        {
            Note(LogKind.Nation, $"{Of(nation)} took notice at sea. No nearby port added local heat.");
            return;
        }
        var before = Shut(port);
        var market = State.Ports[port];
        var priorHeat = market.Heat;
        market.Heat += tuning.Heat * share;
        Note(LogKind.Nation, $"{PlaceName(port)} heard about your attack off its coast.", $"local heat {priorHeat:0.##} to {market.Heat:0.##}");
        if (!before && Shut(port) && !Hostile(nation))
            Note(LogKind.Nation, $"{PlaceName(port)} has had enough of you. It will shut its gates until things cool down, whatever the rest of {The(nation)} thinks.");
    }

    /// <summary>One port that won't have you, because of what you did off its own coast. A rank buys some patience.</summary>
    private bool Shut(string port) => Shut(State.Ports[port], RulerOf(port));

    private bool Shut(Port port, Nation ruler) =>
        port.Heat >= Rules.Data.Hunters.Shut + (IsCrown(ruler) ? With(ruler).Rank * 30 : 0);

    private void TendHunters()
    {
        var tuning = Rules.Data.Hunters;
        foreach (var port in State.Ports.Values) port.Heat = port.Heat < 1 ? 0 : port.Heat * Math.Pow(1 - tuning.Cooling, 1 / 30.4);
        foreach (var nation in Crowns)
        {
            var service = With(nation);
            var out_ = State.Vessels.Where(v => v.Hunting && v.Nation == nation).ToArray();
            if (!Hostile(nation))
            {
                if (Relieving(nation)) continue;
                foreach (var hunter in out_) Recall(hunter);
                continue;
            }

            if (Day < service.HunterAfter || Day < State.Peace || !Fresh(service)) continue;
            var wanted = HunterLimit(nation);
            if (out_.Length >= wanted || State.Vessels.Count(v => v.Hunting) >= tuning.MostInAll) continue;

            // Somebody who is a match for you and not too far off. They know roughly what you sail.
            var mine = Match(Player.Crew, Player.Guns);
            var ship = IdleHunterHulls(nation)
                .MinBy(v => Math.Abs(Math.Log(Match(v.Crew, v.Guns) / Math.Max(1, mine * 1.15))) * 3000 + (v.Position - service.Seen!.At).Length);
            if (ship is null) continue;
            service.HunterAfter = Day + tuning.EveryDays;
            (ship.Hunting, ship.Told) = (true, false);
            ship.SailsOn = Day;
            var dispatchedFrom = ship.From;
            SetOut(ship, Lair(nation, service.Seen!.At, dispatchedFrom));
            if (State.InPort == dispatchedFrom)
            {
                ship.Told = true;
                Note(LogKind.Nation, $"{Of(nation)} sent the {ship.Name} from {PlaceName(dispatchedFrom)} to search near {PlaceName(ship.To)}.");
            }
        }

        static double Match(double crew, double guns) => crew * 0.5 + guns * 3;
    }

    private bool Fresh(Service service) => service.Seen is { } seen && Day - seen.Day < Rules.Data.Hunters.SightingDays;

    private int HunterLimit(Nation nation)
    {
        var settings = Rules.Data.Hunters;
        return Math.Min(settings.Most, 1 + (int)((Rules.Data.Standing.Hostile - State.Standing[nation]) / settings.PointsEach));
    }

    private IEnumerable<Vessel> IdleHunterHulls(Nation nation) => State.Vessels
        .Where(v => v.Nation == nation && v.Trade == Trade.Warship && Idle(v) && IsPort(v.From));

    private void Recall(Vessel hunter) => (hunter.Hunting, hunter.Told) = (false, false);

    /// <summary>The port or passage nearest to where you were last seen.</summary>
    private string Lair(Nation nation, Vec2 at, string from) =>
        Homes(nation).Concat(Rules.Chart.Map.Passages.Keys).Where(k => k != from).MinBy(k => (Rules.Chart.Places[k] - at).Length)!;

    /// <summary>A hunter that finds nothing asks for news in port and tries again.</summary>
    private void SearchAgain(Vessel hunter)
    {
        var service = With(hunter.Nation);
        if (!Relieving(hunter.Nation) && (!Hostile(hunter.Nation) || !Fresh(service))) Recall(hunter);
        else hunter.SailsOn = Day + luck.Range(2, 6);
    }

    // The ways back

    /// <summary>What it costs to make peace with a nation from here. 0 when there is nothing to settle.</summary>
    public double Fine(Nation nation)
    {
        var tuning = Rules.Data.Standing;
        if (Here is not { } town || !State.Standing.TryGetValue(nation, out var now) || now >= tuning.AfterFine) return 0;
        if (town.Nation != nation && !town.Haven) return 0;
        var steep = (1 - now / Rules.Data.Amends.SteepAfter) * (1 + With(nation).Fines * Rules.Data.Amends.FineAgain);
        return Math.Round((tuning.AfterFine - now) * tuning.FinePerPoint * steep * (town.Haven ? tuning.GoBetween : 1));
    }

    public Reply PayFine(Nation nation)
    {
        var fine = Fine(nation);
        if (fine <= 0) return Reply.No("There is nothing to settle here.");
        if (fine > Purse) return Reply.No($"You have only {Purse:0} pesos.");
        Spend(fine);
        With(nation).Fines++;
        Settle(nation, Rules.Data.Standing.AfterFine, $"You paid {fine:0} pesos to settle the quarrel");
        var access = Here is { Haven: false } town && town.Nation == nation
            ? HarbourTerms(State.InPort!)
            : $"Standing is now {Rules.Data.Standing.AfterFine:0}; {Adjective(nation)} harbours reopen (merchants still require better standing, rank, disguise or Charm).";
        return Reply.Yes($"{Of(nation)} will let bygones be bygones, for {fine:0} pesos. {access}");
    }

    private void Settle(Nation nation, double standing, string why, bool coolPorts = true)
    {
        var before = State.Standing[nation];
        State.Standing[nation] = standing;
        With(nation).Lawful = 0;
        With(nation).Why = $"Better. {why}.";
        if (standing > before + 1e-6) RecordServiceNote(With(nation), favorable: true, why, standing - before);
        if (coolPorts)
            foreach (var port in Homes(nation)) State.Ports[port].Heat = Math.Min(State.Ports[port].Heat, Rules.Data.Hunters.Shut * 0.5);
        Note(LogKind.Nation, $"{Of(nation)}: better. {why}.", $"{before:0} to {standing:0} of 100");
    }

    public double EnvoyPrice(Nation nation) => Math.Round(Rules.Data.Amends.Envoy * (1 + Math.Max(0, -State.Standing[nation]) / 100));

    /// <summary>Why no envoy can go to a nation from here. Null when one can.</summary>
    public string? NoEnvoy(Nation nation) => Here is not { } town ? "You are at sea."
        : State.Standing[nation] >= 0 ? $"You have no quarrel with {The(nation)}."
        : town.Nation == nation ? "Speak to the governor yourself."
        : With(nation).Envoy ? $"An envoy is already on his way to {The(nation)}."
        : Bearer(nation) is null ? "No ship here can carry one. Ask again in a few days." : null;

    /// <summary>A ship in this harbour that would be let into that nation's chief port.</summary>
    private Vessel? Bearer(Nation nation) =>
        State.Vessels.FirstOrDefault(v => v.Trade == Trade.Merchant && Idle(v) && v.From == State.InPort && v.From != Capital(nation) && Welcome(v.Nation, Capital(nation)));

    /// <summary>Sends somebody to speak for you. He only helps if his ship gets there.</summary>
    public Reply SendEnvoy(Nation nation)
    {
        if (NoEnvoy(nation) is { } why) return Reply.No(why);
        var price = EnvoyPrice(nation);
        if (price > Purse) return Reply.No($"He asks {price:0} pesos, and you have {Purse:0}.");
        Spend(price);
        var ship = Bearer(nation)!;
        var to = Capital(nation);
        With(nation).Envoy = true;
        SetOut(ship, to, new Dispatch(to, Consignment.Envoy, WriteReport(ship.From, ship.Name), Recipient: nation));
        Note(LogKind.Nation, $"Your envoy sails for {PlaceName(to)} in the {ship.Name}.");
        return Reply.Yes($"The {ship.Name} takes him to {PlaceName(to)}. Everything depends on her getting there.");
    }

    /// <summary>Why a nation isn't offering you a pardon here. Null when it is.</summary>
    public string? NoPardon(Nation nation) => Here is not { } town || !Hostile(nation) ? "There is nothing to pardon."
        : town.Nation != nation && !town.Haven ? "Nobody here can speak for them."
        : !Crowns.Any(c => AtWar(c, nation)) ? $"{Of(nation)} is at peace, and has no need of you."
        : With(nation).NextPardon > Day ? $"They pardoned you once. They won't again before {ReportDay(With(nation).NextPardon):yyyy}."
        : State.Renown.Word < Rules.Data.Amends.PardonWord ? "Nobody would believe your promise." : null;

    /// <summary>A crown at war would rather have you quiet than hanged. You promise to leave its ships alone.</summary>
    public Reply AcceptPardon(Nation nation)
    {
        if (NoPardon(nation) is { } why) return Reply.No(why);
        var service = With(nation);
        (service.PardonUntil, service.NextPardon) = (Day + Rules.Data.Amends.PardonDays, Day + Rules.Data.Amends.PardonAgain);
        Settle(nation, Rules.Data.Amends.AfterPardon, $"You took its pardon, and promised to leave its ships alone until {ReportDay(service.PardonUntil):MMMM yyyy}");
        return Reply.Yes("You are a free captain again. See that you keep your promise.");
    }
}
