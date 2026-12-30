using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Any scene of choices: a boarding, a mutiny, a cell or a beach. It knows nothing about the rules behind it.</summary>
public partial class SceneSheet(CareerStage stage) : CareerSheet(stage)
{
    private readonly IScene scene = stage.Career.Scene!;
    private ulong ready;

    public override void _EnterTree()
    {
        switch (scene)
        {
            case FaceOff: Sound.Play("clash", .6f); break;
            case Boarding or Repel: Sound.Play("grapple", .6f); break;
            case { Title: "Taking the town" }: Sound.Play("sighted", .46f, .9f); break;
            case { Title: "Marooned" }: Sound.Play("splash_2", .65f); break;
            case { Title: "Taken prisoner" }: Sound.Play("stamp", .75f, .72f); break;
            case { Title: "The crew comes aft" }: Sound.Play("watch_alarm", .65f); break;
        }
    }

    private int Edge => scene switch
    {
        Boarding b => b.RoundsWon - b.RoundsLost,
        FaceOff f => f.Won - f.Lost,
        Repel r => r.RoundsWon - r.RoundsLost,
        _ => 0,
    };

    private ConfrontationBrief Brief => Career.ConfrontationSummary(scene);
    private bool OnDeck => scene is Boarding or Repel;
    protected override string? Picture => scene is FaceOff { Practice: true } ? "scenes/governor.jpg"
        : scene.Title switch { "Marooned" => "scenes/marooned.jpg", "Taken prisoner" => "scenes/jail.jpg", "The crew comes aft" => "scenes/divide.jpg", _ => null };
    protected override string? Portrait => Brief.PortraitKey;
    protected override string Title => scene.Now?.Heading ?? scene.Title;
    private int? previousEdge;

    private string EncounterVenue => scene switch
    {
        Boarding b => $"Boarding deck · {b.Title}",
        Repel r => $"Your quarterdeck · {r.Title}",
        FaceOff { Practice: true } => Career.State.InPort is { } port
            ? $"Governor’s hall at {Career.PlaceName(port)}"
            : "Practice salle",
        FaceOff when Career.FacingSubscriber is { } sub => Career.State.InPort is { } port
            ? $"Shore reckoning at {Career.PlaceName(port)} · {Career.SubscriberName(sub)}"
            : $"Quarterdeck reckoning · {Career.SubscriberName(sub)}",
        FaceOff => "Quarterdeck",
        _ => scene.Title,
    };

    protected override string Subtitle => scene switch
    {
        Boarding b => $"{b.Title} · {b.Across} across · {b.Reserve} in reserve · {b.TheirMen} defending · Lost {b.YourLosses}/{b.TheirLosses} · Rounds {b.RoundsWon}–{b.RoundsLost} (first to {b.RoundsToWin})",
        Repel r => $"Your deck · {r.Title} · Your men {r.YourMen} · Theirs {r.TheirMen} · Lost {r.YourLosses}/{r.TheirLosses} · Rounds {r.RoundsWon}–{r.RoundsLost} (first to {r.RoundsToWin})",
        FaceOff f => $"{f.Title} · Exchanges {f.Won}–{f.Lost} (first to 2) · Position {f.Advantage:+0%;-0%;0%}",
        _ => scene.Title,
    };
    protected override bool CanGoBack => false;
    protected override (float Left, float Right) Place => (OnDeck ? 0.52f : scene.Title == "Taking the town" ? 0.42f : 0.47f, 0.975f);

    public override void Back() => Pile.Open(new PauseSheet(Stage));

    protected override void Fill()
    {
        if (scene.Now is not { } now) return;
        // A press meant for the guns mustn't choose something.
        if (ready == 0) ready = Time.GetTicksMsec() + 600;
        var brief = Brief;
        if (scene is FaceOff { Practice: true } || scene is FaceOff && Career.FacingSubscriber is not null)
            Write($"Venue · {EncounterVenue}", 16, Ui.Faded);
        else if (brief.Venue is { } venue)
            Write(brief.Light is { } light ? $"{venue} · {light}" : venue, 17, Ui.Soft);
        if (scene is Boarding or Repel or FaceOff)
        {
            var edge = Edge;
            var swung = previousEdge is { } prior && prior != edge;
            var stance = edge > 0 ? "Advantage: you have the upper hand"
                : edge < 0 ? "Advantage: opponent presses you"
                : "Advantage: evenly matched";
            if (swung)
                stance += edge > previousEdge ? " (momentum shifted your way)" : " (reversal — momentum turned against you)";
            Write(brief.PortraitCaption, 15, Ui.Faded);
            Write(brief.KitSummary, 16, brief.HasUpgradedKit ? Ui.Green : Ui.Faded);
            Write(stance, 17, edge > 0 ? Ui.Green : edge < 0 ? Ui.Red : Ui.Soft);
        }
        if (scene is Boarding board)
        {
            var coverTag = board.IsCovered
                ? $"Retreat covered ({board.Reserve}/{board.CoverRequired} reserve)"
                : $"Retreat UNCOVERED ({board.Reserve}/{board.CoverRequired} reserve needed)";
            var loneTag = (board.Across == 1 ? " · Last hand across!" : "")
                + (board.TheirMen == 1 ? " · Last defender standing!" : "");
            Write($"Clock paused while ordering · {coverTag}{loneTag}", 15, board.IsCovered ? Ui.Faded : Ui.Red);
        }
        Write(now.Story, 20);
        if (OnDeck) Coach("boarding", "Compare your party with the defenders. Keep at least 30% in reserve to cover a retreat or reinforce after the rush.");
        for (var i = 0; i < now.Choices.Count; i++)
        {
            var choice = now.Choices[i];
            var odds = choice.Odds is null ? "" : Figures ? $":  {choice.Odds}, {choice.Chance:P0}" : $":  {choice.Odds}";
            var text = $"{i + 1}   {choice.Label}{odds}\n{choice.Detail}{(Figures && choice.Workings is { } workings ? $"\n{workings}" : "")}";
            Choice(text, () => Choose(choice.Key), choice.Closed);
        }

        Foot.Say("1 to 4, or arrows and Enter  choose      [detail]  show the figures", "D-pad  move      {A}  choose      [detail]  show the figures");
    }

    public override void _Process(double delta)
    {
        if (!Visible || scene.Now is not { } now) return;
        for (var i = 0; i < now.Choices.Count && i < 4; i++)
            if (Input.IsActionJustPressed($"choice_{i + 1}") && now.Choices[i].Closed is null)
            {
                Choose(now.Choices[i].Key);
                return;
            }
    }

    private void Choose(string key)
    {
        if (Time.GetTicksMsec() < ready || Career.Scene != scene || scene.Now is not { } before ||
            !before.Choices.Any(choice => choice.Key == key && choice.Closed is null)) return;
        var subscriber = Career.FacingSubscriber;
        var edge = Edge;
        if (OnDeck) Stage.Learn("shore-boarding");
        previousEdge = edge;
        Career.Choose(key);
        if (CueAfterChoice(key, before, edge) is { } cue) Sound.Play(cue, .62f);
        if (Career.Scene == scene)
        {
            Refresh();
            return;
        }

        if (scene is Boarding { Result: { } result })
            Stage.TellShoreOutcome(string.Join(" ", result.Story.TakeLast(2)));
        else if (scene is Repel { Result: { End: RepelEnd.CutFree or RepelEnd.ThrownBack } repelResult })
            Stage.TellShoreOutcome(string.Join(" ", repelResult.Story.TakeLast(2)));
        else if (scene is Repel { Result: { } otherRepel } && Career.Spoils is null)
            Stage.TellShoreOutcome(string.Join(" ", otherRepel.Story.TakeLast(1)));
        else if (scene is FaceOff { Result: { } faceOff } && Career.Spoils is null && subscriber is null)
            Stage.TellShoreOutcome(faceOff.End switch
            {
                FaceOffEnd.Escape => $"{scene.Title}: opponent escaped ({faceOff.Won}–{faceOff.Lost}).",
                FaceOffEnd.Deal => $"{scene.Title}: settled on terms ({faceOff.Won}–{faceOff.Lost}).",
                FaceOffEnd.Release => $"{scene.Title}: spared without terms ({faceOff.Won}–{faceOff.Lost}).",
                _ => $"{scene.Title}: resolved ({faceOff.Won}–{faceOff.Lost}).",
            });
        Pile.Close(this);
        if (scene.Title == "Taking the town" && Stage.Career.LastTownVictory is { } town)
        {
            Stage.Career.DismissTownVictory();
            Pile.Open(new TownAftermathSheet(Stage, town));
        }
        else if (subscriber is { } id && Career.Scene is null && Career.World.Engagement is null)
            Pile.Open(new AccountSheet(Stage, id));
    }

    private string? CueAfterChoice(string key, SceneStep before, int edge)
    {
        if (scene.Title == "Taking the town")
        {
            if (ReferenceEquals(before, scene.Now)) return null;
            return scene.Now?.Heading switch
            {
                "Set terms" => "encounter_gain",
                "Back to the ships" => "shore_retreat",
                null => null,
                _ when key == "land" => "assault_order",
                _ => "page",
            };
        }

        if (scene is Boarding { Result.End: BoardingEnd.Yielded or BoardingEnd.CapturedOnTerms })
        {
            if (Career.Spoils is not null) Stage.HeardNegotiatedPrize();
            return "audience_peace";
        }

        // The prize or succeeding captivity sheet owns its own one-shot.
        if (Career.Spoils is not null) return null;
        return scene switch
        {
            Boarding { Result.End: BoardingEnd.Withdrew } => "shore_retreat",
            Boarding { Result.End: BoardingEnd.ThrownBack } => "encounter_loss",
            Boarding { Result.End: BoardingEnd.ShipLost } => null,
            Boarding { Result.Won: true } => "encounter_gain",
            Repel { Result.End: RepelEnd.CutFree } => "shore_retreat",
            Repel { Result.End: RepelEnd.GaveUp } => "sail_reef",
            Repel { Result.End: RepelEnd.ShipLost } => null,
            Repel { Result.End: RepelEnd.TookHer or RepelEnd.ThrownBack } => "encounter_gain",
            FaceOff { Result.End: FaceOffEnd.Escape or FaceOffEnd.Release } => "shore_retreat",
            FaceOff { Result.End: FaceOffEnd.Deal or FaceOffEnd.Settle } => "audience_peace",
            FaceOff { Result: not null } => "encounter_gain",
            Boarding or Repel or FaceOff when Edge != edge => Edge > edge ? "encounter_gain" : "encounter_loss",
            Boarding or Repel or FaceOff when !ReferenceEquals(before, scene.Now) => "page",
            _ => null,
        };
    }
}

/// <summary>What was lost, why, and what comes next. The way back to sea starts here.</summary>
public partial class LossSheet(CareerStage stage) : CareerSheet(stage)
{
    private readonly LossReport loss = stage.Career.Loss!;

    protected override string? Picture => loss.Title == "Marooned" ? "scenes/marooned.jpg" : loss.Title.StartsWith("A prisoner") ? "scenes/jail.jpg" : null;
    protected override string Title => loss.Title;
    protected override string Subtitle => loss.Why;
    protected override bool CanGoBack => false;

    public override void _EnterTree() => Sound.Play("sting_defeat");

    protected override void Fill()
    {
        if (loss.Days > 0) Write($"{loss.Days} days passed · {Career.Date:d MMMM yyyy}", 17, Ui.Faded);
        Write("What you lost", 22);
        foreach (var gone in loss.Lost) Write($"•  {gone}", 19);
        if (loss.Next is { } next)
        {
            Rule();
            Write("What you still have", 22);
            Write(next, 19);
        }

        Rule();
        Choice("Go on", () =>
        {
            Career.AcknowledgeLoss();
            Pile.Close(this);
        });
        Foot.Say("Enter  go on", "{A}  go on");
    }
}

/// <summary>A captured ship: what to take and what becomes of her.</summary>
public partial class PrizeSheet(CareerStage stage) : CareerSheet(stage)
{
    private Spoils Spoils => Career.Spoils!;

    protected override string Picture => "scenes/prize.jpg";
    protected override string Title => $"The {Spoils.Name} is yours";
    protected override string Subtitle => $"{Career.Adjective(Spoils.Nation)} {Spoils.Ship.Class.Called}, hull {Spoils.Ship.Hull:P0}, sails {Spoils.Ship.Sails:P0}, {Spoils.Ship.Guns} guns. {(Spoils.Held > 0 ? $"{Spoils.Gold:N0} pesos taken to the chest ({Spoils.Held:N0} left under terms; now {Career.Company.Chest:N0} pesos)." : $"{Spoils.Gold:N0} pesos credited to the chest (now {Career.Company.Chest:N0} pesos).")}";
    protected override bool CanGoBack => false;
    protected override (float Left, float Right) Place => (0.42f, 0.975f);

    public override void Back() => Pile.Open(new PauseSheet(Stage));

    protected override void Fill()
    {
        if (Career.Spoils is null) return;
        if (Spoils.Outcome is { } outcome)
            Write(outcome, 17, Ui.Green);
        if (Spoils.RivalPrize)
            Write("This share comes from money aboard the prize. The rival's fortune ashore stays ashore.", 16, Ui.Faded);
        foreach (var nation in Career.Crowns.Where(n => Career.With(n).Rank == 0 && Career.AtWar(n, Spoils.Nation)))
            if (Career.GovernorRecommendation(nation) is { } haven)
                Choice($"Chart {Career.PlaceName(haven)} for a commission\n{Career.State.Ports[haven].Governor} can hear your petition after you settle the prize.",
                    () => Pile.Open(new ChartSheet(Stage, destination: haven)));
        if (Career.PrizeSpecialist is { } specialist)
        {
            Write($"Specialist passenger aboard · Roster {Career.State.Officers.Count}/{OnTheAccount.Sim.Career.OfficerCapacity} (unique jobs; declining still lets you decide the prize).", 16, Ui.Faded);
            Write($"{specialist.Name} · {FleetSheet.OfficerTitle(specialist.Job)} (skill {specialist.Skill}/3, {specialist.Temperament}) · {Career.OfficerReport(specialist)}", 17);
            var effect = Career.SpecialistEffect(specialist);
            var benefit = effect.Length > 0 ? effect : FleetSheet.OfficerBenefit(specialist.Job) + ".";
            Choice($"Invite {specialist.Name} to join you · {FleetSheet.OfficerTitle(specialist.Job)}\n{benefit} No signing fee.",
                () => Say(Career.SignSpecialist(), "stamp"), Career.CannotSignSpecialist);
            Rule();
        }
        Write($"Your hold: {Career.Laden:0.##} of {Career.Hold:0.##} tons, {Career.Room:0.##} free.", 18, Career.Room < 1 ? Ui.Red : Ui.Ink);
        var prizeCargoTons = Career.Goods.Sum(g => Spoils.Cargo.GetValueOrDefault(g));
        if (prizeCargoTons >= 0.01)
            Choice($"Strip prize cargo into free hold\nTakes highest-value goods first up to {Career.Room:0.##} t free",
                () => Say(Career.TakeAllPrizeCargo(), "gun_loaded"), Career.Room < 0.01 ? "Your hold is full." : null);
        foreach (var good in Career.Goods)
        {
            var (hers, yours) = (Spoils.Cargo.GetValueOrDefault(good), Career.Company.Cargo[good]);
            if (hers < 0.01 && yours < 0.01) continue;
            var row = Row();
            row.Text(Career.Rules.Data.Goods[good].Name, 20).CustomMinimumSize = new Vector2(130, 0) * Ui.Scale;
            var figures = row.Text($"hers {hers:0.##}, yours {yours:0.##} t", 18);
            figures.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            Move(row, "Take all", hers >= 0.01, good, hers);
            Move(row, "Take 10", hers >= 0.01, good, 10);
            Move(row, "Leave 10", yours >= 0.01, good, -10);
        }

        if (Spoils.Fittings.Count > 0)
            Write($"Fittings kept with the prize · {string.Join(", ", Spoils.Fittings.Select(Career.FittingName))}", 17);
        if (Spoils.Ship.Guns > 0)
        {
            var transfer = Career.PrizeGunTransfer;
            Write($"Mounted guns · yours {Career.Player.Guns}/{Career.Flagship.Guns} · prize {Spoils.Ship.Guns}", 17);
            Choice(transfer > 0 ? $"Take {transfer} guns into open mounts\nLeaves {Spoils.Ship.Guns - transfer} aboard the prize" : "Take guns",
                () => Say(Career.TakePrizeGuns(), "gun_loaded"), transfer == 0 ? "Your flagship has no open mounts." : null);
        }
        Write(Career.PrizeDeclineSummary(), 16, Ui.Faded);
        if (Spoils.Volunteers > 0)
        {
            var recruits = Math.Min(Career.Berths, Spoils.Volunteers);
            var onDeck = Math.Min(recruits, Math.Max(0, Career.BerthLimit - (int)Career.Player.Crew));
            Choice($"Take on {recruits} of {Spoils.Volunteers} willing hands\n{onDeck} on deck · {recruits - onDeck} in reserve",
                () => Say(Career.TakeMen(recruits), "stamp"), recruits == 0 ? "Your ship has no room for more men." : null);
        }
        if (Spoils.Held > 0)
        {
            Write($"You gave them terms, and {Spoils.Held:N0} pesos are theirs to keep.", 18);
            Choice($"Take the {Spoils.Held:N0} pesos as well\nBreaks your word, and people will hear of it", () => Say(Career.BreakTerms()));
        }

        Rule();
        Write($"Fleet · {Career.FleetCount}/{OnTheAccount.Sim.Career.FleetCapacity} · 1 flagship, {Career.State.Prizes.Count} alongside, {Career.State.Cruises.Count} away, {Career.HideoutGuards.Count()} guarding home.", 17);
        if (Career.QuotePrizeKeep() is { } keepForecast)
            Write(keepForecast.Summary, 16, keepForecast.MissingHands > 0 || keepForecast.FleetFull ? Ui.Red : Ui.Faded);
        Write("Minimum crew follows hull class regardless of damage. Prizes trailing over 70 m off station are towed forward.", 15, Ui.Faded);
        Choice($"Keep her\n{Career.PrizeFatePreview(PrizeFate.Keep)}", () => Decide(PrizeFate.Keep), Career.CannotKeep);
        Choice($"Sink her\n{Career.PrizeFatePreview(PrizeFate.Sink)}", () => Decide(PrizeFate.Sink));
        Choice($"Let her go\n{Career.PrizeFatePreview(PrizeFate.LetGo)}", () => Decide(PrizeFate.LetGo));
        if (Career.State.Flag.Kind == Colours.Red)
            Choice($"No quarter\n{Career.PrizeFatePreview(PrizeFate.NoQuarter)}", () => Decide(PrizeFate.NoQuarter));
        Foot.Say("Arrows and Enter, or the mouse", "D-pad  move      {A}  choose");
    }

    private void Move(Node row, string text, bool open, Good good, double tons)
    {
        var button = row.Button(text, () => Say(Career.TakeCargo(good, tons), "gun_loaded"), 17);
        button.Disabled = !open;
        if (button is InkButton ink) ink.SetCompact(86 * Ui.Scale);
    }

    private void Decide(PrizeFate fate)
    {
        var reply = Career.DecidePrize(fate);
        if (!reply.Done)
        {
            Say(reply);
            return;
        }

        Sound.Play(fate is PrizeFate.Sink or PrizeFate.NoQuarter ? "sink" : "sail_set");
        Pile.Close(this);
    }
}
