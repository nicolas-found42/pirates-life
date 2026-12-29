using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class PauseSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Title => "On the Account";
    protected override string Subtitle => $"Captain {Career.State.Captain}, {Career.Date:d MMMM yyyy}. {(Career.State.SingleSave ? "This career keeps one save, which updates by itself." : "Your progress is also saved by itself in every port.")}";
    protected override (float Left, float Right) Place => (0.32f, 0.68f);

    protected override void Fill()
    {
        Choice("Go on", Back);
        var closed = Career.CanSave ? null : "Not in the middle of a fight or a scene.";
        if (!Career.State.SingleSave)
        {
            Choice("Save", () =>
            {
                var name = Session.DatedName(Career);
                var wrong = Session.Save(Career, name);
                Say(wrong is null ? Reply.Yes($"Saved as {name}.") : Reply.No(wrong), "stamp");
            }, closed);
            Choice("Open a save", () => Pile.Open(new SavesSheet()));
        }

        Choice("Ship's papers", () => Pile.Open(new PapersSheet(Stage)));
        Choice("Fleet", () => Pile.Open(new FleetSheet(Stage)));
        Choice("Options", () => Pile.Open(new OptionsSheet()));
        Choice(Career.CanSave ? "Save and leave" : "Leave\nYou will go on from the last save", () =>
        {
            if (Stage.Quit() is { } problem) Say(Reply.No(problem));
        });
        Foot.Say("Esc  go on", "{B}  go on");
    }
}

public partial class SavesSheet : Sheet
{
    private string? doubted, damaged;

    protected override string Title => "Saved careers";
    protected override (float Left, float Right) Place => (0.25f, 0.75f);

    protected override void Fill()
    {
        var all = Session.Saves.All;
        if (all.Count == 0) Write("There are none yet.", 18, Ui.Faded);
        if (damaged is { } broken)
            Choice($"Open the save before {broken}\nIt was kept in case of this", () => Open(broken, previous: true));
        foreach (var save in all)
        {
            var row = Row();
            var button = row.Button($"{save.Name}\n{save.Written:d MMM yyyy, HH:mm}", () => Open(save.Name, previous: false), 19);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.Button(doubted == save.Name ? "Press again" : "Delete", () =>
            {
                if (doubted == save.Name) Session.Saves.Delete(save.Name);
                doubted = doubted == save.Name ? null : save.Name;
                Refresh();
            }, 17);
        }

        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    private void Open(string name, bool previous)
    {
        try
        {
            var career = Session.Open(name, previous);
            Prototypes.Show(GetTree(), new CareerStage(career));
        }
        catch (DataFileException e)
        {
            damaged = !previous && Session.Saves.All.Any(s => s.Name == name && s.HasPrevious) ? name : null;
            GD.PushWarning(e.Message);
            Say(Reply.No($"{name} can't be opened: {(e.Problem.Contains("newer version") ? "it comes from a newer version of the game" : "the file is damaged")}. {(damaged is null ? "Nothing else was touched." : "The save before it is still there.")}"));
        }
    }
}

public partial class NewCareerSheet : Sheet
{
    private readonly StartData start = Session.Rules.Data.Start;
    private string captain = Session.FirstFreeName();
    private int names;
    private bool single;
    private LineEdit box = null!;

    public override bool Typing => box.HasFocus();
    protected override string Title => "A new career";
    protected override string Subtitle => $"{start.Year}. A sloop, {start.Crew} men and {start.Fortune:N0} pesos, in a harbour that asks no questions.";
    protected override (float Left, float Right) Place => (0.28f, 0.72f);

    protected override void Fill()
    {
        Write("Your captain's name", 19);
        box = new LineEdit { Text = captain, MaxLength = 28 };
        box.AddThemeFontSizeOverride("font_size", Ui.Points(24));
        box.AddThemeFontOverride("font", Ui.Heading);
        box.TextChanged += text => captain = text;
        box.TextSubmitted += _ => Begin();
        Body.AddChild(box);
        Choice("Another name", () =>
        {
            captain = start.OtherNames[names++ % start.OtherNames.Length];
            Refresh();
        });
        Choice($"Saving: {(single ? "one save that updates by itself" : "whenever you like")}\n{(single ? "What is done is done" : "At sea and in port, and by itself as well")}", () =>
        {
            single = !single;
            Refresh();
        });
        Rule();
        Choice("Begin", Begin);
        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    protected override Control First(List<Control> all) => all.OfType<Button>().First(b => b.Text == "Begin");

    private void Begin()
    {
        var name = string.Join(' ', captain.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (name == "") Say(Reply.No("A captain needs a name."));
        else if (Session.Taken(name)) Say(Reply.No($"There is already a saved career for {name}. Choose another name, or delete that one first."));
        else
        {
            var seed = DevCapture.Argument("seed") is { } given ? ulong.Parse(given) : (ulong)Time.GetUnixTimeFromSystem();
            Prototypes.Show(GetTree(), new CareerStage(new Career(Session.Rules, seed, single, name)));
        }
    }
}

public partial class PrototypesSheet : Sheet
{
    private bool sure;

    protected override string Title => "Stage 0 prototypes";
    protected override string Subtitle => "The four small games that came first, with their tuning sliders. What you set there also applies to a career.";
    protected override (float Left, float Right) Place => (0.28f, 0.72f);

    protected override void Fill()
    {
        var parts = Playtest.Guide.Parts;
        if (Playtest.Log is not { } log) Choice("Start the playtest\nAll four in order, then one page of questions. About an hour", () => Playtest.Start(GetTree()));
        else
        {
            Choice(log.Finished ? "Change my answers\nThe playtest is finished and saved"
                : log.Part >= parts.Length ? "Continue the playtest\nNext: the questions"
                : $"Continue the playtest\nNext: part {log.Part + 1} of {parts.Length}, {parts[log.Part].Title.ToLowerInvariant()}", () => Playtest.Continue(GetTree()));
            Choice(sure ? "Press again to start over\nThis drops the saved progress" : "Start the playtest over", () =>
            {
                if (sure) Playtest.Start(GetTree());
                sure = true;
                if (IsInsideTree()) Refresh();
            });
        }

        Rule();
        foreach (var part in parts) Choice(part.Title, () => Prototypes.Show(GetTree(), Prototypes.All[part.Key].Make()));
        Rule();
        Choice("Back", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}

public partial class OptionsSheet : Sheet
{
    protected override string Title => "Options";
    protected override (float Left, float Right) Place => (0.24f, 0.76f);

    protected override void Fill()
    {
        var now = Options.Now;
        Level("Music", now.Music, v => Options.Change(o => o.Music = v));
        Level("Guns and other effects", now.Effects, v => Options.Change(o => o.Effects = v));
        Level("Sea, wind and rain", now.Surroundings, v => Options.Change(o => o.Surroundings = v));
        Rule();
        double[] sizes = [1, 1.15, 1.3, 1.5];
        var size = Math.Max(0, Array.FindIndex(sizes, s => Math.Abs(s - now.TextSize) < 0.01));
        string[] words = ["ordinary", "large", "larger", "largest"];
        Set($"Text size: {words[size]}", "", o => o.TextSize = sizes[(size + 1) % sizes.Length]);
        Set($"Flags: {(now.ClearFlags ? "easy to tell apart" : "ordinary")}", "Colours that everyone can tell apart, and bolder patterns", o => o.ClearFlags = !o.ClearFlags);
        Set($"Camera: {(now.CalmCamera ? "calm" : "lively")}", "Calm means no shaking, no lightning flashes and slower moves", o => o.CalmCamera = !o.CalmCamera);
        Set($"Figures: {(now.Figures ? "shown" : "hidden")}", "The numbers behind prices, odds, morale and opinions", o => o.Figures = !o.Figures);
        Set($"First voyage prompts: {(now.Teaching ? "on" : "off")}", "One idea at a time, each gone once you have used it", o =>
        {
            o.Teaching = !o.Teaching;
            if (o.Teaching) o.Learnt.Clear();
        });
        Set($"Window: {(now.FullScreen ? "full screen" : "in a window")}", "", o => o.FullScreen = !o.FullScreen);
        Rule();
        Choice("Controls\nChange any key or button", () => Pile.Open(new ControlsSheet()));
        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    private void Set(string text, string what, Action<OptionsFile> change) => Choice(what == "" ? text : $"{text}\n{what}", () =>
    {
        Options.Change(change);
        Refresh();
    });

    private void Level(string name, double value, Action<double> set)
    {
        var row = Row();
        row.Text(name, 20).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var step = (int)Math.Round(value * 10);
        row.Text($"{(step == 0 ? "off" : new string('●', step) + new string('○', 10 - step))}", 20);
        row.Button("−", () => Move(-1), 20).Disabled = step == 0;
        row.Button("+", () => Move(1), 20).Disabled = step == 10;

        void Move(int by)
        {
            set((step + by) / 10.0);
            Refresh();
        }
    }
}

public partial class ControlsSheet : Sheet
{
    private (string Action, bool Pad)? asking;

    /// <summary>A press is only heard once the one that asked for it is over.</summary>
    private ulong from;

    protected override string Title => "Controls";
    protected override string Subtitle => "Choose a key or a button, then press the new one.";
    protected override (float Left, float Right) Place => (0.2f, 0.8f);
    public override bool Typing => asking is not null;

    protected override void Fill()
    {
        foreach (var (action, title, when) in Controls.Changeable)
        {
            var row = Row();
            var name = row.Text(title, 19);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            foreach (var pad in (bool[])[false, true])
            {
                var waiting = asking == (action, pad);
                var button = row.Button(waiting ? pad ? "Press a button…" : "Press a key…" : pad ? Controls.PadName(action) : Controls.KeyName(action), () =>
                {
                    (asking, from) = ((action, pad), Time.GetTicksMsec() + 250);
                    Refresh();
                }, 17);
                button.CustomMinimumSize = new Vector2(190, 0) * Ui.Scale;
            }

            foreach (var pad in (bool[])[false, true])
                if (Controls.Clashes(action, pad).ToArray() is { Length: > 0 } clashes) Write($"! {(pad ? "Button" : "Key")} also used for: {string.Join(", ", clashes).ToLowerInvariant()}", 15, Ui.Red);
        }

        Rule();
        Choice("Put everything back to normal", () =>
        {
            Controls.ChangeNothing();
            Refresh();
        });
        Choice("Done", Back);
        Foot.Say("Esc  back", "{B}  back");
    }

    public override void _Input(InputEvent input)
    {
        if (asking is not { } wanted || Time.GetTicksMsec() < from) return;
        var (key, pad) = Controls.Written(input);
        if ((wanted.Pad ? pad : key) is null) return;
        GetViewport().SetInputAsHandled();
        asking = null;
        Controls.Change(wanted.Action, wanted.Pad ? null : key, wanted.Pad ? pad : null);
        Sound.Play("stamp", 0.7f);
        Refresh();
    }

    public override void Back()
    {
        // While it waits for a press, going back means keeping the old one.
        if (asking is not null)
        {
            asking = null;
            Refresh();
        }
        else base.Back();
    }
}
