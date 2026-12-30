using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class NewCareerSheet : Sheet
{
    private static readonly (Specialty Value, string Name, string Detail)[] Specialties =
    [
        (Specialty.Gunnery, "Gunnery", "Flagship aim ×1.20 and reload ×1.18."),
        (Specialty.Navigation, "Navigation", "Flagship sailing ×1.12, with detailed route surveys. Stacks with an appointed Navigator."),
        (Specialty.Medicine, "Medicine", "Treat more boarding casualties and recover ×1.33 faster. A Surgeon and medicines can help at the same time."),
        (Specialty.Charm, "Charm", "Recruit ×1.20 more hands, pay 20% less for courtship gifts and get better purchase quotes. Some reluctant merchants will hear you out."),
        (Specialty.Cunning, "Cunning", "Gain 10 percentage points when bluffing, read treasure clues and draw less suspicion under cover."),
    ];

    private static readonly (Nation Value, string Name, string Detail)[] Nations =
    [
        (Nation.England, "England", "Begin with +5 standing with the English crown."),
        (Nation.France, "France", "Begin with +5 standing with the French crown."),
        (Nation.Spain, "Spain", "Begin with +5 standing with the Spanish crown."),
        (Nation.Netherlands, "Netherlands", "Begin with +5 standing with the Dutch crown."),
    ];

    private readonly StartData start = Session.Rules.Data.Start;
    private string captain = Session.FirstFreeName();
    private CaptainProfile profile = new(Gender.Man, 0, Nation.France, Specialty.Gunnery);
    private Difficulty difficulty = Difficulty.AbleSeaman;
    private int eraYear = Session.Rules.Data.Start.Year;
    private int names;
    private bool single, homePort;
    private string Departure => Career.EmbarkationPort(Session.Rules, profile.Nation, eraYear, homePort);
    private StartingKit Kit => Career.StartingKitFor(Session.Rules, profile.Nation, eraYear, difficulty, customSetup: true);
    private LineEdit? box;
    private bool beginning;

    public override bool Typing => box?.HasFocus() == true;
    protected override string Title => "A new career";
    protected override string Subtitle =>
        $"{Session.Rules.Chart.Map.Harbours[Departure].Name}, {eraYear} · {profile.Specialty} · {DifficultySheet.NameOf(difficulty)}\n"
        + $"{Session.Rules.Ships[Kit.Ship].Name} · {Kit.Crew} hands, {Kit.Guns} guns, {Kit.Fortune:N0} pesos";
    protected override string Portrait => CaptainPortrait.Key(profile);
    protected override string Picture => "scenes/chart_paper.jpg";
    protected override (float Left, float Right) Place => (0.28f, 0.72f);

    protected override void Fill()
    {
        Section("Captain");
        Write("Captain’s name", 16, Ui.Faded);
        box = new LineEdit { Text = captain, MaxLength = 28, PlaceholderText = "Enter a name" };
        box.AddThemeFontSizeOverride("font_size", Ui.Points(25));
        Ui.StyleInput(box);
        box.CustomMinimumSize = new Vector2(0, 44);
        box.TextChanged += text => captain = text;
        box.TextSubmitted += _ => Begin();
        Body.AddChild(box);
        Choice("Another name", SuggestName);
        Choice($"Gender · {profile.Gender}", () => Choose("Gender", profile.Gender,
            [(Gender.Man, "Man", ""), (Gender.Woman, "Woman", "")], gender => profile = profile with { Gender = gender }));
        Choice($"Portrait · {CaptainPortrait.Name(profile.Portrait)}", ChoosePortrait);
        Section("Voyage & rules");
        var era = Career.EraFor(eraYear);
        var eras = Career.HistoricalEras.Select(e => (e.Year, $"{e.Year} — {e.Name}", e.Summary)).ToArray();
        Choice($"Historical era · {era.Year} — {era.Name}\n{era.Summary}",
            () => Choose("Historical era", eraYear, eras, year => eraYear = year));
        Choice($"Nation · {Nations.First(n => n.Value == profile.Nation).Name}",
            () => Choose("Nation", profile.Nation, Nations, nation => profile = profile with { Nation = nation }));
        var harbours = Session.Rules.Chart.Map.Harbours;
        var home = Career.HomePort(Session.Rules, profile.Nation, eraYear);
        if (home != start.Port)
            Choice($"Departure · {harbours[Departure].Name}", () =>
                Choose("Departure", homePort, new (bool, string, string)[]
                {
                    (false, harbours[start.Port].Name, "Set out from the free port among privateers."),
                    (true, harbours[home].Name, $"Find local work and charts in this {Career.Adjective(profile.Nation)} harbour."),
                }, value => homePort = value));
        var kit = Kit;
        Write($"Opening kit · {Session.Rules.Ships[kit.Ship].Name} · {kit.Crew} hands · {kit.Guns} guns · {kit.Fortune:N0} pesos{(difficulty == Difficulty.Landsman ? " (+500 Landsman bonus)" : "")}", 16, Ui.Green);
        Write($"{kit.Provisions:N0} tons of provisions · First day {Career.OpeningDate(eraYear):d MMMM yyyy} · Last day {Career.LastDayFor(eraYear):d MMMM yyyy}", 16, Ui.Faded);
        var specialty = Specialties.First(s => s.Value == profile.Specialty);
        Choice($"Specialty · {specialty.Name}\n{specialty.Detail}",
            () => Choose("Specialty", profile.Specialty, Specialties, skill => profile = profile with { Specialty = skill }));
        var preset = CareerDifficultyInfo.Options.First(d => d.Value == difficulty);
        Choice($"Difficulty · {preset.Name}\n{preset.Detail}",
            () => Choose("Difficulty", difficulty, CareerDifficultyInfo.Options, value => difficulty = value));
        Choice(single
            ? "Saving · One save, updated automatically\nSingle-save continuity: manual saves, quick-save and loading another slot are disabled for this captain."
            : "Saving · Manual saves and autosave\nAutosaves in port and around battles. Switching to one save disables manual saves, quick-save and loading another slot.", () =>
        {
            single = !single;
            Refresh();
        });
        Choice("Back", Back);

        var startBtn = Footer.Button("Set sail", Begin, 25);
        startBtn.CustomMinimumSize = new Vector2(0, 66);
        if (startBtn is InkButton ink)
        {
            ink.Prominent = true;
            ink.Caption = "Begin career  →";
            ink.Alignment = HorizontalAlignment.Left;
        }
        Footer.Button("Read embarkation papers", PreviewDeparture, 19);
        Foot.Say("Esc  back", "{B}  back");
    }

    protected override Control First(List<Control> all) => all.OfType<Button>().FirstOrDefault(b => b.Text == "Set sail") ?? all[0];

    private void SuggestName()
    {
        var choices = profile.Gender == Gender.Woman
            ? new[] { "Anne Vane", "Mary Rooke", "Jeanne Mercier", "Isabel de la Cruz", "Margriet Smit" }
            : start.OtherNames;
        for (var i = 0; i < choices.Length; i++)
        {
            var name = choices[names++ % choices.Length];
            if (name == captain || Session.Taken(name)) continue;
            captain = name;
            Hush();
            Refresh();
            return;
        }
        Say(Reply.No("These names already have a career. Enter a different name."));
    }

    private void Choose<T>(string title, T current, (T Value, string Name, string Detail)[] options, Action<T> select)
    {
        var choices = options.Select(item => new CaptainChoice(item.Name, item.Detail, () =>
        {
            select(item.Value);
            Hush();
        })).ToArray();
        var selected = Array.FindIndex(options, item => EqualityComparer<T>.Default.Equals(item.Value, current));
        Pile.Open(new CaptainChoiceSheet(title, choices, selected));
    }

    private void ChoosePortrait()
    {
        var choices = Enumerable.Range(0, CaptainPortrait.Count).Select(id =>
        {
            var sample = profile with { Portrait = id };
            return new CaptainChoice(CaptainPortrait.Name(id), "", () =>
            {
                profile = sample;
                Hush();
            }, CaptainPortrait.Texture(sample));
        }).ToArray();
        Pile.Open(new CaptainChoiceSheet("Portrait", choices, profile.Portrait));
    }

    private void PreviewDeparture()
    {
        var era = Career.EraFor(eraYear);
        var nation = Nations.First(n => n.Value == profile.Nation);
        var port = Session.Rules.Chart.Map.Harbours[Departure].Name;
        Pile.Open(new EmbarkationSheet(profile, captain, port, nation.Name, era, Kit, difficulty, homePort, Begin));
    }

    private void Begin()
    {
        if (beginning) return;
        var name = string.Join(' ', captain.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (name == "") Say(Reply.No("A captain needs a name."));
        else if (Session.Taken(name)) Say(Reply.No($"There is already a saved career for {name}. Choose another name, or delete that one first."));
        else
        {
            beginning = true;
            var seed = DevCapture.Argument("seed") is { } given ? ulong.Parse(given) : (ulong)Time.GetUnixTimeFromSystem();
            var career = new Career(Session.Rules, seed, single, name, profile, difficulty, homePort, eraYear);
            career.AssignCareerRecord();
            Sound.Play("ship_bell", .65f);
            Prototypes.Show(GetTree(), new CareerStage(career));
        }
    }
}

internal sealed record CaptainChoice(string Name, string Detail, Action Select, Texture2D? Preview = null);

internal partial class CaptainChoiceSheet(string title, CaptainChoice[] choices, int selected) : Sheet
{
    protected override string Title => title;
    protected override (float Left, float Right) Place => (0.28f, 0.72f);

    protected override void Fill()
    {
        foreach (var choice in choices)
        {
            void Select()
            {
                choice.Select();
                Back();
            }

            var name = choice.Detail == "" ? choice.Name : $"{choice.Name}\n{choice.Detail}";
            if (choice.Preview is null)
            {
                Choice(name, Select);
                continue;
            }
            var row = Row(12);
            row.AddChild(new TextureRect
            {
                Texture = choice.Preview,
                CustomMinimumSize = new Vector2(72, 90),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore,
            });
            var button = row.Button(name, Select, 19);
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    protected override Control First(List<Control> all) => all[Math.Clamp(selected, 0, choices.Length - 1)];
}

internal static class CareerDifficultyInfo
{
    public static readonly (Difficulty Value, string Name, string Detail)[] Options =
    [
        Preset(Difficulty.Landsman, "Landsman", "Less dangerous enemies and more forgiving odds."),
        Preset(Difficulty.AbleSeaman, "Able Seaman", "Standard enemies and odds."),
        Preset(Difficulty.SeaDog, "Sea Dog", "More dangerous enemies and harder odds."),
        Preset(Difficulty.Terror, "Terror", "The most dangerous enemies and odds."),
    ];

    private static (Difficulty Value, string Name, string Detail) Preset(Difficulty value, string name, string detail) =>
        (value, name, $"{detail} Enemy aim and reload ×{Career.EnemyPerformanceFor(value):0.##}. "
            + $"Boarding and shore pressure {Career.PressureFor(value) * 100:+0;-0;0} points. "
            + $"Gear loss per item {(int)value * 5}% at refit, {(int)value * 10}% after capture or marooning. Fame ×{Career.MultiplierFor(value):0.##}.");
}
