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
    private Action? fitPlacard;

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
        var shade = new TextureRect { Texture = Art.Picture("ui/vignette.png"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0.65f) };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(sheets);

        var latest = Session.Saves.All.FirstOrDefault();
        var roomy = latest is null && Ui.Scale <= 1.16f;
        var placard = new TitlePlacard();
        placard.AddThemeStyleboxOverride("panel", Ui.Sheet(16));
        placard.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterLeft, LayoutPresetMode.Minsize, 64);
        placard.GrowHorizontal = GrowDirection.End;
        placard.GrowVertical = GrowDirection.Both;
        AddChild(placard);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(445 * Ui.Scale, 0) };
        column.AddThemeConstantOverride("separation", 4);
        placard.AddChild(column);

        // The crest and fleuron step aside when a save fills the menu or the type is enlarged.
        var crest = new TextureRect
        {
            Texture = Art.Picture("ui/crest.png"), CustomMinimumSize = new Vector2(214, 132), Visible = roomy,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore,
        };
        column.AddChild(crest);
        var titleSize = Ui.Scale > 1.3f ? 56 : 62;
        var title = column.Text("On the Account", titleSize);
        title.AddThemeFontOverride("font", Ui.Heading);
        title.AddThemeFontSizeOverride("font_size", Ui.Points(titleSize));
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var subtitle = column.Aside("The Caribbean · 1690 to 1722", 22, Ui.Soft);
        subtitle.AddThemeFontSizeOverride("font_size", Ui.Points(22));
        subtitle.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(new TextureRect
        {
            Texture = Art.Picture("ui/divider.png"), CustomMinimumSize = new Vector2(0, 32), Visible = Ui.Scale <= 1.3f,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        });

        // The menu scrolls only when a save or enlarged type would push the page past the screen.
        var menuScroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        Ui.StyleScroll(menuScroll);
        column.AddChild(menuScroll);
        var menuBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        menuBox.AddThemeConstantOverride("separation", 0);
        menuScroll.AddChild(menuBox);

        if (latest is not null) AddEntry(menuBox, $"Continue\n{latest.Name}", () => Continue(latest.Name));
        AddEntry(menuBox, "New career", () => sheets.Open(new NewCareerSheet()));
        if (latest is not null) AddEntry(menuBox, "Saved careers", () => sheets.Open(new SavesSheet()));
        AddEntry(menuBox, "Try a ship", () => Prototypes.Show(GetTree(), new SeaTrials()));
        AddEntry(menuBox, "Pirate-o-pedia", () => sheets.Open(new EncyclopediaSheet()));
        AddEntry(menuBox, "Options", () => sheets.Open(new OptionsSheet()));
        AddEntry(menuBox, "Stage 0 prototypes", () => sheets.Open(new PrototypesSheet()));
        AddEntry(menuBox, "Retirement roll", () => sheets.Open(new CareerRollSheet()));
        AddEntry(menuBox, "Quit", () => Sound.Finish(GetTree()));

        problem = column.Text(size: 17, colour: Ui.Red);
        problem.AddThemeFontOverride("font", Ui.Italic);
        problem.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        problem.Visible = false;
        column.AddChild(new OrnamentRule { Modulate = new Color(1, 1, 1, 0.7f) });
        var hint = column.Hint("Arrows or mouse to choose   ·   Enter to confirm", "D-pad to choose   ·   {A} to confirm", 16, Ui.Faded);
        hint.AddThemeFontOverride("font", Ui.Italic);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        var version = column.Text($"Version {ProjectSettings.GetSetting("application/config/version")}", 12, Ui.Faded);
        version.AddThemeFontOverride("font", Ui.SmallCaps);
        version.AddThemeFontSizeOverride("font_size", Ui.Points(12));
        version.HorizontalAlignment = HorizontalAlignment.Center;

        void FitPlacard()
        {
            var screen = GetViewportRect().Size.Y;
            if (screen <= 0) return;
            menuScroll.CustomMinimumSize = new Vector2(0, 0);
            var overhead = 0f;
            var shown = 0;
            foreach (var child in column.GetChildren())
            {
                if (child is not Control { Visible: true } control || control == menuScroll) continue;
                overhead += control.GetCombinedMinimumSize().Y;
                shown++;
            }
            var sep = column.GetThemeConstant("separation");
            var box = placard.GetThemeStylebox("panel");
            var margins = box.GetMargin(Side.Top) + box.GetMargin(Side.Bottom);
            var natural = menuBox.GetCombinedMinimumSize().Y;
            var fixedPart = overhead + shown * sep + margins;
            var room = Math.Max(120f, screen - 36f - fixedPart);
            menuScroll.CustomMinimumSize = new Vector2(0, Math.Min(natural, room));
        }
        fitPlacard = FitPlacard;
        Callable.From(FitPlacard).CallDeferred();
        GetViewport().SizeChanged += fitPlacard;

        Ui.Loop([.. menu]);
        menu[0].GrabFocus();
        Sound.Quiet();
        Sound.Play(Music.Calm);

        if (ToPrototypes) sheets.Open(new PrototypesSheet());
        ToPrototypes = false;
        if (started) return;
        started = true;
        DevCapture.AttachIfRequested(GetTree());
        var directFile = Sim.SaveFileLocator.FindCareerArg(OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()));
        var wanted = DevCapture.Argument("scene") ?? "";
        if (directFile is not null && wanted == "") Callable.From(() => OpenDirectFile(directFile)).CallDeferred();
        else if (wanted == "playtest") Callable.From(() => Playtest.Continue(GetTree())).CallDeferred();
        else if (wanted == "career") Callable.From(() => Prototypes.Show(GetTree(), new CareerStage(Rehearsal.Career()))).CallDeferred();
        else if (wanted == "ships") Callable.From(() => Prototypes.Show(GetTree(), new SeaTrials())).CallDeferred();
        else if (wanted == "stress") Callable.From(() => Prototypes.Show(GetTree(), new StressStage())).CallDeferred();
        else if (Prototypes.All.TryGetValue(wanted, out var match)) Callable.From(() => Prototypes.Show(GetTree(), match.Make())).CallDeferred();
    }

    public override void _ExitTree()
    {
        if (fitPlacard is not null) GetViewport().SizeChanged -= fitPlacard;
        fitPlacard = null;
    }

    public override void _Process(double delta)
    {
        // Coming back from a sheet, the menu takes the focus again.
        if (covered && !sheets.Any) menu[0].GrabFocus();
        covered = sheets.Any;
    }

    private void AddEntry(Node parent, string text, Action pressed)
    {
        var entry = parent.Button(text, pressed, 27);
        entry.CustomMinimumSize = new Vector2(0, 49);
        menu.Add(entry);
    }

    private void OpenDirectFile(string filePath)
    {
        try
        {
            Prototypes.Show(GetTree(), new CareerStage(Session.OpenFile(filePath)));
        }
        catch (Sim.DataFileException e)
        {
            GD.PushWarning(e.Message);
            (problem.Text, problem.Visible) = ($"{Path.GetFileName(filePath)} could not be opened: {e.Problem}.", true);
            Sound.Play("ui_refuse");
        }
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

/// <summary>The title page: a sheet of paper sealed with red wax at its top corner.</summary>
public partial class TitlePlacard : PanelContainer
{
    public override void _Ready()
    {
        base._Ready();
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        var seal = Art.Picture("ui/seal.png");
        var top = Mathf.Max(-30f, 5f - (float)GlobalPosition.Y);
        DrawTextureRect(seal, new Rect2(Size.X - 46, top, 82, 82), false);
    }
}
