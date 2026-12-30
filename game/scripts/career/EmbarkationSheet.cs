using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

internal partial class EmbarkationSheet(CaptainProfile profile, string captain, string port, string nation,
    HistoricalEra era, StartingKit kit, Difficulty difficulty, bool homePort, Action begin) : Sheet
{
    protected override string Title => "Embarkation papers";
    protected override string Subtitle => $"{captain} · {port} · {Career.OpeningDate(era.Year):d MMMM yyyy}";
    protected override string Picture => !homePort ? "scenes/port_pirate.jpg" : profile.Nation switch
    {
        Nation.England => "scenes/port_english.jpg",
        Nation.Spain => "scenes/port_spanish.jpg",
        Nation.Netherlands => "scenes/chart_paper.jpg",
        _ => "scenes/port_french.jpg",
    };
    protected override string Portrait => CaptainPortrait.Key(profile);

    protected override void Fill()
    {
        Section("Flag and berth");
        Body.AddChild(new TextureRect
        {
            Texture = Flags.Of(profile.Nation),
            CustomMinimumSize = new Vector2(64, 40),
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        Write($"{nation} · +{Career.EmbarkationStanding:0} standing at departure.", 20, Ui.Green);
        Write(homePort ? "You sign on at a yard under your home flag. Local work and any resident contacts will be listed when you arrive."
            : "You sign on at a free port. Local work and any resident contacts will be listed when you arrive.", 18);
        Section(era.Name);
        Write(era.Summary, 19);
        var wars = era.Wars ?? Session.Rules.Data.Wars;
        var opponents = wars.Where(war => war.Contains(profile.Nation)).SelectMany(war => war)
            .Where(n => n != profile.Nation).Distinct().Order().Select(n => n.ToString()).ToArray();
        Write(opponents.Length > 0 ? $"{nation} is at war with {string.Join(", ", opponents)} at departure."
            : $"{nation} has no declared enemy crown at departure.", 18, Ui.Faded);
        Section("Signed aboard");
        Write($"{Session.Rules.Ships[kit.Ship].Name} · {kit.Crew} hands · {kit.Guns} guns · {kit.Provisions:0.#} tons of provisions", 20);
        Write($"{kit.Fortune:N0} pesos in your purse{(difficulty == Difficulty.Landsman ? $" including {Career.LandsmanGoldBonus:N0} for Landsman" : "")}.", 18);
        Write($"{profile.Specialty} · {DifficultySheet.NameOf(difficulty)} · Your last day at sea is {Career.LastDayFor(era.Year):d MMMM yyyy}.", 18, Ui.Faded);
        Section("The Good Intent");
        Write("The Good Intent sailed under commission. Its investors called the papers forged when the politics turned. Your old shipmates were hanged, and one of their witnesses still talks in taverns.", 18);
        Write("Ask for the Subscribers to open the investigation. You can embark without taking up the account.", 17, Ui.Faded);
        Choice("Return to the signup sheet", Back);
        Choice("Confirm and begin the career", () =>
        {
            Back();
            begin();
        });
        Foot.Say("Esc  back", "{B}  back");
    }
}
