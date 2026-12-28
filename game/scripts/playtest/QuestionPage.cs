using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Every question of the playtest on one page. A controller reaches all of it; only the notes need a keyboard.</summary>
public partial class QuestionPage : Control
{
    private readonly PlaytestLog log = Playtest.Log!;

    /// <summary>The page from top to bottom, as rows of things that take focus.</summary>
    private readonly List<Control[]> rows = [];

    private ScrollContainer scroll = null!;
    private Button finish = null!;
    private PanelContainer done = null!;
    private Label where = null!;
    private Button doneFirst = null!;

    public override void _Ready()
    {
        this.Backdrop();
        scroll = new ScrollContainer { FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        AddChild(scroll);
        scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var middle = new CenterContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(middle);
        var page = new VBoxContainer { CustomMinimumSize = new Vector2(1240, 0) };
        page.AddThemeConstantOverride("separation", 16);
        middle.AddChild(page);

        var top = Section(page);
        top.Text("What did you think?", 36);
        top.Text(Controls.Named("D-pad  move      {A}  choose      Right stick  scroll      Notes are optional and need the keyboard"), 18, Ui.Faded);
        foreach (var (part, i) in Playtest.Guide.Parts.Select((p, i) => (p, i))) Ask(Section(page), part, i + 1);

        var last = Section(page);
        last.Text("Anything else", 26);
        Notes(last, log.Notes, text => log.Notes = text);
        finish = last.Button("", Finish, 24);
        rows.Add([finish]);
        rows.Add([last.Button($"Go back to part {Playtest.Guide.Parts.Length}", () => Playtest.GoTo(GetTree(), Playtest.Guide.Parts.Length - 1))]);
        rows.Add([last.Button("Save and stop for now", () => GetTree().ChangeSceneToFile("res://main.tscn"))]);

        done = this.Panel(LayoutPreset.Center);
        var thanks = new VBoxContainer { CustomMinimumSize = new Vector2(760, 0) };
        thanks.AddThemeConstantOverride("separation", 14);
        done.AddChild(thanks);
        thanks.Text("Playtest finished", 36);
        where = thanks.Text(size: 18);
        where.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
        doneFirst = thanks.Button("Back to the menu", () => GetTree().ChangeSceneToFile("res://main.tscn"));
        var change = thanks.Button("Change an answer", () =>
        {
            (done.Visible, scroll.Visible) = (false, true);
            finish.GrabFocus();
        });
        Ui.Loop(doneFirst, change);
        done.Visible = false;

        Link();
        rows[0][0].GrabFocus();
    }

    public override void _Process(double delta)
    {
        scroll.ScrollVertical += (int)(Input.GetAxis("camera_in", "camera_out") * 1500 * delta);
    }

    private static VBoxContainer Section(Node page)
    {
        var sheet = new PanelContainer();
        sheet.AddThemeStyleboxOverride("panel", Ui.Sheet());
        page.AddChild(sheet);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        sheet.AddChild(column);
        return column;
    }

    private void Ask(VBoxContainer section, PlaytestPart part, int number)
    {
        var answers = log.Of(part);
        section.Text($"{number}. {part.Title}", 26);
        section.Text(log.Recap(part), 16, Ui.Faded);
        foreach (var ask in part.Asks)
        {
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", 8);
            section.AddChild(line);
            line.Text(ask.Ask, 20).CustomMinimumSize = new Vector2(400, 0);
            var row = rows.Count;
            var options = new Button[ask.Options.Length];
            for (var i = 0; i < options.Length; i++)
            {
                var option = ask.Options[i];
                options[i] = line.Button(option, () =>
                {
                    answers.Answers[ask.Key] = option;
                    Playtest.Save();
                    foreach (var button in options) button.SetPressedNoSignal(button.Text == option);
                    Link();
                    Entry(rows[row + 1]).GrabFocus();
                }, 18);
                options[i].ToggleMode = true;
                options[i].SetPressedNoSignal(answers.Answers.GetValueOrDefault(ask.Key) == option);
                Mark(options[i]);
            }

            rows.Add(options);
        }

        Notes(section, answers.Notes, text => answers.Notes = text);
    }

    /// <summary>A chosen answer has to stand out from the one that merely has focus.</summary>
    private static void Mark(Button option)
    {
        var box = Ui.Sheet(8);
        box.BgColor = Ui.Green;
        option.AddThemeStyleboxOverride("pressed", box);
        option.AddThemeStyleboxOverride("hover_pressed", box);
        option.AddThemeColorOverride("font_pressed_color", Ui.Paper);
        option.AddThemeColorOverride("font_hover_pressed_color", Ui.Paper);
    }

    private void Notes(VBoxContainer section, string text, Action<string> keep)
    {
        var notes = new TextEdit
        {
            Text = text,
            PlaceholderText = "Notes, if you have any",
            CustomMinimumSize = new Vector2(0, 92),
            WrapMode = TextEdit.LineWrappingMode.Boundary,
            TabInputMode = false,
        };
        var box = Ui.Sheet(8);
        box.BgColor = new Color("fbf5e4");
        notes.AddThemeStyleboxOverride("normal", box);
        notes.AddThemeStyleboxOverride("focus", Ui.FocusRing());
        notes.AddThemeFontSizeOverride("font_size", 18);
        notes.AddThemeColorOverride("font_color", Ui.Ink);
        notes.AddThemeColorOverride("caret_color", Ui.Ink);
        notes.AddThemeColorOverride("font_placeholder_color", Ui.Faded);
        notes.TextChanged += () =>
        {
            keep(notes.Text);
            Playtest.Save();
        };
        section.AddChild(notes);
        rows.Add([notes]);
    }

    private static Control Entry(Control[] row) => row.FirstOrDefault(c => c is Button { ToggleMode: true, ButtonPressed: true }) ?? row[0];

    /// <summary>Up and down go to the chosen answer in the next row, or its first. Left and right stay in the row.</summary>
    private void Link()
    {
        for (var r = 0; r < rows.Count; r++)
        for (var i = 0; i < rows[r].Length; i++)
        {
            var here = rows[r][i];
            here.FocusNeighborTop = here.GetPathTo(r == 0 ? here : Entry(rows[r - 1]));
            here.FocusNeighborBottom = here.GetPathTo(r == rows.Count - 1 ? here : Entry(rows[r + 1]));
            here.FocusNeighborLeft = here.GetPathTo(rows[r][Math.Max(0, i - 1)]);
            here.FocusNeighborRight = here.GetPathTo(rows[r][Math.Min(rows[r].Length - 1, i + 1)]);
        }

        var left = log.Unanswered(Playtest.Guide);
        finish.Text = left == 0 ? "Finish and save my answers" : $"Finish and save my answers ({left} not answered)";
    }

    private void Finish()
    {
        var path = Playtest.Finish();
        where.Text = path is null ? "Your answers could not be saved to a file. They are still on the last page." : $"Your answers are saved in:\n{path}";
        (done.Visible, scroll.Visible) = (true, false);
        doneFirst.GrabFocus();
    }
}
