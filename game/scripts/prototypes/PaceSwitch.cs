using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>
/// Prototype for issue #5: does moving from travel to battle on one sea feel natural? V swaps between
/// the easing camera and a short fade, so the two can be compared.
/// </summary>
public partial class PaceSwitch : SeaStage
{
    public const string Keys = "A / D  steer      W / S  full or reduced sail\nSpace  open fire      C  give chase\nQ / E  turn camera      wheel or R / F  zoom\nV  swap the view      T  tuning      Esc  menu";
    public const string Pad = "Left stick  steer      D-pad up / down  full or reduced sail\n{R1} or {R2}  open fire      {L1}  give chase\nRight stick  turn camera and zoom\n{B}  swap the view      {View}  tuning      {Menu}  menu";

    private const float FadeSeconds = 0.35f;

    private static readonly (string Tag, string Class, string Colour)[] Cast =
    [
        ("", "sloop", "a8552f"), ("Trader", "merchantman", "6d4a7a"), ("Raider", "brigantine", "2f3440"), ("Coaster", "sloop", "4d7f8c"),
    ];

    private readonly WindDial dial = new();
    private readonly Smoke smoke = new();
    private readonly ColorRect curtain = new() { Color = new Color("173a45", 0), MouseFilter = Control.MouseFilterEnum.Ignore };
    private Label pace = null!, state = null!, news = null!, style = null!;
    private float newsLeft, lean;
    private Vector3 gap;
    private bool fading;

    public override void _Ready()
    {
        base._Ready();
        AddChild(smoke);
        BuildHud();
        Launch();
        // Pick up the playtest where it stopped: the easing camera first, then the fade.
        fading = DevCapture.Argument("view") == "fade" || Playtest.Met("easing") && !Playtest.Met("fade");
        Send(new Command.CutClock(fading));
        Rig.EaseSeconds = 1;
        Rig.Distance = 520;
        Rig.DistanceLimits = new Vector2(150, 1100);
        LookFor(battle: false);
        Rig.Snap();
    }

    private void Launch()
    {
        var world = new Sim.World(Data, LoadSea("narrows"), seed: 1690);
        world.AddShip(Classes["sloop"], new Vec2(-250, 1300), 350);
        world.AddCaptain(world.AddShip(Classes["merchantman"], new Vec2(-60, 960), 340), Behaviour.Trader, new Vec2(-250, -100), new Vec2(800, -1700), new Vec2(200, 1500));
        world.AddCaptain(world.AddShip(Classes["brigantine"], new Vec2(700, -1500), 200), Behaviour.Raider, new Vec2(100, -1100), new Vec2(1600, -1200), new Vec2(900, -2200));
        world.AddCaptain(world.AddShip(Classes["sloop"], new Vec2(-500, 200), 20), Behaviour.Trader, new Vec2(100, 1500), new Vec2(0, -1500));
        Open(world, [.. Cast.Select(c => (c.Class, c.Colour))]);
    }

    protected override void ReadInput(float delta)
    {
        base.ReadInput(delta);
        var target = Nearest();
        if (Input.IsActionJustPressed("fire")) TryEngage(target, withGunfire: true);
        if (Input.IsActionJustPressed("chase")) TryEngage(target, withGunfire: false);
        if (Input.IsActionJustPressed("switch_view") && !Frozen)
        {
            fading = !fading;
            Send(new Command.CutClock(fading));
            Tell(fading ? "Now using the fade" : "Now using the easing camera");
        }
    }

    private void TryEngage(Ship target, bool withGunfire)
    {
        var reach = withGunfire ? World.Tuning.Engagement.FireRange : World.Tuning.Engagement.CommitRange;
        if ((target.Position - Player.Position).Length > reach) Tell($"Nobody within {reach:0} m");
        else Send(new Command.Engage(target.Id, withGunfire));
    }

    private Ship Nearest() => World.Ships.Skip(1).MinBy(s => (s.Position - Player.Position).Length)!;

    protected override void OnEvent(WorldEvent happened)
    {
        switch (happened)
        {
            case WorldEvent.EngagementStarted { Engagement: var e }:
                Tell(e.StartedBy == Player
                    ? e.WithGunfire ? "You open fire" : "You give chase"
                    : $"{Cast[e.StartedBy.Id].Tag} is coming for you");
                ChangeView(battle: true);
                break;
            case WorldEvent.EngagementEnded:
                Playtest.Count(fading ? "fade" : "easing");
                Tell(!fading && Playtest.Met("easing") && !Playtest.Met("fade")
                    ? Controls.Pad ? Controls.Named("Now press {B} for the fade") : "Now press V for the fade"
                    : "Clear water. Back to travelling");
                ChangeView(battle: false);
                break;
            case WorldEvent.ShotFired shot:
                var away = (shot.At.Position - shot.By.Position).ToScene().Normalized();
                smoke.Burst(ViewOf(shot.By).Position + Vector3.Up * 4 + away * 5, away, 9);
                break;
        }
    }

    private void ChangeView(bool battle)
    {
        if (!fading)
        {
            LookFor(battle);
            return;
        }

        Frozen = true;
        var fade = CreateTween();
        fade.TweenProperty(curtain, "color:a", 1, FadeSeconds);
        fade.TweenCallback(Callable.From(() =>
        {
            LookFor(battle);
            lean = battle ? 1 : 0;
            Rig.Snap();
            Frozen = false;
        }));
        fade.TweenProperty(curtain, "color:a", 0, FadeSeconds);
    }

    /// <summary>The compass direction of the view never changes here, so bearings are kept.</summary>
    private void LookFor(bool battle)
    {
        Rig.Tilt = battle ? 42 : 56;
        Rig.Framing = battle ? BattleDistance() : null;
    }

    /// <summary>From the player to the opponent. Keeps the last one after a battle, so the view can ease away from it.</summary>
    private Vector3 Gap() => gap = World.Engagement is { } e ? ViewOf(e.Opponents[0]).Position - ViewOf(Player).Position : gap;

    private float BattleDistance() => CameraRig.ToSeeBoth(Gap().Length());

    protected override Vector3 Focus(float delta)
    {
        // In battle, look towards the opponent and stay far enough back to see both ships.
        lean = Mathf.MoveToward(lean, World.Engagement is null ? 0 : 1, delta);
        if (Rig.Framing is not null && World.Engagement is not null) Rig.Framing = BattleDistance();
        return ViewOf(Player).Position + Gap().LimitLength(340) * 0.32f * Mathf.SmoothStep(0, 1, lean);
    }

    private void Tell(string message) => (news.Text, newsLeft) = (message, 4);

    protected override void ShowHud(float delta)
    {
        var wind = Vec2.FromBearing(World.Wind.From + 180, 6 * World.Wind.Strength).ToScene();
        smoke.Drift(wind, delta);
        var nearest = Nearest();
        var away = nearest.Position - Player.Position;
        dial.Show(Player, World.Wind.From, World.Wind.Strength, Rig.Yaw, away.Bearing);

        foreach (var ship in World.Ships.Skip(1))
            ViewOf(ship).Tag = Cast[ship.Id].Tag;
        pace.Text = World.Clock == ClockSpeed.Engagement ? "Battle" : "Open sea";
        pace.AddThemeColorOverride("font_color", World.Clock == ClockSpeed.Engagement ? Ui.Red : Ui.Ink);
        var start = new DateTime(1690, 3, 1).AddDays(World.Day);
        state.Text = $"{start:d MMMM yyyy}\n{Cast[nearest.Id].Tag}: {away.Length:0} m\n"
            + (World.Engagement is { ApartFor: > 0 } e ? $"Escaping: {World.Tuning.Engagement.EscapeSeconds - e.ApartFor:0} s" : World.Engagement is null ? "" : $"Escape beyond {World.Tuning.Engagement.EscapeRange:0} m");
        style.Text = $"View: {(fading ? "fade" : "easing camera")}";
        newsLeft -= delta;
        news.GetParent<Control>().Visible = newsLeft > 0;
    }

    private void BuildHud()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 18);
        Hud.Panel(Control.LayoutPreset.BottomLeft).AddChild(row);
        row.AddChild(dial);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(230, 0), Alignment = BoxContainer.AlignmentMode.Center };
        row.AddChild(column);
        pace = column.Text(size: 26);
        state = column.Text();

        var help = new VBoxContainer();
        Hud.Panel(Control.LayoutPreset.TopLeft).AddChild(help);
        help.Hint(Keys, Pad);
        style = help.Text(size: 16, colour: Ui.Red);
        news = Hud.Panel(Control.LayoutPreset.CenterTop, 72).Text(size: 26);

        var tuning = Dials = new TuningPanel();
        Hud.AddChild(tuning);
        tuning.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 20);
        tuning.GrowHorizontal = Control.GrowDirection.Begin;
        Tuning Now() => World.Tuning;
        void Set(Tuning next) => Send(new Command.SetTuning(next));
        tuning.Row("Travel speed ×", 1, 12, () => Now().Sailing.TravelSpeed, v => Set(Now() with { Sailing = Now().Sailing with { TravelSpeed = v } }));
        tuning.Row("Travel agility ×", 1, 6, () => Now().Sailing.TravelAgility, v => Set(Now() with { Sailing = Now().Sailing with { TravelAgility = v } }));
        tuning.Row("Travel seconds a day", 0.5, 10, () => Now().Clock.TravelSecondsPerDay, v => Set(Now() with { Clock = Now().Clock with { TravelSecondsPerDay = v } }));
        tuning.Row("Battle seconds a day", 10, 600, () => Now().Clock.EngagementSecondsPerDay, v => Set(Now() with { Clock = Now().Clock with { EngagementSecondsPerDay = v } }), "0");
        tuning.Row("Ease seconds", 0, 4, () => Now().Engagement.EaseSeconds, v =>
        {
            Set(Now() with { Engagement = Now().Engagement with { EaseSeconds = v } });
            Rig.EaseSeconds = Mathf.Max(0.1f, (float)v);
        });
        tuning.Row("Chase range", 100, 1000, () => Now().Engagement.CommitRange, v => Set(Now() with { Engagement = Now().Engagement with { CommitRange = v } }), "0");
        tuning.Row("Gun range", 100, 1000, () => Now().Engagement.FireRange, v => Set(Now() with { Engagement = Now().Engagement with { FireRange = v } }), "0");
        tuning.Row("Escape range", 200, 1500, () => Now().Engagement.EscapeRange, v => Set(Now() with { Engagement = Now().Engagement with { EscapeRange = v } }), "0");
        tuning.Row("Escape seconds", 0, 30, () => Now().Engagement.EscapeSeconds, v => Set(Now() with { Engagement = Now().Engagement with { EscapeSeconds = v } }), "0");

        Hud.AddChild(curtain);
        curtain.SetAnchorsPreset(Control.LayoutPreset.FullRect);
    }
}
