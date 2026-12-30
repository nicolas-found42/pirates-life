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
        var identity = Row(10);
        identity.AddChild(new TextureRect
        {
            Texture = Flags.Of(origin),
            CustomMinimumSize = new Vector2(Ui.Points(36), Ui.Points(23)),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        var originLine = identity.Text(
            $"{Career.StartYear} ({Career.EraFor(Career.StartYear).Name})  ·  {Career.Adjective(origin)} captain{(specialty == Specialty.None ? "" : $" · {specialty}")}",
            18, Ui.Faded);
        originLine.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        originLine.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        var commissions = Career.State.Service
            .Where(entry => entry.Value.Rank > 0 && Career.RankOf(entry.Key) is not null)
            .OrderByDescending(entry => entry.Value.Rank)
            .ToArray();
        if (commissions.Length == 0)
        {
            Write("Crown commissions · Uncommissioned (no letter of marque held)", 17, Ui.Soft);
        }
        else
        {
            foreach (var (nation, service) in commissions)
            {
                var rank = Career.RankOf(nation)!;
                var badge = Row(8);
                badge.AddChild(new TextureRect
                {
                    Texture = Flags.Of(nation),
                    CustomMinimumSize = new Vector2(Ui.Points(30), Ui.Points(19)),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                });
                var rankLabel = badge.Text($"{new string('◆', service.Rank)}  {rank.Title} of {Career.The(nation)} · {rank.Benefit}", 17, Ui.Green);
                rankLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                rankLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            }
        }
        var effects = Career.FlagshipModifiers;
        Write($"Flagship · Sailing ×{effects.Sailing:0.##} · Aim ×{effects.Aiming:0.##} · Reload ×{effects.Reloading:0.##}", 17, Ui.Faded);
        if (Career.Aboard(Job.Navigator) is { } navigator)
            Write($"Navigator aboard · {navigator.Name} (skill {navigator.Skill}) · Fine route survey active.", 17, Ui.Faded);
        else if (Career.HasFineRouteSurvey)
            Write("Route survey · Fine route survey active (Navigation specialty).", 17, Ui.Faded);
        Write($"Treatment · About {Career.SurgeonFactor:P0} of boarding casualties can be saved.", 17, Ui.Faded);
        Section("Health and years at sea");
        Write($"Career deadline · {OnTheAccount.Sim.Career.LastDayFor(Career.StartYear):d MMMM yyyy}", 17, Ui.Faded);
        Write(Career.DeadlineSettlementRule, 16, Ui.Faded);
        Write(Career.WoundStatusText, 18, Career.WoundDays > 0 ? Ui.Red : Ui.Green);
        Write($"Protected retirement savings: {Career.ProtectedSavings:N0} pesos (spendable {Career.SpendableFortune:N0})  ·  Landed estate: {Career.TotalLandAcres:N0} acres ({Career.LandEstateValue:N0} pesos value)", 17, Ui.Green);
        Choice($"Your sea chest   ·   {Career.State.Equipment.Count} of {Enum.GetValues<Gear>().Length} kinds", () => Pile.Open(new EquipmentSheet(Stage)));
        Choice($"Top Ten Pirates · Rank #{Career.PlayerPirateRank}  ·  Pirates Defeated {Career.PiratesDefeatedCount}/9", () => Pile.Open(new RivalsSheet(Stage)));
        Choice($"Ceremonies & replays  ·  {Career.Ceremonies.Count} recorded", () => Pile.Open(new CeremonyReplaySheet(Stage)));
        var fame = Career.ExplainFame();
        Section("Fame");
        Write($"{fame.Sum(entry => entry.Line.Earned):0.##} fame", 30, Ui.Ink);
        if (Career.Retired)
            Write("Each gain kept the difficulty multiplier you earned it with.", 17, Ui.Faded);
        else
        {
            Write($"{DifficultySheet.NameOf(Career.State.Difficulty)}  ·  Fame earned at ×{Career.FameMultiplier:0.##}", 17, Ui.Faded);
            Write("You can change difficulty between encounters. At division the crew suggests one harder tier at 150% of expected pay or one easier tier below 60%.", 17, Ui.Faded);
            Choice("Change difficulty", () => Pile.Open(new DifficultySheet(Stage)),
                Career.CanSave ? null : "Settle this encounter first.");
        }
        Rule();

        foreach (var entry in fame)
        {
            AddSource(Body, entry.Line);
            Write($"Peak base progress {entry.BaseProgress:0.##}/{entry.Line.Weight:0}", 16, Ui.Faded);
            Write(entry.Current, 17);
            Write(entry.Target, 17, Ui.Faded);
            foreach (var gain in entry.Gains)
                Write($"{DifficultySheet.NameOf(gain.Difficulty)} · {gain.BasePoints:0.##} base ×{gain.Multiplier:0.##} = {gain.BasePoints * gain.Multiplier:0.##} fame", 16);
            if (entry.EarlierEarned > .000001)
                Write($"{entry.EarlierEarned:0.##} fame in earlier records without a difficulty breakdown.", 16, Ui.Faded);
            Rule();
        }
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
        var preview = Career.PreviewRetirement();
        if (preview.FinalShare > 0)
        {
            Write($"Take {preview.FinalShare:N0} pesos from the final split. {preview.ProtectedGain:N0} of it goes to protected savings.", 22);
            Write($"Before and after · {Career.SpendableFortune:N0} → {preview.SpendableAfter:N0} spendable · {Career.ProtectedSavings:N0} → {preview.ProtectedSavingsAfter:N0} protected (total {preview.TotalFortuneAfter:N0} pesos).", 17);
            Write(Career.ProtectedDivisionExplanation(preview.FinalShare), 16, Ui.Faded);
        }
        else
        {
            Write("No undivided plunder remains. Retiring keeps your settled fortune without another payment.", 20, Ui.Soft);
            Write($"Retained fortune · {preview.TotalFortuneAfter:N0} pesos ({preview.ProtectedSavingsAfter:N0} protected · {preview.SpendableAfter:N0} spendable).", 17);
        }
        Write($"Retirement location · {preview.Residence}", 18, Ui.Ink);
        Write($"Expected occupation · {preview.Occupation} ({preview.ProjectedScore:0.#} projected fame)", 18, Ui.Green);
        Write(preview.OccupationReason, 16, Ui.Faded);
        Write($"Finish today · {Career.Date:d MMMM yyyy}", 18, Ui.Green);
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
    protected override string Picture => Ending.Occupation switch
    {
        "Quayside merchant" or "Shipping investor" => "scenes/merchant.jpg",
        "Convoy pilot" => "scenes/prize.jpg",
        "Boatyard keeper" => "scenes/shipwright.jpg",
        "Harbour commissioner" => "scenes/governor.jpg",
        "Ferry hand" => "scenes/port_french.jpg",
        _ => "scenes/chart_paper.jpg",
    };
    protected override (float Left, float Right) Place => (.35f, .92f);
    protected override bool CanGoBack => false;

    protected override void Fill()
    {
        Write($"Final fame  ·  {Ending.Score:0.#}", 26, Ui.Green);
        if (Career.State.Fame.SettledCaptains.Count > 0)
            Write($"Rival fame {Career.State.Fame.Rivals.Earned:0.##}  ·  Historical captains settled {Career.State.Fame.SettledCaptains.Count}  ·  Classic nine {Career.PiratesDefeatedCount}/9", 17, Ui.Faded);
        if (Ending.Occupation is { Length: > 0 } occupation)
        {
            Section("Life ashore");
            Write(occupation, 23);
            if (Ending.OccupationReason is { } reason) Write(reason, 17, Ui.Faded);
        }
        if (Ending.Residence is { Length: > 0 } residence)
            Write($"Residence: {residence}{(Ending.Companions is { Length: > 0 } comp ? $"  ·  Companions: {string.Join(", ", comp)}" : "")}", 18, Ui.Ink);
        Write($"Final fortune: {Career.Company.Fortune:N0} pesos  ·  Protected savings: {Ending.ProtectedSavings:N0} pesos  ·  Owned land: {Ending.LandAcres:N0} acres", 17, Ui.Green);
        if (Ending.FinalShare > 0)
            Write($"Final settlement payment: {Ending.FinalShare:N0} pesos (settled once — revisiting these pages pays no further share).", 16, Ui.Faded);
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
