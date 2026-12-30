using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>The captain's papers: ships, crew, nations and the log, one page each.</summary>
public partial class PapersSheet(CareerStage stage) : CareerSheet(stage)
{
    private static readonly string[] Pages = ["Ships", "Crew", "Orders", "Nations", "Log"];
    private static int page;
    private static Career? lastCareer;
    private static readonly int[] savedScroll = new int[5];
    private static int logPage;

    internal static PapersSheet Logbook(CareerStage stage)
    {
        EnsureCareerState(stage.Career);
        page = Pages.Length - 1;
        return new PapersSheet(stage);
    }

    private static void EnsureCareerState(Career current)
    {
        if (ReferenceEquals(lastCareer, current)) return;
        lastCareer = current;
        Array.Clear(savedScroll);
        logPage = 0;
    }

    internal static PapersSheet NationsPage(CareerStage stage)
    {
        page = 3;
        return new PapersSheet(stage);
    }
    private int leaving = -1;

    protected override string Title => Pages[page];
    protected override string Subtitle => Standing();
    protected override string Portrait => CaptainPortrait.Key(Career.State.Profile);
    protected override (float Left, float Right) Place => (0.18f, 0.82f);

    public override void _Ready()
    {
        EnsureCareerState(Career);
        base._Ready();
        if (savedScroll[page] > 0) RestoreScroll(savedScroll[page]);
    }

    public override void Cover()
    {
        savedScroll[page] = ScrollPosition;
        base.Cover();
    }

    public override void Back()
    {
        savedScroll[page] = ScrollPosition;
        base.Back();
    }

    public override void Turn(int by)
    {
        savedScroll[page] = ScrollPosition;
        page = (page + by + Pages.Length) % Pages.Length;
        Sound.Play("page", 0.6f);
        Hush();
        Refresh();
        if (savedScroll[page] > 0) RestoreScroll(savedScroll[page]);
    }

    protected override void Fill()
    {
        var tabs = Row(6);
        for (var i = 0; i < Pages.Length; i++)
        {
            var index = i;
            var btn = tabs.Button(Pages[i], () => Turn(index - page), 18);
            btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (btn is InkButton ink) ink.SetTab(i == page);
        }

        switch (page)
        {
            case 0: Ships(); break;
            case 1: Crew(); break;
            case 2: Orders(); break;
            case 3: Nations(); break;
            default: Log(); break;
        }

        if (page is not (2 or 3) || page == 2 && !Career.Orders.Any()) Rule();
        Choice("Close", Back);
        Foot.Say("[tab_left] [tab_right]  turn the page      [detail]  show the figures      Esc  close", "[tab_left] [tab_right]  turn the page      [detail]  show the figures      {B}  close");
    }

    // The fleet is the first action on Ships. Shoulder buttons still turn the pages.
    protected override Control First(List<Control> all) => all[page == 0 ? Pages.Length : page];

    private void Ships()
    {
        var (me, kind) = (Career.Player, Career.Flagship);
        Choice("Fleet\nGive orders to ships and officers", () => Pile.Open(new FleetSheet(Stage)));
        Choice($"Rivals · Top Ten #{Career.PlayerPirateRank} · Pirates Defeated {Career.PiratesDefeatedCount}/9\nTop Ten standings, nine-rival progress, sightings and stories", () => Pile.Open(new RivalsSheet(Stage)));
        Choice("Contacts and leads\nStory, letters, fugitives, treasure and hideout", () => Pile.Open(new ContactsSheet(Stage)));
        Choice("Captain’s record · Fame and difficulty", () => Pile.Open(new LegacySheet(Stage)));
        Choice("Your sea chest · Personal equipment", () => Pile.Open(new EquipmentSheet(Stage)));
        Choice("Caribbean chronicle · News and relief", () => Pile.Open(new HistorySheet(Stage)));
        Rule();
        Write($"The {Career.State.Flagship}, your flagship", 24);
        Write($"{kind.Name}. {kind.Draught switch { Draught.Shallow => "She draws little water and can cross the shallows", Draught.Medium => "The shallows slow her", _ => "The shallows slow her badly and hurt her" }}. Carries {kind.Hold:0} tons before making room for reserves, and needs {kind.MinCrew} hands to sail.", 17);
        Gauge("Hull", me.Hull, $"{me.Hull:P0}", me.Hull > 0.4 ? Ui.Green : Ui.Red);
        Gauge("Sails", me.Sails, $"{me.Sails:P0}", me.Sails > 0.4 ? Ui.Green : Ui.Red);
        Gauge("Guns", (double)me.Guns / kind.Guns, $"{me.Guns} of {kind.Guns}", Ui.Green);
        Gauge("Crew on deck", me.CrewShare, $"{me.FightingCrew:0} of {Career.BerthLimit} can fight (min {kind.MinCrew} · max {Career.CarryingCrewLimit(me.Kind, Career.State.Fittings)})", Ui.Green);
        if (Career.ReserveCrew > 0)
            Write($"{me.Crew:0} hands aboard, including {Career.ReserveCrew:0} reserves below. They take {Career.ReserveCrew * OnTheAccount.Sim.Career.TonsPerReserve:0.#} tons of cargo space.", 17);
        Write("Hold:  " + (Career.Laden < 0.5 ? "empty" : string.Join(",  ", Career.Goods.Where(g => Career.Company.Cargo[g] >= 0.5).Select(g => $"{Career.Company.Cargo[g]:0} t {Career.Rules.Data.Goods[g].Name.ToLowerInvariant()}"))) + ".", 17);
        Rule();
        if (Career.State.Prizes.Count == 0) Write("You have no prizes with you.", 17, Ui.Faded);
        foreach (var prize in Career.State.Prizes.ToArray())
        {
            var info = Career.InspectFleetCrew(prize);
            Write($"The {prize.Name}, prize. {info.ClassName}, hull {prize.Hull:P0}, sails {prize.Sails:P0}, {prize.Guns} guns. {info.CurrentHands} hands ({info.FightingHands}/{info.FightingBerths} fight · min {info.MinCrew} · max {info.MaxCarryingHands}).", 18);
            Choice($"Manage the {prize.Name}", () => Pile.Open(new FleetPrizeSheet(Stage, prize)));
        }

        var deeds = Career.State.Deeds;
        Rule();
        Write($"So far: {deeds.Prizes} ships taken, {deeds.Sunk} sunk, {deeds.Losses} of your own lost, {deeds.Plunder:N0} pesos of plunder, {deeds.Voyages} voyages divided.", 17);
    }

    private void Crew()
    {
        var company = Career.Company;
        Choice("Officers", () => Pile.Open(new FleetSheet(Stage, 1)));
        if (Career.WoundDays > 0)
            Write(Career.PapersWoundText, 18, Ui.Red);
        if (Career.Date.Year >= OnTheAccount.Sim.Career.LastDayFor(Career.StartYear).Year)
            Write($"Final year · {Career.DeadlineSettlementRule}", 16, Ui.Red);
        Gauge("Morale", company.Morale / 100, Career.MoraleSummary(Figures),
            company.Morale >= 45 ? Ui.Green : Ui.Red);
        Write("Morale shifts gradually each day toward its target rather than jumping immediately after recruiting or plunder.", 16, Ui.Faded);
        Write("What they are thinking", 22);
        if (Career.MoraleCauses.Count == 0) Write("Nothing much. A quiet voyage.", 18);
        foreach (var (points, why) in Career.MoraleCauses)
        {
            var timing = why.StartsWith("They are proud") || why.StartsWith("They mourn") ? " · fades with time" : "";
            Write($"{(points > 0 ? "▲" : "▼")}  {why}{timing}{(Figures ? $" ({points:+0;−0})" : "")}.", 18, points > 0 ? Ui.Green : Ui.Red);
        }
        if (Career.HungerStatus is { } hunger) Write(hunger, 17, Ui.Red);
        if (Career.DesertionWarning)
            Write("Some may desert at the next port's arrival roll call. Bring in plunder and improve morale before landing.", 17, Ui.Red);
        if (Career.Aboard(Job.Quartermaster) is { } quartermaster) Write(Career.SpecialistEffect(quartermaster), 16, Ui.Faded);
        Rule();
        Write("Plunder", 22);
        var most = Math.Max(1, Math.Max(Career.EachHas, Career.EachExpects));
        Gauge("Each has", Career.EachHas / most, $"{Career.EachHas:N0} pesos coming", Ui.Green);
        Gauge("Hopes for", Career.EachExpects / most, $"{Career.EachExpects:N0} pesos, {Career.MonthsOut:0.#} months out", Ui.Red);
        Write($"In three months they will hope for {Career.ExpectedAfter(Career.MonthsOut + 3):N0}, and in a year for {Career.ExpectedAfter(Career.MonthsOut + 12):N0}. The longer the voyage, the faster it grows, until you divide the plunder in a port.", 17);
        if (Figures) Write($"The chest is reckoned in {company.Shares:0} shares, one for the most men there have been this voyage. Shares of the dead go to their families.", 16, Ui.Faded);
        Rule();
        Write(Career.ProvisionsSummary(), 18, Career.LowFoodWarning ? Ui.Red : Ui.Ink);
        if (Career.Aboard(Job.Cooper) is { } cooper)
            Write($"{cooper.Name} saves {Career.MonthlySpoilageSaved:0.##} tons a month from the usual {Career.MonthlyRations:0.##}.", 17, Ui.Faded);
        Write(company.Repute switch { < 0.75 => "In the taverns they say you pay badly.", > 1.15 => "In the taverns they say you pay well.", _ => "In the taverns they say nothing much about you." }, 17);
    }

    private void Orders()
    {
        var orders = Career.Orders.ToArray();
        if (orders.Length == 0) Write("You have promised nobody anything. Governors, merchants and people in taverns have work for a captain they trust.", 18, Ui.Faded);
        foreach (var mission in orders)
        {
            Write($"★ {mission.Title}", 22);
            if (mission.State == Progress.Taken) Write(Career.MissionBrief(mission), 17);
            Write(Career.Standing(mission), 18, mission.State == Progress.Done ? Ui.Green : Ui.Ink);
            if (mission.State == Progress.Taken)
            {
                var left = Math.Max(0, Career.Deadline(mission) - Career.Day);
                Write($"Due {Career.ReportDay(Career.Deadline(mission)):d MMM yyyy} · {left:0} days left · {mission.Pay:N0} pesos and {mission.Standing:0.##} base standing for doing it.", 17, left < 20 ? Ui.Red : Ui.Faded);
            }

            var to = Career.Destination(mission);
            if (to != Career.State.InPort) Choice($"Set a course for {Career.PlaceName(to)}", () =>
            {
                Stage.Course = to;
                Say(Reply.Yes($"The course is for {Career.PlaceName(to)}, {ChartSheet.TravelTime(Career, to)} away."), "stamp");
            }, Stage.Course == to ? "It is your course already." : null);
            if (mission.State == Progress.Taken) Choice(leaving == mission.Id ? "Yes, give it up\nPeople will say you break your promises" : "Give it up", () =>
            {
                if (leaving == mission.Id) Say(Career.Abandon(mission), "page");
                else
                {
                    leaving = mission.Id;
                    Refresh();
                }
            });
            Rule();
        }

        if (Career.ConsortShip is { } consort) Write($"The {consort.Name} sails with you for another {Career.State.Consort!.Until - Career.Day:0} days.", 18);
    }

    private void Nations()
    {
        var hostile = Career.Rules.Data.Standing.Hostile;
        Reputation();
        Rule();
        if (Career.State.Divided is { Told: true } oath) Write(Career.LoyaltyReport(oath), 17, Ui.Red);
        foreach (var pact in Career.State.Pacts) Write(Career.RecentCrownNews(pact), 15, Ui.Faded);
        Rule();
        foreach (var (nation, standing) in Career.State.Standing)
        {
            Gauge(Career.Of(nation), (standing + 100) / 200, $"{GovernorSheet.Capital(CareerHud.Opinion(standing, Career))}{(Figures ? $" ({standing:0}; hostile at {hostile:0})" : "")}", Flags.Stripe(nation), Flags.Of(nation));
            var service = Career.With(nation);
            if (Career.RankOf(nation) is { } rank) Write($"You are its {rank.Title}. {rank.Benefit}.", 17, Ui.Green);
            if (standing > 0 || service.Rank > 0) Write(Career.WhyNoHonour(nation) is { } not ? $"Next: {not}" : $"Any of its governors will make you {Career.NextRank(nation)!.Title}.", 16);
            var (foes, friends) = Career.ReportedRelations(nation);
            Write($"{(foes.Length > 0 ? $"At war with {Listed(foes)}, and glad of anyone who hurts them" : "At peace")}{(friends.Length > 0 ? $". Allied with {Listed(friends)}" : "")}.", 16, Ui.Faded);
            if (standing <= hostile)
            {
                Write($"Its ports are shut to you, and there are {Career.Bounty(nation):N0} pesos on your head.{(service.Seen is { } seen && Career.Day - seen.Day < Career.Rules.Data.Hunters.SightingDays ? $" Last sighting · {ReportSightingAge(Career.Day - seen.Day)}." : " It has lost track of you.")}", 17, Ui.Red);
                Write("Settle with one of its governors or the go-between in a haven. Take a pardon if it is at war. Send an envoy from a friendly port, or wait: old quarrels fade.", 16, Ui.Faded);
            }
            else if (service.PardonUntil > Career.Day) Write($"You promised to leave its ships alone for another {service.PardonUntil - Career.Day:0} days.", 17, Ui.Red);

            if (Career.Hostile(nation))
            {
                Write(Career.HunterReport(nation), 16);
                if (Career.Fine(nation) is > 0 and var fine)
                    Write($"Settlement here · {fine:N0} pesos · standing restored to {Career.Rules.Data.Standing.AfterFine:0} · prior fines {service.Fines}", 16);
            }
            Choice($"Ranks and privileges of {Career.The(nation)}", () => Pile.Open(new CrownRanksSheet(Stage, nation)));
            if (service.Envoy) Write("Your envoy is on his way.", 16);
            if (service.Why != "") Write($"Lately: {service.Why}", 16);
            Rule();
        }
    }

    private static string ReportSightingAge(double days) => Math.Round(days) switch
    {
        0 => "today",
        1 => "one day ago",
        _ => $"{days:0} days ago",
    };

    private void Log()
    {
        foreach (var lead in Career.State.TavernReports.Where(lead => !Career.IsBarmaidLeadCurrent(lead)))
            Write($"Out of date · {lead.Ship} · Last sighting {Career.ReportDay(lead.Day):d MMM yyyy}.", 16, Ui.Faded);
        var totalPages = Career.LogPageCount();
        logPage = Math.Clamp(logPage, 0, totalPages - 1);
        var entries = Career.LogPage(logPage);
        foreach (var line in entries)
        {
            var row = Row(10);
            row.Glyph(CareerHud.LogIcon(line.Kind), 16f);
            var date = Career.ReportDay(line.Day);
            row.Text($"{date:d MMM yyyy}", 15, Ui.Faded).CustomMinimumSize = new Vector2(100, 0) * Ui.Scale;
            var text = row.Text(Figures && line.Change is { } change ? $"{line.Text} ({change})" : line.Text, 17);
            text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            // Lets the arrow keys and D-pad walk down the page.
            row.FocusMode = FocusModeEnum.All;
            row.FocusEntered += () => text.AddThemeColorOverride("font_color", Ui.Red);
            row.FocusExited += () => text.AddThemeColorOverride("font_color", Ui.Ink);
        }
        if (totalPages > 1)
        {
            var start = logPage * OnTheAccount.Sim.Career.LogPageSize + 1;
            var end = start + entries.Count - 1;
            Write($"Showing {start}–{end} of {Career.Log.Count} retained entries (saves keep up to {OnTheAccount.Sim.Career.MaxRetainedLogEntries}; oldest {OnTheAccount.Sim.Career.LogTrimBatch} trim when full).", 16, Ui.Faded);
            var nav = Row(8);
            if (logPage > 0)
            {
                var newer = nav.Button("Newer entries", () =>
                {
                    logPage--;
                    savedScroll[page] = 0;
                    RefreshPage();
                }, 17);
                newer.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            }
            if (logPage + 1 < totalPages)
            {
                var older = nav.Button("Older entries", () =>
                {
                    logPage++;
                    savedScroll[page] = 0;
                    RefreshPage();
                }, 17);
                older.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            }
        }
        else if (Career.Log.Count > 0)
            Write($"Retains up to {OnTheAccount.Sim.Career.MaxRetainedLogEntries} log entries in the save ({Career.Log.Count} recorded).", 16, Ui.Faded);
    }
}
