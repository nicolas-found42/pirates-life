using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>What the captain can see at a glance while sailing and fighting.</summary>
public partial class CareerHud(CareerStage stage) : Control
{
    private const float LineSeconds = 11;
    // The smallest canvas is 1440 × 900, including at the largest type size.
    private const float CentreWidth = 480;
    private static float SideWidth => Math.Min(372, 312 * Ui.Scale);

    private sealed class Told(Control row)
    {
        public Control Row { get; } = row;
        public float Left { get; set; } = LineSeconds;
    }

    private readonly WindDial dial = new();
    private readonly ConditionPanel mine = new(), hers = new();
    private readonly List<Told> lines = [];
    private readonly HintLabel[] shotNames = new HintLabel[3];
    private readonly ProgressBar load = new() { MaxValue = 1, Step = 0, ShowPercentage = false, CustomMinimumSize = new Vector2(420, 12) };
    private Label date = null!, purse = null!, food = null!, crew = null!, share = null!, orders = null!, herView = null!, herLead = null!, sailing = null!, loaded = null!, news = null!, herWhat = null!, warning = null!;
    private HintLabel prompt = null!, lesson = null!, fleet = null!;
    private Control guns = null!, sightPanel = null!, herPanel = null!, lessonPanel = null!, promptPanel = null!, feedPanel = null!, keypadPanel = null!;
    private Button helmPortBtn = null!, helmStarboardBtn = null!, roundBtn = null!, chainBtn = null!, grapeBtn = null!, chaseBtn = null!;
    private VBoxContainer sights = null!, feed = null!;

    /// <summary>Continuous helm input while holding the on-screen command keypad buttons (UI-02).</summary>
    public float KeypadHelm => (helmStarboardBtn?.ButtonPressed == true ? 1f : 0f) - (helmPortBtn?.ButtonPressed == true ? 1f : 0f);
    private TextureRect herFlag = null!, myFlag = null!;
    private readonly ProgressBar doubt = new() { MaxValue = 1, Step = 0, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 10) };
    private float newsLeft, newsWeight, sinceListed = 1;
    private int listed = -1;

    private Career Career => stage.Career;
    private World World => stage.Career.World;
    private Ship Player => stage.Career.Player;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        var voyage = Column(this.Panel(LayoutPreset.TopLeft), 2);
        var dated = new HBoxContainer();
        dated.AddThemeConstantOverride("separation", 10);
        voyage.AddChild(dated);
        myFlag = dated.Icon(Flags.Yours, 22);
        date = dated.Text(size: 26);
        purse = voyage.Text(size: 18);
        food = voyage.Text(size: 18);
        crew = voyage.Text(size: 18);
        share = voyage.Text(size: 18);

        orders = voyage.Text(size: 18);
        fleet = voyage.Hint("", "", 17, Ui.Green);
        foreach (var label in new Label[] { purse, food, crew, share, orders, fleet }) Wrap(label, SideWidth);

        feedPanel = this.Panel(LayoutPreset.TopLeft);
        feed = Column(feedPanel, 4);
        feed.CustomMinimumSize = new Vector2(SideWidth, 0);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        var helm = this.Panel(LayoutPreset.BottomLeft);
        helm.AddChild(row);
        row.AddChild(dial);
        sailing = row.Text(size: 18);
        dial.CustomMinimumSize = new Vector2(192, 192);
        Wrap(sailing, Math.Min(182, 150 * Ui.Scale));

        var middle = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        middle.AddThemeConstantOverride("separation", 8);
        AddChild(middle);
        middle.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize, 20);
        (middle.GrowHorizontal, middle.GrowVertical) = (GrowDirection.Both, GrowDirection.Begin);
        lessonPanel = Boxed(middle, out var lessonColumn);
        lesson = lessonColumn.Hint("", "", 20, Ui.Ink);
        Wrap(lesson, CentreWidth);
        promptPanel = Boxed(middle, out var promptColumn);
        prompt = promptColumn.Hint("", "", 21, Ui.Red);
        Wrap(prompt, CentreWidth);
        prompt.HorizontalAlignment = HorizontalAlignment.Center;
        guns = Boxed(middle, out var gunColumn);
        var kinds = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        kinds.AddThemeConstantOverride("separation", 16);
        gunColumn.AddChild(kinds);
        foreach (var shot in Enum.GetValues<Shot>())
        {
            var item = kinds.Hint("", "", 18);
            shotNames[(int)shot] = item;
            item.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            item.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            item.HorizontalAlignment = HorizontalAlignment.Center;
        }

        loaded = gunColumn.Text(size: 17);
        Wrap(loaded, CentreWidth);
        Ui.StyleBar(load, Ui.Red, 11);
        gunColumn.AddChild(load);

        keypadPanel = Boxed(middle, out var keypadColumn);
        keypadPanel.MouseFilter = MouseFilterEnum.Stop;
        var row1 = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row1.AddThemeConstantOverride("separation", 6);
        keypadColumn.AddChild(row1);
        helmPortBtn = KeypadButton(row1, "◄ Port", () => { }, holdable: true);
        KeypadButton(row1, "▲ Full", () => stage.KeypadSetSail(Sail.Full));
        KeypadButton(row1, "▼ Reef", () => stage.KeypadSetSail(Sail.Reduced));
        helmStarboardBtn = KeypadButton(row1, "Stbd ►", () => { }, holdable: true);
        KeypadButton(row1, "Fire", () => stage.KeypadFire());

        var row2 = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row2.AddThemeConstantOverride("separation", 6);
        keypadColumn.AddChild(row2);
        roundBtn = KeypadButton(row2, "Round", () => stage.KeypadLoadShot(Shot.Round));
        chainBtn = KeypadButton(row2, "Chain", () => stage.KeypadLoadShot(Shot.Chain));
        grapeBtn = KeypadButton(row2, "Grape", () => stage.KeypadLoadShot(Shot.Grape));
        chaseBtn = KeypadButton(row2, "Chase", () => stage.ToggleChaseCamera());
        KeypadButton(row2, "Port", () => stage.KeypadPort());
        KeypadButton(row2, "Chart", () => stage.KeypadChart());
        KeypadButton(row2, "Quests", () => stage.KeypadQuests());
        keypadPanel.Visible = Options.Now.CommandKeypad;

        this.Panel(LayoutPreset.BottomRight).AddChild(mine);

        var right = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        right.AddThemeConstantOverride("separation", 10);
        AddChild(right);
        right.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight, LayoutPresetMode.Minsize, 20);
        right.GrowHorizontal = GrowDirection.Begin;
        herPanel = Boxed(right, out var herColumn, SizeFlags.ShrinkEnd);
        herColumn.AddThemeConstantOverride("separation", 4);
        var title = new HBoxContainer();
        title.AddThemeConstantOverride("separation", 8);
        herColumn.AddChild(title);
        herFlag = title.Icon(Flags.White, 22);
        herLead = title.Text("Another sail", 14, Ui.Red);
        herLead.AddThemeFontOverride("font", Ui.SmallCaps);
        herWhat = herColumn.Text(size: 18);
        Wrap(herWhat, SideWidth);
        herView = herColumn.Text(size: 18, colour: Ui.Soft);
        Wrap(herView, SideWidth);
        Ui.StyleBar(doubt, Ui.Red, 10);
        herColumn.AddChild(doubt);
        herColumn.AddChild(hers);
        sightPanel = Boxed(right, out var sightColumn, SizeFlags.ShrinkEnd);
        var sightTitle = sightColumn.Text("In sight", 16, Ui.Red);
        sightTitle.AddThemeFontOverride("font", Ui.SmallCaps);
        sights = Column(sightColumn, 2);

        var top = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(top);
        top.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 28);
        top.GrowHorizontal = GrowDirection.Both;
        Boxed(top, out var newsColumn);
        news = newsColumn.Text(size: 27);
        Wrap(news, CentreWidth);
        news.HorizontalAlignment = HorizontalAlignment.Center;
        Boxed(top, out var warningColumn);
        warning = warningColumn.Text(size: 25, colour: Ui.Red);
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

    private static VBoxContainer Column(Node parent, int gap)
    {
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", gap);
        parent.AddChild(column);
        return column;
    }

    private static Button KeypadButton(Node parent, string text, Action pressed, bool holdable = false)
    {
        var btn = parent.Button(text, pressed, 15);
        btn.FocusMode = FocusModeEnum.None;
        btn.MouseFilter = MouseFilterEnum.Stop;
        if (btn is InkButton ink) ink.SetCompact((holdable ? 76 : 66) * Ui.Scale);
        return btn;
    }

    /// <summary>A sheet of paper that sits in a column with others.</summary>
    private static PanelContainer Boxed(Node parent, out VBoxContainer column, SizeFlags side = SizeFlags.ShrinkCenter)
    {
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = side };
        panel.AddThemeStyleboxOverride("panel", Ui.Card(9));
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

    /// <summary>A line of the log, shown for a while at the side.</summary>
    public void Note(LogLine line)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.Text(Mark(line.Kind), 17, Ui.Red).CustomMinimumSize = new Vector2(20, 0) * Ui.Scale;
        var text = row.Text(Options.Now.Figures && line.Change is { } change ? $"{line.Text} ({change})" : line.Text, 17, Ui.Soft);
        text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        feed.AddChild(row);
        lines.Add(new Told(row));
        // The journal keeps the whole exchange, even when a broadside makes several entries at once.
        while (lines.Count > (Ui.Scale > 1.15f ? 1 : 3)) Drop(lines[0]);
    }

    public static string Mark(LogKind kind) => kind switch { LogKind.Battle => "×", LogKind.Crew => "•", LogKind.Nation => "◆", LogKind.Trade => "◇", LogKind.Port => "■", LogKind.Name => "☠", _ => "·" };

    private void Drop(Told line)
    {
        line.Row.QueueFree();
        lines.Remove(line);
    }

    public void Show(float delta)
    {
        var company = Career.Company;
        date.Text = $"{Career.Date:d MMMM yyyy}";
        purse.Text = $"Chest {company.Chest:N0}   Yours {company.Fortune:N0}";
        var months = Career.MonthsOfFood;
        food.Text = $"Food for {(months < 1 ? $"{months * 30.4:0} days" : $"{months:0.#} months")}{(months < 1.5 ? "  ! low" : "")}";
        food.AddThemeColorOverride("font_color", months < 1.5 ? Ui.Red : Ui.Ink);
        var heading = Career.MoraleTarget - company.Morale;
        crew.Text = $"{Career.Men:0} men, {Career.Mood.ToString().ToLowerInvariant()}{(heading > 4 ? " ▲" : heading < -4 ? " ▼" : "")}{(Options.Now.Figures ? $" ({company.Morale:0} → {Career.MoraleTarget:0})" : "")}";
        if (Career.ReserveCrew > 0) crew.Text += $"\n{Player.FightingCrew:0} on deck, {Career.ReserveCrew:0} in reserve";
        crew.AddThemeColorOverride("font_color", Career.Mood <= Mood.Unhappy ? Ui.Red : Ui.Ink);
        share.Text = $"Share {Career.EachHas:N0}   Expected {Career.EachExpects:N0}";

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
        var danger = Player.Fate == Fate.Afloat ? stage.Danger() ?? Career.NavigatorWarning : null;
        warning.Text = danger ?? "";
        warning.GetParent().GetParent<Control>().Visible = danger is not null;

        foreach (var line in lines.ToArray())
        {
            line.Left -= delta;
            line.Row.Modulate = new Color(1, 1, 1, Mathf.Clamp(line.Left, 0, 1));
            if (line.Left <= 0) Drop(line);
        }

        feedPanel.Visible = lines.Count > 0;
        feedPanel.Position = new Vector2(20, purse.GetParent().GetParent<Control>().Size.Y + 34);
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
            orders.Visible = true;
            var nearby = Career.State.Prizes.Where(p => p.Ship >= 0 && World.Engagement!.Allies.Any(s => s.Id == p.Ship)).ToArray();
            orders.Text = nearby.Length == 0 ? "No prize in the fight" : string.Join("\n", nearby.Select(p => $"{p.Name} · {Career.PrizeOrder(p)}"));
            return;
        }

        var next = World.Engagement is not null ? null : Career.Orders.OrderBy(m => m.State == Progress.Done ? 0 : 1).ThenBy(Career.Deadline).FirstOrDefault();
        orders.Visible = next is not null;
        if (next is null) return;
        var more = Career.Orders.Count() - 1;
        orders.Text = $"★ {next.Title}{(next.State == Progress.Taken ? $", {Math.Max(0, Career.Deadline(next) - Career.Day):0} days left" : "")}{(more > 0 ? $" (+{more})" : "")}{(Ui.Scale > 1.15f ? "" : $"\n{Career.Standing(next)}")}";
    }

    /// <summary>What the chosen ship thinks you are, and what she would do about it.</summary>
    private void ShowView(Vessel? vessel, Ship her)
    {
        List<string> lines = [];
        doubt.Visible = false;
        if (vessel is not null)
        {
            var mission = Career.Concerning(vessel);
            if (mission is not null) lines.Add(mission.Kind == Errand.Escort ? "★ She is in your care" : "★ The one you were sent for");
            else if (Career.State.Consort?.Vessel == vessel.Id) lines.Add("She is at your orders");
            else if (vessel.Hunting) lines.Add("▲ She was sent to find you");
            if (World.Engagement is null && Career.State.Consort?.Vessel != vessel.Id && mission is not { Kind: Errand.Escort } && stage.Gap(her) < 450)
            {
                var chance = Career.WouldStrike(her);
                lines.Add($"{chance switch { <= 0 => "She would not strike to you unhurt", < 0.2 => "She might just strike to you unhurt", < 0.5 => "She may well strike to you", _ => "She would probably strike to you" }}{(Options.Now.Figures && chance > 0 ? $" ({chance:P0})" : "")}");
                if ((mission is null || Career.HasPardon(vessel.Nation)) && Career.Licence(vessel) is { } licence) lines.Add(licence);
                // Last, so that the bar comes right below it.
                if (Career.FalseColours)
                {
                    var fooled = Career.Fooled(vessel);
                    (doubt.Visible, doubt.Value) = (fooled, Career.Suspicion(vessel));
                    lines.Add(fooled ? $"She takes you for {(Career.State.Flag.Nation == Nation.England ? "an" : "a")} {Career.Adjective(Career.State.Flag.Nation)} ship. Doubts:" : "She has seen through your colours");
                }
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
        var wind = World.WindAt(Player.Position);
        var flow = Passage.Current(Career.Rules.Chart, Player.Position);
        sailing.Text = $"{(Player.ChangingSail ? "Changing sail" : Player.Sail == Sail.Full ? "Full sail" : "Reduced sail")}\n"
            + $"{(Player.InIrons ? "In irons! Bear away" : (Player.Speed / Player.Class.Speed) switch { < 0.25 => "Barely moving", < 0.55 => "Slow", < 0.85 => "Good speed", _ => "Flying" })}\n"
            + $"{(wind < 0.7 ? "Light airs" : wind < 1.2 ? "Fair breeze" : wind < 1.6 ? "Strong wind" : "Gale")} from the {CareerStage.Compass(World.Wind.From)}"
            + (World.Weather?.FairSquall is { } cloud && cloud.Power * cloud.DepthAt(Player.Position) > 0.02 ? "\nWhite squall · extra speed" : "")
            + (flow.Length > .4 ? $"\nCurrent {CareerStage.Compass(flow.Bearing)} {flow.Length:0.#} m/s" : "")
            + (stage.Course is { } to ? $"\nTo {Career.PlaceName(to)}:\n{ChartSheet.TravelTime(Career, to)}" : "")
            + (Options.Now.Figures ? $"\n{Player.Speed:0.0} of {Player.Class.Speed:0.0} m/s\nWind ×{wind:0.0#}" : "");
    }

    /// <summary>Which way to steer for a place: along the route, and not straight through an island.</summary>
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
        chaseBtn.Text = stage.ChaseCamera ? "Orbit" : "Chase";
    }

    private void ShowGuns()
    {
        var fight = World.Engagement;
        guns.Visible = fight is not null || stage.Target is { } near && stage.Gap(near) < Math.Max(260, Player.ShotRange(World.Tuning.Gunnery, Player.Shot));
        if (!guns.Visible) return;
        foreach (var shot in Enum.GetValues<Shot>())
        {
            shotNames[(int)shot].AddThemeColorOverride("font_color", Player.Shot == shot ? Ui.Red : Ui.Faded);
            var name = $"{(Player.Shot == shot ? "▶ " : "")}[shot_{shot.ToString().ToLowerInvariant()}] {shot}";
            if (!Player.CanLoad(shot)) name = $"{shot} · unfitted";
            shotNames[(int)shot].Say(name, name);
        }

        var reach = Player.ShotRange(World.Tuning.Gunnery, Player.Shot);
        var gap = stage.Target is { } her ? stage.Gap(her) : 0;
        loaded.Text = World.Firing(Player) ? "Firing broadside…" : $"{(int)Player.Loaded} of {Player.Guns} loaded" + (Player.ChangingSail && !Player.Ready ? ", waiting for the sails"
            : gap > reach ? $".  {gap:0} m off, range {reach:0} m" : Player.Ready ? ".  Ready" : "");
        if (fight is not null)
        {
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
            else if (gap > reach)
                loaded.Text += $"\nBreak away beyond {distance:0} m · hold fire";
        }
        load.Value = Player.Guns == 0 ? 0 : Player.Loaded / Player.Guns;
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
            herWhat.Text = vessel is null ? "Your prize" : $"{Career.Adjective(vessel.Nation)} {her.Class.Called}, {(stage.Gap(her) < 350 ? Career.Purpose(vessel) : vessel.Trade.ToString().ToLowerInvariant())}{temper}\n"
                + $"{Career.Of(vessel.Nation)}: {hostile}.  {stage.Gap(her):0} m off{(vessel.Laden > her.Class.Hold * 0.5 && vessel.Trade == Trade.Merchant ? ", low in the water" : "")}";
            if (vessel is not null && stage.Gap(her) < 350 && World.Engagement is null)
                herWhat.Text += $"\n{Career.PlaceName(vessel.From)} → {Career.PlaceName(vessel.To)}";
            if (stage.TargetRival is { } rival)
                herWhat.Text = $"{Career.Profile(rival).Name} · {her.Class.Called}\n{stage.Gap(her):0} m off · {(Controls.Pad ? "Papers › Rivals" : "N for the dossier")}";
            ShowView(vessel, her);
            var identified = vessel is not null && PursuitLead.Sighted(stage, her, vessel) is { } pursuit
                ? $"{Career.NameOf(her)} · {pursuit}" : Career.NameOf(her);
            hers.Show(World.Engagement is null ? identified : $"{identified} · {(int)her.Loaded}/{her.Guns} loaded", her);
        }

        sinceListed += delta;
        var seen = stage.InSight.Where(s => s != stage.Target && Career.VesselOf(s) is not null)
            .Take(World.Engagement is not null ? 0 : Ui.Scale > 1.15f ? 3 : 5).ToArray();
        sightPanel.Visible = seen.Length > 0;
        if (sinceListed < 0.4f && listed == seen.Length) return;
        (sinceListed, listed) = (0, seen.Length);
        foreach (var old in sights.GetChildren()) old.QueueFree();
        foreach (var ship in seen)
        {
            var vessel = Career.VesselOf(ship)!;
            var row = new HBoxContainer();
            sights.AddChild(row);
            row.Icon(Flags.Of(vessel.Nation), 16);
            var hunting = stage.Hunting(ship);
            var bearing = CareerStage.Compass((ship.Position - Player.Position).Bearing);
            var contact = row.Text($"{(hunting ? "▲ " : Career.Concerning(vessel) is not null ? "★ " : "")}{ship.Class.Name}, {bearing} {stage.Gap(ship):0} m", 16, hunting ? Ui.Red : Ui.Ink);
            Wrap(contact, SideWidth - 42);
        }
    }

    public static string Opinion(double standing, Career career) =>
        standing <= career.Rules.Data.Standing.Hostile ? "wants you hanged" : standing < -10 ? "wary of you" : standing < 15 ? "has no opinion of you" : standing < 45 ? "thinks well of you" : "counts you a friend";

    private void ShowPrompt()
    {
        var text = "";
        if (Career.TreasureCourses.FirstOrDefault(Career.AtTreasure) is { } hunt)
            text = $"[port]  {hunt.Title} · {(hunt.AtSea ? "Search the wreck" : "Go ashore")}";
        else if (Career.NearbySettlement is { } settlement) text = $"[port]  Visit {settlement.Name} ({settlement.Leader})";
        else if (Career.NearbyCove is { } cove) text = $"[port]  Put in at {cove.Name}";
        else if (Career.Bombarding is null && Career.Offing is { } port)
            text = Career.ClosedHarbour is not null ? $"[port]  Sneak into {Career.PlaceName(port)} or smuggle goods" : Career.Refusal(port) is { } why ? why : $"[port]  Put into {Career.PlaceName(port)}";
        else if (World.Engagement is null && stage.Target is { } her && Career.VesselOf(her) is { } vessel)
        {
            var reach = World.Tuning.Engagement.CommitRange * World.Clearness;
            text = stage.Gap(her) < reach ? $"[attack]  {(Career.Concerning(vessel) is { Kind: Errand.Escort } ? "Turn on" : "Go after")} the {vessel.Name}" : "";
        }

        var fort = FortHint(stage);
        if (fort != "") text = text == "" ? fort : $"{text}     {fort}";
        if (stage.Halted && text == "") text = "[halt]  Resume sailing";
        if (text == "" && stage.Course is not null && World.Engagement is null)
            text = stage.Following ? "[passage]  Take the helm" : "[passage]  Follow chart course";
        promptPanel.Visible = text != "";
        prompt.Say(text, text);
    }

    /// <summary>One idea at a time on the first voyage, each gone for good once it has been used.</summary>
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
