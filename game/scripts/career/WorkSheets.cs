using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Which flag to fly, and what people make of your name.</summary>
public partial class ColoursSheet(CareerStage stage) : CareerSheet(stage)
{
    protected override string Title => "Colours";
    protected override string Subtitle => $"You are flying {Flown(Career)}.";
    protected override (float Left, float Right) Place => (0.47f, 0.975f);

    public static string Flown(Career career) => career.State.Flag switch
    {
        { Kind: Colours.Black } => "the black flag", { Kind: Colours.Red } => "the red flag", { Kind: Colours.Own } => "your own colours",
        var flag => $"the {Career.Adjective(flag.Nation)} flag{(career.FalseColours ? ", and have no right to" : "")}",
    };

    protected override void Fill()
    {
        Stage.Learn("colours");
        Reputation();
        Rule();
        Raise(new Ensign(Colours.Own), "Your own colours");
        foreach (var nation in Career.Crowns) Raise(new Ensign(Colours.Nation, nation), $"The {Career.Adjective(nation)} flag");
        Raise(new Ensign(Colours.Black), "The black flag");
        Raise(new Ensign(Colours.Red), "The red flag");
        Rule();
        Choice("Close", Back);
        Foot.Say("Enter  raise      [detail]  show the figures      Esc  close", "{A}  raise      [detail]  show the figures      {B}  close");
    }

    private void Raise(Ensign flag, string name)
    {
        var flying = Career.State.Flag == flag;
        var button = Choice($"{name}\n{Career.Meaning(flag)}", () =>
        {
            var reply = Career.Hoist(flag);
            Say(reply, "sail_set");
            if (reply.Done) Pile.Close(this);
        }, flying ? "Flying now." : null);
        (button.Icon, button.ExpandIcon) = (Flags.Of(flag), true);
        button.AddThemeConstantOverride("icon_max_width", (int)(62 * Ui.Scale));
        button.AddThemeConstantOverride("h_separation", 14);
    }
}

/// <summary>Chooses who governs a town, for a captain a nation trusts that far.</summary>
public partial class NamingSheet(CareerStage stage) : CareerSheet(stage)
{
    private string? port;

    protected override string Picture => "scenes/governor.jpg";
    protected override string Title => port is null ? "Name a governor" : $"A governor for {Career.PlaceName(port)}";
    protected override string Subtitle => port is null ? "Which town needs a new man?" : "He sails at once, and takes over when he gets there.";

    public override void Back()
    {
        if (port is null) base.Back();
        else
        {
            port = null;
            Refresh();
        }
    }

    protected override void Fill()
    {
        if (port is { } town)
        {
            void Send(Leaning leaning, string text) => Choice(text, () =>
            {
                Say(Career.NameGovernor(town, leaning), "stamp");
                port = null;
            }, Career.NoNaming(town));
            Send(Leaning.Trader, "A merchant\nThe town grows richer, and its merchant pays more");
            Send(Leaning.Soldier, "A soldier\nMore men in the fort, and more guns");
            Send(Leaning.Friend, "A friend of yours\nHis work pays a quarter more");
        }
        else
            foreach (var key in Career.Rules.Data.Towns.Where(t => t.Value.Nation == Career.Here!.Nation).Select(t => t.Key).OrderBy(Career.PlaceName))
            {
                var now = Career.State.Ports[key];
                Choice($"{Career.PlaceName(key)}\n{now.Governor}{now.Leaning switch { Leaning.Trader => ", a merchant", Leaning.Soldier => ", a soldier", Leaning.Friend => ", a friend of yours", _ => "" }}", () =>
                {
                    port = key;
                    Hush();
                    Refresh();
                }, Career.NoNaming(key));
            }

        Rule();
        Choice(port is null ? "Done" : "Another town", Back);
        Foot.Say("Esc  back", "{B}  back");
    }
}
