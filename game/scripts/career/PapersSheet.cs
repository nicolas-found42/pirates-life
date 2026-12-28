using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>The captain's papers: ships, crew, nations and the log, one page each.</summary>
public partial class PapersSheet(CareerStage stage) : CareerSheet(stage)
{
    private static readonly string[] Pages = ["Ships", "Crew", "Nations", "Log"];
    private static int page;

    protected override string Title => Pages[page];
    protected override string Subtitle => Standing();
    protected override (float Left, float Right) Place => (0.18f, 0.82f);

    public override void Turn(int by)
    {
        page = (page + by + Pages.Length) % Pages.Length;
        Sound.Play("page", 0.6f);
        Hush();
        Refresh();
    }

    protected override void Fill()
    {
        var tabs = Row();
        for (var i = 0; i < Pages.Length; i++)
        {
            var index = i;
            tabs.Button(i == page ? $"▶ {Pages[i]}" : Pages[i], () => Turn(index - page), 18).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }

        switch (page)
        {
            case 0: Ships(); break;
            case 1: Crew(); break;
            case 2: Nations(); break;
            default: Log(); break;
        }

        Rule();
        Choice("Close", Back);
        Foot.Say("[tab_left] [tab_right]  turn the page      [detail]  show the figures      Esc  close", "[tab_left] [tab_right]  turn the page      [detail]  show the figures      {B}  close");
    }

    protected override Control First(List<Control> all) => all[page];

    private void Ships()
    {
        var (me, kind) = (Career.Player, Career.Flagship);
        Write($"The {Career.State.Flagship}, your flagship", 24);
        Write($"{kind.Name}. {kind.Draught switch { Draught.Shallow => "She draws little water and can cross the shallows", Draught.Medium => "The shallows slow her", _ => "The shallows slow her badly and hurt her" }}. Holds {kind.Hold:0} tons and {kind.Crew} men, and needs {kind.MinCrew} to sail.", 17);
        Gauge("Hull", me.Hull, $"{me.Hull:P0}", me.Hull > 0.4 ? Ui.Green : Ui.Red);
        Gauge("Sails", me.Sails, $"{me.Sails:P0}", me.Sails > 0.4 ? Ui.Green : Ui.Red);
        Gauge("Guns", (double)me.Guns / kind.Guns, $"{me.Guns} of {kind.Guns}", Ui.Green);
        Gauge("Crew", me.CrewShare, $"{me.Crew:0} of {kind.Crew}", Ui.Green);
        Write("Hold:  " + (Career.Laden < 0.5 ? "empty" : string.Join(",  ", Career.Goods.Where(g => Career.Company.Cargo[g] >= 0.5).Select(g => $"{Career.Company.Cargo[g]:0} t {Career.Rules.Data.Goods[g].Name.ToLowerInvariant()}"))) + ".", 17);
        Rule();
        if (Career.State.Prizes.Count == 0) Write("You have no prizes with you.", 17, Ui.Faded);
        foreach (var prize in Career.State.Prizes.ToArray())
        {
            var prizeKind = Career.Rules.Ships[prize.Kind];
            Write($"The {prize.Name}, prize. {prizeKind.Name}, hull {prize.Hull:P0}, sails {prize.Sails:P0}, {prize.Guns} guns. {prizeKind.MinCrew} of your men sail her.", 18);
            YardSheet.Offer(this, Career, prize, Choice, Say);
        }

        var deeds = Career.State.Deeds;
        Rule();
        Write($"So far: {deeds.Prizes} ships taken, {deeds.Sunk} sunk, {deeds.Losses} of your own lost, {deeds.Plunder:N0} pesos of plunder, {deeds.Voyages} voyages divided.", 17);
    }

    private void Crew()
    {
        var company = Career.Company;
        Gauge("Morale", company.Morale / 100, $"{GovernorSheet.Capital(Career.Mood.ToString().ToLowerInvariant())}{(Career.MoraleTarget - company.Morale is > 4 ? ", and rising ▲" : Career.MoraleTarget - company.Morale < -4 ? ", and falling ▼" : ", and steady")}{(Figures ? $" ({company.Morale:0}, heading for {Career.MoraleTarget:0})" : "")}",
            company.Morale > 45 ? Ui.Green : Ui.Red);
        Write("What they are thinking", 22);
        if (Career.MoraleCauses.Count == 0) Write("Nothing much. A quiet voyage.", 18);
        foreach (var (points, why) in Career.MoraleCauses) Write($"{(points > 0 ? "▲" : "▼")}  {why}{(Figures ? $" ({points:+0;−0})" : "")}.", 18, points > 0 ? Ui.Green : Ui.Red);
        Rule();
        Write("Plunder", 22);
        var most = Math.Max(1, Math.Max(Career.EachHas, Career.EachExpects));
        Gauge("Each has", Career.EachHas / most, $"{Career.EachHas:N0} pesos coming", Ui.Green);
        Gauge("Hopes for", Career.EachExpects / most, $"{Career.EachExpects:N0} pesos, {Career.MonthsOut:0.#} months out", Ui.Red);
        Write($"In three months they will hope for {Career.ExpectedAfter(Career.MonthsOut + 3):N0}, and in a year for {Career.ExpectedAfter(Career.MonthsOut + 12):N0}. The longer the voyage, the faster it grows, until you divide the plunder in a port.", 17);
        if (Figures) Write($"The chest is reckoned in {company.Shares:0} shares, one for the most men there have been this voyage. Shares of the dead go to their families.", 16, Ui.Faded);
        Rule();
        Write($"{Career.Men:0} men eat {Career.EatenAMonth:0.0} tons a month. There is enough for {Career.MonthsOfFood:0.#} months.", 18);
        Write(company.Repute switch { < 0.75 => "In the taverns they say you pay badly.", > 1.15 => "In the taverns they say you pay well.", _ => "In the taverns they say nothing much about you." }, 17);
    }

    private void Nations()
    {
        var hostile = Career.Rules.Data.Standing.Hostile;
        foreach (var (nation, standing) in Career.State.Standing)
        {
            Gauge(Career.Of(nation), (standing + 100) / 200, $"{GovernorSheet.Capital(CareerHud.Opinion(standing, Career))}{(Figures ? $" ({standing:0}; hostile at {hostile:0})" : "")}", Flags.Stripe(nation), Flags.Of(nation));
            var wars = Career.State.Standing.Keys.Where(n => Career.Rules.AtWar(n, nation)).Select(Career.Of).ToArray();
            Write(standing <= hostile ? "Its ports are shut to you and its warships hunt you. Pay a fine through a governor or the go-between in Tortuga, or wait: old quarrels fade."
                : wars.Length > 0 ? $"At war with {string.Join(" and ", wars)}, and glad of anyone who hurts them." : "At peace.", 16, Ui.Faded);
            if (Career.State.Log.LastOrDefault(l => l.Kind == LogKind.Nation && l.Text.StartsWith(Career.Of(nation))) is { } last) Write($"Lately: {last.Text}{(Figures && last.Change is { } change ? $" ({change})" : "")}", 16);
            Rule();
        }
    }

    private void Log()
    {
        foreach (var line in Career.Log.Reverse().Take(80))
        {
            var row = Row(10);
            row.Text(CareerHud.Mark(line.Kind), 17, Ui.Red).CustomMinimumSize = new Vector2(22, 0) * Ui.Scale;
            var date = new DateOnly(Career.Rules.Data.Start.Year, 3, 1).AddDays((int)line.Day);
            row.Text($"{date:d MMM yyyy}", 15, Ui.Faded).CustomMinimumSize = new Vector2(100, 0) * Ui.Scale;
            var text = row.Text(Figures && line.Change is { } change ? $"{line.Text} ({change})" : line.Text, 17);
            text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            // Lets the arrow keys and D-pad walk down the page.
            row.FocusMode = FocusModeEnum.All;
            row.FocusEntered += () => text.AddThemeColorOverride("font_color", Ui.Red);
            row.FocusExited += () => text.AddThemeColorOverride("font_color", Ui.Ink);
        }
    }
}
