using System.Text.Json;
using OnTheAccount.Sim;
using OnTheAccount.Tests;

internal static partial class Support
{
    private static readonly List<Dictionary<string, object?>> Checks = [];

    private static void Main(string[] args)
    {
        if (args.Length != 2) throw new ArgumentException("Supply the vessel reference and result paths.");
        using var fixture = JsonDocument.Parse(File.ReadAllText(args[0]));
        CargoAndCrew(fixture.RootElement);
        ShoreAndCrime();
        CommerceAndCareer();
        FurtherDetails();
        PoliticalDetails();
        if (Checks.Count == 0 || Checks.Select(check => check["id"]).Distinct().Count() != Checks.Count)
            throw new InvalidDataException("Missing observations or duplicate IDs.");
        File.WriteAllText(args[1], JsonSerializer.Serialize(Checks));
    }

    private static void Check(string id, object actual, object design, string source, object? reference = null, double? tolerance = null)
    {
        var row = new Dictionary<string, object?>
        {
            ["id"] = id, ["expected"] = reference, ["actual"] = actual, ["source"] = source, ["design"] = design
        };
        if (tolerance is not null) row["tolerance"] = tolerance;
        Checks.Add(row);
    }

    private static Career Start(ulong seed = 7, int? year = null, Difficulty difficulty = Difficulty.AbleSeaman)
    {
        var c = new Career(GameData.Rules, seed, startYear: year, difficulty: difficulty);
        c.State.Peace = double.MaxValue;
        return c;
    }

    private static void Require(Reply reply)
    {
        if (!reply.Done) throw new InvalidOperationException(reply.Text);
    }

    private static Reply Call(Career c, string destination)
    {
        if (c.State.InPort == destination) return Reply.Yes("Already there.");
        if (!c.AtSea) Require(c.LeavePort());
        c.Player.MoveTo(c.Rules.Chart.Places[destination], 0, 0);
        return c.EnterPort();
    }

    private static Career Reload(Career c) => Career.Load(c.Rules, c.Save(), "Supporting observation");

    private static Officer AddOfficer(Career c, Job job, int skill)
    {
        var (id, profile) = c.Rules.Data.Officers.Roster.First(pair => pair.Value.Job == job);
        var officer = new Officer { Id = id, Name = profile.Name, Job = job, Skill = skill, Temperament = profile.Temperament };
        c.State.Officers.Add(officer);
        return officer;
    }

    private static Prize AddPrize(Career c, string kind, string name)
    {
        var @class = c.Rules.Ships[kind];
        var prize = new Prize { Name = name, Kind = kind, Hull = 1, Sails = 1, Guns = @class.Guns, Ship = -1, Crew = @class.MinCrew };
        c.State.Prizes.Add(prize);
        return prize;
    }

    private static Ship BringAlongside(Career c, Vessel vessel)
    {
        var at = new Vec2(-900, 0);
        c.Player.MoveTo(at, 90, 5);
        vessel.Lying = false;
        vessel.Position = at + new Vec2(100, 0);
        vessel.Way = c.Rules.Chart.RouteFrom(vessel.Position, vessel.To);
        vessel.Along = 0;
        c.State.UntilLooked = 0;
        c.Step();
        return c.World.Find(vessel.Ship) ?? throw new InvalidOperationException("Merchant did not appear.");
    }

    private static void CargoAndCrew(JsonElement fixture)
    {
        var reviewedHulls = fixture.EnumerateArray().OrderBy(row => row.GetProperty("record").GetInt32()).ToArray();
        if (reviewedHulls.Length != 27) throw new InvalidDataException("Requires all audited PC hulls.");
        var gross = new List<double>();
        var expected = new List<double>();
        var reference = new List<double>();
        foreach (var row in reviewedHulls)
        {
            var c = Start();
            var key = row.GetProperty("key").GetString()!;
            var prize = AddPrize(c, key, "Capacity fixture");
            c.Player.Fit(crew: c.Flagship.MinCrew + 1);
            var before = c.Hold;
            c.State.Prizes.Remove(prize);
            gross.Add(before - c.Hold);
            expected.Add(row.GetProperty("design").GetProperty("hold").GetDouble());
            reference.Add(row.GetProperty("reference").GetProperty("hold").GetDouble());
        }
        Check("COM-019.detail.gross_hold_by_hull", gross, expected,
            "Actual free fleet hold difference with and without each unladen minimum-crewed prize, matched against audited ship records.", reference);

        {
            var c = Start();
            var frigate = AddPrize(c, "frigate", "Evidence");
            frigate.Crew = 310;
            var before = c.PrizeFightingCrew(frigate);
            frigate.Fittings.Add(Fitting.Hammocks);
            Check("COM-039.detail.frigate_hammocks", new[] { before, c.PrizeFightingCrew(frigate) },
                new[] { 200, 240 }, "Actual frigate fighting complement with 310 hands on board before and after a fitting. PC equipped ceiling applied to the same crew.",
                new[] { 200, 300 });
        }

        {
            var c = Start();
            c.Player.Fit(hull: .5, sails: .5);
            var prize = AddPrize(c, "brig", "Detached repairs");
            prize.Hull = prize.Sails = .5;
            AddOfficer(c, Job.Carpenter, 2);
            AddOfficer(c, Job.Sailmaker, 2);
            Require(c.LeavePort());
            c.Pass(1);
            Check("COM-058.detail.shipwright_daily_scope",
                new[] { c.Player.Hull, c.Player.Sails, prize.Hull, prize.Sails }.Select(v => Math.Round(v, 5)).ToArray(),
                new[] { .504, .506, .5, .5 }, "One actual sea day with level-two specialist repairs on half-damaged flagship and prize.");
        }

        {
            var c = Start();
            Require(c.LeavePort());
            c.Step();
            var original = c.Player.Effects.Reloading;
            AddOfficer(c, Job.MasterGunner, 3);
            c.Step();
            Check("COM-061.detail.gunner_mount_reload", c.Player.Effects.Reloading / original, 1.24,
                "Actual flagship reload effect installed by the normal sailing tick with a skill-three gunner.", 4d / 3, 1e-7);
        }

        {
            var c = Start();
            c.Player.Fit(crew: 50);
            AddOfficer(c, Job.Surgeon, 3);
            c.BoardingLosses(20, "the controlled boarding");
            c.State.Wound = 30;
            Check("COM-062.detail.surgeon_casualties", 50 - c.Player.Crew, 16,
                "Apply twenty real boarding casualties with a skill-three surgeon and no Medicine specialty.", 10);
            Check("COM-062.detail.surgeon_recovery", c.WoundDays, 20,
                "Live 30-point captain wound recovery estimate with a surgeon aboard.");
        }

        {
            var c = Start();
            Require(c.LeavePort());
            c.Player.Fit(crew: 60);
            var vessel = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant);
            var hull = BringAlongside(c, vessel);
            for (var i = 0; i < 5; i++) AddPrize(c, "war_canoe", $"Brought home {i + 1}");
            c.Take(hull);
            var blockedAtSix = c.FleetCount == 6 && !c.DecidePrize(PrizeFate.Keep).Done;
            c.State.Prizes.RemoveAt(0);
            Require(c.DecidePrize(PrizeFate.Keep));
            Check("NAV-065.detail.capture_limit", new { blockedAtSix, final = Reload(c).FleetCount },
                new { blockedAtSix = true, final = 6 }, "A seventh captured hull is rejected at capacity, then the same prize can be kept with one free slot.");
        }

        {
            var c = Start();
            var port = c.State.Ports[c.State.InPort!];
            port.CannonStock = 0;
            port.CannonStockDay = (int)c.Day;
            c.Player.Fit(guns: 0);
            var noAmmo = !c.BuyCannon().Done;
            c.Pass(2);
            var before = c.QuoteCannon().Stock;
            c.Pass(1);
            var first = c.QuoteCannon();
            var room = c.Room;
            Require(c.BuyCannon());
            Check("NAV-068.detail.persistent_restock", new { noAmmo, before, first.Stock, mounted = c.Player.Guns },
                new { noAmmo = true, before = 0, Stock = 1, mounted = 1 },
                "A depleted active port recovers its first cannon on day three, which is then purchased and mounted.");
            Check("NAV-069.detail.mounts_leave_room", c.Room - room, 0d,
                "Purchase and mount a gun from newly replenished stock and observe actual free hold before and after.", -1d, 1e-8);
        }
    }

    private static void ShoreAndCrime()
    {
        foreach (var tier in new[] { 1, 2 })
        {
            var c = Prisoner();
            var jail = c.ArrestAshore!.JailDays;
            var paid = c.Purse;
            var day = c.Day;
            c.State.Equipment[Gear.Lockpicks] = tier;
            Require(c.ResolveArrest(ArrestChoice.PickLock));
            Check($"ACN-119.detail.lockpick_tier_{tier}", new
            {
                days = c.Day - day,
                ashoreEnded = c.AtSea && c.ArrestAshore is null,
                free = c.Purse == paid
            }, new { days = Math.Ceiling(jail / (tier == 1 ? 2d : 4d)), ashoreEnded = true, free = true },
                "Real arrest under a cover identity, with actual release time and purse after selecting Pick Lock.");
        }

        {
            var c = Prisoner();
            c.Company.Fortune = 2000;
            var quote = c.ArrestAshore!.Ransom;
            var paid = c.Purse;
            Require(c.ResolveArrest(ArrestChoice.Ransom));
            Check("ACN-120.detail.harbour_ransom", new { price = paid - c.Purse, quoted = quote, freed = c.AtSea },
                new { price = 420, quoted = 420, freed = true },
                "Harsh harbour arrest at standing minus 100; settle the offered ransom through the real arrest outcome.");
        }

        {
            var c = Start();
            Require(c.LeavePort());
            c.Player.MoveTo(c.Rules.Chart.Places["tortuga"], 0, 0);
            var heading = Enumerable.Range(-12, 25).Select(i => i * 5).First(h => c.ShoreBeach(h) is not null);
            var needs = c.Flagship.MinCrew + 6;
            c.Player.Fit(crew: needs - 1);
            var below = c.SendScouts(heading) is null;
            c.Player.Fit(crew: needs);
            var walk = c.SendScouts(heading) ?? throw new InvalidOperationException("Scouts at exact complement did not launch.");
            Check("NAV-082.detail.land_party_complement", new { below, needs, launched = !walk.Returned },
                new { below = true, needs = 14, launched = true },
                "Attempt to send scouts from the opening sloop just below and at the fourteen-hand launch threshold.");
            var former = walk.Party;
            var passed = c.WalkAshore(walk, new Vec2(1e6, 1e6)).Done;
            Check("COM-109.detail.outside_chart_rejection", new { passed, moved = former != walk.Party, trail = walk.Trail.Count },
                new { passed = false, moved = false, trail = 1 }, "A launched shore party attempts an out-of-chart move without changing location or trail.");
        }

        {
            var rewards = Enumerable.Range(1, 40).Select(seed =>
            {
                var c = Start((ulong)seed);
                var lead = c.FugitiveLeads.Single();
                Require(c.OpenFugitiveCase(lead.Id));
                return c.FugitiveBounty(Reload(c).FugitiveCasesKnown.Single());
            }).Distinct().Order().ToArray();
            Check("ACN-155.detail.warrant_rewards", rewards, new[] { 240, 410 },
                "Forty actual Tortuga warrant openings with saved rewards. Original range covers all five named offence tiers, not just opening Tortuga.",
                new[] { 1000, 2000, 3000, 4000, 5000 });
        }
    }

    private static Career Prisoner()
    {
        for (ulong seed = 1; seed <= 32; seed++)
        {
            var c = Start(seed);
            c.State.Standing[Nation.Spain] = -100;
            if (Call(c, "baracoa").Done) throw new InvalidOperationException("Baracoa unexpectedly granted entry.");
            c.EnterUnderCover(ShoreCover.Envoy, ShoreWatch.Night, ShoreBribe.None);
            if (c.ArrestAshore is not null) return c;
        }
        throw new InvalidOperationException("No harbour arrest in the controlled seeds.");
    }

    private static void CommerceAndCareer()
    {
        {
            var c = Start();
            c.Company.Chest = 1200;
            var months = c.MonthsOut;
            Require(c.Divide());
            Check("COM-065.detail.early_division", new { months, cashSettled = c.Company.Chest == 0, saved = Reload(c).Company.Fortune == c.Company.Fortune },
                new { months = 0, cashSettled = true, saved = true },
                "Actually divide at the initial port before one month has elapsed and reload the resulting career.");
        }

        {
            var c = Start();
            var cache = c.RivalCaches.First();
            var initial = c.CachePieces(cache).Take(2).Select(piece => piece.Price).ToArray();
            for (int piece = 0; piece < 2; piece++)
            {
                Require(Call(c, cache.Sources[piece]));
                var purse = c.Purse;
                var price = c.CachePieces(cache)[piece].Price;
                Require(c.ReadCacheFragment(cache, piece));
                if (Math.Abs(purse - c.Purse - price) > 1e-8) throw new InvalidOperationException("Map piece settlement diverged from its quote.");
            }
            Check("COM-101.detail.later_map_discount", new
            {
                difference = c.CachePieces(cache)[1].Price - initial[1],
                owned = Reload(c).RivalCaches[0].Fragments.Count
            }, new { difference = -20, owned = 2 },
                "Buy two source-specific map pieces in their actual ports. Both settle at their own quotes and two owned fragments change the later quote by twenty.");
        }

        {
            var c = Start();
            var port = c.State.Ports[c.State.InPort!];
            port.Purse = 0;
            port.Wealth = 1200;
            c.Pass(1);
            Check("WLD-111.detail.daily_merchant_cash", port.Purse, port.Wealth / 120,
                "After setting a drained market to 1,200 wealth, let one simulation day pass. Compare available funds with one part in 120 of the wealth after the daily economy update.", tolerance: 1e-8);
        }

        {
            var years = new[] { 1600, 1620, 1640, 1660, 1680, 1690 };
            var started = years.Select(year => Start(year: year).StartYear).ToArray();
            Check("WLD-107.detail.playable_start_years", started, years,
                "Each offered year launches a real career with its own era and equipment. PC reference years verified from audit.",
                new[] { 1600, 1620, 1640, 1660, 1680 });
            var last = Start(year: 1690);
            Check("WLD-107.detail.sixth_era_open_ports", new
            {
                active = last.ActivePorts.Count(), coro = last.IsActivePort("coro"), gibraltar = last.IsActivePort("gibraltar")
            }, new { active = 53, coro = true, gibraltar = true },
                "Start a new 1690 career and inspect current harbour availability, including Coro and Gibraltar.");
        }
    }
}
