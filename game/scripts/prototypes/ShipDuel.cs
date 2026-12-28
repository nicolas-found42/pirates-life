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
    public const string Keys = "A / D  steer      W / S  full or reduced sail\nSpace  fire the side facing her\nR  round      C  chain      G  grape      (or 1 2 3)\nQ / E  turn camera      Z / X  zoom      Esc  menu";
    public const string Pad = "Left stick  steer      D-pad up / down  full or reduced sail\n{A} or {R2}  fire the side facing her\n{X}  round      {Y}  chain      {B}  grape\nRight stick  turn camera and zoom      {Menu}  menu";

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
    private readonly BoardingData boardings = GameData.Load<BoardingData>("boardings.json");
    private readonly HintLabel[] shotNames = new HintLabel[3];
    private readonly ProgressBar load = new() { MaxValue = 1, Step = 0, ShowPercentage = false, CustomMinimumSize = new Vector2(420, 12) };
    private Label loaded = null!;
    private ScenePanel deck = null!;
    private Label deckTally = null!;
    private PanelContainer deckPanel = null!;
    private Control helpPanel = null!;
    private bool figures;

    /// <summary>Counts down before new buttons can be pressed, so a press meant for the guns doesn't choose something.</summary>
    private float calm;
    private Label state = null!, news = null!, report = null!, past = null!;
    private PanelContainer reportPanel = null!;
    private Label verdictAsk = null!;
    private Button usual = null!, onward = null!;
    private Duel duel = null!;
    private float newsLeft, newsWeight, over;
    private bool closed;

    /// <summary>Whether the player knew this captain's temper from the start.</summary>
    private bool known;
    private string rival = "merchantman";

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
        string[] merchants = ["cautious", "proud"];
        var captain = chosen ?? merchants[new SimRandom(seed).NextULong() % (ulong)merchants.Length];
        rival = captain == "hunter" ? "brigantine" : "merchantman";
        duel = new Duel(Data, Classes["sloop"], Classes[rival], temperaments[captain], boardings.Tuning, seed++);
        Open(duel.World, ("sloop", "a8552f"), (rival, rival == "brigantine" ? "2f3440" : "6d4a7a"));
        (over, closed, newsLeft, known, calm) = (0, false, 0, chosen is not null, 0);
        deckPanel.Visible = false;
        reportPanel.Visible = false;
        Rig.Framing = CameraRig.ToSeeBoth((float)(duel.Hers.Position - duel.Mine.Position).Length);
        Rig.Yaw = (float)(duel.Hers.Position - duel.Mine.Position).Bearing;
        Rig.Snap();
        Tell(!known ? (Playtest.Running ? $"Fight {Playtest.Counted("fights") + 1}. Who commands her?" : "A merchantman. Who commands her?") : $"A {rival} under a {duel.Temperament.Name.ToLowerInvariant()} captain", 1);
    }

    protected override void Advance(Command[] commands) => duel.Step(commands);

    protected override void ReadInput(float delta)
    {
        if (reportPanel.Visible)
        {
            if (Playtest.Running) return; // the buttons do it all
            if (Input.IsActionJustPressed("choice_1")) Close("dull");
            else if (Input.IsActionJustPressed("choice_2")) Close("fine");
            else if (Input.IsActionJustPressed("choice_3")) Close("fun");
            if (Input.IsActionJustPressed("next_captain"))
            {
                NextCaptain();
                Tell($"Next captain: {(chosen is null ? "unknown" : temperaments[chosen].Name.ToLowerInvariant())}", 3);
            }

            return;
        }

        if (duel.Boarding is not null && duel.Report is null)
        {
            Board();
            return;
        }

        base.ReadInput(delta);
        foreach (var shot in Enum.GetValues<Shot>())
            if (Input.IsActionJustPressed($"shot_{shot.ToString().ToLowerInvariant()}")) Send(new Command.LoadShot(0, shot));
        if (Input.IsActionJustPressed("fire") && duel.Report is null) Fire();
        if (Playtest.Running) return; // ten fights, each to its end, against whoever turns up
        if (Input.IsActionJustPressed("again")) Begin();
        if (!Input.IsActionJustPressed("next_captain")) return;
        NextCaptain();
        Begin();
    }

    /// <summary>The guns go off whether or not she is in front of them, as they did in 2004.</summary>
    private void Fire()
    {
        if (Player.Broadside == 0) Tell("Still loading", 1);
        else Send(new Command.Fire());
    }

    /// <summary>Puts changed numbers into the fight that is being fought.</summary>
    private void Retune()
    {
        Send(new Command.SetTuning(Duel.ForBattle(Data)));
        Send(new Command.Refit(0, Classes["sloop"]));
        Send(new Command.Refit(1, Classes[rival]));
    }

    private void Board()
    {
        if (!deckPanel.Visible)
        {
            deckPanel.Visible = true;
            calm = 0.6f;
            ShowDeck();
        }

        if (Input.IsActionJustPressed("figures"))
        {
            figures = !figures;
            ShowDeck();
        }

        for (var i = 0; i < 4; i++)
            if (Input.IsActionJustPressed($"choice_{i + 1}") && duel.Boarding!.Now is { } now && i < now.Choices.Count && now.Choices[i].Closed is null)
            {
                Decide(now.Choices[i].Key);
                break;
            }
    }

    private void Decide(string choice)
    {
        if (calm > 0 || duel.Boarding is null || duel.Report is not null) return;
        duel.Choose(choice);
        if (duel.Report is null) ShowDeck();
        else
        {
            deckPanel.Visible = false;
            Tell(string.Join(" ", duel.Boarding.Result!.Story.TakeLast(1)), 3);
        }
    }

    private void ShowDeck()
    {
        var fight = duel.Boarding!;
        deckTally.Text = $"Your men: {fight.Reserve + fight.Across}      Her men: {fight.TheirMen}";
        if (fight.Now is { } now) deck.Show(now, figures);
    }

    private static void NextCaptain() => chosen = chosen switch { null => "proud", "proud" => "cautious", "cautious" => "hunter", _ => null };

    /// <summary>Raking does nothing extra in 2004, so it is only worth pointing out when the bonus is turned up.</summary>
    private bool Rakes(WorldEvent.BallHit hit) => hit.Raking && World.Tuning.Gunnery.RakeBonus > 1;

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
                smoke.Burst(hit.Ball.Position.ToScene(5), -hit.Ball.Velocity.ToScene().Normalized(), 2, Rakes(hit) ? "e08a3c" : "8a6140", 0.55f);
                if (Rakes(hit)) Tell(hit.Ball.By == Player ? "Raking hit!" : "She rakes you!", 1);
                break;
            case WorldEvent.BallSplashed splash:
                smoke.Burst(splash.Ball.Position.ToScene(1), Vector3.Up * 0.8f, 1, "eaf7f5", 0.6f);
                break;
            case WorldEvent.ShipsTouched when duel.Boarding is not null: Tell("The hulls meet. Boarders away!", 3); break;
            case WorldEvent.GoalChanged change when change.Goal != Goal.Surrender:
                Tell(change.Goal switch { Goal.Flee => "Her captain turns to run", Goal.Board => "She means to board you", _ => "She turns to fight" }, 2);
                break;
            case WorldEvent.ShipStruck struck: Tell("She strikes her colours! Come alongside to take her", 3); break;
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
        var reach = Data.Gunnery.Shots[Player.Shot].Range;
        arcs.Show(ViewOf(Player), Data.Gunnery, World.Bears(Player, duel.Hers) && gap.Length < reach);
        dial.Show(Player, World.Wind.From, World.Wind.Strength, Rig.Yaw, gap.Bearing);
        mine.Show("Your sloop", Player);
        hers.Show(!known ? duel.Hers.Class.Name : $"{duel.Hers.Class.Name}, {duel.Temperament.Name.ToLowerInvariant()} captain", duel.Hers);
        var lasted = (int)(duel.Report?.Seconds ?? duel.Seconds);
        state.Text = $"{lasted / 60}:{lasted % 60:00}\n{gap.Length:0} m\n{(Player.ChangingSail ? "Changing sail" : Player.Sail == Sail.Full ? "Full sail" : "Reduced sail")}";
        helpPanel.Visible = !Dials!.Visible;

        foreach (var shot in Enum.GetValues<Shot>())
            shotNames[(int)shot].AddThemeColorOverride("font_color", Player.Shot == shot ? Ui.Red : Ui.Faded);
        loaded.Text = $"{(int)Player.Loaded} of {Player.Guns} guns loaded" + (Player.ChangingSail && !Player.Ready ? ", waiting for the sails"
            : gap.Length > reach ? $".  Out of range: {Player.Shot.ToString().ToLowerInvariant()} carries {reach:0} m"
            : Player.Ready ? ".  Ready" : "");
        load.Value = Player.Guns == 0 ? 0 : Player.Loaded / Player.Guns;

        calm -= delta;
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
            var t = (float)(ball.Flown / ball.Carries);
            node.Position = ball.Position.ToScene(4 + Mathf.Sin(t * Mathf.Pi) * (float)ball.Carries * 0.05f);
            node.Scale = Vector3.One * (ball.Shot == Shot.Grape ? 0.55f : ball.Shot == Shot.Chain ? 1.1f : 0.9f);
        }
    }

    private void ShowReport(DuelReport result)
    {
        var title = result.End switch
        {
            DuelEnd.Captured => $"She's yours. Prize worth {result.Prize}%",
            DuelEnd.Boarded => $"You took her by boarding. Prize worth {result.Prize}%",
            DuelEnd.ThrownBack => "Your boarders were thrown back",
            DuelEnd.SunkHer => $"Sunk. Prize worth {result.Prize}%",
            DuelEnd.SheGotAway => "She got away",
            DuelEnd.BrokeOff => "You broke off",
            DuelEnd.Sunk => "You were sunk",
            _ => "You were taken",
        };
        report.Text = $"{title}\n{(int)result.Seconds / 60}:{(int)result.Seconds % 60:00} against a {duel.Temperament.Name.ToLowerInvariant()} captain\n\n"
            + string.Join("\n", result.Reasons.Select(r => $"•  {r}"));
        past.Text = History.Count == 0 ? "" : "Earlier fights\n" + string.Join("\n", History.Select((f, i) => (f, i)).TakeLast(8)
            .Select(x => $"{x.i + 1}.  {x.f.Report.End switch { DuelEnd.Captured => "Captured", DuelEnd.Boarded => "Boarded", DuelEnd.ThrownBack => "Thrown back", DuelEnd.SunkHer => "Sank her", DuelEnd.SheGotAway => "Got away", DuelEnd.BrokeOff => "Broke off", _ => "Lost" }}, {x.f.Captain.ToLowerInvariant()}, {(int)x.f.Report.Seconds / 60}:{(int)x.f.Report.Seconds % 60:00}, mostly {x.f.Report.MainShot.ToString().ToLowerInvariant()}, prize {x.f.Report.Prize}%{(x.f.Verdict == "" ? "" : $", {x.f.Verdict}")}"));
        if (Playtest.Running)
        {
            // Count it now, so stopping at the report doesn't lose the fight.
            Playtest.Count("fights");
            Playtest.Count(result.End switch { DuelEnd.Captured => "captured", DuelEnd.Boarded => "boarded", DuelEnd.ThrownBack => "thrown back", DuelEnd.SunkHer => "sunk", DuelEnd.SheGotAway => "got away", DuelEnd.BrokeOff => "broke off", _ => "lost" });
            Playtest.Save();
            Save(result, "");
            verdictAsk.Text = Playtest.Log!.Progress(Playtest.Now);
        }

        reportPanel.Visible = true;
        calm = 0.6f;
        (Playtest.Met("fights") ? onward : usual).GrabFocus();
    }

    private void Close(string verdict)
    {
        if (closed || calm > 0 || duel.Report is not { } result) return;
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
        shots.AddThemeConstantOverride("separation", 16);
        guns.AddChild(shots);
        foreach (var (shot, use) in new[] { (Shot.Round, "guns and hull"), (Shot.Chain, "sails"), (Shot.Grape, "crew") })
            shotNames[(int)shot] = shots.Hint($"{shot.ToString()[0]}  {shot} ({use})", $"{shot switch { Shot.Round => "{X}", Shot.Chain => "{Y}", _ => "{B}" }}  {shot} ({use})", 18);
        loaded = guns.Text(size: 16);
        load.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(Ui.Ink, 0.18f) });
        load.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = Ui.Red });
        guns.AddChild(load);

        Hud.Panel(Control.LayoutPreset.BottomRight).AddChild(mine);
        Hud.Panel(Control.LayoutPreset.TopRight).AddChild(hers);
        var help = Hud.Panel(Control.LayoutPreset.TopLeft);
        helpPanel = help;
        help.Hint(
            Keys + "\nT  tuning" + (Playtest.Running ? "" : "      Tab  change opponent      Enter  start again"),
            Pad + "\n{View}  tuning" + (Playtest.Running ? "" : "      {L1}  change opponent      {R3}  start again"));

        var tuning = Dials = new TuningPanel();
        Hud.AddChild(tuning);
        tuning.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft, Control.LayoutPresetMode.Minsize, 20);
        // The sail handling dials are in the steering prototype, and there is no room for them here.
        tuning.Add(Feel.Rules.Where(d => d.Key is not ("reducedSailSpeed" or "setSailWork" or "turnThatStops")), Retune);
        foreach (var part in (string[])["speed", "turning", "hull", "rigging"])
        {
            Dial Of(string ship) => Feel.ShipDials(ship).First(d => d.Key == $"{ship}.{part}");
            var name = part switch { "speed" => "speed", "turning" => "turning (° a second)", "hull" => "hits to sink", _ => "hits to dismast" };
            tuning.Add($"Your {name}", () => Of("sloop"), Retune);
            tuning.Add($"Her {name}", () => Of(rival), Retune);
        }

        tuning.Swapping(Retune);

        deckPanel = Hud.Panel(Control.LayoutPreset.Center);
        deckPanel.MouseFilter = Control.MouseFilterEnum.Stop;
        var boarding = new VBoxContainer();
        deckPanel.AddChild(boarding);
        deckTally = boarding.Text(size: 20, colour: Ui.Red);
        deck = new ScenePanel(Decide);
        boarding.AddChild(deck);
        boarding.Hint("1 to 4, or arrows and Enter  choose      I  show the figures", "D-pad  move      {A}  choose      {X}  show the figures", colour: Ui.Faded);
        deckPanel.Visible = false;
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
            onward = verdicts.Button(Playtest.NextName, () =>
            {
                if (calm <= 0) Playtest.Next(GetTree());
            });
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
