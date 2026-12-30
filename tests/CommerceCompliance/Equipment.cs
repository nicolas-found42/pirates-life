using OnTheAccount.Sim;
using OnTheAccount.Tests;

internal static partial class Probe
{
    private sealed record EquipmentFixture(string Source, int[] PcPrices, EquipmentPair[] Pairs);
    private sealed record EquipmentPair(string Gear, string AuditId, string[] PcNames, string[] Names, int[] Prices);

    private static void Equipment(EquipmentFixture fixture)
    {
        var kinds = Enum.GetValues<Gear>();
        if (fixture.Pairs.Length != kinds.Length || fixture.PcPrices.Length != 2 ||
            !fixture.Pairs.Select(pair => Enum.Parse<Gear>(pair.Gear)).Order().SequenceEqual(kinds.Order()))
            throw new InvalidDataException("Every equipment pair must have one independent fixture.");

        var majorPrices = new List<int>();
        var smallPrices = new List<int>();
        foreach (var pair in fixture.Pairs)
        {
            var kind = Enum.Parse<Gear>(pair.Gear);
            if (pair.Prices.Length != 2 || pair.PcNames.Length != 2 || pair.Names.Length != 2)
                throw new InvalidDataException($"Incomplete equipment fixture for {kind}.");
            var career = Start();
            var small = Start();
            Visit(small, SettlementKind.European);
            FindGear(career, kind);
            FindGear(small, kind);
            var names = new List<string>();
            var prices = new List<int>();
            var successful = new List<bool>();
            var total = 0;
            var startingPurse = career.Purse;
            var startingSmallPurse = small.Purse;
            foreach (var tier in new[] { 1, 2 })
            {
                var offer = career.GearOffers().Single(o => o.Kind == kind);
                var smallOffer = small.GearOffers().Single(o => o.Kind == kind);
                names.Add(Career.GearName(offer.Kind, offer.Tier));
                prices.Add(offer.Price);
                majorPrices.Add(offer.Price);
                smallPrices.Add(smallOffer.Price);
                total += smallOffer.Price;
                successful.Add(career.BuyGear(offer).Done);
                successful.Add(small.BuyGear(smallOffer).Done);
                successful.Add(!career.BuyGear(offer).Done && !small.BuyGear(smallOffer).Done);
                career = Reload(career);
                successful.Add(career.Tier(kind) == tier && small.Tier(kind) == tier);
            }
            successful.Add(career.GearOffers().All(o => o.Kind != kind));
            successful.Add(Math.Abs(startingPurse - career.Purse - prices.Sum()) < 1e-9);
            successful.Add(Math.Abs(startingSmallPurse - small.Purse - total) < 1e-9);
            var expected = new { names = pair.Names, prices = pair.Prices, success = Enumerable.Repeat(true, 11).ToArray() };
            Invariant($"{pair.AuditId}.trade.purchase", new { names, prices, success = successful }, expected,
                "Audit equipment.csv design baseline. Both live offers, payments, replay rejection and major-market save/reload.");
            EquipmentEffect(kind, pair.AuditId);
        }

        Check("COM-100.trade.major_price_tiers", majorPrices, fixture.Pairs.SelectMany(_ => fixture.PcPrices).ToArray(),
            fixture.Source, fixture.Pairs.SelectMany(pair => pair.Prices).ToArray(), unit: "pesos");
        Invariant("COM-100.trade.minor_price_tiers", smallPrices,
            fixture.Pairs.SelectMany(pair => pair.Prices.Select(price => price * 11 / 10)).ToArray(),
            "Mounted European minor settlement; purchased all seventeen pairs at recorded tier rates.");

        var rotation = Start();
        var months = new List<Gear[]>();
        for (var i = 0; i < 5; i++)
        {
            months.Add(rotation.GearOffers().Select(offer => offer.Kind).ToArray());
            NextMonth(rotation);
        }
        Invariant("COM-098.trade.rotation", new
        {
            slots = months.Select(month => month.Length).ToArray(),
            unique = months.SelectMany(month => month).Distinct().Count()
        }, new { slots = new[] { 4, 4, 4, 4, 4 }, unique = 17 },
            "Five consecutive months at a major port without purchases, actual offers.");

        var chest = Start();
        var cleanEmpty = chest.State.Equipment.Count == 0;
        chest.Company.Fortune = 20_000;
        var firstOffer = chest.GearOffers().First();
        var majorBefore = chest.Purse;
        Require(chest.BuyGear(firstOffer));
        var majorDebitMatched = Math.Abs(majorBefore - chest.Purse - firstOffer.Price) < 1e-8;
        chest = Reload(chest);
        var tierOnePersisted = chest.Tier(firstOffer.Kind) == 1;
        var upgradeOffer = chest.GearOffers().Single(o => o.Kind == firstOffer.Kind);
        var upgradeBefore = chest.Purse;
        Require(chest.BuyGear(upgradeOffer));
        var upgradeDebitMatched = Math.Abs(upgradeBefore - chest.Purse - upgradeOffer.Price) < 1e-8;
        chest = Reload(chest);
        var tierTwoPersisted = chest.Tier(firstOffer.Kind) == 2;
        var upgradedSlotEmpty = chest.GearOffers().All(o => o.Kind != firstOffer.Kind);
        var book = EncyclopediaBook.Build(chest.Rules);
        var guideExists = book.Find("gear:guide") is not null;
        var resolvedArticles = Enum.GetValues<Gear>().SelectMany(kind => new[] { 1, 2 }.Select(tier =>
        {
            var article = book.Find($"gear:{kind.ToString().ToLowerInvariant()}:{tier}");
            var effect = Career.GearEffect(kind, tier);
            return article is not null && article.Title == Career.GearName(kind, tier)
                && !string.IsNullOrWhiteSpace(effect) && article.Paragraphs.Contains(effect);
        })).Count(ok => ok);
        Invariant("QST-058.trade.sea_chest_access_and_presentation", new
        {
            cleanEmpty,
            majorDebitMatched,
            tierOnePersisted,
            upgradeDebitMatched,
            tierTwoPersisted,
            upgradedSlotEmpty,
            guideExists,
            resolvedArticles
        }, new
        {
            cleanEmpty = true,
            majorDebitMatched = true,
            tierOnePersisted = true,
            upgradeDebitMatched = true,
            tierTwoPersisted = true,
            upgradedSlotEmpty = true,
            guideExists = true,
            resolvedArticles = 34
        }, "Compare a clean empty Sea chest against a progressed saved chest across tier 1 and tier 2 trading purchases, concrete rule effects and working gear encyclopedia links for all 17 kinds × 2 tiers.");
    }

    private static void FindGear(Career career, Gear kind)
    {
        career.Company.Fortune = 20_000;
        for (var month = 0; month < 17; month++)
        {
            if (career.GearOffers().Any(offer => offer.Kind == kind)) return;
            NextMonth(career);
        }
        throw new InvalidOperationException($"The market never offered {kind}.");
    }

    private static void NextMonth(Career career)
    {
        var date = career.Date;
        career.Pass(date.AddMonths(1).DayNumber - date.DayNumber);
    }

    private static T[] Tiers<T>(Gear kind, Func<Career, int, T> observe)
    {
        return Enumerable.Range(0, 3).Select(tier =>
        {
            var career = Start();
            career.State.Equipment[kind] = tier;
            return observe(career, tier);
        }).ToArray();
    }

    private static void EquipmentEffect(Gear kind, string auditId)
    {
        string id = $"{auditId}.trade.effect";
        switch (kind)
        {
            case Gear.Sword:
            case Gear.Pistol:
            case Gear.Jacket:
                var odds = Enumerable.Range(0, 3).Select(tier => StrikeOdds(kind, tier)).ToArray();
                var changes = odds.Select(pair => pair.Select((v, phase) => (int)Math.Round((v - odds[0][phase]) * 100)).ToArray()).ToArray();
                int[][] expected = kind switch
                {
                    Gear.Sword => [[0, 0], [5, 5], [10, 10]],
                    Gear.Pistol => [[0, 0], [7, 0], [14, 0]],
                    _ => [[0, 0], [0, 4], [0, 8]]
                };
                Invariant(id, changes, expected, "Matched seeded face-off. Observed percentage-point Strike odds on opening and after Bargain.");
                break;
            case Gear.Armor:
                var runs = Enumerable.Range(0, 3).Select(ArmorRuns).ToArray();
                Invariant(id, new
                {
                    tierOnePreventsWounds = runs[1].Count(x => x.Wounded) < runs[0].Count(x => x.Wounded),
                    tierTwoPreventsMoreWounds = runs[2].Count(x => x.Wounded) < runs[1].Count(x => x.Wounded),
                    exchangesPreserved = runs.Skip(1).All(run => run.Select(x => (x.Won, x.Lost))
                        .SequenceEqual(runs[0].Select(x => (x.Won, x.Lost))))
                }, new { tierOnePreventsWounds = true, tierTwoPreventsMoreWounds = true, exchangesPreserved = true },
                    "Eighty matched seeded face-offs per tier. Measures wound and exchange outcomes, not the exact prevention probability.");
                break;
            case Gear.Shoes:
            case Gear.Hat:
                Invariant(id, Tiers(kind, (career, _) => WelcomeChoices(career)),
                    new[] { new[] { false, false }, new[] { true, false }, new[] { true, true } },
                    "Live public welcome decision with garrisons of 80 and 150. Excludes formal dance mechanics.");
                break;
            case Gear.Jewelry:
                var jewelry = Tiers(kind, (career, tier) =>
                {
                    if (tier == 0) return 0;
                    var contact = career.Rules.Data.Partners.First(p => p.Preference == Confidence.Kept && career.IsActivePort(p.Port));
                    Require(Call(career, contact.Port));
                    career.State.Ports[contact.Port].Visits = 2;
                    Require(career.ChoosePartner(contact, "meet"));
                    Require(career.ChoosePartner(contact, "private"));
                    Require(career.ChoosePartner(contact, "jewelry"));
                    return Reload(career).Tier(Gear.Jewelry);
                });
                Check(id, jewelry[1..], new[] { 0, 1 }, "Audit QST-046 PC tier decrement versus actual saved tiers after two separate qualifying gifts.",
                    new[] { 0, 0 });
                break;
            case Gear.Spyglass:
                Check(id, Tiers(kind, (career, _) => career.LookoutRange / career.Rules.Weather.Sight),
                    new[] { 1d, 800d / 600, 1000d / 600 }, "Audit QST-047 original sight ratios, measured live lookout before local weather.",
                    new[] { 1d, 1.2, 1.4 });
                break;
            case Gear.Rutter:
                Invariant(id, Tiers(kind, (career, _) => Enum.GetValues<SettlementKind>().Select(value =>
                {
                    var site = career.Settlements.First(s => s.Kind == value
                        && (career.Rules.Chart.Marks[s.Mark].Spot() - career.Player.Position).Length > career.Sight
                        && (career.Rules.Chart.Aim(s.Mark) - career.Player.Position).Length > career.Sight);
                    return career.HasSettlementOnChart(site) && !site.Discovered;
                }).Count(visible => visible)), new[] { 0, 1, 4 },
                    "One distant unvisited site of each settlement kind, actual chart visibility.");
                break;
            case Gear.Barometer:
                Invariant(id, Tiers(kind, (career, _) =>
                {
                    Require(career.LeavePort());
                    career.Step();
                    var weather = career.World.Weather!;
                    var position = career.Player.Position;
                    const int radius = 400;
                    weather.Brew(position, radius, 60);
                    double band = weather.Tuning.StormCore;
                    return new[] { 0d, band - .08, band - .03 }
                        .Select(distance => weather.HarmAt(position + new Vec2(radius * distance, 0), career.World.StormEdgeAllowance) > 0).ToArray();
                }), new[] { new[] { true, true, true }, new[] { true, true, false }, new[] { true, false, false } },
                    "Live harm at storm centre and two distances just inside the unassisted core.");
                break;
            case Gear.Instrument:
                Invariant(id, Tiers(kind, (career, _) =>
                {
                    career.Company.Began = -120;
                    career.Company.Grief = 13;
                    career.Company.Hungry = 1;
                    var causes = career.MoraleCauses;
                    var debt = -causes.Single(x => x.Why.StartsWith("Each man has only", StringComparison.Ordinal)).Points;
                    var relief = causes.Where(x => x.Why.Contains("fiddle", StringComparison.OrdinalIgnoreCase)
                        || x.Why.Contains("concertina", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Points);
                    return (int)Math.Round(relief / debt * 100);
                }), new[] { 0, 15, 30 }, "Live morale attribution for a long voyage with low shares, hunger and grief.");
                break;
            case Gear.Disguise:
                Invariant(id, Tiers(kind, (career, _) =>
                {
                    Require(Call(career, "antigua"));
                    career.State.Ports["antigua"].Heat = 10;
                    return career.MerchantRefusal("antigua") is null;
                }), new[] { false, true, true }, "Real merchant refusal check after docking, at heat 10.");
                break;
            case Gear.Medicine:
                Invariant(id, Tiers(kind, (career, _) =>
                {
                    career.State.Wound = 30;
                    return career.WoundDays;
                }), new[] { 30, 24, 20 }, "Live wound recovery estimate without a surgeon from a 30-point wound.");
                break;
            case Gear.Artifact:
            case Gear.Relic:
                var mission = kind == Gear.Relic;
                Invariant(id, Tiers(kind, (career, tier) =>
                {
                    var site = Visit(career, mission ? SettlementKind.Mission : SettlementKind.Village);
                    var cost = career.LostCityInformantCost(mission);
                    var before = career.Purse;
                    Require(career.AskSettlementForLostCity(site));
                    return new[] { cost, (int)Math.Round(before - career.Purse), career.Tier(kind),
                        mission ? career.AbbotIntercedeCost : 0, mission ? career.AmnestyVoyageCost : 0 };
                }), mission ? new[] { new[] { 150, 150, 0, 180, 220 }, new[] { 0, 0, 1, 90, 110 }, new[] { 0, 0, 2, 0, 0 } }
                    : new[] { new[] { 150, 150, 0, 0, 0 }, new[] { 0, 0, 1, 0, 0 }, new[] { 0, 0, 2, 0, 0 } },
                    "Actual lost-city tip transaction at a visited site, item retention and mission service quotes.");
                break;
            case Gear.Lockpicks:
            case Gear.Signal:
                Invariant(id, EscapeDays(kind), new[] { 48, 36 }, "Seeded live loss, actual first successful tool-assisted escape and equipment retained after reload.");
                break;
            default:
                throw new InvalidOperationException($"No equipment effect probe for {kind}.");
        }
    }

    private static double[] StrikeOdds(Gear kind, int tier)
    {
        var situation = new FaceOffSituation("A rival", FaceOffTemperament.Proud, true, 0,
            SwordTier: kind == Gear.Sword ? tier : 0, PistolTier: kind == Gear.Pistol ? tier : 0,
            JacketTier: kind == Gear.Jacket ? tier : 0);
        var face = new FaceOff(situation, 10);
        var first = face.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value;
        face.Choose("bargain");
        return [first, face.Now!.Choices.Single(c => c.Key == "strike").Chance!.Value];
    }

    private static FaceOffResult[] ArmorRuns(int tier) => Enumerable.Range(1, 80).Select(seed =>
    {
        var target = new FaceOffSituation("A rival", FaceOffTemperament.Vain, true, -.1, DifficultyPressure: .1, ArmorTier: tier);
        var face = new FaceOff(target, (ulong)seed);
        while (face.Result is null) face.Choose(face.Won == 2 ? "deal" : "strike");
        return face.Result;
    }).ToArray();

    private static bool[] WelcomeChoices(Career career)
    {
        var contact = career.Rules.Data.Partners.First(p => career.IsActivePort(p.Port)
            && career.Rules.Data.Towns[p.Port] is { Haven: false, Independent: false });
        Require(Call(career, contact.Port));
        career.State.Ports[contact.Port].Visits = 1;
        return new[] { 80, 150 }.Select(garrison =>
        {
            career.State.Ports[contact.Port].Garrison = garrison;
            return career.PartnerChoices(contact).Single(choice => choice.Key == "public-meet").Closed is null;
        }).ToArray();
    }

    private static int[] EscapeDays(Gear kind) => new[] { 1, 2 }.Select(tier =>
    {
        for (ulong seed = 1; seed <= 24; seed++)
        {
            var career = new Career(GameData.Rules, seed, difficulty: Difficulty.Landsman);
            Require(career.LeavePort());
            career.State.Equipment[kind] = tier;
            var vessel = career.State.Vessels.First(v => v is { Trade: Trade.Warship, Nation: Nation.Spain });
            var ship = Lay(career, vessel, new Vec2(300, -300), new Vec2(80, 0));
            career.Defeated(ship, kind == Gear.Signal);
            var key = kind == Gear.Signal ? "fire" : "escape";
            if (career.Scene?.Now?.Choices.Any(o => o.Key == key && o.Closed is null) != true) continue;
            career.Choose(key);
            if (!career.CanSave) continue;
            if (Reload(career).Tier(kind) != tier) return -1;
            return career.Loss!.Days;
        }
        return -1;
    }).ToArray();
}
