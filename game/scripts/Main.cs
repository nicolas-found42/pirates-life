using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// Title screen. `-- --scene=handling` opens a prototype directly, `--scene=playtest` picks up the playtest,
/// `--scene=career` starts a career and `--scene=stress` measures the game with twelve ships in a storm.
/// </summary>
public partial class Main : Control
{
    private static bool started;

    /// <summary>Set by a prototype, so that leaving it leads back to the list it came from.</summary>
    public static bool ToPrototypes { get; set; }

    private readonly Sheets sheets = new();
    private readonly List<Button> menu = [];
    private Label problem = null!;
    private bool covered;

    public override void _Ready()
    {
        Playtest.Running = false;
        if (!started)
        {
            Options.Apply();
            Controls.Register();
            // The root's theme wouldn't reach controls below a 3D scene or a layer.
            ThemeDB.Singleton.GetDefaultTheme().DefaultFont = Ui.Body;
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, new DeviceWatch());
            Sound.Start(GetTree().Root);
            GetTree().Root.TreeExiting += Art.Forget;
        }

        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var painting = new TextureRect { Texture = Art.Picture("scenes/title.jpg"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered };
        AddChild(painting);
        painting.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(sheets);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        this.Panel(LayoutPreset.CenterLeft, 70).AddChild(column);
        column.Text("On the Account", 58);
        column.Text("The Caribbean, 1690 to 1722", 20, Ui.Faded);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        var latest = Session.Saves.All.FirstOrDefault();
        if (latest is not null) menu.Add(column.Button($"Continue\n{latest.Name}", () => Continue(latest.Name)));
        menu.Add(column.Button("New career", () => sheets.Open(new NewCareerSheet())));
        if (latest is not null) menu.Add(column.Button("Saved careers", () => sheets.Open(new SavesSheet())));
        menu.Add(column.Button("Try a ship", () => Prototypes.Show(GetTree(), new SeaTrials())));
        menu.Add(column.Button("Options", () => sheets.Open(new OptionsSheet())));
        menu.Add(column.Button("Stage 0 prototypes", () => sheets.Open(new PrototypesSheet())));
        menu.Add(column.Button("Retirement roll", () => sheets.Open(new CareerRollSheet())));
        menu.Add(column.Button("Quit", () => Sound.Finish(GetTree())));
        problem = column.Text(size: 17, colour: Ui.Red);
        problem.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        problem.CustomMinimumSize = new Vector2(440, 0);
        problem.Visible = false;
        column.Hint("Arrows and Enter, or the mouse", "D-pad  move      {A}  choose", colour: Ui.Faded);
        column.Text($"Version {ProjectSettings.GetSetting("application/config/version")}", 14, Ui.Faded);
        Ui.Loop([.. menu]);
        menu[0].GrabFocus();
        Sound.Quiet();
        Sound.Play(Music.Calm);

        if (ToPrototypes) sheets.Open(new PrototypesSheet());
        ToPrototypes = false;
        if (started) return;
        started = true;
        DevCapture.AttachIfRequested(GetTree());
        var wanted = DevCapture.Argument("scene") ?? "";
        if (wanted == "playtest") Callable.From(() => Playtest.Continue(GetTree())).CallDeferred();
        else if (wanted == "career") Callable.From(() => Prototypes.Show(GetTree(), new CareerStage(Rehearsal.Career()))).CallDeferred();
        else if (wanted == "ships") Callable.From(() => Prototypes.Show(GetTree(), new SeaTrials())).CallDeferred();
        else if (wanted == "stress") Callable.From(() => Prototypes.Show(GetTree(), new StressStage())).CallDeferred();
        else if (Prototypes.All.TryGetValue(wanted, out var match)) Callable.From(() => Prototypes.Show(GetTree(), match.Make())).CallDeferred();
    }

    public override void _Process(double delta)
    {
        // Coming back from a sheet, the menu takes the focus again.
        if (covered && !sheets.Any) menu[0].GrabFocus();
        covered = sheets.Any;
    }

    private void Continue(string name)
    {
        try
        {
            Prototypes.Show(GetTree(), new CareerStage(Session.Open(name)));
        }
        catch (Sim.DataFileException e)
        {
            GD.PushWarning(e.Message);
            (problem.Text, problem.Visible) = ($"{name} can't be opened, because the file is damaged. Look under Saved careers for an earlier one.", true);
            Sound.Play("ui_refuse");
        }
    }
}
