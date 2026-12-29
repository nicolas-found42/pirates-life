using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Any scene of choices: a boarding, a mutiny, a cell or a beach. It knows nothing about the rules behind it.</summary>
public partial class SceneSheet(CareerStage stage) : CareerSheet(stage)
{
    private readonly IScene scene = stage.Career.Scene!;
    private ulong ready;

    private bool OnDeck => scene is Boarding or Repel;
    protected override string? Picture => scene.Title switch { "Marooned" => "scenes/marooned.jpg", "Taken prisoner" => "scenes/jail.jpg", "The crew comes aft" => "scenes/divide.jpg", _ => null };
    protected override string? Portrait => scene.Title switch { "Taken prisoner" => "jailer", "The crew comes aft" => "quartermaster", "Marooned" or "Taking the town" => null, _ => FoeCaptain() };
    protected override string Title => scene.Now?.Heading ?? scene.Title;
    protected override string Subtitle => scene switch
    {
        Boarding b => $"{b.Title}.  Your men: {b.Reserve + b.Across}{(b.Across > 0 ? $", {b.Across} across" : "")}.  Theirs: {b.TheirMen}.",
        Repel r => $"{r.Title}.  Your men: {r.YourMen}.  Theirs: {r.TheirMen}.",
        _ => scene.Title,
    };
    protected override bool CanGoBack => false;
    protected override (float Left, float Right) Place => (OnDeck ? 0.52f : scene.Title == "Taking the town" ? 0.42f : 0.47f, 0.975f);

    private string? FoeCaptain()
    {
        if (Career.FacingSubscriber is { } subscriber)
            return subscriber switch
            {
                Subscriber.Insurer => "merchant", Subscriber.Silver => "captain_proud",
                Subscriber.Banker => "captain_cautious", Subscriber.Paymaster => "captain_wily", _ => "captain_ruthless",
            };
        var her = Career.World.Ships.Where(s => Career.VesselOf(s) is not null).MinBy(Stage.Gap);
        return her is null ? null : $"captain_{Career.VesselOf(her)!.Temper switch { "hunter" => "ruthless", var temper => temper }}";
    }

    public override void Back() => Pile.Open(new PauseSheet(Stage));

    protected override void Fill()
    {
        if (scene.Now is not { } now) return;
        // A press meant for the guns mustn't choose something.
        if (ready == 0) ready = Time.GetTicksMsec() + 600;
        Write(now.Story, 20);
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
        if (Time.GetTicksMsec() < ready || Career.Scene != scene) return;
        if (OnDeck && key is not ("yield" or "sheer" or "withdraw" or "terms")) Sound.Play("clash", 0.8f);
        var subscriber = Career.FacingSubscriber;
        Career.Choose(key);
        if (Career.Scene == scene)
        {
            Refresh();
            return;
        }

        if (scene is Boarding { Result.Won: true } or Repel { Result.End: RepelEnd.TookHer or RepelEnd.ThrownBack }) Sound.Play("cheer");
        Pile.Close(this);
        if (subscriber is { } id && Career.Scene is null && Career.World.Engagement is null)
            Pile.Open(new AccountSheet(Stage, id));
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
    protected override string Subtitle => $"{Career.Adjective(Spoils.Nation)} {Spoils.Ship.Class.Called}, hull {Spoils.Ship.Hull:P0}, sails {Spoils.Ship.Sails:P0}, {Spoils.Ship.Guns} guns. {Spoils.Gold:N0} pesos were aboard, and they are in the chest.";
    protected override bool CanGoBack => false;
    protected override (float Left, float Right) Place => (0.42f, 0.975f);

    public override void Back() => Pile.Open(new PauseSheet(Stage));

    protected override void Fill()
    {
        if (Career.Spoils is null) return;
        if (Career.PrizeSpecialist is { } specialist)
        {
            Write(Career.OfficerReport(specialist), 17);
            Choice($"Invite {specialist.Name} to join you · {FleetSheet.OfficerTitle(specialist.Job)}\n{FleetSheet.OfficerBenefit(specialist.Job)}. No signing fee.",
                () => Say(Career.SignSpecialist(), "stamp"), Career.CannotSignSpecialist);
            Rule();
        }
        Write($"Your hold: {Career.Laden:0} of {Career.Hold:0} tons, {Career.Room:0} free.", 18, Career.Room < 1 ? Ui.Red : Ui.Ink);
        foreach (var good in Career.Goods)
        {
            var (hers, yours) = (Spoils.Cargo.GetValueOrDefault(good), Career.Company.Cargo[good]);
            if (hers < 0.5 && yours < 0.5) continue;
            var row = Row();
            row.Text(Career.Rules.Data.Goods[good].Name, 20).CustomMinimumSize = new Vector2(130, 0) * Ui.Scale;
            var figures = row.Text($"hers {hers:0}, yours {yours:0} t", 18);
            figures.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            Move(row, "Take all", hers >= 0.5, good, hers);
            Move(row, "Take 10", hers >= 0.5, good, 10);
            Move(row, "Leave 10", yours >= 0.5, good, -10);
        }

        if (Spoils.Volunteers > 0) Choice($"Take on her men: {Spoils.Volunteers} would join you", () => Say(Career.TakeMen(Spoils.Volunteers), "stamp"), Career.Berths == 0 ? "Your ship has no room for more men." : null);
        if (Spoils.Held > 0)
        {
            Write($"You gave them terms, and {Spoils.Held:N0} pesos are theirs to keep.", 18);
            Choice($"Take the {Spoils.Held:N0} pesos as well\nBreaks your word, and people will hear of it", () => Say(Career.BreakTerms()));
        }

        Rule();
        var kind = Spoils.Ship.Class;
        Choice($"Keep her\n{kind.MinCrew} of your men sail her in your wake, cargo and all, until you sell her or make her your flagship", () => Decide(PrizeFate.Keep), Career.CannotKeep);
        Choice("Sink her\nWhat you haven't taken goes down with her", () => Decide(PrizeFate.Sink));
        Choice($"Let her go\n{Career.Of(Spoils.Nation)} will think a little better of you, and her people will say you spared them", () => Decide(PrizeFate.LetGo));
        if (Career.State.Flag.Kind == Colours.Red) Choice("No quarter\nWhat the red flag promises. You would be feared far more, and believed far less", () => Decide(PrizeFate.NoQuarter));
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
