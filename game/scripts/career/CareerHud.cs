using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>What the captain can see at a glance while sailing and fighting.</summary>
public partial class CareerHud(CareerStage stage) : Control
{
    private const float LineSeconds = 11;
    // Godot keeps the logical canvas height at 900 px across 16:9 and 16:10 windows; at high text scale (e.g. 150%),
    // compact the HUD slips so the top-right target card never overlaps the bottom-right flagship card.
    private bool TightHighScale
    {
        get
        {
            var size = GetViewport()?.GetVisibleRect().Size ?? new Vector2(1440, 900);
            return Ui.Scale > 1.32f && (size.Y / Ui.Scale < 680f || size.X / Ui.Scale < 1100f);
        }
    }
    private float CentreWidth => TightHighScale ? 430f : 490f;
    private float SideWidth => TightHighScale ? 344f : Math.Min(372f, 312f * Ui.Scale);

    private sealed class Told(Control row)
    {
        public Control Row { get; } = row;
        public float Left { get; set; } = LineSeconds;
    }

    private readonly WindDial dial = new();
    private ConditionPanel mine = null!, hers = null!;
    private readonly List<Told> lines = [];
    private readonly HintLabel[] shotNames = new HintLabel[3];
    private readonly TextureRect[] shotIcons = new TextureRect[3];
    private readonly EngravedGauge load = new(420f, 11f, Ui.Red);
    private Label date = null!, purse = null!, food = null!, crew = null!, share = null!, orders = null!, herView = null!, herLead = null!, sailing = null!, loaded = null!, news = null!, herWhat = null!, warning = null!;
    private TextureRect moraleIcon = null!, ordersIcon = null!;
    private Control helm = null!;
    private Control ordersRow = null!;
    private HintLabel prompt = null!, lesson = null!, fleet = null!, gunHints = null!;
    private Control guns = null!, sightPanel = null!, herPanel = null!, lessonPanel = null!, promptPanel = null!, feedPanel = null!, keypadPanel = null!;
    private Button pursueBtn = null!, fireBtn = null!, helmPortBtn = null!, helmStarboardBtn = null!, roundBtn = null!, chainBtn = null!, grapeBtn = null!, chaseBtn = null!;
    private VBoxContainer sights = null!, feed = null!;

    /// <summary>Continuous helm input while holding the on-screen command keypad buttons (UI-02).</summary>
    public float KeypadHelm => (helmStarboardBtn?.ButtonPressed == true ? 1f : 0f) - (helmPortBtn?.ButtonPressed == true ? 1f : 0f);
    private TextureRect herFlag = null!, myFlag = null!;
    private readonly EngravedGauge doubt = new(240f, 10f, Ui.Red);
    private float newsLeft, newsWeight, sinceListed = 1;
    private int listed = -1;

    private Career Career => stage.Career;
    private World World => stage.Career.World;
    private Ship Player => stage.Career.Player;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        // Top-left: Captain's voyage slip
        var voyage = Column(this.Panel(LayoutPreset.TopLeft, 18, PaperStyle.Slip, 7), 3);
        var dated = HeaderBand(voyage);
        myFlag = dated.Icon(Flags.Yours, 22);
        date = dated.Text(size: 24);
        voyage.AddChild(new ColorRect { Color = new Color(Ui.Gold, 0.42f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore });
        purse = voyage.Text(size: 17);
        food = voyage.Text(size: 17);

        var crewRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        crewRow.AddThemeConstantOverride("separation", 6);
        voyage.AddChild(crewRow);
        crew = crewRow.Text(size: 17);
        moraleIcon = crewRow.Glyph("up", 13f);
        moraleIcon.Visible = false;

        share = voyage.Text(size: 16, colour: Ui.Soft);

        ordersRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        ordersRow.AddThemeConstantOverride("separation", 6);
        voyage.AddChild(ordersRow);
        ordersIcon = ordersRow.Glyph("star", 15f);
        orders = ordersRow.Text(size: 17);
        orders.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        fleet = voyage.Hint("", "", 16, Ui.Green);
        foreach (var label in new Label[] { purse, food, share, fleet }) Wrap(label, SideWidth - 16);
        crew.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        orders.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        orders.CustomMinimumSize = new Vector2(Math.Min(274, SideWidth - 46), 0);

        // Log feed slip (below voyage slip)
        feedPanel = this.Panel(LayoutPreset.TopLeft, 18, PaperStyle.Slip, 6);
        feed = Column(feedPanel, 5);
        feed.CustomMinimumSize = new Vector2(SideWidth - 12, 0);

        // Bottom-left: Navigator's brass binnacle & sailing readout
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        helm = this.Panel(LayoutPreset.BottomLeft, 18, PaperStyle.Slip, 6);
        helm.AddChild(row);
        row.AddChild(dial);
        var sailWrap = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(sailWrap);
        sailing = sailWrap.Text(size: 17);
        sailing.AddThemeConstantOverride("line_spacing", 2);
        var dialSize = TightHighScale ? 136f : Ui.Scale > 1.25f ? 156f : 198f;
        dial.CustomMinimumSize = new Vector2(dialSize, dialSize);
        Wrap(sailing, TightHighScale ? 168f : Ui.Scale > 1.25f ? 186f : Math.Min(190, 168 * Ui.Scale));

        // Center-bottom: Dispatch prompts, gunnery slip & optional command keypad
        var middle = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        middle.AddThemeConstantOverride("separation", 6);
        AddChild(middle);
        middle.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize, 18);
        (middle.GrowHorizontal, middle.GrowVertical) = (GrowDirection.Both, GrowDirection.Begin);

        lessonPanel = Boxed(middle, out var lessonColumn, style: PaperStyle.Dispatch, padding: 6);
        lesson = lessonColumn.Hint("", "", 18, Ui.Ink);
        lesson.HorizontalAlignment = HorizontalAlignment.Center;
        Wrap(lesson, CentreWidth);

        promptPanel = Boxed(middle, out var promptColumn, style: PaperStyle.Dispatch, padding: 6);
        prompt = promptColumn.Hint("", "", 20, Ui.Red);
        Wrap(prompt, CentreWidth);
        prompt.HorizontalAlignment = HorizontalAlignment.Center;

        guns = Boxed(middle, out var gunColumn, style: PaperStyle.Slip, padding: 7);
        var kinds = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        kinds.AddThemeConstantOverride("separation", 12);
        gunColumn.AddChild(kinds);
        string[] shotGlyphs = ["shot_round", "shot_chain", "shot_grape"];
        foreach (var shot in Enum.GetValues<Shot>())
        {
            var idx = (int)shot;
            var cell = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
            cell.AddThemeConstantOverride("separation", 6);
            kinds.AddChild(cell);
            shotIcons[idx] = cell.Glyph(shotGlyphs[idx], 19f);
            var item = cell.Hint("", "", 17);
            shotNames[idx] = item;
            Wrap(item, Math.Min(138, 102 * Ui.Scale));
            item.HorizontalAlignment = HorizontalAlignment.Center;
        }

        loaded = gunColumn.Text(size: 16, colour: Ui.Soft);
        Wrap(loaded, CentreWidth);
        gunColumn.AddChild(load);
        gunHints = gunColumn.Hint("[fire] Fire   ·   [target] Target   ·   [chase_camera] View", "[fire] Fire   ·   [target] Target   ·   [chase_camera] View", 15, Ui.Faded);
        Wrap(gunHints, CentreWidth);
        gunHints.HorizontalAlignment = HorizontalAlignment.Center;

        keypadPanel = Boxed(middle, out var keypadColumn, style: PaperStyle.Slip, padding: 6);
        keypadPanel.MouseFilter = MouseFilterEnum.Stop;
        var row1 = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row1.AddThemeConstantOverride("separation", 6);
        keypadColumn.AddChild(row1);
        helmPortBtn = KeypadButton(row1, "‹ Port", () => { }, holdable: true);
        KeypadButton(row1, "Full", () => stage.KeypadSetSail(Sail.Full));
        KeypadButton(row1, "Reef", () => stage.KeypadSetSail(Sail.Reduced));
        helmStarboardBtn = KeypadButton(row1, "Stbd ›", () => { }, holdable: true);
        chaseBtn = KeypadButton(row1, "Chase", stage.ToggleChaseCamera);

        var row2 = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row2.AddThemeConstantOverride("separation", 6);
        keypadColumn.AddChild(row2);
        roundBtn = KeypadButton(row2, "Round", () => stage.KeypadLoadShot(Shot.Round));
        chainBtn = KeypadButton(row2, "Chain", () => stage.KeypadLoadShot(Shot.Chain));
        grapeBtn = KeypadButton(row2, "Grape", () => stage.KeypadLoadShot(Shot.Grape));
        KeypadButton(row2, "Target", stage.KeypadTarget);
        pursueBtn = KeypadButton(row2, "Pursue", stage.KeypadPursue, needsTarget: true);
        fireBtn = KeypadButton(row2, "Fire", stage.KeypadFire, needsTarget: true);

        var row3 = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row3.AddThemeConstantOverride("separation", 6);
        keypadColumn.AddChild(row3);
        KeypadButton(row3, "Land", stage.KeypadPort);
        KeypadButton(row3, "Chart", stage.KeypadChart);
        KeypadButton(row3, "Quests", stage.KeypadQuests);
        KeypadButton(row3, "Fleet", stage.KeypadFleet);
        KeypadButton(row3, "Menu", stage.KeypadMenu);
        keypadPanel.Visible = Options.Now.CommandKeypad;

        // Bottom-right: Flagship condition slip
        var compact = TightHighScale;
        mine = new ConditionPanel(compact);
        hers = new ConditionPanel(compact);
        this.Panel(LayoutPreset.BottomRight, compact ? 12 : 18, PaperStyle.Slip, compact ? 5 : 7).AddChild(mine);

        // Top-right: Target spyglass slip & Ships in sight
        var right = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        right.AddThemeConstantOverride("separation", compact ? 4 : 8);
        AddChild(right);
        right.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight, LayoutPresetMode.Minsize, compact ? 12 : 18);
        right.GrowHorizontal = GrowDirection.Begin;

        herPanel = Boxed(right, out var herColumn, SizeFlags.ShrinkEnd, PaperStyle.Slip, compact ? 5 : 7);
        herColumn.AddThemeConstantOverride("separation", compact ? 2 : 4);
        var title = HeaderBand(herColumn);
        herFlag = title.Icon(Flags.White, compact ? 18 : 22);
        herLead = title.Text("Another sail", compact ? 12 : 14, Ui.Red);
        herLead.AddThemeFontOverride("font", Ui.SmallCaps);
        herColumn.AddChild(new ColorRect { Color = new Color(Ui.Gold, 0.42f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore });
        herWhat = herColumn.Text(size: compact ? 13 : 17);
        herWhat.AddThemeConstantOverride("line_spacing", compact ? 0 : 2);
        Wrap(herWhat, SideWidth);
        herView = herColumn.Text(size: compact ? 13 : 17, colour: Ui.Soft);
        if (compact) herView.AddThemeConstantOverride("line_spacing", 0);
        Wrap(herView, SideWidth);
        herColumn.AddChild(doubt);
        herColumn.AddChild(hers);

        sightPanel = Boxed(right, out var sightColumn, SizeFlags.ShrinkEnd, PaperStyle.Slip, 7);
        var sightHead = HeaderBand(sightColumn);
        sightHead.Glyph("sec_charts", 15f);
        var sightTitle = sightHead.Text("In sight", 15, Ui.Red);
        sightTitle.AddThemeFontOverride("font", Ui.SmallCaps);
        sightColumn.AddChild(new ColorRect { Color = new Color(Ui.Gold, 0.42f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore });
        sights = Column(sightColumn, 3);

        // Center-top: Sleek horizontal dispatch strips for news & storm warnings
        var top = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", 6);
        AddChild(top);
        top.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 20);
        top.GrowHorizontal = GrowDirection.Both;
        Boxed(top, out var newsColumn, style: PaperStyle.Dispatch, padding: 6);
        news = newsColumn.Text(size: 24);
        Wrap(news, CentreWidth);
        news.HorizontalAlignment = HorizontalAlignment.Center;
        Boxed(top, out var warningColumn, style: PaperStyle.Dispatch, padding: 6);
        warning = warningColumn.Text(size: 22, colour: Ui.Red);
        Wrap(warning, CentreWidth);
        warning.HorizontalAlignment = HorizontalAlignment.Center;
    }

    internal bool Covers(Rect2 box)
    {
        if (!Visible) return false;
        for (var i = 0; i < GetChildCount(); i++)
            if (GetChild(i) is Control { Visible: true } panel && panel.GetGlobalRect().Intersects(box)) return true;
        return false;
    }

    private static void Wrap(Label text, float width)
    {
        text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        text.CustomMinimumSize = new Vector2(width, 0);
    }

    private static HBoxContainer HeaderBand(Node parent)
    {
        var band = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        band.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color("e5d3ae", 0.44f),
            BorderColor = new Color(Ui.Ink, 0.28f),
            BorderWidthBottom = 1,
            ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 2, ContentMarginBottom = 3,
        });
        parent.AddChild(band);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);
        band.AddChild(row);
        return row;
    }

    private static VBoxContainer Column(Node parent, int gap)
    {
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", gap);
        parent.AddChild(column);
        return column;
    }

    private Button KeypadButton(Node parent, string text, Action pressed, bool holdable = false, bool needsTarget = false)
    {
        // A release after a boarding, a lost target or a change of mode is not a fresh order.
        var target = stage.Target;
        var encounter = World.Engagement;
        var btn = parent.Button(text, () =>
        {
            if (stage.Sheets.TakesInput || encounter != World.Engagement || !keypadPanel.IsVisibleInTree()) return;
            if (needsTarget && target != stage.Target) return;
            pressed();
        }, TightHighScale ? 13 : 15);
        btn.ButtonDown += () => (target, encounter) = (stage.Target, World.Engagement);
        btn.FocusMode = FocusModeEnum.None;
        btn.MouseFilter = MouseFilterEnum.Stop;
        if (btn is InkButton ink)
        {
            // InkButton draws centred captions with 10 px padding on each side.
            var caption = Ui.BodySemi.GetStringSize(text, fontSize: ink.GetThemeFontSize("font_size")).X;
            var factor = TightHighScale ? 0.78f : 1f;
            ink.SetCompact(Math.Max((holdable ? 74 : 60) * Ui.Scale * factor, caption + 20));
        }
        return btn;
    }

    /// <summary>A laid-paper slip or dispatch banner in a column with others.</summary>
    private static PaperPanel Boxed(Node parent, out VBoxContainer column, SizeFlags side = SizeFlags.ShrinkCenter, PaperStyle style = PaperStyle.Slip, int padding = 8)
    {
        var panel = new PaperPanel(style, padding) { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = side };
        parent.AddChild(panel);
        column = Column(panel, 4);
        return panel;
    }

    /// <summary>A line in the middle of the screen. A weightier one is not pushed aside by a lighter one.</summary>
    public void Tell(string text, float weight)
    {
        if (newsLeft > 0 && weight < newsWeight) return;
        (news.Text, newsLeft, newsWeight) = (text, 1.4f + weight * 0.9f, weight);
    }

    /// <summary>A line of the log, shown for a while at the side with its bespoke VectorCraft emblem.</summary>
    public void Note(LogLine line)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 7);
        row.Glyph(LogIcon(line.Kind), 18f);
        var text = row.Text(Options.Now.Figures && line.Change is { } change ? $"{line.Text} ({change})" : line.Text, 16, Ui.Soft);
        text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        feed.AddChild(row);
        lines.Add(new Told(row));
        while (lines.Count > (Ui.Scale > 1.15f ? 1 : 3)) Drop(lines[0]);
    }

    public static string Mark(LogKind kind) => kind switch { LogKind.Battle => "×", LogKind.Crew => "•", LogKind.Nation => "◆", LogKind.Trade => "◇", LogKind.Port => "■", LogKind.Name => "☠", _ => "·" };

    public static string LogIcon(LogKind kind) => kind switch
    {
        LogKind.Battle => "battle",
        LogKind.Crew => "crew",
        LogKind.Nation => "nation",
        LogKind.Trade => "trade",
        LogKind.Port => "port",
        LogKind.Name => "skull",
        _ => "note",
    };

    private void Drop(Told line)
    {
        line.Row.QueueFree();
        lines.Remove(line);
    }

    public void Show(float delta)
    {
        var company = Career.Company;
        date.Text = $"{Career.Date:d MMMM yyyy}";
        purse.Text = $"Chest {company.Chest:N0}   ·   Yours {company.Fortune:N0}";
        food.Text = Career.HudFoodSummary();
        food.AddThemeColorOverride("font_color", Career.LowFoodWarning ? Ui.Red : Ui.Ink);
        crew.Text = Career.HudCrewSummary(Options.Now.Figures);
        crew.AddThemeColorOverride("font_color", Career.Mood <= Mood.Unhappy ? Ui.Red : Ui.Ink);
        var trend = Career.MoraleTrend;
        moraleIcon.Visible = trend != 0;
        if (moraleIcon.Visible) moraleIcon.Texture = Art.Picture(trend > 0 ? "ui/icons/up.png" : "ui/icons/down.png");
        share.Text = $"Share {Career.EachHas:N0} / {Career.EachExpects:N0} due  ·  Fame {Career.EarnedFame:0.#}";

        myFlag.Texture = Flags.Of(Career.State.Flag);
        ShowOrders();

        ShowSailing();
        ShowGuns();
        ShowKeypad();
        ShowOthers(delta);
        ShowPrompt();
        ShowLesson();
        mine.Show(Career.State.Flagship, Player, Career.BerthLimit);

        newsLeft -= delta;
        news.GetParent().GetParent<Control>().Visible = newsLeft > 0 || stage.Halted;
        if (stage.Halted) news.Text = "Paused";
        var danger = Player.Fate == Fate.Afloat
            ? stage.Danger() ?? Career.NavigatorWarning ?? NavalHud.StormWarningLine(Career.CurrentStormExposure())
            : null;
        warning.Text = danger ?? "";
        warning.GetParent().GetParent<Control>().Visible = danger is not null;

        foreach (var line in lines.ToArray())
        {
            line.Left -= delta;
            line.Row.Modulate = new Color(1, 1, 1, Mathf.Clamp(line.Left, 0, 1));
            if (line.Left <= 0) Drop(line);
        }

        // Keep only as many complete reports as fit between the two instruments.
        var room = helm.Position.Y - purse.GetParent().GetParent<Control>().Size.Y - 80;
        for (var i = lines.Count - 1; i >= 0; --i)
        {
            room -= lines[i].Row.GetCombinedMinimumSize().Y + 5;
            lines[i].Row.Visible = room >= 0;
        }
        feedPanel.Visible = lines.Any(line => line.Row.Visible);
        feedPanel.Position = new Vector2(18, purse.GetParent().GetParent<Control>().Size.Y + 26);
        feedPanel.Size = Vector2.Zero;
    }

    /// <summary>The promise that runs out first, or one that is ready to be paid for.</summary>
    private void ShowOrders()
    {
        var captained = stage.HasBattleCaptains;
        var distress = World.Engagement is null ? stage.DistressInSight : null;
        fleet.Visible = captained || distress is not null;
        if (captained) fleet.Say("[fleet]  Fleet orders", "[papers]  Fleet orders");
        else if (distress is not null)
            fleet.Say($"[fleet]  The {distress.Prize.Name} needs help", $"[papers]  The {distress.Prize.Name} needs help");
        if (captained)
        {
            ordersRow.Visible = true;
            ordersIcon.Visible = false;
            var nearby = Career.State.Prizes.Where(p => p.Ship >= 0 && World.Engagement!.Allies.Any(s => s.Id == p.Ship)).ToArray();
            orders.Text = nearby.Length == 0 ? "No prize in the fight" : string.Join("\n", nearby.Select(p => $"{p.Name} · {Career.PrizeOrder(p)}"));
            return;
        }

        var next = World.Engagement is not null ? null : Career.Orders.OrderBy(m => m.State == Progress.Done ? 0 : 1).ThenBy(Career.Deadline).FirstOrDefault();
        ordersRow.Visible = next is not null;
        ordersIcon.Visible = next is not null;
        if (next is null) return;
        var more = Career.Orders.Count() - 1;
        orders.Text = $"{next.Title}{(next.State == Progress.Taken ? $", {Math.Max(0, Career.Deadline(next) - Career.Day):0} days left" : "")}{(more > 0 ? $" (+{more})" : "")}{(Ui.Scale > 1.15f ? "" : $"\n{Career.Standing(next)}")}";
    }

    /// <summary>What the chosen ship thinks you are, and what she would do about it.</summary>
    private void ShowView(Vessel? vessel, Ship her)
    {
        List<string> lines = [];
        doubt.Visible = false;
        if (vessel is not null)
        {
            var mission = Career.Concerning(vessel);
            if (mission is not null) lines.Add(mission.Kind == Errand.Escort ? "In your care" : "The vessel you were sent for");
            else if (Career.State.Consort?.Vessel == vessel.Id) lines.Add("Sailing under your orders");
            else if (vessel.Hunting) lines.Add("Hunter sent to find you");
            if (World.Engagement is null && Career.State.Consort?.Vessel != vessel.Id && mission is not { Kind: Errand.Escort } && stage.Gap(her) < 450)
            {
                var chance = Career.WouldStrike(her);
                lines.Add($"{chance switch { <= 0 => "She would not strike to you unhurt", < 0.2 => "She might just strike to you unhurt", < 0.5 => "She may well strike to you", _ => "She would probably strike to you" }}{(Options.Now.Figures && chance > 0 ? $" ({chance:P0})" : "")}");
                if ((mission is null || Career.HasPardon(vessel.Nation)) && Career.Licence(vessel) is { } licence) lines.Add(licence);
                if (Career.FalseColours)
                {
                    var fooled = Career.Fooled(vessel);
                    (doubt.Visible, doubt.Value) = (fooled, Career.Suspicion(vessel));
                    lines.Add(fooled ? $"She takes you for {(Career.State.Flag.Nation == Nation.England ? "an" : "a")} {Career.Adjective(Career.State.Flag.Nation)} ship. Doubts:" : "She has seen through your colours");
                }
                if (Career.PreBattleWarning(vessel, her) is { } hailWarning) lines.Add(hailWarning);
            }
        }

        herView.Visible = lines.Count > 0;
        herView.Text = string.Join("\n", lines);
    }

    private void ShowSailing()
    {
        List<(DialMark, double)> marks = [];
        if (World.Weather?.Storm is { } storm && (storm.Position - Player.Position).Length - storm.Radius < Career.LookoutRange) marks.Add((DialMark.Storm, (storm.Position - Player.Position).Bearing));
        if (stage.Course is { } course) marks.Add((DialMark.Course, Towards(course)));
        foreach (var ship in stage.InSight.Where(s => s != stage.Target)) marks.Add((stage.Hunting(ship) ? DialMark.Hunter : DialMark.Ship, (ship.Position - Player.Position).Bearing));
        dial.Marks = marks;
        dial.Show(Player, World.Wind.From, World.WindAt(Player.Position), stage.Yaw, stage.Target is { } t ? (t.Position - Player.Position).Bearing : null);
        sailing.Text = NavalHud.SailingReadout(
            Career,
            stage.Course,
            stage.Course is { } to ? ChartSheet.TravelTime(Career, to) : null,
            Options.Now.Figures,
            Ui.Scale > 1.25f);
    }

    private double Towards(string place)
    {
        var chart = Career.Rules.Chart;
        var at = Player.Position;
        var route = Career.Plot(place);
        var next = route.Way.Skip(1).FirstOrDefault(p => (p - at).Length > 45 && chart.Open(at, p), route.Way[^1]);
        return (next - at).Bearing;
    }

    private void ShowKeypad()
    {
        keypadPanel.Visible = Options.Now.CommandKeypad;
        if (!keypadPanel.Visible) return;
        roundBtn.Disabled = !Player.CanLoad(Shot.Round);
        chainBtn.Disabled = !Player.CanLoad(Shot.Chain);
        grapeBtn.Disabled = !Player.CanLoad(Shot.Grape);
        roundBtn.TooltipText = $"Load round shot ({Controls.KeyName("shot_round")})";
        chainBtn.TooltipText = chainBtn.Disabled ? "Fit chain shot at a shipwright first" : $"Aim for the rigging ({Controls.KeyName("shot_chain")})";
        grapeBtn.TooltipText = grapeBtn.Disabled ? "Fit grape shot at a shipwright first" : $"Aim for the crew ({Controls.KeyName("shot_grape")})";
        chaseBtn.Text = stage.ChaseCamera ? "Orbit" : "Chase";
        chaseBtn.TooltipText = $"Switch camera ({Controls.KeyName("chase_camera")})";
        var canPursue = Career.CanPursueTarget(stage.Target);
        var canFire = Career.CanOpenFireOn(stage.Target);
        pursueBtn.Disabled = !canPursue;
        pursueBtn.TooltipText = World.Engagement is not null ? "Already engaged"
            : stage.Target is null ? "Select a target first"
            : !canPursue ? $"Close within {World.Tuning.Engagement.CommitRange * World.Clearness:0} m to pursue"
            : $"Engage the selected ship without firing ({Controls.KeyName("attack")})";
        fireBtn.Disabled = !canFire;
        fireBtn.TooltipText = Player.Guns == 0 ? "No cannon aboard"
            : Player.Broadside == 0 ? "Still loading"
            : World.Firing(Player) ? "Firing broadside"
            : stage.Target is null && World.Engagement is null ? "Choose a target first"
            : !canFire ? $"Close within {Math.Min(Player.OpeningRange(World.Tuning.Engagement), Player.ShotRange(World.Tuning.Gunnery, Player.Shot)):0} m to open fire"
            : $"Order a broadside ({Controls.KeyName("fire")})";
    }

    private void ShowGuns()
    {
        var fight = World.Engagement;
        guns.Visible = fight is not null || stage.Target is { } near && stage.Gap(near) < Math.Max(260, Player.ShotRange(World.Tuning.Gunnery, Player.Shot));
        if (!guns.Visible) return;
        foreach (var shot in Enum.GetValues<Shot>())
        {
            var idx = (int)shot;
            var active = Player.Shot == shot;
            var fitted = Player.CanLoad(shot);
            shotNames[idx].AddThemeColorOverride("font_color", active ? Ui.Red : fitted ? Ui.Ink : Ui.Faded);
            shotNames[idx].AddThemeFontOverride("font", active ? Ui.BodySemi : Ui.Body);
            shotIcons[idx].Modulate = active ? Colors.White : fitted ? new Color(1f, 1f, 1f, 0.88f) : new Color(0.68f, 0.62f, 0.56f, 0.42f);
            var name = fitted ? $"[shot_{shot.ToString().ToLowerInvariant()}] {shot}" : $"{shot} ×";
            shotNames[idx].Say(name, name);
        }

        var gunnery = NavalHud.GunneryReadout(Career, stage.Target);
        loaded.Text = gunnery.Line;
        if (Options.Now.Figures)
        {
            var factors = Career.FlagshipModifiers;
            loaded.Text += $"\nAim ×{factors.Aiming:0.##} · Reload ×{factors.Reloading:0.##}";
        }
        if (fight is not null)
        {
            if (gunnery.SolutionLine is { } solution) loaded.Text += $"\n{solution}";
            var distance = fight.EscapeDistance(World.Tuning.Engagement, World.Clearness);
            foreach (var enemy in fight.Opponents)
                if (enemy.Battery is { } fort) distance = Math.Max(distance, fort.Range + 45);
            if (fight.Flotsam.MinBy(item => (item.Position - Player.Position).Length) is { } nearest)
            {
                var offset = nearest.Position - Player.Position;
                var task = nearest.Kind == FlotsamKind.Barrel ? $"Barrel · {Flotsam.Gold} pesos"
                    : Career.Berths > 0 ? "Rescue a sailor" : "Sailor · no room aboard";
                loaded.Text += $"\n{task} · {offset.Length:0} m {CareerStage.Compass(offset.Bearing)}";
            }
            else if (fight.ApartFor > 0)
                loaded.Text += $"\nBreaking away · {Math.Ceiling(World.Tuning.Engagement.EscapeSeconds - fight.ApartFor)} s";
            else
                loaded.Text += $"\nBreak away beyond {distance:0} m · hold fire";
        }
        load.Value = Player.Guns == 0 ? 0 : Player.Loaded / Player.Guns;
        load.FillColor = Player.Ready ? Ui.Green : Ui.Red;
    }

    private void ShowOthers(float delta)
    {
        herPanel.Visible = stage.Target is not null;
        if (stage.Target is { } her && !TryShowBattery(her))
        {
            var vessel = Career.VesselOf(her);
            var temper = Options.Now.Figures && vessel is not null ? $", {Career.Rules.Temperaments[vessel.Temper].Name.ToLowerInvariant()} captain" : "";
            herFlag.Texture = vessel is null ? Flags.Yours : Flags.Of(vessel.Nation);
            herLead.Text = vessel is null ? "Your prize" : "Another sail";
            var hostile = vessel is not null && Career.State.Standing.TryGetValue(vessel.Nation, out var standing) ? Opinion(standing, Career) : "nobody's friend";
            var cargoCue = vessel is not null ? Career.CargoLoadCue(vessel, her) : null;
            herWhat.Text = vessel is null ? "Your prize" : $"{Career.Adjective(vessel.Nation)} {her.Class.Called}, {(stage.Gap(her) < 350 ? Career.Purpose(vessel) : vessel.Trade.ToString().ToLowerInvariant())}{temper}\n"
                + $"{stage.Gap(her):0}\u00a0m\u00a0off · {hostile}{(cargoCue is not null ? $", {cargoCue}" : "")}";
            if (vessel is not null && stage.Gap(her) < 350 && World.Engagement is null)
                herWhat.Text += $"\n{Career.ContactRouteSummary(vessel)}";
            if (stage.TargetRival is { } rival)
                herWhat.Text = $"{Career.Profile(rival).Name} · {her.Class.Called}\n{stage.Gap(her):0}\u00a0m\u00a0off · {(Controls.Pad ? "Papers › Rivals" : $"{Controls.KeyName("rivals")} for the dossier")}";
            var metrics = NavalHud.OpponentReadout(Career, her, Options.Now.Figures);
            if (metrics.FittingsLine is { } fittingsLine) herWhat.Text += $"\n{fittingsLine}";
            ShowView(vessel, her);
            var identified = vessel is not null && PursuitLead.Sighted(stage, her, vessel) is { } pursuit
                ? $"{Career.NameOf(her)} · {pursuit}" : Career.NameOf(her);
            hers.Show(World.Engagement is null ? identified : $"{identified} · {metrics.LoadedGuns}/{metrics.Guns} loaded", her);
        }

        sinceListed += delta;
        var seen = stage.InSight.Where(s => s != stage.Target && Career.VesselOf(s) is not null)
            .Take(World.Engagement is not null || (Ui.Scale > 1.25f && stage.Target is not null) ? 0 : Ui.Scale > 1.15f ? 3 : 5).ToArray();
        sightPanel.Visible = seen.Length > 0;
        if (sinceListed < 0.4f && listed == seen.Length) return;
        (sinceListed, listed) = (0, seen.Length);
        foreach (var old in sights.GetChildren()) old.QueueFree();
        foreach (var ship in seen)
        {
            var vessel = Career.VesselOf(ship)!;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 7);
            sights.AddChild(row);
            row.Icon(Flags.Of(vessel.Nation), 15);
            var hunting = stage.Hunting(ship);
            var mission = Career.Concerning(vessel) is not null;
            if (hunting) row.Glyph("skull", 13f);
            else if (mission) row.Glyph("star", 13f);
            var bearing = CareerStage.Compass((ship.Position - Player.Position).Bearing);
            var contact = row.Text($"{ship.Class.Name}, {bearing} {stage.Gap(ship):0} m", 16, hunting ? Ui.Red : Ui.Ink);
            Wrap(contact, SideWidth - 46);
        }
    }

    public static string Opinion(double standing, Career career) =>
        standing <= career.Rules.Data.Standing.Hostile ? "wants you hanged" : standing < -10 ? "wary of you" : standing < 15 ? "has no opinion of you" : standing < 45 ? "thinks well of you" : "counts you a friend";

    private void ShowPrompt()
    {
        var text = "";
        if (Career.TreasureCourses.FirstOrDefault(Career.AtTreasure) is { } hunt)
            text = $"[port]  {hunt.Title} · {(hunt.AtSea ? "Search the wreck" : "Go ashore")}";
        else if (Career.NearbySettlement is { } settlement) text = $"[port]  Visit {settlement.Name} · {Career.DescribeSettlement(settlement)}";
        else if (Career.NearbyCove is { } cove) text = $"[port]  Put in at {cove.Name}";
        else if (Career.Bombarding is null && Career.Offing is { } port)
        {
            var place = Career.DescribeHarbour(port, Options.Now.Figures);
            text = Career.ClosedHarbour is not null ? $"[port]  Sneak into {Career.PlaceName(port)} ({place}) or smuggle goods"
                : Career.Refusal(port) is { } why ? $"{why} ({place})"
                : $"[port]  Put into {Career.PlaceName(port)} · {place}";
            if (Career.PursuitHint(stage.Target) is { } nearbyPursuit)
                text += $"   ·   [attack]  {nearbyPursuit}";
        }
        else if (Career.PursuitHint(stage.Target) is { } pursuit) text = $"[attack]  {pursuit}";

        if (text == "" && Player.AtChartEdge) text = Career.ChartEdgeWarning() ?? "Edge of the chart · come about onto charted water";
        if (text == "" && Player.Ashore) text = "Hull against the shore · steer into open water";
        if (text == "" && Player.InShoals && Player.Class.Draught == Draught.Deep)
            text = "Shoals · hull taking damage";
        if (text == "" && Player.InShoals && Player.Class.Draught == Draught.Medium)
            text = "Shoals · reduced speed";
        if (text == "" && World.Engagement is null && Career.Offing is null && Career.ShoreNearby && Career.CanSave && Career.ShoreBeach() is not null)
            text = "[port]  Put ashore · sound the beach";
        if (text == "" && World.Engagement is { } fight && fight.Opponents.FirstOrDefault(ship => ship.Fate == Fate.Struck) is { } struck)
            text = $"The {Career.NameOf(struck)} struck · close to {World.Tuning.Engagement.TakeRange:0} m to secure her";

        var fort = FortHint(stage);
        if (fort != "") text = text == "" ? fort : $"{text}     {fort}";
        if (stage.Halted && text == "") text = "[halt]  Resume sailing";
        if (text == "" && Career.StragglerCue is { } straggler) text = straggler;
        if (text == "" && stage.Course is not null && World.Engagement is null)
            text = stage.Following ? "[passage]  Take the helm" : "[passage]  Follow chart course";
        if (text == "" && World.Engagement is null && Career.LandsmanOpenWaterPrompt(stage.Course) is { } guide)
            text = $"[chart]  Open water · Nearest open harbour: {Career.PlaceName(guide.Harbour)} ({ChartSheet.TravelTime(Career, guide.Harbour)})";
        promptPanel.Visible = text != "";
        prompt.Say(text, text);
    }

    private void ShowLesson()
    {
        var learnt = Options.Now.Learnt;
        if (Mathf.Abs(Controls.Axis("helm_port", "helm_starboard")) > 0.5f && !learnt.Contains("steer") && World.Tick > 240) stage.Learn("steer");
        if (Player.Sail == Sail.Reduced && !learnt.Contains("sail")) stage.Learn("sail");
        var text = !Options.Now.Teaching ? ""
            : Career.Bombarding is not null ? "Round shot breaks the battery. The dashed edge marks its reach. Keep clear of the shoals."
            : World.Engagement is not null ? learnt.Contains("fight") ? "" : "[fire] fires a broadside. Fit chain for sails or grape for crew. Sail over swimmers and gold. Touch hulls to board."
            : !learnt.Contains("steer") ? "[helm_port] and [helm_starboard] steer. The green lobe on the dial shows which headings are fast in this wind"
            : !learnt.Contains("chart") ? "[chart] opens the chart. Choose somewhere to go, and the gold mark on the dial points the way"
            : !learnt.Contains("sail") && World.Tick > 60 * 30 ? "[sail_reduced] takes in sail, for storms and tight corners. [sail_full] sets it again"
            : World.Engagement is null && stage.InSight.Any() && !learnt.Contains("target") ? "[target] picks out a ship and tells you who she is"
            : World.Engagement is null && stage.Target is not null && !learnt.Contains("attack") ? "[attack] goes after her once you are close. Attacking a nation's ships makes an enemy of it"
            : World.Engagement is null && stage.Target is not null && !learnt.Contains("colours") ? "[colours] raises another flag. A false one lets you get close, and a black one frightens weak crews into giving up"
            : Career.Offing is not null && !learnt.Contains("port") ? "Between the buoys, [port] puts into port" : "";
        if (World.Engagement is not null && Player.Tally.Broadsides > 2 && !learnt.Contains("fight")) stage.Learn("fight");
        lessonPanel.Visible = text != "" && !promptPanel.Visible;
        lesson.Say(text, text);
    }
}
