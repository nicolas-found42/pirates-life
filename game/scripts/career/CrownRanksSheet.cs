using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class CrownRanksSheet(CareerStage stage, Nation nation) : CareerSheet(stage)
{
    private int page;
    private const int PerPage = 3;

    protected override string Title => $"In the service of {Career.The(nation)}";
    protected override string Subtitle => $"Crown standing {Career.State.Standing[nation]:0.##}  ·  {Career.RankOf(nation)?.Title ?? "No letter of marque"}";

    private int PageCount => (Career.Rules.Data.Service.Ranks.Length + PerPage - 1) / PerPage;

    public override void Turn(int by)
    {
        var next = Math.Clamp(page + by, 0, PageCount - 1);
        if (page == next) return;
        page = next;
        Hush();
        Refresh();
    }

    protected override void Fill()
    {
        var service = Career.With(nation);
        Write(Career.WhyNoHonour(nation) ?? $"Eligible for {Career.NextRank(nation)!.Title} at an open harbour.", 17);
        if (Career.ServiceCapNotice(nation) is { } capNotice) Write(capNotice, 16, Ui.Red);
        Write("Local heat can close an audience. Rank eligibility uses crown standing and commitments. Land grants are one-time per crown milestone; further service at Lieutenant-Governor earns standing and contract pay.", 16, Ui.Faded);
        if (Career.GovernorRecommendation(nation) is { } port)
            Choice($"{Career.State.Ports[port].Governor} · {Career.PlaceName(port)}", () => Pile.Open(new ChartSheet(Stage, destination: port)));
        if (service.Rank == 0) Write($"Letter of marque · {Career.LetterPrice(nation):N0} pesos. Cost depends on your other commissions.", 16);
        Rule();
        var ranks = Career.Rules.Data.Service.Ranks;
        var start = page * PerPage;
        for (var i = start; i < Math.Min(start + PerPage, ranks.Length); i++)
        {
            var rank = ranks[i];
            var step = i + 1;
            var land = Career.LandGrantForRank(step);
            Write($"{rank.Title}  ·  {rank.Standing:0} standing{(step == service.Rank ? "  ·  Held" : "")}", 21, step == service.Rank ? Ui.Green : Ui.Ink);
            Write(rank.Benefit, 17);
            Write($"Recruiting ×{rank.Recruits:0.##} · repair labour {rank.Repairs:P0} of normal · merchant margin reduced {rank.Trade:P0}."
                + (land > 0 ? $" First grant {land:N0} acres{(service.HighestRank >= step ? ", already awarded" : "")}." : ""), 16, Ui.Faded);
        }

        Rule();
        if (page > 0) Choice("Previous ranks", () => Turn(-1));
        if (page + 1 < PageCount) Choice("Next ranks", () => Turn(1));
        Choice("Close", Back);
        Foot.Say("[tab_left] [tab_right]  change page      Esc  back", "[tab_left] [tab_right]  change page      {B}  back");
    }
}
