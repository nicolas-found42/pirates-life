using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class LegacySheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Title => Career.Retired ? "Final fame" : "Captain’s record";
    protected override string Subtitle => $"{Career.State.Captain}  ·  Age {Career.Age}  ·  {Career.Date:d MMMM yyyy}";
    protected override string Portrait => CaptainPortrait.Key(Career.State.Profile);
    protected override string Picture => "scenes/chart_paper.jpg";
    protected override (float Left, float Right) Place => (.23f, .77f);

    protected override void Fill()
    {
        var (origin, specialty) = (Career.State.Profile.Nation, Career.State.Profile.Specialty);
        Write($"{Career.StartYear} ({Career.EraFor(Career.StartYear).Name})  ·  {(specialty == Specialty.None ? "No specialty" : $"{Career.Adjective(origin)} captain · {specialty}")}", 18, Ui.Faded);
        Write($"Protected retirement savings: {Career.ProtectedSavings:N0} pesos (spendable {Career.SpendableFortune:N0})  ·  Landed estate: {Career.TotalLandAcres:N0} acres ({Career.LandEstateValue:N0} pesos value)", 17, Ui.Green);
        Choice($"Your sea chest   ·   {Career.State.Equipment.Count} of {Enum.GetValues<Gear>().Length} kinds", () => Pile.Open(new EquipmentSheet(Stage)));
        Choice($"Top Ten Pirates · Rank #{Career.PlayerPirateRank}  ·  Pirates Defeated {Career.PiratesDefeatedCount}/9", () => Pile.Open(new RivalsSheet(Stage)));
        Choice($"Ceremonies & replays  ·  {Career.Ceremonies.Count} recorded", () => Pile.Open(new CeremonyReplaySheet(Stage)));
        var fame = Career.Fame;
        Write($"{fame.Sum(line => line.Earned):0.#} fame", 30, Ui.Ink);
        if (Career.Retired)
            Write("Each gain kept the difficulty multiplier you earned it with.", 17, Ui.Faded);
        else
        {
            Write($"{DifficultySheet.NameOf(Career.State.Difficulty)}  ·  Fame earned at ×{Career.FameMultiplier:0.##}", 17, Ui.Faded);
            Choice("Change difficulty", () => Pile.Open(new DifficultySheet(Stage)));
        }
        Rule();

        foreach (var line in fame) AddSource(Body, line);
        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    internal static void AddSource(VBoxContainer body, FameLine line)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        body.AddChild(row);
        var name = row.Text(line.Source, 17);
        name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.Text($"{line.Earned:0.#} / {line.Weight:0} base", 16, Ui.Faded);

        var meter = new ProgressBar
        {
            MaxValue = 1,
            Step = 0,
            Value = Math.Clamp(line.Earned / line.Weight, 0, 1),
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 6),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        meter.AddThemeStyleboxOverride("background", Ui.BarBackground());
        meter.AddThemeStyleboxOverride("fill", Ui.BarFill(Ui.Green));
        body.AddChild(meter);
    }
}

public partial class DifficultySheet(CareerStage stage) : CareerSheet(stage)
{
    private int currentChoice;

    protected override string Title => "Difficulty";
    protected override string Subtitle => "Affects enemy performance, the odds you face, and the fame you earn from here on.";
    protected override (float Left, float Right) Place => (.26f, .74f);

    protected override void Fill()
    {
        currentChoice = 0;
        var index = 0;
        foreach (var (difficulty, name, detail) in CareerDifficultyInfo.Options)
        {
            var current = Career.State.Difficulty == difficulty;
            if (current) currentChoice = index;
            Choice($"{name}{(current ? "  ·  Current" : "")}\n{detail}", () => Select(difficulty));
            index++;
        }
        Rule();
        Write("Your current record keeps the fame you earned at each earlier difficulty.", 17, Ui.Faded);
        Choice("Back", Back);
        Foot.Say("Arrows and Enter  choose      Esc  back", "D-pad  move      {A}  choose      {B}  back");
    }

    protected override Control First(List<Control> all) => all[currentChoice];

    private void Select(Difficulty difficulty)
    {
        if (difficulty == Career.State.Difficulty) return;
        var reply = Career.ChangeDifficulty(difficulty);
        if (reply.Done) Stage.SaveNow();
        Say(reply, "page");
    }

    internal static string NameOf(Difficulty difficulty) =>
        CareerDifficultyInfo.Options.First(option => option.Value == difficulty).Name;
}

public partial class RetirementSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Title => "Retire from the sea";
    protected override string Subtitle => $"{Career.State.Captain}  ·  Age {Career.Age}";
    protected override string Portrait => CaptainPortrait.Key(Career.State.Profile);
    protected override string Picture => "scenes/divide.jpg";
    protected override (float Left, float Right) Place => (.28f, .72f);

    protected override void Fill()
    {
        var share = Career.Forecast();
        if (share.Chest + share.Extra >= 1)
            Write($"Divide one last time and take your share of {share.Yours:N0} pesos.", 22);
        Write("Retiring finishes this career and records your captain’s fate.", 19);
        Rule();
        Choice("Keep sailing", Back);
        Choice("Retire and finish the career", () =>
        {
            var reply = Career.Retire();
            if (!reply.Done) Say(reply);
        }, Career.CannotRetire());
        Foot.Say("Esc  keep sailing", "{B}  keep sailing");
    }
}

public partial class EpilogueSheet(CareerStage stage) : CareerSheet(stage)
{
    private int page;
    private CareerEnding Ending => Career.Epilogue!;
    private static int PerPage => Ui.Scale >= 1.45f ? 2 : 4;
    private int Pages => Math.Max(1, (Ending.Lines.Length + PerPage - 1) / PerPage);
    protected override string Title => Ending.Title;
    protected override string Subtitle => $"{Career.State.Captain}  ·  Age {Ending.Age}  ·  {Ending.Date:d MMMM yyyy}";
    protected override string Portrait => CaptainPortrait.Key(Career.State.Profile);
    protected override string Picture => "scenes/title.jpg";
    protected override (float Left, float Right) Place => (.35f, .92f);
    protected override bool CanGoBack => false;

    protected override void Fill()
    {
        Write($"Final fame  ·  {Ending.Score:0.#}", 26, Ui.Green);
        if (Ending.Occupation is { Length: > 0 } occupation) Write($"Occupation: {occupation}", 19, Ui.Faded);
        if (Ending.Residence is { Length: > 0 } residence)
            Write($"Residence: {residence}{(Ending.Companions is { Length: > 0 } comp ? $"  ·  Companions: {string.Join(", ", comp)}" : "")}", 18, Ui.Ink);
        Write($"Protected savings: {Ending.ProtectedSavings:N0} pesos  ·  Owned land: {Ending.LandAcres:N0} acres", 17, Ui.Green);
        Rule();
        page = Math.Min(page, Pages - 1);
        foreach (var line in Ending.Lines.Skip(page * PerPage).Take(PerPage)) Write(line, 19);
        Rule();
        if (page + 1 < Pages) Choice("Continue", () => Turn(1));
        else Choice("Return to the title", () =>
        {
            if (Stage.Quit() is { } problem) Say(Reply.No(problem));
        });

        Choice("View final fame breakdown", () => Pile.Open(new LegacySheet(Stage)));
        var recaps = Career.AchievementRecaps();
        if (recaps.Count > 0)
            Choice($"Review individual achievements · {recaps.Count} recorded", () => Pile.Open(new AchievementsIndexSheet(recaps, Career.State.Captain, Stage)));
        if (Career.Ceremonies.Count > 0)
            Choice($"Replay career ceremonies · {Career.Ceremonies.Count} recorded", () => Pile.Open(new CeremonyReplaySheet(Stage)));
        if (page + 1 == Pages)
            Choice("Retirement roll", () => Pile.Open(new CareerRollSheet()));
        if (page > 0) Choice("Previous page", Back);
        if (Pages > 1) Foot.Say($"Page {page + 1} of {Pages}", $"Page {page + 1} of {Pages}");
    }

    public override void Turn(int by)
    {
        var next = Math.Clamp(page + by, 0, Pages - 1);
        if (next == page) return;
        page = next;
        Hush();
        RefreshPage();
    }

    public override void Back() => Turn(-1);
}
