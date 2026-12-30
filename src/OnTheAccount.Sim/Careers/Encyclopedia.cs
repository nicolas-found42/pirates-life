namespace OnTheAccount.Sim;

/// <summary>One cross-linked article in the in-game Pirate-o-pedia encyclopedia (UI-01).</summary>
public sealed record EncyclopediaArticle(
    string Id,
    string Category,
    string Title,
    string Summary,
    string[] Paragraphs,
    string[] Links,
    string? Picture = null);

/// <summary>Browsable, cross-linked in-game encyclopedia built directly from live game rules (UI-01).</summary>
public sealed partial class EncyclopediaBook
{
    public static readonly string[] Categories =
    [
        "Ports",
        "Ship Classes",
        "Nations",
        "Trade Goods",
        "Weather & Sea",
        "Historical Figures",
        "Game Terms",
        "Personal Gear",
        "Specialists",
        "Fittings",
        "Rank & Society",
        "Seamanship",
        "Field Guides",
    ];

    private readonly Dictionary<string, EncyclopediaArticle> byId;
    public IReadOnlyList<EncyclopediaArticle> All { get; }

    private EncyclopediaBook(List<EncyclopediaArticle> articles)
    {
        All = articles;
        byId = articles.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
    }

    public EncyclopediaArticle? Find(string id) => byId.GetValueOrDefault(id);

    public IEnumerable<EncyclopediaArticle> InCategory(string category) =>
        All.Where(a => string.Equals(a.Category, category, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<EncyclopediaArticle> Search(string? query, string? category = null)
    {
        IEnumerable<EncyclopediaArticle> scope = string.IsNullOrWhiteSpace(category) ? All : InCategory(category);
        if (string.IsNullOrWhiteSpace(query)) return scope.ToArray();
        var needle = query.Trim();
        return scope
            .Select(article => (Article: article, Rank: MatchRank(article, needle)))
            .Where(item => item.Rank < int.MaxValue)
            .OrderBy(item => item.Rank)
            .ThenBy(item => item.Article.Title, StringComparer.OrdinalIgnoreCase)
            .Select(item => item.Article)
            .ToArray();
    }

    private static int MatchRank(EncyclopediaArticle article, string needle)
    {
        if (string.Equals(article.Title, needle, StringComparison.OrdinalIgnoreCase)) return 0;
        if (article.Title.StartsWith(needle, StringComparison.OrdinalIgnoreCase)) return 1;
        if (article.Title.Contains(needle, StringComparison.OrdinalIgnoreCase)) return 2;
        if (article.Summary.Contains(needle, StringComparison.OrdinalIgnoreCase)) return 3;
        if (article.Category.Contains(needle, StringComparison.OrdinalIgnoreCase)) return 4;
        if (article.Paragraphs.Any(p => p.Contains(needle, StringComparison.OrdinalIgnoreCase))) return 5;
        return int.MaxValue;
    }

    public static EncyclopediaBook Build(CareerRules rules)
    {
        var raw = new List<EncyclopediaArticle>();

        // 1. Nations
        foreach (var nation in Enum.GetValues<Nation>())
        {
            var towns = rules.Data.Towns.Where(p => p.Value.Nation == nation)
                .OrderByDescending(p => p.Value.Population).ToArray();
            var topPorts = towns.Take(4).Select(p => $"port:{p.Key}").ToArray();
            var summary = nation switch
            {
                Nation.England => "Fast warships, busy sugar ports, and bold privateers operating out of Jamaica and Barbados.",
                Nation.France => "Agile sloops and buccaneer strongholds anchored around Martinique and Hispaniola.",
                Nation.Spain => "Vast silver empire commanding treasure galleons, walled fortresses, and the Main.",
                Nation.Netherlands => "Prosperous trading houses centred on Curaçao and St. Eustatius.",
                Nation.Pirates => "Free ports and corsair havens where captains answer only to the company articles.",
                Nation.Kalinago => "Independent canoe crews and coastal communities guarding ancient Caribbean routes.",
                Nation.Miskitu => "Independent navigators and traders along the western shore.",
                _ => Career.Of(nation),
            };
            var capitalLine = towns.Length > 0
                ? $"Major harbours: {string.Join(", ", towns.Take(5).Select(t => rules.Chart.Map.Harbours.TryGetValue(t.Key, out var h) ? h.Name : t.Key))} ({towns.Length} total)."
                : "No permanent European harbours.";
            raw.Add(new EncyclopediaArticle(
                $"nation:{nation.ToString().ToLowerInvariant()}",
                "Nations",
                Career.Of(nation),
                summary,
                [
                    capitalLine,
                    nation is Nation.England or Nation.France or Nation.Spain or Nation.Netherlands
                        ? "European crowns issue Letters of Marque, award landed estates in 50-acre grants, and discount shipyard fittings at high ranks."
                        : "Independent and pirate communities do not issue European Letters of Marque, but offer refuge, trade, and local intelligence.",
                ],
                [.. topPorts, "term:letter-of-marque", "term:ranks-and-land"],
                "scenes/governor.jpg"));
        }

        // 2. Ports
        foreach (var (key, town) in rules.Data.Towns.OrderBy(p => rules.Chart.Map.Harbours.TryGetValue(p.Key, out var h) ? h.Name : p.Key, StringComparer.Ordinal))
        {
            var name = rules.Chart.Map.Harbours.TryGetValue(key, out var harbour) ? harbour.Name : key;
            var export = town.Stores.MaxBy(s => s.Value.Makes - s.Value.Uses).Key;
            var import = town.Stores.MaxBy(s => s.Value.Uses - s.Value.Makes).Key;
            var yardNote = town.Yard > 0 ? $"Shipwright available (yard factor {town.Yard:0.##}×)." : "No shipwright at this anchorage.";
            raw.Add(new EncyclopediaArticle(
                $"port:{key}",
                "Ports",
                name,
                $"{Career.Adjective(town.Nation)} {(town.Haven ? "pirate haven" : town.Independent ? "independent landing" : "harbour")} · Pop. {town.Population:N0}",
                [
                    town.Story,
                    $"Governed by {town.Governor} ({town.Office}). Tavern: {town.Tavern}.",
                    $"Primary export: {rules.Data.Goods[export].Name}. Strongest import demand: {rules.Data.Goods[import].Name}. {yardNote}",
                ],
                [
                    $"nation:{town.Nation.ToString().ToLowerInvariant()}",
                    $"good:{export.ToString().ToLowerInvariant()}",
                    $"good:{import.ToString().ToLowerInvariant()}",
                    town.Independent ? "term:lost-cities" : "term:divide-the-plunder",
                    "rank:services",
                ],
                town.Nation switch
                {
                    Nation.England => "scenes/port_english.jpg",
                    Nation.Spain => "scenes/port_spanish.jpg",
                    Nation.Pirates => "scenes/port_pirate.jpg",
                    _ => "scenes/port_french.jpg",
                }));
        }

        // 3. Ship Classes (all 27 classes)
        var sortedShips = rules.Ships.OrderBy(s => s.Value.Price).ThenBy(s => s.Key, StringComparer.Ordinal).ToArray();
        for (var i = 0; i < sortedShips.Length; i++)
        {
            var (key, ship) = sortedShips[i];
            var family = ShipFamily(key);
            var links = new List<string> { "term:ranks-and-land", "sea:points", "sea:ship-damage" };
            links.AddRange(sortedShips.Where(other => other.Key != key && ShipFamily(other.Key) == family)
                .Select(other => $"ship:{other.Key}"));
            var preferred = ShipClass.CurveAngles.Zip(ship.WindCurve).Where(p => p.Second >= ship.WindCurve.Max() - .01)
                .Select(p => p.First > 180 ? 360 - p.First : p.First).Distinct();
            raw.Add(new EncyclopediaArticle(
                $"ship:{key}",
                "Ship Classes",
                ship.Name,
                $"{ship.Guns} guns · {ship.Crew} max crew ({ship.MinCrew} min) · {ship.Hold:0} t hold · {ship.Draught} draught",
                [
                    $"The {ship.Name} ({ship.Called}) carries up to {ship.Guns} cannon, {ship.Crew} hands (minimum sailing crew {ship.MinCrew}), and {ship.Hold:0} tons of cargo.",
                    $"Hull length: {ship.Length:0.#} m · Nominal speed: {ship.Speed:0.#} m/s · Draught: {ship.Draught} · Base yard value: {ship.Price:N0} pesos.",
                    $"Family: {family}. Turns {ship.Turning:0.#}°/s at best full-sail speed. Best headings in the ordinary breeze are {string.Join(" / ", preferred.Select(a => $"{a:0.##}°"))} off the wind.",
                    "The catalogue speed is the best battle-pace speed in an ordinary breeze. Live speed varies with the wind, canvas, current and ship condition.",

                    ship.Draught == Draught.Shallow
                        ? "Its shallow draught lets it slip across shoals and coastal banks where deep-hulled warships run aground."
                        : "Watch for coastal shallows and reefs — deeper hulls lose speed and risk grounding on sandbanks.",
                ],
                links.ToArray(),
                "scenes/shipwright.jpg"));
        }

        // 4. Trade Goods
        foreach (var (good, info) in rules.Data.Goods.OrderBy(g => g.Key))
        {
            var makers = rules.Data.Towns
                .OrderByDescending(t => t.Value.Stores[good].Makes - t.Value.Stores[good].Uses)
                .Take(3).Select(t => $"port:{t.Key}").ToArray();
            var buyers = rules.Data.Towns
                .OrderByDescending(t => t.Value.Stores[good].Uses - t.Value.Stores[good].Makes)
                .Take(2).Select(t => $"port:{t.Key}").ToArray();
            raw.Add(new EncyclopediaArticle(
                $"good:{good.ToString().ToLowerInvariant()}",
                "Trade Goods",
                info.Name,
                $"Ordinary price {info.Price:0} pesos/ton",
                [
                    $"{info.Name} trades at an ordinary base rate of {info.Price:0} pesos per ton, rising sharply during shortages, raids, or wartime demand.",
                    good == Good.Provisions
                        ? "Essential food and water for the company. Running low causes hunger, desertion, and eventually mutiny."
                        : good == Good.Munitions
                            ? "Powder and shot fetch a premium in nations at war."
                            : "Buy where warehouses overflow and sell in ports short of supply, or use shipping letters to track prices.",
                ],
                [.. makers, .. buyers, "term:divide-the-plunder"],
                "scenes/merchant.jpg"));
        }

        // 5. Weather & Sea
        raw.Add(new EncyclopediaArticle("weather:trade-winds", "Weather & Sea", "Trade Winds",
            "Prevailing easterlies across the Caribbean Sea",
            [
                "Steady east-north-easterly trade winds blow across the Caribbean throughout the year, shifting south in winter and north in summer.",
                "Fore-and-aft rigs like sloops and pinnaces point closer into the wind; square-rigged galleons and frigates run fastest downwind.",
            ],
            ["weather:hurricanes", "weather:currents", "ship:sloop", "ship:war_galleon"], "scenes/chart_paper.jpg"));
        raw.Add(new EncyclopediaArticle("weather:hurricanes", "Weather & Sea", "Hurricanes & Squalls",
            "Severe summer and autumn storms that shred full canvas",
            [
                "From summer into autumn, cyclonic storms sweep across the Main. Reefing sail protects rigging while crossing a squall’s outer bands.",
                "An upgraded Barometer gives extra margin along storm edges before rigging takes damage.",
            ],
            ["weather:trade-winds", "weather:northers", "weather:shoals"], "scenes/chart_paper.jpg"));
        raw.Add(new EncyclopediaArticle("weather:northers", "Weather & Sea", "Winter Northers",
            "Sudden cold northerly winds sweeping out of the Gulf from December through February",
            [
                "From December through February, repeating winter fronts sweep out of the Gulf of Mexico across Cuba, the Yucatan Channel and the western Caribbean.",
                "During a norther, the wind swings toward the north and strengthens by up to 45% over the ordinary breeze. Northbound beats slow sharply while southbound passages and beam reaches toward the Spanish Main gain speed.",
            ],
            ["weather:trade-winds", "weather:currents", "sea:points"], "scenes/chart_paper.jpg"));
        raw.Add(new EncyclopediaArticle("weather:currents", "Weather & Sea", "Caribbean Currents",
            "Westward equatorial drift, Yucatan & Florida Channel stream, and Panama countercurrent",
            [
                "The Caribbean Current sets westward past the Lesser Antilles, accelerates northward through the Yucatan Channel, and turns east through the Florida Channel toward the Atlantic.",
                "Near the Isthmus of Panama, an eastward countercurrent helps captains beat back against the trades. Currents weaken over shallow banks and inside sheltered bays, and chart route estimates factor both current set and winter wind shifts.",
            ],
            ["weather:trade-winds", "weather:northers", "weather:shoals", "port:havana", "port:portobelo"], "scenes/chart_paper.jpg"));
        raw.Add(new EncyclopediaArticle("weather:shoals", "Weather & Sea", "Shoals & Reefs",
            "Shallow banks that shelter light craft and snag deep-draught warships",
            [
                "Dotted blue banks on the chart mark shallow water. Shallow-draught sloops and pinnaces cross freely, while deep hulls drag and slow.",
                "Unmarked rocks and coastal reefs damage hulls on impact — keep a sharp lookout in fog or night squalls.",
            ],
            ["ship:sloop", "ship:pinnace", "weather:currents"], "scenes/chart_paper.jpg"));

        // 6. Historical Figures (rivals from career.json)
        foreach (var (key, rival) in rules.Data.Rivals.Cast.Where(p => p.Value.History)
            .OrderBy(p => p.Value.Year).ThenBy(p => p.Value.Name, StringComparer.Ordinal))
        {
            var links = new List<string> { $"port:{rival.Home}", $"ship:{rival.Kind}", "term:divide-the-plunder" };
            if (rival.Patron is { } patron) links.Add($"nation:{patron.ToString().ToLowerInvariant()}");
            raw.Add(new EncyclopediaArticle(
                $"figure:{key}",
                "Historical Figures",
                rival.Name,
                $"{(rival.ClassicNine ? "Classic Nine Rival · " : "")}Commanded the {rival.Ship} ({(string.IsNullOrWhiteSpace(rival.HistoricalEra) ? rival.Year.ToString() : rival.HistoricalEra)})",
                [
                    $"{rival.Name} sails the {rival.Ship} ({rules.Ships[rival.Kind].Name}) out of {(rules.Chart.Map.Harbours.TryGetValue(rival.Home, out var h) ? h.Name : rival.Home)}.",
                    rival.Description,
                    $"Boldness {rival.Boldness}/10 · Cunning {rival.Cunning}/10 · Loyalty {rival.Loyalty}/10. Defeating or bringing classic rivals to terms advances your Top Ten Pirates standing.",
                ],
                links.ToArray(),
                "scenes/tavern.jpg"));
        }

        // 7. Game Terms
        raw.Add(new EncyclopediaArticle("term:letter-of-marque", "Game Terms", "Letter of Marque",
            "Royal commission authorising lawful raids against a crown’s enemies",
            [
                "A Letter of Marque makes attacks on a crown’s declared enemies lawful privateering, earning goodwill, promotions, and pardon of wartime prizes when peace returns.",
                "Attacking neutral or friendly ships while holding a commission violates its terms unless the target is wanted on a warrant or holding a hostage.",
            ],
            ["term:ranks-and-land", "nation:england", "nation:france", "nation:spain", "nation:netherlands"], "scenes/governor.jpg"));
        raw.Add(new EncyclopediaArticle("term:ranks-and-land", "Game Terms", "Ranks, Land Grants & Discounts",
            "Crown promotions grant 50-acre estates and shipyard fitting discounts",
            [
                "Rising from Privateer through Captain, Commodore, Knight, Vice-Admiral, and Lieutenant-Governor unlocks higher mission pay, free repairs, naval warship escorts, and naming governors.",
                "Starting at Captain, each new rank step awards a landed estate in units of 50 acres (up to 1,050 acres per crown), valued directly toward your retirement fame.",
                "Knights receive a 25% discount on shipyard fittings, Vice-Admirals pay half price, and Lieutenant-Governors fit out their ships free of charge.",
            ],
            ["term:letter-of-marque", "term:protected-savings", "ship:frigate"], "scenes/governor.jpg"));
        raw.Add(new EncyclopediaArticle("term:divide-the-plunder", "Game Terms", "Divide the Plunder",
            "Share out the company chest ashore, lock retirement savings, and refit",
            [
                "Dividing the plunder pays every hand their share, sells uncommanded prizes and trade cargo, refits the flagship over four months, and lets you adjust difficulty or retire.",
                "Crew morale and future recruiting depend directly on whether each sailor’s share meets expectations for the length of the voyage.",
            ],
            ["term:protected-savings", "term:hideout", "term:prison-marooning"], "scenes/divide.jpg"));
        raw.Add(new EncyclopediaArticle("term:protected-savings", "Game Terms", "Protected Retirement Savings",
            "Unspendable share locked automatically on every division for retirement fame",
            [
                "When you divide the plunder, the game sets aside 75% of your full share, rounded down. It saves less if needed to leave a 400-peso operating stake, counting the spendable cash you already have.",
                "Suppose your share is 800 pesos. With 0 pesos on hand, you save 400 pesos. With 400 pesos on hand, you save 600 pesos. You cannot deposit into or withdraw from protected savings manually.",
                "Protected savings cannot pay for hideout founding or upgrades, merchants, shipyards, taverns, or prison ransom — they remain untouchable and count directly toward Wealth fame alongside owned land at retirement.",
            ],
            ["term:divide-the-plunder", "term:hideout", "term:ranks-and-land"], "scenes/divide.jpg"));
        raw.Add(new EncyclopediaArticle("term:lost-cities", "Game Terms", "The Four Lost Cities",
            "Cíbola, El Dorado, Lost Aztec City, and Lost Incan City",
            [
                "Indigenous village chiefs, Jesuit mission abbots, and independent native port leaders hold fragments of four lost-city maps.",
                "Each informant shares at most one piece per city (free if you carry a native artifact or holy relic, otherwise 150 pesos). Assemble all four pieces to chart the landing and claim the ruins.",
            ],
            ["nation:kalinago", "nation:miskitu", "term:hideout"], "scenes/expedition.jpg"));
        raw.Add(new EncyclopediaArticle("term:hideout", "Game Terms", "Pirate Hideout",
            "Secret cove with dock, storehouse, tavern, lookout, and shore battery",
            [
                "Claim one of four secluded coves for 600 spendable pesos of your own and seven days of work. Upgrade a Storehouse (levels 1–3) to stash up to 4,000 pesos per level (12,000 max) from the undivided crew chest and 16 tons per level (48 tons max) of cargo — personal fortune and protected savings are kept separately.",
                "Upgrade a Dock (levels 1–3) to lay up 1–3 uncaptained prizes safe from division sale. Empty the storehouse, bring out berthed ships and settle any active raid before moving to another cove; high exposure draws crown raids, countered by Lookouts and Batteries.",
            ],
            ["term:divide-the-plunder", "term:protected-savings", "nation:pirates"], "scenes/port_pirate.jpg"));
        raw.Add(new EncyclopediaArticle("term:prison-marooning", "Game Terms", "Prison, Escape & Crew Stashes",
            "Captivity, marooning, and property hidden by loyal shipmates",
            [
                "Losing your last ship in battle leaves you marooned or thrown in irons until you pay ransom, pick the lock, escape, or wait out your sentence.",
                "When imprisoned, loyal crew members salvage a portion of your chest, fittings, cargo, or a tender at your release port for you to reclaim.",
            ],
            ["term:protected-savings", "term:hostage-rescue"], "scenes/tavern.jpg"));
        raw.Add(new EncyclopediaArticle("term:hostage-rescue", "Game Terms", "Courtship & Colonel Mendoza",
            "Letters, favours, hostage rescue voyages, and wedding ceremonies",
            [
                "Build trust with shore contacts through confidences, deliveries, gifts, and letters between sister ports.",
                "If Colonel Mendoza abducts your sweetheart aboard La Venganza, consult the governor for his sailing lead, intercept his galleon at sea, and bring her home safely before your wedding ceremony.",
            ],
            ["term:prison-marooning", "term:ranks-and-land"], "scenes/port_french.jpg"));

        AddGuides(raw, rules);

        // Sanitize all links so every link resolves to an existing article in the book.
        var validIds = raw.Select(a => a.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var clean = raw.Select(a => a with
        {
            Links = a.Links.Where(id => id != a.Id && validIds.Contains(id)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
        }).ToList();

        return new EncyclopediaBook(clean);
    }
}

/// <summary>Parses and formats keyboard shortcuts with explicit Shift modifier support (UI-10).</summary>
public static class KeyBindingFormat
{
    public const string ShiftPrefix = "Shift+";

    public static (string Key, bool Shift) Parse(string spec)
    {
        if (string.IsNullOrWhiteSpace(spec)) return ("", false);
        var trimmed = spec.Trim();
        return trimmed.StartsWith(ShiftPrefix, StringComparison.OrdinalIgnoreCase)
            ? (trimmed[ShiftPrefix.Length..].Trim(), true)
            : (trimmed, false);
    }

    public static string Format(string key, bool shift) =>
        string.IsNullOrWhiteSpace(key) ? "" : shift ? $"{ShiftPrefix}{key.Trim()}" : key.Trim();

    public static bool SameBinding(string a, string b)
    {
        var pa = Parse(a);
        var pb = Parse(b);
        return pa.Shift == pb.Shift && string.Equals(pa.Key, pb.Key, StringComparison.OrdinalIgnoreCase);
    }

    public static bool Matches(string bindingSpec, string pressedKey, bool pressedShift)
    {
        var (key, shift) = Parse(bindingSpec);
        return shift == pressedShift && string.Equals(key, pressedKey, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Locates a direct career save file passed on the command line (UI-04).</summary>
public static class SaveFileLocator
{
    public static string? FindCareerArg(IEnumerable<string> args)
    {
        foreach (var raw in args)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            if (raw.StartsWith("--open-file=", StringComparison.OrdinalIgnoreCase))
            {
                var value = raw["--open-file=".Length..].Trim('"');
                if (!string.IsNullOrWhiteSpace(value)) return value;
                continue;
            }
            if (raw.StartsWith('-')) continue;
            if (raw.EndsWith(".career", StringComparison.OrdinalIgnoreCase) ||
                raw.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                raw.EndsWith(".pirates_savegame", StringComparison.OrdinalIgnoreCase))
                return raw;
        }
        return null;
    }
}

/// <summary>Pan, zoom, and independent overlay filters for the Caribbean chart (UI-13).</summary>
public sealed class ChartFilterState
{
    public bool Events { get; set; } = true;
    public bool Romance { get; set; } = true;
    public bool Soldiers { get; set; } = true;
    public bool Wealth { get; set; } = true;

    /// <summary>Military sightings follow the Soldiers layer; merchant and other traffic follow the Wealth layer.</summary>
    public bool ShowsVessel(bool isMilitary) => isMilitary ? Soldiers : Wealth;

    public string LayerLegend => "Soldiers: garrisons & warships · Wealth: town rings, merchants & treasure";

    public double Zoom { get; private set; } = 1.0;
    public double PanX { get; private set; }
    public double PanY { get; private set; }

    public void ZoomBy(double factor)
    {
        Zoom = Math.Clamp(Zoom * factor, 1.0, 3.0);
        ClampPan();
    }

    public void PanBy(double dx, double dy)
    {
        PanX += dx / Zoom;
        PanY += dy / Zoom;
        ClampPan();
    }

    public void ResetView()
    {
        Zoom = 1.0;
        PanX = 0;
        PanY = 0;
    }

    private void ClampPan()
    {
        var maxPan = Math.Max(0, (Zoom - 1.0) / (2.0 * Zoom));
        PanX = Math.Clamp(PanX, -maxPan, maxPan);
        PanY = Math.Clamp(PanY, -maxPan, maxPan);
    }

    /// <summary>Clips a 2D line segment to an axis-aligned rectangle using Liang-Barsky (UI-13).</summary>
    public static (double X0, double Y0, double X1, double Y1)? ClipSegment(
        double x0, double y0, double x1, double y1,
        double minX, double minY, double maxX, double maxY)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        double t0 = 0.0, t1 = 1.0;

        bool Clip(double p, double q)
        {
            if (Math.Abs(p) < 1e-12) return q >= 0;
            var r = q / p;
            if (p < 0)
            {
                if (r > t1) return false;
                if (r > t0) t0 = r;
            }
            else
            {
                if (r < t0) return false;
                if (r < t1) t1 = r;
            }
            return true;
        }

        if (!Clip(-dx, x0 - minX) || !Clip(dx, maxX - x0) ||
            !Clip(-dy, y0 - minY) || !Clip(dy, maxY - y0))
            return null;

        return (x0 + t0 * dx, y0 + t0 * dy, x0 + t1 * dx, y0 + t1 * dy);
    }
}
