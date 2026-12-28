using Godot;
using OnTheAccount.Sim;
using Side = OnTheAccount.Sim.Side;

namespace OnTheAccount.Game;

/// <summary>
/// Prototype for issue #7: is sloop against merchantman still interesting the tenth time? Every fight is
/// written to duels.csv in Godot's user folder, with the player's verdict on it.
/// </summary>
public partial class ShipDuel : SeaStage
{
    public const string Keys = "A / D  steer      W / S  full or reduced sail\nSpace  fire the side facing her\n1 2 3  choose the next load\nQ / E  turn camera      R / F  zoom      Esc  menu";
    public const string Pad = "Left stick  steer      D-pad up / down  full or reduced sail\n{R1} or {R2}  fire the side facing her\n{X}  choose the next load\nRight stick  turn camera and zoom      {Menu}  menu";

    private sealed record Fought(string Captain, DuelReport Report, string Verdict);

    private static readonly List<Fought> History = [];
    private static ulong seed = (ulong)Time.GetUnixTimeFromSystem();

    /// <summary>Null means a captain picked at random, whose temper you find out afterwards.</summary>
    private static string? chosen;

    private readonly Dictionary<string, Temperament> temperaments = GameData.Load<Dictionary<string, Temperament>>("temperaments.json");
    private readonly WindDial dial = new();
    private readonly ConditionPanel mine = new(), hers = new();
    private readonly Smoke smoke = new();
    private readonly GunArcs arcs = new();
    private readonly Dictionary<Ball, MeshInstance3D> flying = [];
    private readonly SphereMesh shotMesh = new() { Radius = 1, Height = 2, RadialSegments = 6, Rings = 3 };
    private readonly StandardMaterial3D shotPaint = Shapes.Paint("1f1d1b");
    private readonly Label[] shotNames = new Label[3], sideNames = new Label[2];
    private readonly ProgressBar[] loads = new ProgressBar[2];
    private Label state = null!, news = null!, report = null!, past = null!;
    private PanelContainer reportPanel = null!;
    private Label verdictAsk = null!;
    private Button usual = null!, onward = null!;
    private Duel duel = null!;
    private float newsLeft, newsWeight, over;
    private bool closed;

    /// <summary>Whether the player knew this captain's temper from the start.</summary>
    private bool known;

    public override void _Ready()
    {
        base._Ready();
        AddChild(smoke);
        AddChild(arcs);
        BuildHud();
        if (Playtest.Running) chosen = null;
        if (DevCapture.Argument("captain") is { } wanted) chosen = wanted;
        if (DevCapture.Argument("seed") is { } fixedSeed) seed = ulong.Parse(fixedSeed);
        Rig.Tilt = 46;
        Begin();
    }

    private void Begin()
    {
        foreach (var ball in flying.Values) ball.QueueFree();
        flying.Clear();
        var names = temperaments.Keys.Order().ToArray();
        var captain = chosen ?? names[new SimRandom(seed).NextULong() % (ulong)names.Length];
        duel = new Duel(Data, Classes["sloop"], Classes["merchantman"], temperaments[captain], seed++);
        Open(duel.World, ("sloop", "a8552f"), ("merchantman", "6d4a7a"));
        (over, closed, newsLeft, known) = (0, false, 0, chosen is not null);
        reportPanel.Visible = false;
        Rig.Framing = CameraRig.ToSeeBoth((float)(duel.Hers.Position - duel.Mine.Position).Length);
        Rig.Yaw = (float)(duel.Hers.Position - duel.Mine.Position).Bearing;
        Rig.Snap();
        Tell(!known ? (Playtest.Running ? $"Fight {Playtest.Counted("fights") + 1}. Who commands her?" : "A merchantman. Who commands her?") : $"A merchantman under a {duel.Temperament.Name.ToLowerInvariant()} captain", 1);
    }

    protected override void Advance(Command[] commands) => duel.Step(commands);

    protected override void ReadInput(float delta)
    {
        if (reportPanel.Visible)
        {
            if (Playtest.Running) return; // the buttons do it all
            if (Input.IsActionJustPressed("shot_round")) Close("dull");
            else if (Input.IsActionJustPressed("shot_chain")) Close("fine");
            else if (Input.IsActionJustPressed("shot_grape")) Close("fun");
            if (Input.IsActionJustPressed("next_ship"))
            {
                NextCaptain();
                Tell($"Next captain: {(chosen is null ? "unknown" : temperaments[chosen].Name.ToLowerInvariant())}", 3);
            }

            return;
        }

        base.ReadInput(delta);
        foreach (var shot in Enum.GetValues<Shot>())
            if (Input.IsActionJustPressed($"shot_{shot.ToString().ToLowerInvariant()}")) Send(new Command.LoadShot(0, shot));
        if (Input.IsActionJustPressed("shot_next")) Send(new Command.LoadShot(0, (Shot)(((int)Player.NextShot + 1) % 3)));
        if (Input.IsActionJustPressed("fire") && duel.Report is null) Fire();
        if (Playtest.Running) return; // ten fights, each to its end, against whoever turns up
        if (Input.IsActionJustPressed("again")) Begin();
        if (!Input.IsActionJustPressed("next_ship")) return;
        NextCaptain();
        Begin();
    }

    private void Fire()
    {
        var bears = Enum.GetValues<Side>().Where(s => World.Bears(Player, duel.Hers, s)).ToArray();
        if (bears.Length == 0) Tell("Turn your side to her", 1);
        else if (!Player.Battery(bears[0]).Ready) Tell("Still loading", 1);
        else
        {
            var gap = (duel.Hers.Position - Player.Position).Length;
            if (gap > Data.Gunnery.Shots[Player.Battery(bears[0]).Loaded].Range * 1.05) Tell($"Too far for {Player.Battery(bears[0]).Loaded.ToString().ToLowerInvariant()} shot", 1);
            else Send(new Command.Fire());
        }
    }

    private static void NextCaptain() => chosen = chosen switch { null => "proud", "proud" => "cautious", _ => null };

    protected override void OnEvent(WorldEvent happened)
    {
        switch (happened)
        {
            case WorldEvent.BroadsideFired fired:
                var view = ViewOf(fired.By);
                var out_ = Vec2.FromBearing(fired.By.Heading + (fired.Side == Side.Port ? -90 : 90)).ToScene();
                var along = Vec2.FromBearing(fired.By.Heading).ToScene();
                for (var i = -1; i <= 1; i++) smoke.Burst(view.Position + Vector3.Up * 4 + out_ * 6 + along * i * 7, out_, 3);
                break;
            case WorldEvent.BallHit hit:
                smoke.Burst(hit.Ball.Position.ToScene(5), -hit.Ball.Velocity.ToScene().Normalized(), 2, hit.Raking ? "e08a3c" : "8a6140", 0.55f);
                if (hit.Raking) Tell(hit.Ball.By == Player ? "Raking hit!" : "She rakes you!", 1);
                break;
            case WorldEvent.BallSplashed splash:
                smoke.Burst(splash.Ball.Position.ToScene(1), Vector3.Up * 0.8f, 1, "eaf7f5", 0.6f);
                break;
            case WorldEvent.GoalChanged change when change.Goal != Goal.Surrender:
                Tell(change.Goal == Goal.Flee ? "Her captain turns to run" : "She turns to fight", 2);
                break;
            case WorldEvent.ShipStruck struck: Tell(struck.Ship == Player ? "Your crew gives up the fight" : "She strikes her colours!", 3); break;
            case WorldEvent.ShipSunk sunk: Tell(sunk.Ship == Player ? "Your ship is going down" : "She is going down", 3); break;
        }
    }

    protected override Vector3 Focus(float delta)
    {
        var gap = ViewOf(duel.Hers).Position - ViewOf(Player).Position;
        Rig.Framing = CameraRig.ToSeeBoth(gap.Length());
        return ViewOf(Player).Position + gap.LimitLength(340) * 0.36f;
    }

    /// <summary>A weightier message is not pushed aside by a lighter one while it still shows.</summary>
    private void Tell(string message, float weight)
    {
        if (newsLeft > 0 && weight < newsWeight) return;
        (news.Text, newsLeft, newsWeight) = (message, 1.2f + weight * 0.8f, weight);
    }

    protected override void ShowHud(float delta)
    {
        smoke.Drift(Vec2.FromBearing(World.Wind.From + 180, 6 * World.Wind.Strength).ToScene(), delta);
        ShowShots();
        var gap = duel.Hers.Position - Player.Position;
        arcs.Show(ViewOf(Player), Data.Gunnery, side => World.Bears(Player, duel.Hers, side) && gap.Length < Data.Gunnery.Shots[Player.Battery(side).Loaded].Range);
        dial.Show(Player, World.Wind.From, World.Wind.Strength, Rig.Yaw, gap.Bearing);
        mine.Show("Your sloop", Player);
        hers.Show(!known ? "Merchantman" : $"Merchantman, {duel.Temperament.Name.ToLowerInvariant()} captain", duel.Hers);
        var lasted = (int)(duel.Report?.Seconds ?? duel.Seconds);
        state.Text = $"{lasted / 60}:{lasted % 60:00}\n{gap.Length:0} m\n{(Player.Sail == Sail.Full ? "Full sail" : "Reduced sail")}";

        foreach (var shot in Enum.GetValues<Shot>())
            shotNames[(int)shot].AddThemeColorOverride("font_color", Player.NextShot == shot ? Ui.Red : Ui.Faded);
        foreach (var side in Enum.GetValues<Side>())
        {
            var battery = Player.Battery(side);
            sideNames[(int)side].Text = battery.Ready ? $"{side}: {battery.Loaded.ToString().ToLowerInvariant()} ready" : $"{side}: loading {battery.Loaded.ToString().ToLowerInvariant()}";
            loads[(int)side].Value = battery.Load;
        }

        newsLeft -= delta;
        news.GetParent<Control>().Visible = newsLeft > 0;
        if (duel.Report is null || closed) return;
        over += delta;
        if (over > 2.2f && !reportPanel.Visible) ShowReport(duel.Report);
    }

    private void ShowShots()
    {
        foreach (var gone in flying.Keys.Except(World.Balls).ToArray())
        {
            flying[gone].QueueFree();
            flying.Remove(gone);
        }

        foreach (var ball in World.Balls)
        {
            if (!flying.TryGetValue(ball, out var node))
                flying[ball] = node = this.Add(shotMesh, material: shotPaint);
            var toGo = (ball.At.Position - ball.Position).Length;
            var t = (float)(ball.Flown / Math.Max(1, ball.Flown + toGo));
            node.Position = ball.Position.ToScene(4 + Mathf.Sin(t * Mathf.Pi) * (float)(ball.Flown + toGo) * 0.05f);
            node.Scale = Vector3.One * (ball.Shot == Shot.Grape ? 0.55f : ball.Shot == Shot.Chain ? 1.1f : 0.9f);
        }
    }

    private void ShowReport(DuelReport result)
    {
        var title = result.End switch
        {
            DuelEnd.Captured => $"She's yours. Prize worth {result.Prize}%",
            DuelEnd.SunkHer => $"Sunk. Prize worth {result.Prize}%",
            DuelEnd.SheGotAway => "She got away",
            DuelEnd.BrokeOff => "You broke off",
            DuelEnd.Sunk => "You were sunk",
            _ => "You were taken",
        };
        report.Text = $"{title}\n{(int)result.Seconds / 60}:{(int)result.Seconds % 60:00} against a {duel.Temperament.Name.ToLowerInvariant()} captain\n\n"
            + string.Join("\n", result.Reasons.Select(r => $"•  {r}"));
        past.Text = History.Count == 0 ? "" : "Earlier fights\n" + string.Join("\n", History.Select((f, i) => (f, i)).TakeLast(8)
            .Select(x => $"{x.i + 1}.  {x.f.Report.End switch { DuelEnd.Captured => "Captured", DuelEnd.SunkHer => "Sank her", DuelEnd.SheGotAway => "Got away", DuelEnd.BrokeOff => "Broke off", _ => "Lost" }}, {x.f.Captain.ToLowerInvariant()}, {(int)x.f.Report.Seconds / 60}:{(int)x.f.Report.Seconds % 60:00}, mostly {x.f.Report.MainShot.ToString().ToLowerInvariant()}, prize {x.f.Report.Prize}%{(x.f.Verdict == "" ? "" : $", {x.f.Verdict}")}"));
        if (Playtest.Running)
        {
            // Count it now, so stopping at the report doesn't lose the fight.
            Playtest.Count("fights");
            Playtest.Count(result.End switch { DuelEnd.Captured => "captured", DuelEnd.SunkHer => "sunk", DuelEnd.SheGotAway => "got away", DuelEnd.BrokeOff => "broke off", _ => "lost" });
            Playtest.Save();
            Save(result, "");
            verdictAsk.Text = Playtest.Log!.Progress(Playtest.Now);
        }

        reportPanel.Visible = true;
        (Playtest.Met("fights") ? onward : usual).GrabFocus();
    }

    private void Close(string verdict)
    {
        if (closed || duel.Report is not { } result) return;
        closed = true;
        History.Add(new Fought(duel.Temperament.Name, result, verdict));
        if (!Playtest.Running) Save(result, verdict);
        Begin();
    }

    private void Save(DuelReport result, string verdict) => Playtest.Record("duels",
        ["captain", "captain known", "result", "seconds", "prize percent", "main shot", "my hull", "my broadsides", "my accuracy", "verdict"],
        duel.Temperament.Name, known, result.End, (int)result.Seconds, result.Prize, result.MainShot, Player.Hull, Player.Tally.Broadsides, Player.Tally.Accuracy, verdict);

    private void BuildHud()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        Hud.Panel(Control.LayoutPreset.BottomLeft).AddChild(row);
        row.AddChild(dial);
        state = row.Text();
        state.CustomMinimumSize = new Vector2(110, 0);

        var guns = new VBoxContainer();
        Hud.Panel(Control.LayoutPreset.CenterBottom).AddChild(guns);
        var shots = new HBoxContainer();
        shots.AddThemeConstantOverride("separation", 22);
        guns.AddChild(shots);
        foreach (var (shot, use) in new[] { (Shot.Round, "hull"), (Shot.Chain, "sails"), (Shot.Grape, "crew") })
            shotNames[(int)shot] = shots.Text($"{(int)shot + 1}  {shot} ({use})", 20);
        var sides = new HBoxContainer();
        sides.AddThemeConstantOverride("separation", 22);
        guns.AddChild(sides);
        foreach (var side in Enum.GetValues<Side>())
        {
            var column = new VBoxContainer { CustomMinimumSize = new Vector2(190, 0) };
            sides.AddChild(column);
            sideNames[(int)side] = column.Text(size: 16);
            loads[(int)side] = new ProgressBar { MaxValue = 1, Step = 0, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 12) };
            loads[(int)side].AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(Ui.Ink, 0.18f) });
            loads[(int)side].AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = Ui.Red });
            column.AddChild(loads[(int)side]);
        }

        Hud.Panel(Control.LayoutPreset.BottomRight).AddChild(mine);
        Hud.Panel(Control.LayoutPreset.TopRight).AddChild(hers);
        Hud.Panel(Control.LayoutPreset.TopLeft).Hint(
            Playtest.Running ? Keys : Keys + "\nTab  change captain      Enter  start again",
            Playtest.Running ? Pad : Pad + "\n{Y}  change captain      {A}  start again");
        news = Hud.Panel(Control.LayoutPreset.CenterTop, 72).Text(size: 26);

        reportPanel = Hud.Panel(Control.LayoutPreset.Center);
        reportPanel.MouseFilter = Control.MouseFilterEnum.Stop;
        var page = new VBoxContainer { CustomMinimumSize = new Vector2(680, 0) };
        page.AddThemeConstantOverride("separation", 14);
        reportPanel.AddChild(page);
        report = page.Text(size: 20);
        report.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        verdictAsk = page.Text("How was that fight? Answer to start the next one.", 18, Ui.Red);
        var verdicts = new HBoxContainer();
        page.AddChild(verdicts);
        if (Playtest.Running)
        {
            usual = verdicts.Button("Next fight", () => Close(""));
            onward = verdicts.Button(Playtest.NextName, () => Playtest.Next(GetTree()));
        }
        else
        {
            verdicts.Button("Dull", () => Close("dull"));
            usual = verdicts.Button("Fine", () => Close("fine"));
            verdicts.Button("Fun", () => Close("fun"));
        }

        past = page.Text(size: 16, colour: Ui.Faded);
        reportPanel.Visible = false;
    }
}
