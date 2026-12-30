using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>
/// A career being played: the sea around the flagship, with paper screens on top of it for ports, prizes, the chart
/// and everything else that stops the clock.
/// </summary>
public partial class CareerStage(Career career) : SeaStage
{
    private const double SaveSeconds = 180;

    private readonly Smoke smoke = new();
    private readonly GunArcs arcs = new();
    private readonly Shots shots = new();
    private readonly Wreckage wreckage = new();
    private CareerHud? hud;
    private LogLine? lastLine;
    private LogLine? heardNegotiatedPrize;
    private Vector3 ahead;
    private float dressedFor;
    private Vector2 dressedViewport;
    private double sinceSaved, sinceShot = 100, toldWind, wait;
    private long nextHullNotice;
    private Ship? lastHeard;
    private int heardWars = ReportedWars(career);
    private int fameMark = (int)career.EarnedFame;
    private bool crewWasHungry = career.Company.Hungry > 0;
    private bool heardOpeningState;
    private readonly HashSet<Ball> heardShots = [];
    private int gunsLoaded;
    private bool wasReady, stormTold, asked;
    private bool shownEnding;
    private bool saveAfterBattle;
    private bool savedEnding = career.LoadedWithEnding;
    private readonly List<Rect2> labels = [];

    public Career Career => career;
    public Sheets Sheets { get; } = new();
    public Ship? Target { get; private set; }

    /// <summary>Where the player means to go, by its key on the chart. Points the way on the dial.</summary>
    public string? Course { get; set; }
    public bool Halted { get; private set; }
    public bool ChaseCamera => Rig.ChaseMode;
    public float Yaw => Rig.Yaw;
    protected override float ExtraHelm => hud?.KeypadHelm ?? 0f;
    public double Sight => career.Sight;

    /// <summary>Other ships near enough to see, nearest first.</summary>
    public IEnumerable<Ship> InSight => World.Ships.Where(career.VisibleToLookout).OrderBy(Gap);
    internal bool HasBattleCaptains => World.Engagement is not null && career.State.Prizes.Any(p => career.Skipper(p) is not null);

    internal Cruise? DistressInSight => career.State.Cruises.Where(c => c.Phase == CruisePhase.Distress && c.Prize.Ship >= 0)
        .FirstOrDefault(c => World.Find(c.Prize.Ship) is { } ship && Gap(ship) <= Sight);

    public double Gap(Ship ship) => (ship.Position - Player.Position).Length;
    public bool Hunting(Ship ship) => World.Engagement?.Opponents.Contains(ship) == true || career.VesselOf(ship) is not null && World.Captains.Any(c => c.Ship == ship && c.Behaviour == Behaviour.Raider);

    public override void _Ready()
    {
        base._Ready();
        Open(career.World);
        Raise(career.Rules.Chart, career.RulerOf, career.IsActivePort);
        AddChild(smoke);
        AddChild(arcs);
        AddChild(shots);
        AddChild(wreckage);
        AddChild(Sheets);
        Dress();
        Rig.Tilt = 40;
        Rig.Distance = 270;
        Rig.Snap();
        lastLine = career.Log.LastOrDefault();
        toldWind = World.Wind.From;
        Sky.Lightning += after =>
        {
            var thunder = after < 0.6 ? "thunder_1" : "thunder_2";
            if (World.Weather?.Storm is { } activeStorm)
                Sound.At(thunder, StormSoundPosition(activeStorm), 0.9f, after: after);
            else
                Sound.Play(thunder, 0.9f, after: after);
            if (after < 0.6) Rig.Jolt(0.25f);
        };
        GetWindow().CloseRequested += SaveNow;
    }

    /// <summary>Builds the display, and builds it again when the text size or viewport size has changed.</summary>
    private void Dress()
    {
        hud?.QueueFree();
        Hud.AddChild(hud = new CareerHud(this));
        dressedFor = Ui.Scale;
        dressedViewport = GetViewport().GetVisibleRect().Size;
    }

    public override void _ExitTree()
    {
        GetWindow().CloseRequested -= SaveNow;
        Sound.Quiet();
        Sound.Play(Music.None);
        base._ExitTree();
    }

    protected override (string Look, Livery Livery) LookOf(Ship ship) =>
        (ship.Kind, ship == Player || career.PrizeOf(ship) is not null || career.AwayPrize(ship) is not null ? Livery.Yours with { Flag = Flags.Of(career.State.Flag) } : career.VesselOf(ship) is { } vessel ? Livery.Of(vessel.Nation) : Livery.Yours);

    protected override float SeenFrom(Ship ship) => ship == Player || Gap(ship) < Sight * 1.1 ? 1 : 0;

    private PassagePilot? pilot;
    public bool Following => pilot is not null;
    protected override int TravelPace => pilot?.Pace(World) ?? 1;

    protected override void Advance(Command[] commands)
    {
        if (pilot is null)
        {
            career.Step(commands);
            return;
        }
        if (!career.AtSea || pilot.Destination != Course || pilot.Stop(World) is not null)
        {
            pilot = null;
            career.Step(commands);
            return;
        }
        var (helm, sail) = pilot.Orders(World);
        career.Step(helm, sail);
        if (!career.AtSea || pilot.Stop(World) is { } || World.Captains.Any(c => c.Behaviour == Behaviour.Raider && Gap(c.Ship) < 400))
        {
            var message = pilot.Stop(World) ?? "Take the helm";
            if (career.AtSea && World.Engagement is null && pilot.Arrived(World))
            {
                Halted = Frozen = true;
                Course = null;
            }
            pilot = null;
            hud!.Tell(message, 2);
        }
    }

    // The menu is on the way out, so leaving is always a choice made there.
    protected override bool Leaving() => false;

    public string? Quit()
    {
        if (Autosave() is { } error) return error;
        GetTree().ChangeSceneToFile("res://main.tscn");
        return null;
    }

    // Opening a completed career is read-only. A second save on quit would
    // also replace the last playable backup with a duplicate ending.
    internal string? SaveForDocumentSwitch() => !career.CanSave
        ? "Finish the current encounter to save."
        : Autosave();

    private string? Autosave()
    {
        if (!career.CanSave || savedEnding) return null;
        var error = Session.Save(career, Session.AutomaticName(career));
        if (error is null)
        {
            savedEnding = career.Retired;
            saveAfterBattle = false;
        }
        return error;
    }

    internal void SaveNow()
    {
        if (Autosave() is { } error)
        {
            GD.PushWarning(error);
            hud?.Tell("Could not save. Open the menu to try again.", 4);
        }
        sinceSaved = 0;
    }

    public override void _Process(double delta)
    {
        Settle(delta);
        Frozen = Sheets.Any || Halted || wait > 0;
        var viewportSize = GetViewport().GetVisibleRect().Size;
        if (!Sheets.Any && (dressedFor != Ui.Scale || dressedViewport != viewportSize)) Dress();
        hud!.Visible = !Sheets.Any;
        base._Process(delta);
        ReadLog();
        Listen();
        if (Frozen || !career.CanSave) return;
        sinceSaved += delta;
        if (!saveAfterBattle && sinceSaved < SaveSeconds) return;
        saveAfterBattle = false;
        sinceSaved = 0;
        SaveNow();
    }

    /// <summary>Opens the screen that whatever just happened calls for.</summary>
    private void Settle(double delta)
    {
        if (career.FinishIfDue())
        {
            if (shownEnding) return;
            shownEnding = true;
            pilot = null;
            Sheets.CloseAll();
            SaveNow();
            Sheets.Open(new EpilogueSheet(this));
            return;
        }
        // Let a sinking or a boarding be seen before paper covers it.
        if (wait > 0 && (wait -= delta) > 0) return;
        if (career.PardonPending && career.CanSave && Player.Fate == Fate.Afloat && career.Loss is null && !Sheets.ReadingHistory)
        {
            pilot = null;
            SaveNow();
            Sheets.Open(new HistorySheet(this));
            return;
        }
        if (Sheets.Any) return;
        if (career.Loss is not null) Sheets.Open(new LossSheet(this));
        else if (career.Scene is not null) Sheets.Open(new SceneSheet(this));
        else if (career.Spoils is not null) Sheets.Open(new PrizeSheet(this));
        else if (career.LatestCeremony is { } ceremony)
        {
            career.AcknowledgeCeremony();
            SaveNow();
            Sheets.Open(ceremony.Kind switch
            {
                CeremonyKind.Promotion => new PromotionCeremonySheet(this, ceremony),
                CeremonyKind.Wedding => new WeddingCeremonySheet(this, ceremony),
                _ => new CeremonySheet(this, ceremony),
            });
        }
        else if (career.State.InPort is { } port)
        {
            SaveNow();
            Halted = false;
            if (Course == port) Course = null;
            Sheets.Open(new PortSheet(this));
        }
    }

    // Orders

    internal bool OpenRecordShortcut()
    {
        if (Controls.JustPressed("logbook")) Sheets.Open(PapersSheet.Logbook(this));
        else if (Controls.JustPressed("treasure")) Sheets.Open(new TreasureSheet(this));
        else if (Controls.JustPressed("encyclopedia")) Sheets.Open(new EncyclopediaSheet(career: career));
        else if (Controls.JustPressed("quest_log")) Sheets.Open(new QuestLogSheet(this));
        else return false;
        return true;
    }

    protected override void ReadInput(float delta)
    {
        if (Sheets.TakesInput) return;
        // Exact modifier matching via Controls.JustPressed / Controls.Axis keeps Shift+Key shortcuts isolated from unshifted actions (UI-03, UI-10).
        if (Controls.JustPressed("quick_save"))
        {
            QuickSave();
            return;
        }
        if (Controls.JustPressed("quick_load"))
        {
            QuickLoad();
            return;
        }
        if (Controls.JustPressed("back")) Sheets.Open(new PauseSheet(this));
        else if (OpenRecordShortcut()) return;
        else if (Controls.JustPressed("chase_camera")) ToggleChaseCamera();
        else if (Controls.JustPressed("chart")) Sheets.Open(new ChartSheet(this));
        else if (Controls.JustPressed("fort") && OpenFortSheet()) pilot = null;
        else if (Controls.JustPressed("rivals")) Sheets.Open(new RivalsSheet(this, TargetRival));
        else if (Controls.JustPressed("fleet") || Controls.Pad && Controls.JustPressed("papers") && (HasBattleCaptains || DistressInSight is not null))
            Sheets.Open(new FleetSheet(this, DistressInSight is not null && World.Engagement is null ? 2 : 0));
        else if (Controls.JustPressed("papers")) Sheets.Open(new PapersSheet(this));
        else if (Controls.JustPressed("colours")) Sheets.Open(new ColoursSheet(this));
        else if (Controls.JustPressed("detail"))
        {
            Options.Change(o => o.Figures = !o.Figures);
            hud!.Tell(Options.Now.Figures ? "Figures shown" : "Figures hidden", 1);
        }

        if (Controls.JustPressed("halt")) Halted = !Halted;
        if (Sheets.Any || wait > 0) return;
        if (Controls.JustPressed("passage") && World.Engagement is null)
        {
            if (pilot is not null) pilot = null;
            else if (Course is { } destination)
            {
                var requested = new PassagePilot(destination, career.Plot(destination).Via);
                if (requested.Stop(World) is { } reason) hud!.Tell(reason, 2);
                else
                {
                    Halted = false;
                    pilot = requested;
                }
            }
            else hud!.Tell("Choose a harbour on the chart first", 2);
        }
        if (Math.Abs(Controls.Axis("helm_port", "helm_starboard")) > .1f || Math.Abs(ExtraHelm) > .1f ||
            Controls.JustPressed("sail_reduced") || Controls.JustPressed("sail_full") ||
            Controls.JustPressed("attack") || Controls.JustPressed("fire") || Controls.JustPressed("port"))
            pilot = null;
        base.ReadInput(delta);
        if (Controls.JustPressed("sail_full") && Player.Sail != Sail.Full) Sound.Play("sail_set", 0.8f);
        if (Controls.JustPressed("sail_reduced") && Player.Sail != Sail.Reduced) Sound.Play("sail_reef", 0.8f);

        // On a controller the shot buttons have other work until there is a fight.
        if (World.Engagement is not null || !Controls.Pad)
            foreach (var shot in Enum.GetValues<Shot>())
                if (Controls.JustPressed($"shot_{shot.ToString().ToLowerInvariant()}") && Player.Shot != shot)
                {
                    if (career.MissingShotFitting(shot) is { } missing)
                    {
                        hud!.Tell($"Ask a shipwright to fit {career.FittingName(missing).ToLowerInvariant()}", 2);
                        Sound.Play("ui_refuse", 0.6f);
                        continue;
                    }
                    Send(new Command.LoadShot(Player.Id, shot));
                    Sound.Play("page", 0.5f);
                }

        if (Controls.JustPressed("target")) NextTarget();
        if (Controls.JustPressed("attack") && World.Engagement is null) Attack();
        if (Controls.JustPressed("fire")) Fire();
        if (Controls.JustPressed("port")) PutIn();
    }

    public void QuickSave()
    {
        var problem = Session.QuickSave(career);
        if (problem is null)
        {
            Sound.Play("stamp", 0.7f);
            hud?.Tell("Quick-saved", 2);
        }
        else
        {
            Sound.Play("ui_refuse", 0.7f);
            hud?.Tell(problem, 2);
        }
    }

    public void QuickLoad()
    {
        if (career.State.SingleSave)
        {
            Sound.Play("ui_refuse", 0.7f);
            hud?.Tell("This career keeps one save, which updates by itself.", 2);
            return;
        }
        try
        {
            if (Session.QuickLoad(career) is not { } loaded)
            {
                Sound.Play("ui_refuse", 0.7f);
                hud?.Tell($"No quick-save recorded yet ({Controls.KeyName("quick_save")} to save)", 2);
                return;
            }
            Sound.Play("page", 0.7f);
            Prototypes.Show(GetTree(), new CareerStage(loaded));
        }
        catch (DataFileException e)
        {
            GD.PushWarning(e.Message);
            Sound.Play("ui_refuse", 0.7f);
            hud?.Tell("Quick-save could not be opened", 3);
        }
    }

    public void ToggleChaseCamera()
    {
        Rig.ChaseMode = !Rig.ChaseMode;
        Sound.Play("ui_move", 0.55f);
        hud?.Tell(Rig.ChaseMode ? "Chase camera" : "Overhead camera", 1.5f);
    }

    internal void KeypadTarget()
    {
        if (!Sheets.TakesInput && wait <= 0) NextTarget();
    }

    internal void KeypadPursue()
    {
        if (Sheets.TakesInput || wait > 0 || World.Engagement is not null || Target is null) return;
        pilot = null;
        Attack();
    }

    internal void KeypadFleet()
    {
        if (!Sheets.TakesInput) Sheets.Open(new FleetSheet(this));
    }

    internal void KeypadMenu()
    {
        if (!Sheets.TakesInput) Sheets.Open(new PauseSheet(this));
    }

    public void KeypadSetSail(Sail sail)
    {
        if (Sheets.TakesInput || wait > 0) return;
        pilot = null;
        Send(new Command.SetSail(Player.Id, sail));
        Sound.Play(sail == Sail.Full ? "sail_set" : "sail_reef", 0.8f);
    }

    public void KeypadFire()
    {
        if (Sheets.TakesInput || wait > 0) return;
        pilot = null;
        Fire();
    }

    public void KeypadLoadShot(Shot shot)
    {
        if (Sheets.TakesInput || wait > 0 || Player.Shot == shot) return;
        if (career.MissingShotFitting(shot) is { } missing)
        {
            hud?.Tell($"Ask a shipwright to fit {career.FittingName(missing).ToLowerInvariant()}", 2);
            Sound.Play("ui_refuse", 0.6f);
            return;
        }
        Send(new Command.LoadShot(Player.Id, shot));
        Sound.Play("page", 0.5f);
    }

    public void KeypadPort()
    {
        if (Sheets.TakesInput || wait > 0) return;
        pilot = null;
        PutIn();
    }

    public void KeypadChart()
    {
        if (!Sheets.TakesInput) Sheets.Open(new ChartSheet(this));
    }

    public void KeypadQuests()
    {
        if (!Sheets.TakesInput) Sheets.Open(new QuestLogSheet(this));
    }

    internal Rival? TargetRival => Target is { } ship && career.VesselOf(ship) is { } vessel &&
        career.RivalOf(vessel) is { } rival && career.RivalIntel(rival) is not null ? rival : null;

    private void NextTarget()
    {
        var seen = InSight.Where(s => career.PrizeOf(s) is null && career.AwayPrize(s) is null
            && (World.Engagement is null || World.Engagement.Opponents.Contains(s))).ToList();
        if (seen.Count == 0)
        {
            hud!.Tell("Nobody in sight", 1);
            return;
        }

        Target = seen[(Target is null ? 0 : seen.IndexOf(Target) + 1) % seen.Count];
        Sound.Play("ui_move", 0.5f);
        Learn("target");
    }

    private void Attack()
    {
        var her = Target ?? InSight.FirstOrDefault(s => career.VesselOf(s) is not null);
        if (her is null)
        {
            hud!.Tell("Nobody in sight to go after", 1);
            return;
        }

        Target = her;
        var reach = World.Tuning.Engagement.CommitRange * World.Clearness;
        if (Gap(her) > reach)
        {
            hud!.Tell($"She is {Gap(her):0} m away. Get within {reach:0} m", 1);
            Sound.Play("ui_refuse", 0.6f);
            return;
        }

        if (Session.BeforeBattle(career) is { } problem) hud?.Tell(problem, 4);
        Send(new Command.Engage(her.Id, WithGunfire: false));
        asked = true;
        Learn("attack");
    }

    private void Fire()
    {
        if (World.Firing(Player)) return;
        if (Player.Broadside == 0)
        {
            hud!.Tell(Player.Guns == 0 ? "No cannon aboard. Buy guns from a merchant" : "Still loading", 2);
            return;
        }
        if (World.Engagement is null)
        {
            var reach = Math.Min(Player.OpeningRange(World.Tuning.Engagement), Player.ShotRange(World.Tuning.Gunnery, Player.Shot));
            // A selected ship outside range is never permission to attack a passing neutral.
            var her = Target ?? InSight.FirstOrDefault(s => career.VesselOf(s) is not null && Gap(s) < reach);
            if (her is null || Gap(her) >= reach)
            {
                hud!.Tell("Nothing in range", 1);
                return;
            }

            Target = her;
            if (Session.BeforeBattle(career) is { } problem) hud?.Tell(problem, 4);
            Send(new Command.Engage(her.Id, WithGunfire: true));
            asked = true;
        }

        Send(new Command.Fire(Target is { } target && World.Engagement?.Opponents.Contains(target) == true ? target.Id : null));
    }

    private void PutIn()
    {
        var hunts = career.TreasureCourses.Where(career.AtTreasure).ToArray();
        var lostCities = career.NearbyLostCities.ToArray();
        var cove = career.NearbyCove;
        var settlement = career.NearbySettlement;
        if (hunts.Length > 0 || lostCities.Length > 0 || cove is not null || settlement is not null)
        {
            var options = hunts.Length + lostCities.Length + (cove is not null ? 1 : 0) + (settlement is not null ? 1 : 0) + (career.Offing is not null ? 1 : 0);
            if (options > 1)
                Sheets.Open(new LandingSheet(this, hunts, cove, settlement, lostCities));
            else if (lostCities.Length > 0) Sheets.Open(new LostCitySheet(this, lostCities[0]));
            else if (settlement is not null) Sheets.Open(new SettlementSheet(this, settlement));
            else if (cove is not null) Sheets.Open(new HideoutSheet(this));
            else Sheets.Open(FieldChartSheet.Activity(this, hunts[0]));
            return;
        }
        if (career.Offing is null && career.ShoreNearby && career.CanSave)
        {
            Sheets.Open(new ShoreWalkSheet(this));
            return;
        }
        PutIntoPort();
    }

    internal void PutIntoPort(bool inlandConfirmed = false)
    {
        var port = career.Offing;
        if (career.ClosedHarbour is not null)
        {
            Sheets.Open(new CoverSheet(this));
            return;
        }
        if (!inlandConfirmed && port is not null && career.InlandJourneyDays(port) > 0)
        {
            Sheets.Open(new InlandApproachSheet(this, port));
            return;
        }
        var reply = career.EnterPort();
        if (reply.Done)
        {
            Halted = false;
            Sound.Play("ship_bell");
            Learn("port");
            return;
        }

        hud!.Tell(port is null ? "No harbour here. Sail in among the buoys first" : reply.Text, 2);
        Sound.Play("ui_refuse", 0.6f);
    }

    // What happens

    protected override void OnEvent(WorldEvent happened)
    {
        switch (happened)
        {
            case WorldEvent.RockStruck hit when hit.Ship == Player:
                Rig.Jolt(0.5f);
                Sound.Play("hit_hull_*");
                hud!.Tell($"Struck rocks at {hit.Rock.Name}! Hull lost {hit.HullLost:P0}", 3);
                break;
            case WorldEvent.Recovered found:
                Sound.Play("ship_bell", 0.55f);
                hud!.Tell(found.Kind == FlotsamKind.Barrel ? $"+{found.Count * Flotsam.Gold} pesos in the chest"
                    : found.Count == 1 ? "One sailor rescued" : $"{found.Count} sailors rescued", 2);
                break;
            case WorldEvent.BroadsideFired fired:
                sinceShot = 0;
                if (fired.By == Player)
                {
                    Sound.Play("broadside_*");
                    Rig.Jolt(0.45f);
                }
                else if (Gap(fired.By) < 260) Sound.At("broadside_*", fired.By.Position.ToScene(4), Sound.From(Gap(fired.By)) * 0.85f, 0.92f);
                else Sound.At("cannon_far", fired.By.Position.ToScene(4), Sound.From(Gap(fired.By)));
                break;
            case WorldEvent.CannonDischarged gun:
                var discharge = Vec2.FromBearing(gun.By.Heading + (gun.Side == Sim.Side.Port ? -90 : 90)).ToScene();
                var muzzle = gun.By.Battery is { } battery
                    ? (battery.Position + Vec2.FromBearing(battery.Heading, 19)).ToScene(12)
                    : gun.Position.ToScene(4) + discharge * 6;
                smoke.Burst(muzzle, discharge, 1);
                break;
            case WorldEvent.BallHit hit:
                smoke.Burst(hit.Ball.Position.ToScene(5), -hit.Ball.Velocity.ToScene().Normalized(), 2, "8a6140", 0.55f);
                var hitSound = hit.GunsLost > 0 ? "hit_guns"
                    : hit.Ball.Shot switch { Shot.Chain => "hit_sail_1", Shot.Grape => "hit_crew", _ => "hit_hull_1" };
                Sound.At(hitSound, hit.Ball.Position.ToScene(5), .8f);
                if (hit.Ship == Player) Rig.Jolt(0.35f);
                break;
            case WorldEvent.BallSplashed splash:
                smoke.Burst(splash.Ball.Position.ToScene(1), Vector3.Up * 0.8f, 1, "eaf7f5", 0.6f);
                Sound.At("splash_1", splash.Ball.Position.ToScene(1), .42f);
                break;
            case WorldEvent.ShipsTouched when career.Scene is not null || career.Spoils is not null:
                if (career.Scene is not (Boarding or Repel)) Sound.Play("grapple");
                Rig.Jolt(0.7f);
                wait = 0.9;
                hud!.Tell(career.Scene is Repel ? "They grapple your ship" :
                    career.Scene is Boarding ? "Your party goes across" : "The prize is secured", 3);
                break;
            case WorldEvent.ShipsTouched touch when (touch.One == Player || touch.Other == Player) && World.Tick >= nextHullNotice:
                nextHullNotice = World.Tick + World.TicksPerSecond * 3;
                hud!.Tell(career.State.GrappleRest > 0 ? "Grapples cut · shear away from her" : "Hulls brush past · no grapples", 2);
                break;
            case WorldEvent.GoalChanged change when World.Engagement?.Opponents.Contains(change.Captain.Ship) == true && change.Goal != Goal.Surrender:
                hud!.Tell($"The {career.NameOf(change.Captain.Ship)} {change.Goal switch { Goal.Flee => "turns to run", Goal.Board => "means to board you", _ => "turns to fight" }}", 2);
                break;
            case WorldEvent.ShipStruck struck when struck.Ship != Player: hud!.Tell($"The {career.NameOf(struck.Ship)} strikes her colours! Come alongside to take her", 3); break;
            case WorldEvent.ShipSunk { Ship.IsBattery: true }:
                hud!.Tell("The battery falls silent", 3);
                break;
            case WorldEvent.ShipSunk sunk:
                Sound.Play("sink", Sound.From(Gap(sunk.Ship)));
                hud!.Tell(sunk.Ship == Player ? "Your ship is going down" : $"The {career.NameOf(sunk.Ship)} is going down", 4);
                if (sunk.Ship == Player) wait = 3;
                break;
            case WorldEvent.EngagementStarted started:
                saveAfterBattle = true;
                sinceShot = 100;
                Target = started.Engagement.Opponents.FirstOrDefault() ?? Target;
                Sound.ChangingTarget();
                lastHeard = Target;
                if (Target is not null) SignalOpponent(Target);
                break;
        }
    }

    internal void HeardNegotiatedPrize() => heardNegotiatedPrize = career.Log.LastOrDefault(IsPrizeAnnouncement);

    private static bool IsPrizeAnnouncement(LogLine entry) => entry.Kind == LogKind.Battle &&
        entry.Text.StartsWith("You have taken the", StringComparison.Ordinal);

    /// <summary>Tells the player each new line of the log, and gives some of them a sound.</summary>
    private void ReadLog()
    {
        var hungry = career.Company.Hungry > 0;
        if (heardOpeningState && hungry && !crewWasHungry) Sound.Play("encounter_loss", .79f, .72f);
        crewWasHungry = hungry;
        if (!Sheets.Any && career.ConsumeFameMilestone() is { } firstFame)
        {
            fameMark = (int)career.EarnedFame;
            hud?.Tell(firstFame.Message, 3);
            if (heardOpeningState && career is { LatestCeremony: null, Spoils: null, LastTownVictory: null, Loss: null })
                Sound.Play("ship_bell", .46f);
        }
        else if (career.PendingFameMilestone is null && (int)career.EarnedFame > fameMark)
        {
            fameMark = (int)career.EarnedFame;
            // The ceremony, prize or completed assault owns its own outcome sound.
            if (heardOpeningState && career is { LatestCeremony: null, Spoils: null, LastTownVictory: null, Loss: null } &&
                Sheets.Top is not (CeremonySheet or TownAftermathSheet))
                Sound.Play("ship_bell", .46f);
        }
        var wars = ReportedWars(career);
        if (wars != heardWars)
        {
            if (heardOpeningState) Sound.Play((wars & ~heardWars) != 0 ? "audience_war" : "audience_peace", .68f);
            heardWars = wars;
        }
        heardOpeningState = true;
        var log = career.Log;
        if (log.Count == 0 || log[^1] == lastLine) return;
        var from = log.Count - 1;
        while (from > 0 && log[from - 1] != lastLine && log.Count - from < 8) from--;
        for (var i = from; i < log.Count; i++)
        {
            hud!.Note(log[i]);
            if (IsPrizeAnnouncement(log[i]) && log[i] != heardNegotiatedPrize) Sound.Play("sting_victory");
            else if (log[i].Text.Contains("has seen through your colours")) hud!.Tell(log[i].Text, 3);
        }

        lastLine = log[^1];
    }

    private static int ReportedWars(Career from)
    {
        var mask = 0;
        for (var i = 0; i < from.State.Pacts.Count; i++)
            if (from.State.Pacts[i].Heard) mask |= 1 << i;
        return mask;
    }

    /// <summary>What the captain should hear, and the warnings that go with it.</summary>
    private void SignalOpponent(Ship ship)
    {
        var vessel = career.VesselOf(ship);
        if (vessel is null) return;
        Sound.PlayOpponentCue(career.RivalOf(vessel) is not null || career.IsMendozaShip(vessel) ? OpponentMusicKind.Rival
            : Hunting(ship) ? OpponentMusicKind.Hunter
            : ship.Kind.Contains("galleon", StringComparison.OrdinalIgnoreCase) ? OpponentMusicKind.Galleon : OpponentMusicKind.Ordinary);
    }

    private void Listen()
    {
        if (career.Retired)
        {
            Sound.Play(Music.Epilogue);
            return;
        }
        var delta = GetProcessDeltaTime();
        sinceShot += delta;
        var ashore = career.State.InPort is not null || career.VisitingSettlement is not null;
        var fury = (float)(World.Weather?.Fury(Player.Position) ?? 0);
        var strength = (float)World.WindAt(Player.Position);
        var chart = career.Rules.Chart;
        var harbour = ashore ? 0.6f : 0;
        var busy = Sheets.Any && !ashore ? 0.4f : 1;
        Sound.Loop("harbour", harbour);
        Sound.Loop("sea_calm", ashore ? 0 : (0.55f - 0.4f * fury) * busy);
        Sound.Loop("sea_storm", ashore ? 0 : fury * 0.9f * busy);
        Sound.Loop("rain", ashore ? 0 : Mathf.Clamp(fury * 1.5f - 0.1f, 0, 0.8f) * busy);
        Sound.Loop("wind", ashore ? 0 : Mathf.Clamp(0.12f + 0.3f * (strength - 0.6f), 0.05f, 0.9f) * busy, 0.8f + 0.25f * strength);
        Sound.Loop("hull_creak", ashore ? 0 : (0.12f + 0.25f * fury) * busy);
        Sound.Loop("shoal_surf", ashore ? 0 : (float)Math.Clamp(1 - chart.FromShoal(Player.Position) / 90, 0, 1) * (Player.Class.Draught == Draught.Shallow ? 0.18f : 0.6f) * busy);

        // Spatial 3D coastal wildlife, shoreline surf, and harbour ambience (ART-07)
        var shoreDist = chart.FromShore(Player.Position);
        var shorePos = (Player.Position - chart.Seaward(Player.Position) * Math.Max(5, shoreDist)).ToScene(6);
        Sound.LoopSpatial("coastal_surf", "shoal_surf", shorePos,
            !ashore && shoreDist < 240 ? (float)Math.Clamp(1 - shoreDist / 240, 0, 1) * 0.35f * busy : 0, 1.05f);
        Sound.LoopSpatial("coastal_birds", "coastal_birds", shorePos + Vector3.Up * 18,
            !ashore && Sky.Daylight && shoreDist < 180 ? (float)Math.Clamp(1 - shoreDist / 180, 0, 1) * 0.22f * busy : 0, 1.32f);
        // Crossfade fixed quays, rather than teleporting one source between ports.
        foreach (var (key, town) in chart.Map.Harbours)
        {
            var here = town.Town();
            var distance = (here - Player.Position).Length;
            var level = !ashore && distance < 520 ? (float)Math.Pow(1 - distance / 520, 2) : 0;
            Sound.LoopSpatial(key, "harbour", here.ToScene(8), level * (Sky.Daylight ? .48f : .16f) * busy);
        }
        var beam = Vec2.FromBearing(Player.Heading + 90, Player.Class.Length * .48);
        var way = ashore ? 0 : Mathf.Clamp((float)Math.Abs(Player.Speed / Player.Class.Speed), 0, 1);
        var wash = busy * way * (.23f + .12f * fury);
        Sound.LoopSpatial("port_wash", "bow_wash", (Player.Position - beam).ToScene(1), wash, .81f + way * .28f);
        Sound.LoopSpatial("starboard_wash", "bow_wash", (Player.Position + beam).ToScene(1), wash, .87f + way * .26f);
        var fight = World.Engagement;
        var chased = InSight.Any(s => Hunting(s) && Gap(s) < 550);
        var portMusic = Sheets.PortMusic;
        Sound.Play(ashore ? portMusic : fight is not null && (sinceShot < 25 || fight.Opponents.Any(o => Gap(o) < 170)) ? Music.Battle : fight is not null || chased ? Music.Chase : Music.Calm);

        var storm = World.Weather?.Storm;
        if (storm is not null)
        {
            var gapToStorm = Math.Max(0, (storm.Position - Player.Position).Length - storm.Radius);
            var frontLevel = !ashore && gapToStorm < career.LookoutRange
                ? (float)Math.Clamp(1 - gapToStorm / Math.Max(1, career.LookoutRange), 0, 1) * (float)storm.Power * 0.55f * busy
                : 0f;
            Sound.LoopSpatial("storm_front", "sea_storm", StormSoundPosition(storm), frontLevel, 0.92f);
        }
        else
        {
            Sound.LoopSpatial("storm_front", "sea_storm", Player.Position.ToScene(16), 0);
        }

        if (Frozen) return;
        if (Target != lastHeard)
        {
            Sound.ChangingTarget();
            if (Target is not null) SignalOpponent(Target);
            lastHeard = Target;
        }
        // Only a closing shot can whistle past the listener. Each ball gets one chance.
        heardShots.RemoveWhere(b => !World.Balls.Contains(b));
        foreach (var ball in World.Balls)
        {
            if (ball.By == Player || heardShots.Contains(ball)) continue;
            var gap = Player.Position - ball.Position;
            if (gap.Length > 85 || gap.X * ball.Velocity.X + gap.Z * ball.Velocity.Z <= 0) continue;
            heardShots.Add(ball);
            Sound.At("passing_shot", ball.Position.ToScene(8), .48f,
                ball.Shot switch { Shot.Chain => .72f, Shot.Grape => 1.42f, _ => 1 });
        }
        if (Player.Ready && !wasReady && fight is not null) Sound.Play("guns_ready");
        else if ((int)Player.Loaded > gunsLoaded && fight is not null) Sound.Play("gun_loaded");
        (wasReady, gunsLoaded) = (Player.Ready, (int)Player.Loaded);

        if (Angles.Between(World.Wind.From, toldWind) > 22)
        {
            toldWind = World.Wind.From;
            Sound.Play("wind_shift", 0.8f);
            hud!.Tell($"The wind has gone round to the {Compass(toldWind)}", 1);
        }

        if (storm is not null && !stormTold && (storm.Position - Player.Position).Length - storm.Radius < career.LookoutRange)
        {
            stormTold = true;
            Sound.At("thunder_2", StormSoundPosition(storm), 0.65f);
            hud!.Tell($"A storm to the {Compass((storm.Position - Player.Position).Bearing)}. Steer clear, or take in sail", 3);
        }
        else if (storm is null) stormTold = false;

        if (asked)
        {
            if (fight is null && World.Tick % 30 == 0) hud!.Tell("Give the crew a moment to clear the decks", 1);
            asked = fight is null && World.Tick % 30 != 0;
        }
    }

    private Vector3 StormSoundPosition(Storm storm)
    {
        var offset = storm.Position - Player.Position;
        var length = offset.Length;
        if (length < 1) return Player.Position.ToScene(28);
        var reach = Math.Min(length, 320);
        return (Player.Position + offset * (reach / length)).ToScene(28);
    }

    /// <summary>What lies in the ship's path, in time to turn: land and exposed reef rocks for everyone, shallows for deeper hulls, and storm danger.</summary>
    public string? Danger()
    {
        var chart = career.Rules.Chart;
        if (chart.RockAhead(Player.Position, Player.Heading, 168, Player.Class.Length * 0.45) is { } rock)
            return $"Reef rocks ahead ({rock.Name})!";
        for (var i = 1; i <= 12; i++)
        {
            var spot = Player.Position + Vec2.FromBearing(Player.Heading, i * 14);
            if (chart.FromShore(spot) < Player.Class.Length * 0.5) return career.Offing is null ? "Land ahead!" : null;
            if (Player.Class.Draught != Draught.Shallow && chart.FromShoal(spot) < 0) return "Shoals ahead!";
        }

        if (Player.InShoals && Player.Class.Draught != Draught.Shallow) return "In the shallows!";
        if (career.ChartEdgeWarning() is { } edge) return edge;
        if ((World.Weather?.Fury(Player.Position) ?? 0) > 0.25)
            return Player.Sail == Sail.Full ? "Storm! Take in sail" : "In the storm · keep clear of shoals";
        return null;
    }

    public void Learn(string lesson) => Options.Learn(lesson);

    public static string Compass(double bearing) => NavalHud.Compass(bearing);

    // The view

    protected override Vector3 Focus(float delta)
    {
        var me = ViewOf(Player).Position;
        var foe = World.Engagement?.Opponents.Where(o => o.Fate != Fate.Sunk).MinBy(Gap);
        // At close range frame the rigging as well as the hull, even after changing ships.
        var length = (float)Player.Class.Length;
        Rig.DistanceLimits = new Vector2(Mathf.Max(90, length * 2.35f), 620);
        var close = foe is null ? Mathf.Clamp(Mathf.InverseLerp(270, Rig.DistanceLimits.X, Rig.Distance), 0, 1) : 0;
        Rig.FocusHeight = Mathf.Lerp(Rig.FocusHeight, length * 0.26f * close, 1 - Mathf.Exp(-delta * 3));
        var towards = foe is not null ? (foe.Position.ToScene() - me) * 0.5f : Vec2.FromBearing(Player.Heading, 55 * (1 - close)).ToScene();
        var rate = foe is not null ? 2.2f : close > 0 ? 3f : 1.1f;
        ahead = ahead.Lerp(towards with { Y = 0 }, 1 - Mathf.Exp(-delta * rate));
        Rig.Framing = career.Scene is Boarding or Repel ? 130 : foe is null ? null : Rig.ToSeeBoth((foe.Position - Player.Position).ToScene());
        if (!Rig.ChaseMode) Rig.Tilt = foe is null ? 40 : 46;
        return me + ahead;
    }

    protected override void ShowHud(float delta)
    {
        smoke.Drift(Vec2.FromBearing(World.Wind.From + 180, 6 * World.Wind.Strength).ToScene(), Frozen ? 0 : delta);
        shots.Show(World.Balls);
        wreckage.Show(World.Engagement?.Flotsam ?? [], Clock);
        if (Target is { } t && (World.Find(t.Id) != t || t.Fate == Fate.Sunk || Gap(t) > Sight * 1.15)) Target = null;
        if (World.Engagement is { } fight && (Target is null || !fight.Opponents.Contains(Target))) Target = fight.Opponents.Where(o => o.Fate != Fate.Sunk).MinBy(Gap);

        arcs.Visible = World.Engagement is not null || Target is not null && Gap(Target) < Math.Max(260, Player.ShotRange(World.Tuning.Gunnery, Player.Shot));
        if (arcs.Visible) arcs.Show(ViewOf(Player), World.Tuning.Gunnery, Target is not null && World.Bears(Player, Target) && Gap(Target) < Player.ShotRange(World.Tuning.Gunnery, Player.Shot));

        ShowFort();
        ShowNames();

        if (hud!.Visible) hud!.Show(delta);
    }

    private void ShowNames()
    {
        // Give the selected ship and pursuers first claim on the space above the fleet.
        // Stable order within each group prevents names flickering when two ships cross.
        labels.Clear();
        var crowded = InSight.Skip(4).Any();
        var screen = GetViewport().GetVisibleRect();
        var scale = screen.Size.Y / 900f;
        foreach (var ship in World.Ships.OrderBy(s => s == Target ? 0 : Hunting(s) ? 1 : 2))
        {
            if (ship.IsBattery) continue;
            var view = ViewOf(ship);
            view.Livery = LookOf(ship).Livery;
            var vessel = career.VesselOf(ship);
            var hunting = vessel is not null && Hunting(ship);
            if (!view.Visible || ship == Player || ship.Fate == Fate.Sunk || Gap(ship) > 520 && ship != Target && !hunting)
            {
                view.Tag = "";
                continue;
            }

            var prize = career.PrizeOf(ship) ?? career.AwayPrize(ship);
            var name = vessel is null ? prize?.Name ?? career.NameOf(ship) : (hunting ? "▲ " : ship == Target ? "◆ " : career.Concerning(vessel) is not null ? "★ " : "") + vessel.Name;
            var detail = vessel is null ? prize is not null && career.Skipper(prize) is { } captain ? $"Capt. {captain.Name}" : "your prize" : crowded && !hunting && ship != Target && ship.Fate == Fate.Afloat ? ""
                : $"{(vessel.Trade == Trade.Pirate ? "Pirate" : $"{Career.Adjective(vessel.Nation)} {vessel.Trade.ToString().ToLowerInvariant()}")}{(ship.Fate == Fate.Struck ? ", surrendered" : hunting ? World.Captains.Any(c => c.Ship == ship && c.Goal == Goal.Flee) ? ", running from you" : ", after you" : World.Captains.Any(c => c.Ship == ship && c.Quarry is not null) ? ", after your convoy" : "")}";
            if (vessel is not null && career.RivalOf(vessel) is { } rival && career.RivalIntel(rival) is not null)
                detail = $"{career.Profile(rival).Name}{(hunting ? " · pursuing" : "")}";
            var size = new Vector2(24 + 11 * Math.Max(name.Length, detail.Length), detail.Length == 0 ? 32 : 59) * scale;
            var box = new Rect2(Rig.OnScreen(view.TagPosition) - size / 2, size);
            if (!screen.Encloses(box) || hud!.Covers(box) || labels.Exists(other => other.Intersects(box)))
            {
                view.Tag = "";
                continue;
            }
            labels.Add(box);
            view.TagColour = hunting ? new Color("ffb59b") : ship == Target ? new Color("ffe28a") : Ui.Paper;
            view.Tag = detail.Length == 0 ? name : $"{name}\n{detail}";
        }
    }
}
