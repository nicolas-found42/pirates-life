namespace OnTheAccount.Sim;

public sealed partial class EncyclopediaBook
{
    private static string ArticleKey<T>(T value) where T : Enum => value.ToString().ToLowerInvariant();

    public static string ShipFamily(string key) => key switch
    {
        "war_canoe" or "pinnace" or "mail_runner" => "Pinnace family",
        "sloop" or "sloop_of_war" or "royal_sloop" => "Sloop family",
        "brigantine" or "brig" or "brig_of_war" => "Brig family",
        "coastal_barque" or "barque" or "ocean_barque" => "Barque family",
        "fluyt" or "large_fluyt" or "west_indiaman" => "Fluyt family",
        "merchantman" or "large_merchantman" or "east_indiaman" => "Merchantman family",
        "fast_galleon" or "war_galleon" or "flag_galleon" => "Armed galleon family",
        "trade_galleon" or "royal_galleon" or "treasure_galleon" => "Trade galleon family",
        "frigate" or "large_frigate" or "ship_of_the_line" => "Frigate family",
        _ => "Independent class",
    };

    private static void AddGuides(List<EncyclopediaArticle> entries, CareerRules rules)
    {
        void Add(string id, string category, string title, string summary, string[] paragraphs, params string[] related)
            => entries.Add(new(id, category, title, summary, paragraphs, related));
        var fittingLinks = Enum.GetValues<Fitting>().Select(f => $"fitting:{ArticleKey(f)}").ToArray();
        var officerLinks = Enum.GetValues<Job>().Select(j => $"officer:{ArticleKey(j)}").ToArray();
        var gearLinks = Enum.GetValues<Gear>().Select(g => $"gear:{ArticleKey(g)}:1").ToArray();
        Add("gear:guide", "Personal Gear", "Outfitting a captain", "Where to buy, how to upgrade and what can go missing",
        [
            "Travelling merchants sell personal belongings in major and minor taverns. Four categories rotate monthly by market. Major markets quote the same prices at all difficulties. A small settlement adds 10%. Charts and leads are separate offers.",
            "A finer item replaces the basic one. No second copy fits in a slot. Captains can also receive some equipment as presents.",
            "Division risks 0%, 5%, 10% or 15% per item from Landsman through Terror. Capture at sea and marooning roll first, at 0%, 10%, 20% or 30%. The scene uses only equipment you retained.",
        ], gearLinks);
        foreach (var kind in Enum.GetValues<Gear>())
        for (var tier = 1; tier <= 2; tier++)
        {
            var key = ArticleKey(kind);
            Add($"gear:{key}:{tier}", "Personal Gear", Career.GearName(kind, tier), tier == 1 ? "Basic equipment" : "Improved equipment",
            [
                Career.GearEffect(kind, tier),
                $"Ask a travelling merchant when this category is in stock. The ordinary price is {Career.GearPrice(kind, tier)} pesos in town and {Career.GearPrice(kind, tier, true)} pesos in a small tavern.",
                tier == 1 ? "An upgrade takes the place of this item." : $"Buy over the {Career.GearName(kind, 1)} to keep the improved item. Both tiers follow the same loss rules.",
            ], $"gear:{key}:{3 - tier}", "gear:guide");
        }

        foreach (var job in Enum.GetValues<Job>())
        {
            var (name, effect, guide) = job switch
            {
                Job.Navigator => ("Navigator", "Improves sailing speed and route advice. An officer away in a prize no longer provides this bonus to the flagship.", "sea:points"),
                Job.MasterGunner => ("Master gunner", "Improves gunnery and reload. An officer aboard can work the flagship's guns.", "sea:shot"),
                Job.Boatswain => ("Boatswain", "Strengthens the boarding party and improves sail handling while aboard.", "guide:boarding"),
                Job.Carpenter => ("Carpenter", "Makes limited repairs to the flagship's hull outside combat. Finish a full restoration at a yard.", "sea:ship-damage"),
                Job.Surgeon => ("Surgeon", "Treats the captain's wounds and improves recovery, alongside any medicine carried.", "gear:medicine:1"),
                Job.Cooper => ("Cooper", "Preserves the flagship's stores and helps stretch provisions.", "good:provisions"),
                Job.Cook => ("Cook", "Improves the crew's spirits. Even good meals cannot replace missing provisions.", "good:provisions"),
                Job.Sailmaker => ("Sailmaker", "Patches the flagship's rigging outside active combat. Finish a full restoration at a yard.", "sea:ship-damage"),
                _ => ("Quartermaster", "Helps manage the crew's shares and the return from sale at division.", "term:divide-the-plunder"),
            };
            Add($"officer:{ArticleKey(job)}", "Specialists", name, effect,
                [effect, $"Find candidates in ports and among captives. Officers in command elsewhere occupy one of {Career.OfficerCapacity} officer places and do not serve aboard the flagship."], guide);
        }

        foreach (var (fitting, data) in rules.Data.Fittings.Types.OrderBy(x => x.Key))
        {
            var name = fitting switch
            {
                Fitting.CleanHull => "Clean hull", Fitting.LightSails => "Light sails",
                Fitting.StrongFrames => "Strong frames", Fitting.FinePowder => "Fine powder",
                Fitting.Hammocks => "Extra hammocks", Fitting.SwivelGuns => "Swivel guns",
                Fitting.ChainShot => "Chain shot", Fitting.GrapeShot => "Grape shot",
                Fitting.CopperPlating => "Copper plating", Fitting.CottonSails => "Cotton sails",
                _ => "Bronze cannon",
            };
            var effect = fitting switch
            {
                Fitting.CleanHull => "Raises speed with a fair wind.", Fitting.LightSails => "Shortens the time to set or reduce sail.",
                Fitting.StrongFrames => "Reduces damage to the hull.", Fitting.FinePowder => "Improves range and damage to hulls and rigging.",
                Fitting.Hammocks => "Allows more hands to serve on this hull.", Fitting.SwivelGuns => "Improves the boarding party’s strength.",
                Fitting.ChainShot => "Unlocks rigging shot.", Fitting.GrapeShot => "Unlocks a close range load against crews.",
                Fitting.CopperPlating => "Improves turning.", Fitting.CottonSails => "Improves sailing speed.",
                _ => "Reduces shot spread.",
            };
            var yards = rules.Data.Towns.Where(x => x.Value.Yard > 0
                && rules.Data.Fittings.Yards.GetValueOrDefault(x.Key, rules.Data.Fittings.Common).Contains(fitting)).Select(x => x.Key).Order().ToArray();
            Add($"fitting:{ArticleKey(fitting)}", "Fittings", name, effect,
            [
                effect,
                $"Nominal installation takes {data.Days} days. The hull, workshop and rank determine the quote. This fitting stays with the ship.",
                $"Available from {string.Join(", ", yards.Select(key => rules.Chart.Map.Harbours[key].Name))}.",
            ], [..yards.Select(key => $"port:{key}"), "sea:ship-damage", "term:ranks-and-land"]);
        }

        var ranks = rules.Data.Service.Ranks;
        for (var i = 0; i < ranks.Length; i++)
        {
            var rank = ranks[i];
            Add($"rank:{i+1}", "Rank & Society", rank.Title, rank.Benefit,
                [$"Service step {i + 1}. Base standing threshold {rank.Standing:0}.", rank.Benefit,
                 $"Recruiting ×{rank.Recruits:0.##}, repairs ×{rank.Repairs:0.##}, and mission pay ×{rank.Pay:0.##}."], "term:ranks-and-land");
        }
        Add("rank:services", "Rank & Society", "Settlements and services", "What to ask for when you call at a landing",
        [
            "At a crown harbour, the governor handles commissions, honours and official work. Taverns supply crew, rumours and travelling merchants. A place with a suitable yard can fit, repair or buy ships.",
            "In a European minor settlement, ask the mayor about work and the trader about stock. At a pirate haven, look for a lookout or tavern keeper and a berth away from crown rule.",
            "A mission's abbot can treat the crew, offer a shipping commission or intercede with a crown. A village chief can help with herbal remedies, trade and knowledge of lost cities.",
            "Settlement sites are discovered through travel and charts. This directory lists services without revealing the position of any hidden settlement.",
        ], [.. Enumerable.Range(1, ranks.Length).Select(i => $"rank:{i}"), "term:lost-cities", "term:letter-of-marque", "gear:rutter:1"]);
        Add("sea:points", "Seamanship", "Points of sail", "Choose a heading that gives the canvas useful wind",
            ["Port is the ship’s left side looking forward and starboard is the right. Windward is toward the source of the wind. Leeward is away from it.",
             "The points of sail run from close to the wind through a beam reach to a run. Read the wind dial for the ship you command. The green part shows the best headings available now.",
             "Full canvas gives speed in a fair wind. Reduce sail for difficult turns, storm margins and control in a fight."],
            "ship:pinnace", "ship:sloop", "ship:frigate", "weather:trade-winds",
            "sea:fore", "sea:aft", "sea:abaft", "sea:bow", "sea:stern",
            "sea:port", "sea:starboard", "sea:windward", "sea:leeward", "sea:anchor");
        Add("sea:anchor", "Seamanship", "Anchor", "Holding station off a port, reef or landing cove",
            ["Dropping anchor brings a ship to rest off a harbour, settlement or coastal landing so boats can row ashore.",
             "Watch the draught of your hull near coastal banks and reefs before approaching an anchorage."],
            "sea:points", "sea:ship-damage", "weather:shoals", "rank:services");
        Add("sea:fore", "Seamanship", "Fore", "Toward the front half of the ship",
            ["Fore refers to the forward part of a vessel, toward the bow. Fore-and-aft sails align along the hull and point closer into the wind."],
            "sea:aft", "sea:bow", "sea:points");
        Add("sea:aft", "Seamanship", "Aft", "Toward the rear half of the ship",
            ["Aft refers to the rear part of a vessel, toward the stern and quarterdeck."],
            "sea:fore", "sea:abaft", "sea:stern", "sea:points");
        Add("sea:abaft", "Seamanship", "Abaft", "Behind a reference point or behind the beam",
            ["Abaft describes a direction farther toward the stern than another part of the ship, or a bearing behind the vessel’s beam."],
            "sea:aft", "sea:stern", "sea:points");
        Add("sea:bow", "Seamanship", "Bow", "The forward end of the hull that parts the sea",
            ["The bow is the front of the ship. Bow chasers and head-on approaches expose a narrow target but prevent full broadsides from bearing."],
            "sea:fore", "sea:stern", "sea:ship-damage", "sea:shot");
        Add("sea:stern", "Seamanship", "Stern", "The rear end of the hull housing the rudder and cabin",
            ["The stern is the back of the ship. Raking fire across an enemy’s stern damages hull and crew while keeping clear of her broadside."],
            "sea:aft", "sea:abaft", "sea:bow", "sea:ship-damage");
        Add("sea:port", "Seamanship", "Port", "The left-hand side of the ship when facing forward",
            ["Port is the ship’s left side looking toward the bow. Keep track of which broadside faces your target as you turn."],
            "sea:starboard", "sea:points", "sea:bow");
        Add("sea:starboard", "Seamanship", "Starboard", "The right-hand side of the ship when facing forward",
            ["Starboard is the ship’s right side looking toward the bow. Turning the helm to starboard swings the bow right."],
            "sea:port", "sea:points", "sea:bow");
        Add("sea:windward", "Seamanship", "Windward", "The weather side facing the oncoming wind",
            ["Windward (or the weather gauge) lies toward the source of the wind. Holding the windward position lets a captain choose when to close or break off."],
            "sea:leeward", "sea:points", "weather:trade-winds");
        Add("sea:leeward", "Seamanship", "Leeward", "The sheltered side away from the wind",
            ["Leeward lies downwind of the ship. Sailing onto a lee shore leaves little sea room if the wind strengthens."],
            "sea:windward", "sea:points", "weather:shoals");
        Add("sea:ship-damage", "Seamanship", "Damage and recovery", "Read the ship’s hull, sails, crew and guns",
            ["Hull damage can make a ship strike, founder or need a yard. Damage to sails reduces manoeuvring before the ship dismasts. Missing guns and hands reduce firepower.",
             "Seek a shipwright for full repair. A carpenter or sailmaker aboard can patch the relevant damage at sea under limited conditions."],
            [.. officerLinks, .. fittingLinks, "sea:shot"]);
        Add("sea:shot", "Seamanship", "Choosing ammunition", "Use distance and angle to choose round, chain or grape",
            ["Round shot is the longest-range option. Chain shot is most useful against sails and rigging, and grape against people at close range.",
             "Shot selection needs the appropriate fitting and enough time for the next load. Check the gun indicator and bring the target into the broadside arc."], "fitting:chainshot", "fitting:grapeshot", "guide:boarding");
        Add("guide:boarding", "Field Guides", "Boarding and surrender", "Get alongside and decide how to commit the party",
            ["Use Target and then Pursue within the displayed range. Steer alongside to grapple. The boarding choices show the stakes of sending more hands, keeping a reserve, negotiating or breaking away.",
             "A victory leads to the prize and any remaining face-off. A failed exchange can wound the captain or cost crew. Breaking off preserves the ship if the situation still allows it."],
            "guide:boarding-success", "guide:boarding-withdrawal", "guide:boarding-failure",
            "sea:shot", "gear:sword:1", "gear:pistol:1", "gear:armor:1", "gear:jacket:1");
        Add("guide:boarding-success", "Field Guides", "Boarding success", "Take the prize or accept a surrender",
            ["Read a surrender offer before deciding whether to send more hands. On capture, inspect the prize, its condition and the crew she needs. If a rival remains aboard, the face-off determines what happens to that captain."],
            "guide:boarding", "sea:ship-damage");
        Add("guide:boarding-withdrawal", "Field Guides", "Boarding withdrawal", "Leave a reserve to cover the retreat",
            ["Sheer off before committing when the option is available. After men are across, Withdraw is an attempt with stated odds. Sending the last reserve can leave nobody to cover the return."],
            "guide:boarding");
        Add("guide:boarding-failure", "Field Guides", "Boarding failure", "Account for what the company lost",
            ["A lost exchange can cost hands and leave the captain wounded. Read the result before committing survivors. Review the crew and wound recovery from the ship’s papers after getting clear."],
            "guide:boarding", "gear:medicine:1");
        Add("guide:cover", "Field Guides", "Entering under cover", "Choose a credible story and read exposure before committing",
            ["Use Land within the marked approach to a closed port to open the cover choices. Pick a disguise, timing and bribe. The result determines whether limited services will open, the captain must retreat, or the guards make an arrest.",
             "Merchant cover buys a limited amount of provisions at a marked-up price. If jailed, read the wait and lockpick choices before choosing a way out."],
            "guide:cover-success", "guide:cover-withdrawal", "guide:cover-failure", "gear:disguise:1", "gear:lockpicks:1", "term:prison-marooning");
        Add("guide:cover-success", "Field Guides", "Cover accepted", "Use the services your story can reach",
            ["The accepted disguise determines which contacts and services will see you. If passing as a merchant, read both the provisions cap and surcharge before buying supplies."],
            "guide:cover", "gear:disguise:1");
        Add("guide:cover-withdrawal", "Field Guides", "Cover withdrawal", "Return to the ship before taking another risk",
            ["Leave when a retreat is offered. A closed harbour still bars an ordinary call, so consider a different approach or seek a pardon from the crown."],
            "guide:cover", "rank:services");
        Add("guide:cover-failure", "Field Guides", "Cover blown", "Compare escape options after arrest",
            ["An exposed approach can end in an arrest. The arrest decision shows when each route can be attempted, what it costs and how retained lockpicks or a key help."],
            "guide:cover", "gear:lockpicks:1", "term:prison-marooning");
        Add("guide:assault", "Field Guides", "Assaulting a town", "Silence the battery before committing a landing party",
            ["Use Harbour defences near a crown harbour to inspect the battery and its arc. Close to the indicated range, choose Engage the harbour battery and confirm. Use Fire with round shot and a bearing that brings your guns to bear.",
             "After the works fall silent, return to Harbour defences at the anchorage and send the landing party. Review the garrison and keep enough men to cover a retreat. An unsuccessful assault can cost hands and time."],
            "guide:assault-success", "guide:assault-withdrawal", "guide:assault-failure", "sea:shot", "sea:ship-damage");
        Add("guide:assault-success", "Field Guides", "Assault victory", "Read the town’s surrender terms",
            ["Silencing the battery opens the landing choice. After taking the town, review the offered settlement action and its consequences before choosing what to do ashore."],
            "guide:assault", "rank:services");
        Add("guide:assault-withdrawal", "Field Guides", "Assault withdrawal", "Keep enough hands to disengage",
            ["Check the landing force against the garrison before committing. Withdraw if the force is too small or the ship needs repair. At sea, steer out of the battery’s range before stopping to assess damage."],
            "guide:assault", "sea:ship-damage");
        Add("guide:assault-failure", "Field Guides", "Assault defeat", "Regroup after a repulsed landing",
            ["A repulse can cost men and time. Read the recorded losses, review the remaining crew and repair the damage before another serious engagement."],
            "guide:assault", "sea:ship-damage");
        Add("guide:shore", "Field Guides", "Shore expeditions", "Follow map clues from the correct anchorage",
            ["Use the chart or treasure journal to identify the approach. Sail to the mark and use Land. Choose the expedition when more than one landing is available, and leave enough hands to keep the ship safe.",
             "Compare each landmark to the next route choice. A wrong trail can cost time and supplies. Two city fragments support a survey. A complete clue set identifies the exact landing."],
            "guide:shore-success", "guide:shore-withdrawal", "guide:shore-failure", "term:lost-cities", "gear:rutter:1");
        Add("guide:shore-success", "Field Guides", "Expedition success", "Claim the find from the expedition report",
            ["Follow the printed landmarks from the proper anchorage. When the route reaches its goal, read the result and return to the ship’s papers to see the discovery or recovered treasure."],
            "guide:shore", "term:lost-cities");
        Add("guide:shore-withdrawal", "Field Guides", "Expedition withdrawal", "Turn back while the route is still uncertain",
            ["Use the return choice when the trail stops matching the landmarks. Check the chart and supplies before starting again."],
            "guide:shore");
        Add("guide:shore-failure", "Field Guides", "Expedition setback", "Read the landmark and the cost of a wrong turn",
            ["Wrong trails can use time and provisions. Compare the new landmark with your clues and return to the coast if you cannot tell which path is correct."],
            "guide:shore", "term:lost-cities");
        Add("guide:courtship", "Field Guides", "A first visit ashore", "Make an introduction and let a relationship grow at its own pace",
            ["Meet a contact at their home port after an introduction through local standing, work, a return visit or suitable dress.",
             "When a contact shares a confidence, choose whether to keep it private or speak up. Practise your answer first to try both replies without spending time. The contact remembers only the answer you give in the conversation.",
             "Conversations and optional introduction rehearsals are deliberate, untimed choices with no reflex test. Listen before advising, choose a favor that advances their own work, and check whether they want a personal gift or will accept jewelry.",
             "Write from the correspondent’s port when both are ready. Read the reply and return when asked. Friendship remains available if circumstances change."], "term:hostage-rescue", "gear:jewelry:1", "gear:shoes:1", "gear:hat:1");
    }
}
