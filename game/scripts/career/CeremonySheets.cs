using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Dedicated presentation sheet for career ceremonies (promotions, weddings, rescues, lost cities) and their replays.</summary>
public partial class CeremonySheet(CareerStage stage, CeremonyRecord ceremony, bool replay = false) : CareerSheet(stage)
{
    protected CeremonyRecord Record => ceremony;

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
        CeremonyKind.Promotion when ceremony.Nation is { } n && n != Nation.Netherlands => $"governor_{Word(n)}",
        _ => CaptainPortrait.Key(Career.State.Profile),
    };

    protected override (float Left, float Right) Place => (.28f, .92f);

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
        Sound.Play("page", 0.7f);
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
        else if (city.Complete)
        {
            Write($"All four map pieces are assembled! Make landfall at {Career.PlaceName(city.Mark)} to claim {city.Name} ({city.Reward:N0} pesos).", 19, Ui.Green);
            if (Career.AtLostCity(city))
            {
                Choice($"Land and explore {city.Name}", () =>
                {
                    var reply = Career.DiscoverLostCity(city);
                    if (reply.Done)
                    {
                        Stage.SaveNow();
                        Sound.Play("sting_victory");
                        if (Career.LatestCeremony is { Kind: CeremonyKind.LostCity } ceremony)
                        {
                            Career.AcknowledgeCeremony();
                            Pile.Open(new CeremonySheet(Stage, ceremony));
                            return;
                        }
                    }
                    Say(reply, "sting_victory");
                });
            }
            else
            {
                Choice($"Plot a course to {Career.PlaceName(city.Mark)} · {ChartSheet.TravelTime(Career, city.Mark)}",
                    () => Pile.Open(new ChartSheet(Stage, destination: city.Mark)));
            }
        }
        else
        {
            Write($"Still missing {Career.LostCityPieceCount - city.Pieces.Count} map {(Career.LostCityPieceCount - city.Pieces.Count == 1 ? "piece" : "pieces")}. Visit another village chief, mission abbot, or independent chief.", 18);
        }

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
}
