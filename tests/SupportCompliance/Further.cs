using OnTheAccount.Sim;

internal static partial class Support
{
    private static void FurtherDetails()
    {
        {
            var sampled = false;
            for (ulong seed = 1; seed <= 32 && !sampled; seed++)
            {
                var c = Start(seed, difficulty: Difficulty.Terror);
                Require(c.LeavePort());
                c.Player.Fit(crew: 70);
                c.Company.Morale = 30;
                var vessel = c.State.Vessels.First(v => v.Nation == Nation.Spain && v.Trade == Trade.Merchant);
                var hull = BringAlongside(c, vessel);
                hull.Fit(crew: 12);
                var captainCrew = c.Player.Crew;
                c.Take(hull);
                var invited = c.Spoils?.Volunteers ?? 0;
                if (invited is <= 0 or >= 7) continue;
                Require(c.TakeMen(invited));
                Check("COM-040.detail.small_capture_volunteers", new
                {
                    few = invited < captainCrew / 10,
                    boarded = c.Player.Crew - captainCrew == invited,
                    leftCrew = hull.Crew == 12 - invited && hull.Crew > 0
                }, new { few = true, boarded = true, leftCrew = true },
                    "Capture an undermanned merchant at Terror difficulty. A small voluntary band can board and the rival retains its remaining crew.");
                sampled = true;
            }
            if (!sampled) throw new InvalidOperationException("No seeded capture returned positive offers below one tenth of flagship hands.");
        }

        {
            var c = Start(17, difficulty: Difficulty.Terror);
            c.Company.Chest = 1200;
            foreach (var gear in Enum.GetValues<Gear>()) c.State.Equipment[gear] = 2;
            var reordered = Reload(c);
            reordered.State.Equipment.Clear();
            foreach (var gear in Enum.GetValues<Gear>().Reverse()) reordered.State.Equipment[gear] = 2;
            var original = c.Divide();
            var repeated = reordered.Divide();
            Require(original);
            Require(repeated);
            var count = Enum.GetValues<Gear>().Length;
            Check("QST-057.detail.division_item_order", new
            {
                partialLoss = c.State.Equipment.Count > 0 && c.State.Equipment.Count < count,
                noDowngrade = c.State.Equipment.Values.All(tier => tier == 2),
                sameOrderOutcome = original == repeated && Enum.GetValues<Gear>().All(gear => c.Tier(gear) == reordered.Tier(gear)),
                persisted = Reload(c).State.Equipment.Count == c.State.Equipment.Count
            }, new { partialLoss = true, noDowngrade = true, sameOrderOutcome = true, persisted = true },
                "Two actual seeded divisions with opposite insertion order protect stable item-loss order and keep retained items at tier two.");
        }

        {
            var c = Start();
            var map = c.Rules.Chart.Map;
            Require(c.LeavePort());
            var outbound = new Vec2(map.West - 100, map.South - 20);
            c.Player.MoveTo(outbound, 270, 8);
            c.Step();
            Check("COM-110.detail.chart_edge_movement", new
            {
                onBoundary = Math.Abs(c.Player.Position.X - map.West) < 1e-8,
                headingKept = Math.Abs(c.Player.Heading - 270) < 1e-8
            }, new { onBoundary = true, headingKept = true },
                "One real sailing tick from the staged westward course outside the chart. Measures hull constraint and heading only.");
        }

        {
            var c = Start();
            var contact = c.Rules.Data.Partners.Single(profile => profile.Id == "reid");
            Require(Call(c, contact.Port));
            c.State.Ports[contact.Port].Visits = 2;
            Require(c.ChoosePartner(contact, "meet"));
            Require(c.ChoosePartner(contact, "public"));
            var normal = Reload(c);
            var equipped = Reload(c);
            equipped.State.Equipment[Gear.Shoes] = 2;
            var bad = normal.FinishSocialRehearsal(contact, false);
            var withShoes = equipped.FinishSocialRehearsal(contact, false);
            Require(bad);
            Require(withShoes);
            var good = c.FinishSocialRehearsal(contact, true);
            Require(good);
            Check("ACN-133.detail.rehearsal_wrong_response", new
            {
                unchanged = bad.Text == withShoes.Text,
                noAutomaticReport = equipped.State.Notebook.GetValueOrDefault(contact.Correspondent)?.Source != contact.Name,
                successReport = c.State.Notebook.GetValueOrDefault(contact.Correspondent)?.Source == contact.Name
            }, new { unchanged = true, noAutomaticReport = true, successReport = true },
                "Run the wrong-response rehearsal outcome without and with tier-two shoes, alongside a successful control.");
        }

        {
            var c = Start();
            var rival = c.RivalRumours(RivalClueSource.Tavern).FirstOrDefault()
                ?? throw new InvalidOperationException("The opening tavern provided no rival intelligence.");
            Require(c.AskAboutRival(rival, RivalClueSource.Tavern));
            var initial = c.RivalIntel(rival)?.Temperament;
            Require(c.AskAboutRival(rival, RivalClueSource.Contacts));
            var id = rival.Id;
            var saved = Reload(c);
            var intel = saved.RivalIntel(saved.State.Rivals.Single(r => r.Id == id));
            Check("PLT-057.detail.second_clue_temperament", new
            {
                firstUnknown = initial is null,
                secondKnown = intel?.Temperament is not null,
                hint = !string.IsNullOrWhiteSpace(intel?.Hint)
            }, new { firstUnknown = true, secondKnown = true, hint = true },
                "Ask the tavern and harbour pilots for two independent rival clues, then inspect the saved temperament and hint.");
        }

        {
            var c = Start();
            var good = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["morgan"] = "frigate", ["teach"] = "large_frigate", ["kidd"] = "frigate", ["lafitte"] = "sloop_of_war",
                ["bonnet"] = "sloop", ["lolonnais"] = "brigantine", ["brasiliano"] = "brig",
                ["roberts"] = "large_frigate", ["rackham"] = "sloop"
            };
            var real = new Dictionary<string, string>(StringComparer.Ordinal);
            var target = new DateOnly(1719, 1, 1);
            var day = target.DayNumber - new DateOnly(c.StartYear, 3, 1).DayNumber;
            c.World.Skip(day - c.Day);
            c.State.Moved = day;
            c.State.Calendar = day;
            for (var wave = 0; wave < 8 && real.Count < good.Count; wave++)
            {
                foreach (var rival in c.State.Rivals.ToArray())
                {
                    if (c.RivalShip(rival) is not { } ship) continue;
                    if (good.ContainsKey(rival.Id)) real.TryAdd(rival.Id, ship.Kind);
                    c.EndRival(rival, RivalStatus.Retired);
                }
                foreach (var vessel in c.State.Vessels.Where(v => v.Trade == Trade.Pirate && v.Ship < 0))
                {
                    vessel.Lying = true;
                    vessel.SailsOn = double.MaxValue;
                    vessel.Prey = null;
                    vessel.Position = c.Rules.Chart.Aim(vessel.From);
                    vessel.Way = [];
                }
                c.Pass(1);
            }
            Check("NAV-107.detail.signed_on_named_hulls", real.OrderBy(pair => pair.Key).Select(pair => pair.Value).ToArray(),
                good.OrderBy(pair => pair.Key).Select(pair => pair.Value).ToArray(),
                "Observe named original captains taking command of real vessels after opening eligible berths in a staged 1719 career. Excludes successor hulls.",
                new[] { "royal_sloop", "brigantine", "brig_of_war", "brig", "brigantine", "large_frigate", "sloop_of_war", "sloop_of_war", "frigate" });
        }
    }
}
