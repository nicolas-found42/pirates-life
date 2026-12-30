using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>
/// Standalone playable prototype for issue #251: readable blade heights, counter windows,
/// taunts, seeded deck props (gaff &amp; bucket), rope/dodge counters, and stair footing recovery.
/// </summary>
public partial class BladeDrillScene : Control
{
    public const string Keys = "Q/A/Z  high/thrust/low      E/D/C  duck/parry/jump      T  taunt      Esc  menu";
    public const string Pad = "D-pad  choose      {A}  act      {B}  menu";

    private BladeDrill drill = null!;
    private BladeTrackView track = null!;
    private Label status = null!, cue = null!, feedback = null!, history = null!;
    private ulong seed = 7;
    private Difficulty difficulty = Difficulty.AbleSeaman;
    private BladeVenue venue = BladeVenue.Deck;
    private bool reactive;
    private double stagedProgress = 0.45;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var sea = new ColorRect { Color = new Color("1c303a"), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(sea);
        sea.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var backdrop = Art.Illustration("scenes/prize.jpg");
        if (backdrop is not null)
        {
            var art = new TextureRect
            {
                Texture = backdrop,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                MouseFilter = MouseFilterEnum.Ignore,
                Modulate = new Color(1, 1, 1, 0.32f),
            };
            AddChild(art);
            art.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        if (DevCapture.Argument("seed") is { } s && ulong.TryParse(s, out var parsedSeed)) seed = parsedSeed;
        if (DevCapture.Argument("difficulty") is { } d && Enum.TryParse<Difficulty>(d, true, out var parsedDiff)) difficulty = parsedDiff;
        if (DevCapture.Argument("venue") is { } v && Enum.TryParse<BladeVenue>(v, true, out var parsedVenue)) venue = parsedVenue;
        reactive = DevCapture.Argument("reactive") == "1";

        var frame = new PaperPanel(PaperStyle.Ledger, 14)
        {
            AnchorLeft = 0.06f,
            AnchorRight = 0.94f,
            AnchorTop = 0.05f,
            AnchorBottom = 0.95f,
        };
        AddChild(frame);

        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true,
        };
        frame.AddChild(scroll);
        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(col);

        var header = col.Text("Blade drill", 26, Ui.Ink);
        header.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        header.AddThemeFontOverride("font", Ui.Heading);
        status = col.Text(size: 17, colour: Ui.Soft);
        status.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        track = new BladeTrackView { CustomMinimumSize = new Vector2(0, 130) };
        col.AddChild(track);

        cue = col.Text(size: 20, colour: Ui.Red);
        cue.AddThemeFontOverride("font", Ui.BodySemi);
        cue.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        feedback = col.Text(size: 18, colour: Ui.Green);
        feedback.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        var actions = new GridContainer { Columns = 4 };
        actions.AddThemeConstantOverride("h_separation", 8);
        actions.AddThemeConstantOverride("v_separation", 8);
        col.AddChild(actions);

        var firstAction = AddAction(actions, "High Chop (Q)\n+10 · high prop strike", () => Do(BladeMove.HighChop));
        AddAction(actions, "Straight Thrust (A)\n+5 · clash at 50% or later", () => Do(BladeMove.Thrust));
        AddAction(actions, "Low Slash (Z)\n+10 · low prop strike", () => Do(BladeMove.LowSlash));
        AddAction(actions, "Taunt (T)\nRisk up to 20 advantage", () => Do(BladeMove.Taunt));
        AddAction(actions, "Duck (E)\nAvoid a High Chop", () => Do(BladeMove.Duck));
        AddAction(actions, "Parry (D)\nBlock a Thrust", () => Do(BladeMove.Parry));
        AddAction(actions, "Jump (C)\nAvoid a Low Slash", () => Do(BladeMove.Jump));
        AddAction(actions, "Reset Bout\nReplay this seed", () => Start(seed));

        var controls = new HBoxContainer();
        controls.AddThemeConstantOverride("separation", 8);
        col.AddChild(controls);

        AddControl(controls, "Stage High Chop", () => Stage(BladeMove.HighChop, stagedProgress));
        AddControl(controls, "Stage Low Slash", () => Stage(BladeMove.LowSlash, stagedProgress));
        AddControl(controls, "Stage Thrust", () => Stage(BladeMove.Thrust, stagedProgress));
        AddControl(controls, "Cycle Timing", CycleTiming);
        AddControl(controls, "Difficulty", CycleDifficulty);
        AddControl(controls, "Reactive AI", ToggleReactive);
        AddControl(controls, "Next Seed", () => Start(seed + 1));

        history = col.Text(size: 15, colour: Ui.Faded);
        history.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        var foot = col.Hint(Keys, Pad, 15, Ui.Faded);
        foot.AddThemeFontOverride("font", Ui.Italic);

        Start(seed);
        if (DevCapture.Argument("slot") is { } slotArg && int.TryParse(slotArg, out var slot))
            drill.MoveToSlot(slot, triggerStairRecovery: DevCapture.Argument("stair") == "1");
        if (DevCapture.Argument("prop") is { } propArg && Enum.TryParse<DeckProp>(propArg, true, out var prop))
            drill.SetProp(drill.Slot, prop);
        if (DevCapture.Argument("progress") is { } progArg && double.TryParse(progArg, System.Globalization.CultureInfo.InvariantCulture, out var prog))
            stagedProgress = Math.Clamp(prog, 0.05, 0.95);
        if (DevCapture.Argument("stage") is { } stageArg && Enum.TryParse<BladeMove>(stageArg, true, out var move))
            drill.StageOpponent(move, stagedProgress);
        Refresh();
        firstAction.GrabFocus();
    }

    private static Button AddAction(GridContainer parent, string label, Action onClick)
    {
        var button = parent.Button(label, onClick, 16);
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return button;
    }

    private static void AddControl(HBoxContainer parent, string label, Action onClick)
    {
        var button = parent.Button(label, onClick, 14);
        if (button is InkButton ink) ink.SetCompact(0);
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    private void Start(ulong nextSeed)
    {
        seed = nextSeed;
        drill = new BladeDrill(seed, difficulty, venue, reactive);
        // Open with a readable incoming Low Slash at valid mid-window so the player sees live cues immediately.
        drill.StageOpponent(BladeMove.LowSlash, stagedProgress);
        Refresh();
    }

    private void Stage(BladeMove move, double progress)
    {
        drill.StageOpponent(move, progress);
        Refresh();
    }

    private void CycleTiming()
    {
        stagedProgress = stagedProgress <= BladeDrill.CounterWindowOpen ? 0.25
            : stagedProgress < BladeDrill.EarlyCounterCutoff ? 0.45
            : stagedProgress < BladeDrill.CounterWindowClose ? 0.85
            : 0.10;
        if (drill.OpponentState is BladeMove.HighChop or BladeMove.LowSlash or BladeMove.Thrust)
            drill.StageOpponent(drill.OpponentState, stagedProgress);
        Refresh();
    }

    private void CycleDifficulty()
    {
        difficulty = difficulty switch
        {
            Difficulty.Landsman => Difficulty.AbleSeaman,
            Difficulty.AbleSeaman => Difficulty.SeaDog,
            Difficulty.SeaDog => Difficulty.Terror,
            _ => Difficulty.Landsman,
        };
        Start(seed);
    }

    private void ToggleReactive()
    {
        reactive = !reactive;
        Start(seed);
    }

    private void Do(BladeMove move)
    {
        drill.Act(move);
        Refresh();
    }

    private void Refresh()
    {
        var timingBand = drill.OpponentProgress <= BladeDrill.CounterWindowOpen ? "too early"
            : drill.OpponentProgress < BladeDrill.EarlyCounterCutoff ? "early counter"
            : drill.OpponentProgress < BladeDrill.CounterWindowClose ? "counter"
            : "too late";
        var timing = drill.Finished ? "Bout over" : drill.IncomingAttack
            ? $"{drill.OpponentProgress:P0} · {timingBand}" : $"Next timing {stagedProgress:P0}";
        status.Text = $"Seed {drill.Seed} · {drill.Difficulty} · {(drill.ReactiveOpponent ? "Reactive AI" : "Practice")} · "
            + $"Slot {drill.Slot}/16 · Score {drill.PositionScore}/80 · Advantage {drill.Advantage:+0;-0;0} · {drill.Footing} · {timing}";
        cue.Text = drill.Cue;
        feedback.Text = drill.LastBeat?.Summary ?? "Choose an attack, counter, or taunt to test deck interactions.";
        history.Visible = drill.Log.Count > 1;
        history.Text = history.Visible ? $"Previous beat: {drill.Log[^2]}" : "";
        track.Sync(drill);
    }

    public override void _Process(double delta)
    {
        if (Input.IsActionJustPressed("ui_cancel") || Controls.JustPressed("back"))
        {
            GetTree().ChangeSceneToFile("res://main.tscn");
            return;
        }
        if (drill.TickReactive(delta)) Refresh();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Q: Do(BladeMove.HighChop); break;
            case Key.A: Do(BladeMove.Thrust); break;
            case Key.Z: Do(BladeMove.LowSlash); break;
            case Key.E: Do(BladeMove.Duck); break;
            case Key.D: Do(BladeMove.Parry); break;
            case Key.C: Do(BladeMove.Jump); break;
            case Key.T: Do(BladeMove.Taunt); break;
        }
    }
}

/// <summary>Draws the 17-slot deck track, stairs, seeded props, positions, and counter window gauge.</summary>
public partial class BladeTrackView : Control
{
    private BladeDrill? drill;

    public void Sync(BladeDrill state)
    {
        drill = state;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (drill is null || Size.X < 40 || Size.Y < 40) return;
        var margin = 18f;
        var trackW = Size.X - margin * 2;
        var slotW = trackW / BladeDrill.TrackSlots;
        var trackY = 26f;
        var trackH = 54f;

        DrawRect(new Rect2(margin, trackY, trackW, trackH), new Color("e7d9bc"));
        for (var i = 0; i < BladeDrill.TrackSlots; i++)
        {
            var rect = new Rect2(margin + i * slotW, trackY, slotW, trackH);
            if (BladeDrill.IsStairSlot(i))
                DrawRect(rect, new Color("c8a97e", 0.55f));
            else if (i == 0 || i == BladeDrill.TrackSlots - 1)
                DrawRect(rect, new Color("9e2e1e", 0.20f));
            DrawRect(rect, new Color(Ui.Ink, 0.28f), false, 1f);

            var label = BladeDrill.IsStairSlot(i) ? "STAIR" : i.ToString();
            DrawString(Ui.Body, new Vector2(rect.Position.X + 4, trackY + 15), label, fontSize: 11, modulate: Ui.Soft);

            var prop = drill.Props[i];
            if (prop != DeckProp.None)
            {
                var badge = prop == DeckProp.Gaff ? "GAFF" : "BKT";
                var col = prop == DeckProp.Gaff ? new Color("275e63") : new Color("b38534");
                DrawRect(new Rect2(rect.Position.X + 4, trackY + trackH - 18, slotW - 8, 15), col);
                DrawString(Ui.BodySemi, new Vector2(rect.Position.X + 6, trackY + trackH - 6), badge, fontSize: 11, modulate: Ui.PaperLight);
            }
        }

        // Player & opponent markers on the active slot.
        var activeX = margin + (drill.Slot + 0.5f) * slotW;
        DrawCircle(new Vector2(activeX - 10, trackY + 28), 9f, new Color("a8472c"));
        DrawString(Ui.BodyBold, new Vector2(activeX - 14, trackY + 32), "P", fontSize: 12, modulate: Ui.PaperLight);
        DrawCircle(new Vector2(activeX + 10, trackY + 28), 9f, new Color("5a4a78"));
        DrawString(Ui.BodyBold, new Vector2(activeX + 6, trackY + 32), "O", fontSize: 12, modulate: Ui.PaperLight);

        // Counter timing window bar below the deck track.
        var barY = trackY + trackH + 18f;
        var barH = 26f;
        DrawRect(new Rect2(margin, barY, trackW, barH), new Color("d9cbb0"));
        var openX = margin + (float)BladeDrill.CounterWindowOpen * trackW;
        var earlyX = margin + (float)BladeDrill.EarlyCounterCutoff * trackW;
        var closeX = margin + (float)BladeDrill.CounterWindowClose * trackW;
        DrawRect(new Rect2(openX, barY, earlyX - openX, barH), new Color("b38534", 0.55f));
        DrawRect(new Rect2(earlyX, barY, closeX - earlyX, barH), new Color("3b6644", 0.45f));
        DrawRect(new Rect2(margin, barY, trackW, barH), new Color(Ui.Ink, 0.4f), false, 1f);

        if (drill.IncomingAttack && !drill.Finished)
        {
            var markerX = margin + (float)drill.OpponentProgress * trackW;
            DrawLine(new Vector2(markerX, barY - 4), new Vector2(markerX, barY + barH + 4), Ui.Red, 3f);
        }
        DrawString(Ui.Body, new Vector2(margin + 6, barY + 18), "Too early", fontSize: 12, modulate: Ui.Ink);
        DrawString(Ui.BodySemi, new Vector2(openX + 6, barY + 18), "Early counter", fontSize: 12, modulate: Ui.Ink);
        DrawString(Ui.BodySemi, new Vector2(earlyX + 8, barY + 18), "Counter", fontSize: 12, modulate: Ui.Ink);
        DrawString(Ui.Body, new Vector2(closeX + 6, barY + 18), "Too late", fontSize: 12, modulate: Ui.Red);
    }
}
