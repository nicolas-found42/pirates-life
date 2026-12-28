using Godot;

namespace OnTheAccount.Game;

/// <summary>Start screen: pick a prototype. `-- --scene=handling` opens one directly.</summary>
public partial class Main : Control
{
    private static readonly (string Key, string Title, string Question, Func<Node> Make)[] Prototypes =
    [
        ("handling", "Steering with the wind", "Is it fun with no enemies around?", () => new Handling()),
        ("switch", "From travel to battle", "Does it feel natural on one sea, or confusing?", () => new PaceSwitch()),
        ("duel", "One duel", "Is it still interesting the tenth time?", () => new ShipDuel()),
        ("boarding", "Boarding", "Does a one-minute choice feel like a fitting end to a fight?", () => new BoardingScene()),
    ];

    private static bool started;

    public override void _Ready()
    {
        Controls.Register();
        AddChild(new ColorRect { Color = new Color("173a45"), AnchorRight = 1, AnchorBottom = 1 });
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        this.Panel(LayoutPreset.Center).AddChild(column);
        column.Text("On the Account", 44);
        column.Text("Stage 0 prototypes", 20, Ui.Faded);
        foreach (var (_, title, question, make) in Prototypes)
            column.Button($"{title}\n{question}", () => Open(make));
        column.GetChildren().OfType<Button>().First().GrabFocus();

        if (started) return;
        started = true;
        DevCapture.AttachIfRequested(GetTree());
        var wanted = DevCapture.Argument("scene");
        var match = Prototypes.FirstOrDefault(p => p.Key == wanted);
        if (match.Make is not null) Callable.From(() => Open(match.Make)).CallDeferred();
    }

    private void Open(Func<Node> make)
    {
        var tree = GetTree();
        var next = make();
        tree.Root.AddChild(next);
        tree.CurrentScene = next;
        QueueFree();
    }
}
