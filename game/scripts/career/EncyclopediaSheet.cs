using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Browsable, cross-linked in-game Pirate-o-pedia encyclopedia (UI-01).</summary>
public partial class EncyclopediaSheet(string? initialArticleId = null, Career? career = null) : Sheet
{
    private static EncyclopediaBook? cached;
    private static EncyclopediaBook Book => cached ??= EncyclopediaBook.Build(Session.Rules);

    private readonly Stack<(string? Article, int Scroll)> history = [];
    private ScrollContainer ArticleScroll => (ScrollContainer)Body.GetParent().GetParent();
    private string? activeCategory;
    private string? currentId = initialArticleId;
    private string searchQuery = "";
    private LineEdit? searchBox;
    private Button? clearSearchBtn;
    private Label? listHeader;
    private VBoxContainer? articleListBox;

    private EncyclopediaArticle? Current => currentId is null ? null : Book.Find(currentId);

    public override bool Typing => searchBox is not null && GodotObject.IsInstanceValid(searchBox) && searchBox.HasFocus();

    protected override string Picture => "scenes/chart_paper.jpg";
    protected override string Title => Current?.Title ?? "Pirate-o-pedia";
    protected override string Subtitle => Current is { } article
        ? $"{article.Category}  ·  {article.Summary}"
        : $"{Book.All.Count} cross-linked articles covering seamanship, people, ports and the captain’s trade.";
    protected override string RunningHead => Current is { } article ? $"Pirate-o-pedia  ·  {article.Category}" : "Pirate-o-pedia";
    protected override (float Left, float Right) Place => (0.16f, 0.84f);

    protected override void Fill()
    {
        searchBox = null;
        clearSearchBtn = null;
        listHeader = null;
        articleListBox = null;
        if (Current is { } article)
        {
            if (article.Picture is { } pic && Art.Illustration(pic) is { } illustration)
            {
                var frame = new TextureRect
                {
                    Texture = illustration,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                    CustomMinimumSize = new Vector2(0, 165 * Ui.Scale),
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                Body.AddChild(frame);
            }

            Write(article.Summary, 20, Ui.Green);
            Rule();
            if (career is not null && article.Id.StartsWith("port:", StringComparison.OrdinalIgnoreCase)
                && career.State.Ports.TryGetValue(article.Id[5..], out var port))
            {
                var key = article.Id[5..];
                Section("Known in this career");
                if (career.State.InPort == key)
                {
                    var ruler = career.RulerOf(key);
                    Write($"{Career.Of(ruler)} · {port.Governor} · {port.Population:N0} people.", 17);
                    Write(career.HarbourTerms(key), 17);
                    if (career.MerchantRefusal(key) is null)
                    {
                        var quote = career.Ask(Good.Provisions);
                        Write($"The merchant asks {quote.Buy:N2} pesos per ton of provisions and has {quote.Store:N1} tons in stock.", 17);
                    }
                    if (ruler != career.Rules.Data.Towns[key].Nation)
                        Choice($"Look up {Career.Of(ruler)}", () => OpenArticle($"nation:{ruler.ToString().ToLowerInvariant()}"));
                }
                else if (career.Knows(key) is { } report)
                {
                    Write($"{career.ReportDate(report):d MMM yyyy} · {report.Source}{(career.Stale(report) ? " · old report" : "")}", 17, Ui.Faded);
                    Write($"{report.Governor} · {report.Population:N0} people · {report.Garrison:N0} in garrison", 17);
                    if (!string.IsNullOrWhiteSpace(report.Event))
                        Write($"Latest news · {report.Event}", 17, Ui.Soft);
                    if (report.Prices.TryGetValue(Good.Provisions, out var food))
                        Write($"Provisions quoted at {(report.Approximate ? "about " : "")}{food:N0} pesos per ton.", 17);
                }
                else
                    Write("Call at the port or read the dated news for its latest governor, population and prices. The entry below describes the starting port.", 17);
                var town = career.Rules.Data.Towns[key];
                var services = town.Independent ? "Chief or community leader, local trade and news."
                    : town.Haven ? $"Tavern, merchant{(town.Yard > 0 ? ", shipwright" : "")} and pirate lookout."
                    : $"Governor, tavern, merchant{(town.Yard > 0 ? " and shipwright" : "")}.";
                Write($"Port services · {services}", 16, Ui.Faded);
                Section("Starting port");
            }
            if (career is not null && article.Id.StartsWith("nation:", StringComparison.Ordinal)
                && Enum.TryParse<Nation>(article.Id[7..], ignoreCase: true, out var nation)
                && Career.Crowns.Contains(nation))
            {
                Section("Latest reports in this career");
                var (foes, allies) = career.ReportedRelations(nation);
                Write(foes.Length == 0 ? "No war reported with another crown." : $"War reported with {string.Join(", ", foes.Select(Career.Of))}.", 17);
                if (allies.Length > 0) Write($"Reported allies · {string.Join(", ", allies.Select(Career.Of))}.", 17);
                if (career.RankOf(nation) is { } rank)
                    Choice($"Your rank · {rank.Title}", () => OpenArticle($"rank:{career.With(nation).Rank}"));
                Section("Background");
            }
            if (article.Id == "sea:points" || article.Id.StartsWith("ship:", StringComparison.Ordinal))
            {
                var ship = Session.Rules.Ships.GetValueOrDefault(article.Id.StartsWith("ship:") ? article.Id[5..] : "sloop");
                if (ship is not null) Body.AddChild(new PointsOfSailDiagram(ship));
            }
            foreach (var (paragraph, index) in article.Paragraphs.Select((value, index) => (value, index)))
            {
                Write(paragraph, 18);
                if (index == 0 && article.Links.Length > 0 && Book.Find(article.Links[0]) is { } related)
                    Choice($"Look up {related.Title}", () => OpenArticle(related.Id));
            }

            if (article.Links.Length > 0)
            {
                Section("See also");
                foreach (var linkId in article.Links)
                {
                    if (Book.Find(linkId) is not { } target) continue;
                    Choice($"{target.Title}\n{target.Category} · {target.Summary}", () => OpenArticle(target.Id));
                }
            }

            Rule();
            if (history.Count > 0) Choice("Previous article", Back);
            Choice("Back to encyclopedia index", () =>
            {
                history.Clear();
                currentId = null;
                RefreshPage();
            });
            Choice("Close", () => Pile.Close(this));
            Foot.Say("Enter  open link     Esc  previous / index", "{A}  open link     {B}  previous / index");
            return;
        }

        searchBox = null;
        clearSearchBtn = null;
        listHeader = null;
        articleListBox = null;

        Section("Categories");
        var catRow1 = Row(6);
        var row1Btns = new List<Button> { AddCategoryButton(catRow1, null, "All") };
        for (var i = 0; i < 3 && i < EncyclopediaBook.Categories.Length; i++)
            row1Btns.Add(AddCategoryButton(catRow1, EncyclopediaBook.Categories[i], EncyclopediaBook.Categories[i]));
        LinkHorizontal(row1Btns);
        var catRow2 = Row(6);
        var row2Btns = new List<Button>();
        for (var i = 3; i < Math.Min(7, EncyclopediaBook.Categories.Length); i++)
            row2Btns.Add(AddCategoryButton(catRow2, EncyclopediaBook.Categories[i], EncyclopediaBook.Categories[i]));
        LinkHorizontal(row2Btns);
        for (var at = 7; at < EncyclopediaBook.Categories.Length; at += 3)
        {
            var row = Row(6);
            var buttons = EncyclopediaBook.Categories.Skip(at).Take(3)
                .Select(category => AddCategoryButton(row, category, category)).ToList();
            LinkHorizontal(buttons);
        }

        var searchRow = Row(8);
        searchRow.Text("Find:", 17, Ui.Faded);
        searchBox = new LineEdit
        {
            Text = searchQuery,
            PlaceholderText = "Search terms, ships, ports or rules…",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 36),
        };
        searchBox.AddThemeFontSizeOverride("font_size", Ui.Points(18));
        Ui.StyleInput(searchBox);
        searchRow.AddChild(searchBox);
        clearSearchBtn = searchRow.Button("Clear", () =>
        {
            searchQuery = "";
            if (searchBox is not null) searchBox.Text = "";
            PopulateArticles();
        }, 16);
        clearSearchBtn.Visible = !string.IsNullOrWhiteSpace(searchQuery);
        searchBox.TextChanged += text =>
        {
            searchQuery = text;
            PopulateArticles();
        };
        searchBox.TextSubmitted += _ =>
        {
            var match = Book.Search(searchQuery, activeCategory).FirstOrDefault();
            if (match is not null) OpenArticle(match.Id);
        };

        listHeader = Write("", 16, Ui.Red);
        listHeader.AddThemeFontOverride("font", Ui.SmallCaps);
        articleListBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        articleListBox.AddThemeConstantOverride("separation", 1);
        Body.AddChild(articleListBox);
        PopulateArticles();

        Rule();
        Choice("Close", () => Pile.Close(this));
        Foot.Say("Arrows and Enter  read article     Esc  close", "D-pad  browse     {A}  read     {B}  close");
    }

    protected override Control First(List<Control> all) => all.OfType<Button>().FirstOrDefault() ?? all[0];

    private void PopulateArticles()
    {
        if (articleListBox is null || listHeader is null) return;
        foreach (var child in articleListBox.GetChildren())
        {
            articleListBox.RemoveChild(child);
            child.QueueFree();
        }
        var filtered = Book.Search(searchQuery, activeCategory);
        if (clearSearchBtn is not null) clearSearchBtn.Visible = !string.IsNullOrWhiteSpace(searchQuery);
        var scope = activeCategory ?? "All articles";
        listHeader.Text = string.IsNullOrWhiteSpace(searchQuery)
            ? $"{scope} ({filtered.Count})"
            : $"{scope} matching “{searchQuery.Trim()}” ({filtered.Count})";
        if (filtered.Count == 0)
        {
            var empty = articleListBox.Text("No articles match that search. Clear the filter or choose another category.", 17, Ui.Faded);
            empty.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            return;
        }
        foreach (var entry in filtered)
        {
            var button = articleListBox.Button($"{entry.Title}{(activeCategory is null ? $"  ·  {entry.Category}" : "")}\n{entry.Summary}", () => OpenArticle(entry.Id), 20);
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
    }

    private Button AddCategoryButton(HBoxContainer row, string? category, string label)
    {
        var active = string.Equals(activeCategory, category, StringComparison.OrdinalIgnoreCase);
        var btn = row.Button(label, () =>
        {
            activeCategory = category;
            RefreshPage();
        }, 16);
        btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (btn is InkButton ink) ink.SetTab(active);
        return btn;
    }

    private static void LinkHorizontal(List<Button> row)
    {
        for (var i = 0; i < row.Count; i++)
        {
            if (i > 0) row[i].FocusNeighborLeft = row[i].GetPathTo(row[i - 1]);
            if (i + 1 < row.Count) row[i].FocusNeighborRight = row[i].GetPathTo(row[i + 1]);
        }
    }

    private void OpenArticle(string id)
    {
        if (Book.Find(id) is null) return;
        if (!string.Equals(currentId, id, StringComparison.OrdinalIgnoreCase))
            history.Push((currentId, ArticleScroll.ScrollVertical));
        currentId = id;
        Sound.Play("page", 0.55f);
        RefreshPage();
    }

    public override void Back()
    {
        if (history.Count > 0)
        {
            var previous = history.Pop();
            currentId = previous.Article;
            Sound.Play("ui_back", 0.5f);
            RefreshPage();
            Callable.From(() => { if (IsInsideTree()) ArticleScroll.ScrollVertical = previous.Scroll; }).CallDeferred();
            return;
        }
        if (currentId is not null)
        {
            currentId = null;
            Sound.Play("ui_back", 0.5f);
            RefreshPage();
            return;
        }
        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            searchQuery = "";
            if (searchBox is not null) searchBox.Text = "";
            PopulateArticles();
            return;
        }
        base.Back();
    }
}

/// <summary>Unified sailing quest log opened directly via F11 or the command keypad (UI-14).</summary>
public partial class QuestLogSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Picture => "scenes/chart_paper.jpg";
    protected override string Title => "Quest log";
    protected override string Subtitle => $"Captain {Career.State.Captain}  ·  {Career.Date:d MMMM yyyy}  ·  Active leads and expeditions";
    protected override (float Left, float Right) Place => (0.2f, 0.8f);

    protected override void Fill()
    {
        if (Career.ActiveKidnapping is { } kidnap)
        {
            var victim = Career.Rules.Data.Partners.FirstOrDefault(p => p.Id == kidnap.PartnerId);
            Section("Urgent rescue");
            Write($"{kidnap.CaptorName} abducted {victim?.Name ?? "your sweetheart"} aboard the {kidnap.VesselName}.", 19, Ui.Red);
            Write(Career.RescueShorePort is { } shore
                ? $"Held at the bonded store in {Career.PlaceName(shore)} through {Career.ReportDay(kidnap.ShoreUntil):d MMMM}."
                : kidnap.LeadGiven
                ? $"Reported route: {Career.PlaceName(kidnap.FromPort)} → {Career.PlaceName(kidnap.ToPort)}. Intercept at sea!"
                : $"Visit the governor of {Career.PlaceName(victim?.Port ?? Career.State.InPort ?? "portRoyal")} for his sailing lead.", 17);
            Choice("Plot rescue on chart", () => Pile.Open(new ChartSheet(Stage, destination: Career.RescueShorePort ?? (kidnap.LeadGiven ? kidnap.ToPort : victim?.Port))));
            Choice("Read the rescue dossier", () => Pile.Open(new PartnerSheet(Stage, victim)));
        }

        Section("Active missions");
        var orders = Career.Orders.ToArray();
        if (orders.Length == 0)
            Write("No active commissions or errands. Visit a governor, merchant, or tavern for work.", 17, Ui.Faded);
        foreach (var mission in orders)
        {
            var left = Math.Max(0, Career.Deadline(mission) - Career.Day);
            var target = Career.Destination(mission);
            Choice($"★ {mission.Title}  ·  {left:0} days left\n{Career.Standing(mission)}", () => Pile.Open(new ChartSheet(Stage, destination: target)));
        }

        Section("The Good Intent");
        var account = Career.State.Account;
        Write(!Career.Investigating ? "Ask in a tavern ashore about the five Subscribers."
            : account.Ending == AccountEnding.Unfinished ? $"{Career.AccountPages} of 5 pages assembled."
            : $"Concluded: {account.Ending}.", 18, account.Ending == AccountEnding.Unfinished ? Ui.Ink : Ui.Green);
        Choice("Open the Good Intent account", () => Pile.Open(new AccountSheet(Stage)));

        Section("Lost Cities & treasures");
        var foundCities = Career.State.LostCities.Count(c => c.Discovered);
        Write($"Lost Cities discovered: {foundCities} of {Career.State.LostCities.Count}", 18, foundCities > 0 ? Ui.Green : Ui.Ink);
        foreach (var city in Career.State.LostCities)
        {
            var status = city.Discovered ? "Discovered"
                : city.Complete ? $"Charted at {Career.PlaceName(city.Mark)}"
                : $"{city.Pieces.Count}/4 map pieces";
            Write($"· {city.Name} — {status}", 16, city.Discovered ? Ui.Green : Ui.Soft);
        }
        var openTreasures = Career.TreasureCourses.Count();
        Write($"Charted treasures: {openTreasures}  ·  Sea legends solved: {Career.State.LegendsSolved.Count}/4  ·  Rival caches: {Career.State.RivalCaches.Count}", 17, Ui.Soft);
        Choice("Open treasures, maps and legends", () => Pile.Open(new TreasureSheet(Stage)));

        Section("Courtship & officers");
        var officersWithQuests = Career.State.Officers.Where(o => o.Quest != OfficerQuest.Fulfilled).ToArray();
        var knownPartners = Career.KnownPartners.Count();
        Write($"Known shore contacts: {knownPartners}  ·  Active officer personal quests: {officersWithQuests.Length}", 17, Ui.Soft);
        Choice("Contacts and romance", () => Pile.Open(new PartnerSheet(Stage)));
        Choice("Fleet and officer roster", () => Pile.Open(new FleetSheet(Stage)));

        Rule();
        Choice("Open Caribbean chart", () => Pile.Open(new ChartSheet(Stage)));
        Choice("Pirate-o-pedia", () => Pile.Open(new EncyclopediaSheet(career: Career)));
        Choice("Close", Back);
        Foot.Say("[quest_log]  quest log     Enter  open     Esc  close", "{A}  open     {B}  close");
    }
}

/// <summary>List of individual clickable achievements from a career (END-08).</summary>
public partial class AchievementsIndexSheet(IReadOnlyList<AchievementRecap> recaps, string captain, CareerStage? stage = null) : Sheet
{
    protected override string Picture => "scenes/chart_paper.jpg";
    protected override string Title => "Career achievements";
    protected override string Subtitle => $"Captain {captain}  ·  Select any milestone for its recap or ceremony replay.";
    protected override (float Left, float Right) Place => (0.22f, 0.78f);

    protected override void Fill()
    {
        if (recaps.Count == 0)
            Write("No individual milestones were recorded during this voyage.", 19, Ui.Faded);
        foreach (var recap in recaps)
        {
            var dated = recap.Date is { } d ? $"  ·  {d:d MMM yyyy}" : "";
            Choice($"{recap.Category} · {recap.Title}{dated}\n{recap.Detail}", () => Pile.Open(new AchievementRecapSheet(recap, stage, captain)));
        }
        Rule();
        Choice("Back", Back);
        Foot.Say("Enter  open recap     Esc  back", "{A}  open recap     {B}  back");
    }
}

/// <summary>Individual achievement recap dialog with ceremony replay when available (END-08).</summary>
public partial class AchievementRecapSheet(AchievementRecap recap, CareerStage? stage = null, string? captain = null) : Sheet
{
    protected override string Picture => "scenes/title.jpg";
    protected override string Title => recap.Title;
    protected override string Subtitle => $"{(string.IsNullOrWhiteSpace(captain) ? "" : $"Captain {captain}  ·  ")}{(recap.Date is { } d ? $"{recap.Category}  ·  {d:d MMMM yyyy}" : recap.Category)}";
    protected override (float Left, float Right) Place => (0.26f, 0.74f);

    protected override void Fill()
    {
        Write(recap.Detail, 21);
        Rule();
        if (stage is not null && recap.CeremonyId is int cid &&
            stage.Career.Ceremonies.FirstOrDefault(c => c.Id == cid) is { } ceremony)
        {
            Choice("Replay ceremony scene", () => Pile.Open(ceremony.Kind switch
            {
                CeremonyKind.Promotion => new PromotionCeremonySheet(stage, ceremony, replay: true),
                CeremonyKind.Wedding => new WeddingCeremonySheet(stage, ceremony, replay: true),
                _ => new CeremonySheet(stage, ceremony, replay: true),
            }));
        }
        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}
