namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private static readonly DiveSite[] SoundingStations = Enum.GetValues<DiveSite>();
    private static readonly Seabed[] BottomKinds = Enum.GetValues<Seabed>();
    private const int BearingInterval = 18;
    private const int NeededDivers = 4;
    private const double RoughWater = .28;
    private const double CastTime = .25;
    private const double DiveTime = .5;

    // Adjacent bearings share a drift corridor. The same bottom occurs once outside the corridor,
    // so neither the lead line nor the bearings alone can identify the wreck.
    private sealed record WreckBank(int Heading, int Corridor, int Strand, int Depth, Seabed Bottom)
    {
        public int Bearing(int station) => (Heading + BearingInterval * station) % 360;
        public bool SameBed(int station) => station % 2 == Strand;
        public int DepthAt(int station) => Depth + (SameBed(station) ? 0 : 2);
        public Seabed BottomAt(int station) => SameBed(station) ? Bottom : BottomKinds[((int)Bottom + 1) % BottomKinds.Length];
        public DiveSite Site => (DiveSite)(Corridor * 2 + Strand);
        public WreckBearing Lead => new(Bearing(Corridor * 2), Bearing(Corridor * 2 + 1), Depth, Bottom);
    }

    private static WreckBank Bank(TreasureHunt hunt)
    {
        var random = new SimRandom(hunt.Seed ^ 0x4543484F554E4445UL);
        return new WreckBank((int)(random.NextULong() % 360), (int)(random.NextULong() % 2),
            (int)(random.NextULong() % 2), 5 + (int)(random.NextULong() % 5),
            BottomKinds[(int)(random.NextULong() % (ulong)BottomKinds.Length)]);
    }

    public WreckBearing WreckClue(TreasureHunt hunt) => Bank(hunt).Lead;

    public IEnumerable<WreckSounding> SalvageSites(TreasureHunt hunt)
    {
        if (!hunt.AtSea || !hunt.Soundings.TookBearings) yield break;
        var bank = Bank(hunt);
        foreach (var site in SoundingStations)
        {
            var i = (int)site;
            var sounded = hunt.Soundings.Casts.Contains(site);
            yield return new WreckSounding(site, bank.Bearing(i), sounded ? bank.DepthAt(i) : null, sounded ? bank.BottomAt(i) : null);
        }
    }

    public string? WreckWindow(TreasureHunt hunt)
    {
        if (IsHistoryWreck(hunt) && !hunt.Solved && WreckRemaining(hunt) == 0)
            return "The other salvage crews have already cleared the bank.";
        if (!hunt.AtSea || !AtTreasure(hunt) || !AtSea || !CanSave || Player.Fate != Fate.Afloat)
            return "Stand off the wreck bank in clear water before lowering a boat.";
        if (World.Weather?.Fury(Player.Position) >= RoughWater)
            return "A squall is over the bank. The boat cannot hold its position.";
        // Only vessels whose lookout could see the work can threaten a recovery. Distant traffic
        // still moves while time passes, so it can cross into range during a dive.
        var reach = 170 * World.Clearness;
        foreach (var vessel in State.Vessels)
        {
            if (vessel.Lying || vessel.Id == State.Consort?.Vessel || ReturningCharter(vessel)) continue;
            var ship = vessel.Ship < 0 ? null : World.Find(vessel.Ship);
            if (ship is { Fate: not Fate.Afloat }) continue;
            var position = ship?.Position ?? vessel.Position;
            if ((position - Player.Position).Length > reach) continue;
            if (RivalOf(vessel) is not null || IsAccountHunter(vessel) ||
                vessel.Trade == Trade.Warship && Hostile(vessel.Nation))
                return $"The {vessel.Name} is closing on the bank. Bring the boat back until she is clear.";
        }
        return null;
    }

    public Reply TakeWreckBearings(TreasureHunt hunt)
    {
        if (WreckWindow(hunt) is { } closed) return Reply.No(closed);
        if (hunt.Soundings.TookBearings) return Reply.No("The bearings are already recorded.");
        Pass(CastTime);
        hunt.Soundings.TookBearings = true;
        return Reply.Yes("The lookout marks four lines across the bank. Compare them with the account of the sinking.");
    }

    public string? CannotSoundWreck(TreasureHunt hunt, DiveSite site)
    {
        if (WreckWindow(hunt) is { } closed) return closed;
        if (!hunt.Soundings.TookBearings || !Enum.IsDefined(site)) return "Take bearings before putting out the lead line.";
        return hunt.Soundings.Casts.Contains(site) ? "The sounding is already in your book." : null;
    }

    public Reply SoundWreck(TreasureHunt hunt, DiveSite site)
    {
        if (CannotSoundWreck(hunt, site) is { } closed) return Reply.No(closed);
        Pass(CastTime);
        hunt.Soundings.Casts.Add(site);
        var sounded = SalvageSites(hunt).Single(s => s.Site == site);
        return Reply.Yes($"The lead finds {sounded.Fathoms} fathoms over {sounded.Bottom!.Value.ToString().ToLowerInvariant()}.");
    }

    public string? CannotDiveWreck(TreasureHunt hunt, DiveSite site)
    {
        if (WreckWindow(hunt) is { } closed) return closed;
        if (!Enum.IsDefined(site) || !hunt.Soundings.TookBearings || !hunt.Soundings.Casts.Contains(site))
            return "Sound this station before sending divers.";
        if (Player.Crew < Flagship.MinCrew + NeededDivers)
            return "Keep the sailing crew aboard and find four spare hands for the boat.";
        return null;
    }

    public Reply DiveWreck(TreasureHunt hunt, DiveSite site)
    {
        if (CannotDiveWreck(hunt, site) is { } closed) return Reply.No(closed);
        Pass(DiveTime);
        if (WreckWindow(hunt) is { } interrupted)
            return Reply.No($"The divers return empty-handed. {interrupted} The soundings are still in your book.");
        if (Bank(hunt).Site != site) return Reply.No("The divers find stones and weed. The wreck lies under another sounding.");
        return RecoverTreasure(hunt);
    }

    private void ValidateSalvage(TreasureHunt hunt)
    {
        if (hunt.Soundings is null || hunt.Soundings.Casts is null ||
            (!hunt.Soundings.TookBearings && hunt.Soundings.Casts.Count != 0) ||
            ((!hunt.AtSea || !hunt.Matched) && hunt.Soundings.TookBearings) ||
            hunt.Soundings.Casts.Any(site => !Enum.IsDefined(site)) ||
            (hunt.AtSea && hunt.Solved && !hunt.Soundings.Casts.Contains(Bank(hunt).Site)))
            throw new InvalidDataException("The wreck soundings are inconsistent.");
    }
}
