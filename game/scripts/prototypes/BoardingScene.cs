using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>
/// Prototype for issue #8: does a one-minute choice feel like a fitting end to a fight? The rules sit
/// behind <see cref="IScene"/>, so this display can be replaced without touching them.
/// </summary>
public partial class BoardingScene : Control
{
    public const string Keys = "1 to 4, or arrows and Enter  choose\nI  show the figures      Esc  menu";
    public const string Pad = "D-pad  move      {A}  choose\n{X}  show the figures      {Menu}  menu";

    private readonly BoardingData data = GameData.Load<BoardingData>("boardings.json");
    private readonly DeckSilhouettes decks = new();
    private readonly List<Button> presets = [];
    private readonly List<string> route = [];
    private ScenePanel panel = null!;
    private VBoxContainer ending = null!;
    private Label title = null!, tally = null!, outcome = null!, clock = null!;
    private Boarding scene = null!;
    private ulong seed = (ulong)Time.GetUnixTimeFromSystem();
    private int preset;
    private double seconds;
    private bool figures, counted;
    private Label ask = null!;
    private Button usual = null!, onward = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(decks);
        decks.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var list = new VBoxContainer();
        this.Panel(LayoutPreset.TopLeft).AddChild(list);
        list.Hint(Playtest.Running ? "Situations" : "Situations (Tab)", Playtest.Running ? "Situations" : "Situations ({Y})", colour: Ui.Faded);
        for (var i = 0; i < data.Situations.Length; i++)
        {
            var index = i;
            var button = list.Button(data.Situations[i].Name, () => Begin(index), 16);
            button.FocusMode = FocusModeEnum.None;
            // The playtest goes through them in order, once each, so there the list only shows the place.
            if (Playtest.Running) button.MouseFilter = MouseFilterEnum.Ignore;
            presets.Add(button);
        }

        var top = new VBoxContainer();
        this.Panel(LayoutPreset.TopRight).AddChild(top);
        top.Text("Standalone boarding rehearsal · never changes a career save", 14, Ui.Faded);
        title = top.Text(size: 24);
        tally = top.Text(size: 18);
        clock = top.Text(size: 16, colour: Ui.Faded);
        top.Hint(Keys, Pad, colour: Ui.Faded);

        var bottom = new VBoxContainer { CustomMinimumSize = new Vector2(1150, 0) };
        this.Panel(LayoutPreset.CenterBottom, 24).AddChild(bottom);
        panel = new ScenePanel(Choose);
        bottom.AddChild(panel);
        ending = new VBoxContainer();
        ending.AddThemeConstantOverride("separation", 12);
        bottom.AddChild(ending);
        outcome = ending.Text(size: 20);
        outcome.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        outcome.CustomMinimumSize = new Vector2(1130, 0);
        ask = ending.Text("Was that a fitting end to a fight? Answer to go on.", 18, Ui.Red);
        var verdicts = new HBoxContainer();
        ending.AddChild(verdicts);
        if (Playtest.Running)
        {
            usual = verdicts.Button("Next situation", () => Close(""));
            onward = verdicts.Button(Playtest.NextName, () => Playtest.Next(GetTree()));
        }
        else
        {
            verdicts.Button("Dull", () => Close("dull"));
            usual = verdicts.Button("Fine", () => Close("fine"));
            verdicts.Button("Fun", () => Close("fun"));
        }

        if (DevCapture.Argument("seed") is { } fixedSeed) seed = ulong.Parse(fixedSeed);
        figures = DevCapture.Argument("figures") is not null;
        // Wait for a layout, so the crews know where the decks are.
        Callable.From(() => Begin(DevCapture.Argument("preset")?.ToInt() ?? (int)Playtest.Counted("situations") % data.Situations.Length)).CallDeferred();
    }

    private void Begin(int index)
    {
        preset = index;
        scene = new Boarding(data.Situations[index], data.Tuning, seed++);
        (seconds, counted) = (0, false);
        route.Clear();
        for (var i = 0; i < presets.Count; i++) presets[i].Disabled = i == index;
        decks.Begin(scene.Reserve, scene.TheirMen);
        Refresh();
    }

    private void Choose(string choice)
    {
        route.Add(choice);
        scene.Choose(choice);
        decks.Show(scene.Across, scene.Reserve, scene.TheirMen, touching: scene.Across > 0 || route.Any(r => r is "broadside" or "bow" or "surprise"));
        Refresh();
    }

    private void Refresh()
    {
        title.Text = scene.Title;
        tally.Text = $"Your men: {scene.Across} across · {scene.Reserve} reserve (lost {scene.YourLosses})"
            + $"\nTheir men: {scene.TheirMen} defending (lost {scene.TheirLosses})"
            + $"\nRounds {scene.RoundsWon}–{scene.RoundsLost} (first to {scene.RoundsToWin}) · Clock paused on orders";
        panel.Visible = scene.Now is not null;
        ending.Visible = scene.Now is null;
        if (scene.Now is { } now) panel.Show(now, figures);
        if (scene.Result is not { } result) return;

        var end = result.End switch
        {
            BoardingEnd.Yielded => "They yield without a fight",
            BoardingEnd.Captured => "You take the ship",
            BoardingEnd.CapturedOnTerms => "They surrender on terms",
            BoardingEnd.Withdrew => "You withdraw",
            BoardingEnd.ThrownBack => "You are thrown back",
            _ => "You lose your ship",
        };
        outcome.Text = $"{end}\n{string.Join(" ", result.Story)}\n\nYou lost {result.YourLosses} men and they lost {result.TheirLosses}. Prize taken: {result.Prize}%.";
        if (Playtest.Running && !counted)
        {
            counted = true;
            Playtest.Count("situations");
            Playtest.Count(result.End switch
            {
                BoardingEnd.Yielded => "yielded",
                BoardingEnd.Captured => "captured",
                BoardingEnd.CapturedOnTerms => "surrendered on terms",
                BoardingEnd.Withdrew => "withdrew",
                BoardingEnd.ThrownBack => "thrown back",
                _ => "lost the ship",
            });
            Playtest.Save();
            Record(result, "");
            ask.Text = Playtest.Log!.Progress(Playtest.Now);
        }

        (Playtest.Met("situations") ? onward : usual).GrabFocus();
    }

    private void Close(string verdict)
    {
        if (scene.Result is not { } result) return;
        if (!Playtest.Running) Record(result, verdict);
        Begin((preset + 1) % data.Situations.Length);
    }

    private void Record(BoardingResult result, string verdict) => Playtest.Record("boardings", ["situation", "choices", "result", "seconds", "my losses", "their losses", "prize percent", "figures shown", "verdict"],
            scene.Title, string.Join(' ', route), result.End, (int)seconds, result.YourLosses, result.TheirLosses, result.Prize, figures, verdict);

    public override void _Process(double delta)
    {
        if (!Playtest.Running && Controls.JustPressed("back"))
        {
            GetTree().ChangeSceneToFile("res://main.tscn");
            return;
        }

        if (scene is null) return;
        if (scene.Now is not null) seconds += delta;
        clock.Text = $"{seconds:0} s";
        if (!Playtest.Running && Input.IsActionJustPressed("next_ship")) Begin((preset + 1) % data.Situations.Length);
        if (Input.IsActionJustPressed("figures"))
        {
            figures = !figures;
            Refresh();
        }

        for (var i = 0; i < 4; i++)
        {
            if (!Input.IsActionJustPressed($"choice_{i + 1}")) continue;
            if (scene.Now is { } now)
            {
                if (i < now.Choices.Count && now.Choices[i].Closed is null) Choose(now.Choices[i].Key);
            }
            else if (i < 3 && !Playtest.Running) Close(i switch { 0 => "dull", 1 => "fine", _ => "fun" });
            break;
        }
    }
}
