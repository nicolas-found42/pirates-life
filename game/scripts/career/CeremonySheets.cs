using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Dedicated presentation sheet for career ceremonies (promotions, weddings, rescues, lost cities) and their replays.</summary>
public partial class CeremonySheet(CareerStage stage, CeremonyRecord ceremony, bool replay = false) : CareerSheet(stage)
{
    protected CeremonyRecord Record => ceremony;
    internal bool IsReplay => replay;

    public override void _EnterTree()
    {
        if (replay) return;
        switch (ceremony.Kind)
        {
            case CeremonyKind.Wedding: Sound.Play("ship_bell", .7f, 1.24f); break;
            case CeremonyKind.Rescue: Sound.Play("cheer", .72f); break;
            case CeremonyKind.LostCity: Sound.Play("sting_divide", .68f); break;
        }
    }

    protected override string Title => ceremony.Title;
    protected override string Subtitle => $"{(replay ? "Replay  ·  " : "")}{ceremony.Place}  ·  {Career.ReportDay(ceremony.Day):d MMMM yyyy}  ·  Officiant: {ceremony.Officiant}";

    protected override string Picture => ceremony.Kind switch
    {
        CeremonyKind.Promotion => "scenes/governor.jpg",
        CeremonyKind.Wedding => "scenes/port_french.jpg",
        CeremonyKind.LostCity => "scenes/expedition.jpg",
        _ => "scenes/port_english.jpg",
    };

    protected override string? Portrait => ceremony.Kind switch
    {
        _ => CaptainPortrait.Key(Career.State.Profile),
    };

    protected override (float Left, float Right) Place => (.28f, .92f);

    private void AddCeremonyCompany()
    {
        if (ceremony.Kind == CeremonyKind.Wedding)
            Body.AddChild(new WeddingChapel { CustomMinimumSize = new Vector2(0, Ui.Points(126)), MouseFilter = MouseFilterEnum.Ignore });
        var party = Row(8);
        void Participant(string role, string name)
        {
            var place = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            party.AddChild(place);
            place.Text(role, 14, Ui.Faded);
            place.Text(name, 19, Ui.Ink).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        Participant("Captain", ceremony.CaptainName ?? Career.State.Captain);
        var partner = Career.Rules.Data.Partners.FirstOrDefault(p => p.Id == ceremony.PartnerId);
        Participant(ceremony.Kind == CeremonyKind.Wedding ? "Partner" : "Rescued", partner?.Name ?? "Shore contact");
        Participant(ceremony.Kind == CeremonyKind.Wedding ? "Officiant" : "Witness", ceremony.Officiant);
    }

    protected override void Fill()
    {
        var banner = ceremony.Kind switch
        {
            CeremonyKind.Promotion => "Royal Investiture Ceremony",
            CeremonyKind.Wedding => "Wedding Ceremony",
            CeremonyKind.Rescue => "Hostage Rescue & Reunion",
            CeremonyKind.LostCity => "Lost City Discovery",
            _ => "Ceremony",
        };
        Write(banner, 24, Ui.Green);
        if (replay)
            Write("Recorded ceremony replay — no rank, land, gold or fame is awarded again.", 16, Ui.Faded);
        if (ceremony.Kind is CeremonyKind.Wedding or CeremonyKind.Rescue)
            AddCeremonyCompany();
        if (ceremony is { Kind: CeremonyKind.Promotion, Rank: { } rank, Nation: { } crown } &&
            rank >= 1 && rank <= Career.Rules.Data.Service.Ranks.Length)
        {
            var ribbon = Row(8);
            ribbon.AddChild(new TextureRect
            {
                Texture = Flags.Of(crown),
                CustomMinimumSize = new Vector2(Ui.Points(36), Ui.Points(24)),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            var ribbonLabel = ribbon.Text($"{ceremony.CaptainName ?? Career.State.Captain}  ·  {new string('◆', rank)}  {Career.Rules.Data.Service.Ranks[rank - 1].Title} of {Career.The(crown)}", 19, Ui.Green);
            ribbonLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            ribbonLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        Write($"Officiant: {ceremony.Officiant}   ·   {ceremony.Place}   ·   {Career.ReportDay(ceremony.Day):d MMMM yyyy}", 17, Ui.Faded);
        Rule();
        foreach (var line in ceremony.Lines) Write(line, 19);
        Rule();
        Choice(replay ? "Back to replays" : "Continue", Back);
        Foot.Say("Enter  continue      Esc  back", "{A}  continue      {B}  back");
    }
}

/// <summary>Dedicated promotion investiture ceremony scene (ART-03).</summary>
public partial class PromotionCeremonySheet(CareerStage stage, CeremonyRecord ceremony, bool replay = false)
    : CeremonySheet(stage, ceremony, replay);

/// <summary>Dedicated wedding ceremony scene with named officiant (LOVE-05).</summary>
public partial class WeddingCeremonySheet(CareerStage stage, CeremonyRecord ceremony, bool replay = false)
    : CeremonySheet(stage, ceremony, replay);

/// <summary>Lists recorded promotion, wedding, rescue, and discovery ceremonies for clickable replay.</summary>
public partial class CeremonyReplaySheet(CareerStage stage, CeremonyKind? filter = null) : CareerSheet(stage)
{
    protected override string Title => filter switch
    {
        CeremonyKind.Promotion => "Promotion ceremonies",
        CeremonyKind.Wedding => "Wedding ceremony",
        _ => "Ceremonies & replays",
    };

    protected override string Subtitle => "Revisit your captain’s investitures, wedding, rescues, and discoveries";
    protected override string Picture => "scenes/chart_paper.jpg";
    protected override (float Left, float Right) Place => (.28f, .88f);

    protected override void Fill()
    {
        var items = Career.Ceremonies
            .Where(c => filter is null || c.Kind == filter)
            .OrderByDescending(c => c.Id)
            .ToArray();

        if (items.Length == 0)
        {
            Write("No ceremonies recorded yet. Earn a crown promotion, marry a sweetheart, rescue a captive, or uncover a lost city.", 18, Ui.Faded);
        }
        else
        {
            foreach (var ceremony in items)
            {
                var date = Career.ReportDay(ceremony.Day).ToString("d MMM yyyy");
                Choice($"{ceremony.Title}\n{ceremony.Place} · {date} · Officiant: {ceremony.Officiant}", () => OpenReplay(ceremony));
            }
        }
        Rule();
        Choice("Back", Back);
        Foot.Say("Enter  replay ceremony      Esc  back", "{A}  replay ceremony      {B}  back");
    }

    private void OpenReplay(CeremonyRecord ceremony)
    {
        Sheet sheet = ceremony.Kind switch
        {
            CeremonyKind.Promotion => new PromotionCeremonySheet(Stage, ceremony, replay: true),
            CeremonyKind.Wedding => new WeddingCeremonySheet(Stage, ceremony, replay: true),
            _ => new CeremonySheet(Stage, ceremony, replay: true),
        };
        Pile.Open(sheet);
    }
}

/// <summary>Map-fragment log and expedition launch sheet for one of the four Lost Cities (QUEST-07).</summary>
public partial class LostCitySheet(CareerStage stage, LostCity city) : CareerSheet(stage)
{
    protected override string Title => city.Name;
    protected override string Subtitle => city.Discovered
        ? $"Discovered · {city.Reward:N0} pesos recovered"
        : $"{city.Subtitle} · {city.Pieces.Count} of {Career.LostCityPieceCount} map pieces";
    protected override string Picture => "scenes/expedition.jpg";
    protected override (float Left, float Right) Place => (.34f, .96f);

    protected override void Fill()
    {
        Write("Gather four separate map pieces from indigenous village chiefs, Jesuit mission abbots, or independent native leaders across the Caribbean.", 17, Ui.Faded);
        Rule();
        if (city.Discovered)
        {
            Write($"Discovered at {Career.PlaceName(city.Mark)} on {Career.ReportDay(city.DiscoveredDay):d MMMM yyyy}. Your crew carried {city.Reward:N0} pesos from the ruins.", 20, Ui.Green);
        }
        else if (city.Pieces.Count >= 2)
        {
            Write(city.Complete
                ? $"All four fragments point to {Career.PlaceName(city.Mark)}."
                : "Your fragments narrow the search. Compare nearby landings using the distance and bearing from the charted landmark.", 18);
            foreach (var site in Career.CitySearchSites(city))
            {
                var place = Career.PlaceName(site);
                if (city.SearchedApproaches.Contains(site))
                {
                    Write($"{place} · searched without a find", 17, Ui.Faded);
                    continue;
                }
                if (Career.AtCitySearchSite(site))
                {
                    Choice($"Search from {place} · ridge trail\n1½ days, no expedition stores", () => Search(site, true));
                    Choice($"Search from {place} · river path\n1 day and one ton of provisions", () => Search(site, false));
                }
                else
                    Choice($"Chart {place}\n{Career.CitySiteReading(city, site)}", () => Pile.Open(new ChartSheet(Stage, destination: site)));
            }
        }
        else
            Write("Gather two map fragments to compare likely landings. Complete the map for a precise approach.", 18);

        Rule();
        Write("Map fragments", 22);
        foreach (var piece in Career.LostCityPieces(city))
        {
            var header = $"{piece.Index + 1}. {piece.Title}";
            if (piece.Clue is { } clue)
            {
                Write($"{header}  ·  from {piece.Informant}", 18, Ui.Green);
                Write(clue, 17);
            }
            else
            {
                Write($"{header}  ·  Undiscovered", 17, Ui.Faded);
            }
        }

        Rule();
        Choice("Back to treasure and legends", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    private void Search(string key, bool ridge)
    {
        var reply = Career.SearchCityApproach(city, key, ridge);
        if (reply.Done) Stage.SaveNow();
        if (reply.Done && Career.LatestCeremony is { Kind: CeremonyKind.LostCity } ceremony)
        {
            Career.AcknowledgeCeremony();
            Pile.Open(new CeremonySheet(Stage, ceremony));
            return;
        }
        Say(reply, "page");
    }
}
