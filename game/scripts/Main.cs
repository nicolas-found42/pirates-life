using System.Globalization;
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
    private PaperPanel placard = null!;
    private Control ornaments = null!;
    private Label problem = null!;
    private bool covered;
    private Action? fitPlacard;

    public override void _Ready()
    {
        Playtest.Running = false;
        if (!started)
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            Options.Apply();
            Controls.Register();
            ThemeDB.Singleton.GetDefaultTheme().DefaultFont = Ui.Body;
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, new DeviceWatch());
            Sound.Start(GetTree().Root);
            GetTree().Root.TreeExiting += Art.Forget;
        }

        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var painting = new TextureRect { Texture = Art.Picture("scenes/title.jpg"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered };
        AddChild(painting);
        painting.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var shade = new TextureRect { Texture = Art.Picture("ui/vignette.png"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0.58f) };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(sheets);

        var latest = Session.Saves.All.FirstOrDefault();
        var roomy = latest is null && Ui.Scale <= 1.16f;
        placard = new PaperPanel(PaperStyle.Ledger, 16);
        placard.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterLeft, LayoutPresetMode.Minsize, 64);
        placard.GrowHorizontal = GrowDirection.End;
        placard.GrowVertical = GrowDirection.Both;
        AddChild(placard);

        // Non-layout ornament overlay synced to the placard bounds (wax seal seated gracefully inside the folio, never clipping awkwardly off the edge).
        ornaments = new TitleOrnaments(placard, showSeal: Ui.Scale <= 1.32f);
        AddChild(ornaments);

        var column = new VBoxContainer { CustomMinimumSize = new Vector2(452 * Ui.Scale, 0) };
        column.AddThemeConstantOverride("separation", 4);
        placard.AddChild(column);

        var crest = new TextureRect
        {
            Texture = Art.Picture("ui/crest.png"), CustomMinimumSize = new Vector2(264, 144), Visible = roomy,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore,
        };
        column.AddChild(crest);

        var titleSize = Ui.Scale > 1.3f ? 54 : 60;
        var title = column.Text("On the Account", titleSize);
        title.AddThemeFontOverride("font", Ui.Heading);
        title.AddThemeFontSizeOverride("font_size", Ui.Points(titleSize));
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var subtitle = column.Aside("The Caribbean · 1690 to 1722", 21, Ui.Soft);
        subtitle.AddThemeFontSizeOverride("font_size", Ui.Points(21));
        subtitle.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(new TextureRect
        {
            Texture = Art.Picture("ui/divider.png"), CustomMinimumSize = new Vector2(0, 28), Visible = Ui.Scale <= 1.3f,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        });

        var menuScroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        Ui.StyleScroll(menuScroll);
        column.AddChild(menuScroll);
        var menuBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        menuBox.AddThemeConstantOverride("separation", 0);
        menuScroll.AddChild(menuBox);

        if (latest is not null) AddEntry(menuBox, $"Continue\n{latest.Name}", () => Continue(latest.Name));
        AddEntry(menuBox, "New career", () => sheets.Open(new NewCareerSheet()));
        if (latest is not null) AddEntry(menuBox, "Saved careers", () => sheets.Open(new SavesSheet()));
        AddEntry(menuBox, "Try a ship\nStandalone sailing rehearsal · never changes a career save", () => Prototypes.Show(GetTree(), new SeaTrials()),
            "Standalone sailing rehearsal · never creates or changes a career save");
        AddEntry(menuBox, "Pirate-o-pedia", () => sheets.Open(new EncyclopediaSheet()));
        AddEntry(menuBox, "Options", () => sheets.Open(new OptionsSheet()));
        AddEntry(menuBox, "Prototypes & development trials\nStandalone rehearsals · never changes a career save", () => sheets.Open(new PrototypesSheet()),
            "Standalone sailing, gunnery and boarding rehearsals · never changes a career save");
        AddEntry(menuBox, "Retirement roll", () => sheets.Open(new CareerRollSheet()));
        AddEntry(menuBox, "Credits", () => sheets.Open(new CreditsSheet()));
        AddEntry(menuBox, "Quit", () => Sound.Finish(GetTree()));

        problem = column.Text(size: 17, colour: Ui.Red);
        problem.AddThemeFontOverride("font", Ui.Italic);
        problem.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        problem.Visible = false;
        column.AddChild(new OrnamentRule { Modulate = new Color(1, 1, 1, 0.72f) });
        var hint = column.Hint("Arrows or mouse to choose   ·   Enter to confirm", "D-pad to choose   ·   {A} to confirm", 15, Ui.Faded);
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
        // A warm Finder open starts another copy of Godot with the document in argv.
        // Keep captures, headless tests and developer-run instances out of the live inbox.
        var verificationId = OS.HasFeature("template") && DisplayServer.GetName() == "headless"
            && DevCapture.Argument("capture") is not null && DevCapture.Argument("saves") is not null
            && Guid.TryParseExact(DevCapture.Argument("verify-document-inbox"), "N", out var id) ? id : (Guid?)null;
        var desktopInbox = wanted.Length == 0 && !DevCapture.Rehearsing && OS.GetName() == "macOS"
            && OS.HasFeature("template") && DisplayServer.GetName() != "headless";
        if (desktopInbox || verificationId is not null)
        {
            var inbox = new Sim.CareerFileInbox(verificationId is { } test ? $"ota-verify-{test.ToString("N")[..12]}" : "on-the-account-files-v1");
            if (directFile is not null && inbox.ForwardAsync(directFile).GetAwaiter().GetResult())
            {
                if (verificationId is not null) CareerFileRequests.Trace("Verification document forwarded.");
                Callable.From(() => Sound.Finish(GetTree())).CallDeferred();
                return;
            }
            if (verificationId is not null && directFile is not null)
            {
                GD.PushError("Verification could not forward the requested document.");
                Callable.From(() => Sound.Finish(GetTree(), 1)).CallDeferred();
                return;
            }
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, new CareerFileRequests(inbox, verificationId is not null));
        }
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
        // Hide the title folio cleanly while a modal sheet (New career, Options, Roll) is open so it never peeks behind.
        var showTitle = !sheets.Any;
        if (placard.Visible != showTitle)
        {
            placard.Visible = showTitle;
            ornaments.Visible = showTitle;
        }
        if (covered && !sheets.Any) menu[0].GrabFocus();
        covered = sheets.Any;
    }

    private void AddEntry(Node parent, string text, Action pressed, string? tooltip = null)
    {
        var entry = parent.Button(text, pressed, 25);
        entry.CustomMinimumSize = new Vector2(0, 42);
        if (tooltip is not null) entry.TooltipText = tooltip;
        menu.Add(entry);
    }

    internal void OpenDirectFile(string filePath)
    {
        try
        {
            Prototypes.Show(GetTree(), new CareerStage(Session.OpenFile(filePath)));
        }
        catch (Sim.DataFileException e)
        {
            GD.PushWarning(e.Message);
            (problem.Text, problem.Visible) = ($"{Path.GetFileName(filePath)} could not be opened. {Session.DocumentProblem(e)}", true);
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
            (problem.Text, problem.Visible) = ($"{name} could not be opened. {Session.DocumentProblem(e)} Look under Saved careers for an earlier backup.", true);
            Sound.Play("ui_refuse");
        }
    }
}

/// <summary>Draws the molded PhotoCraft Venetian wax seal with gold-trimmed silk ribbons seated on the title folio.</summary>
public partial class TitleOrnaments(Control placard, bool showSeal) : Control
{
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        placard.Resized += QueueRedraw;
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (!IsInstanceValid(placard) || placard.Size.X < 60 || !showSeal) return;
        var pos = placard.Position;
        var sz = placard.Size;

        // Molded Venetian wax seal with crimson silk ribbons seated gracefully in the lower-right footer margin of the title folio
        var seal = Art.Picture("ui/seal.png");
        const float s = 104f;
        var at = pos + new Vector2(sz.X - s - 24f, sz.Y - s - 38f);
        DrawTextureRect(seal, new Rect2(at, new Vector2(s, s)), false);
    }
}
