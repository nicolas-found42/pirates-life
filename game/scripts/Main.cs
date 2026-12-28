using Godot;

namespace OnTheAccount.Game;

/// <summary>
/// Start screen: run the playtest, or pick one prototype. `-- --scene=handling` opens a prototype directly,
/// and `--scene=playtest` picks up the playtest.
/// </summary>
public partial class Main : Control
{
    private static bool started;

    public override void _Ready()
    {
        Playtest.Running = false;
        if (!started)
        {
            Controls.Register();
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, new DeviceWatch());
        }

        var column = this.Page(LayoutPreset.Center);
        column.Text("On the Account", 44);
        column.Text("Stage 0 prototypes", 20, Ui.Faded);
        var parts = Playtest.Guide.Parts;
        List<Button> menu = [];
        if (Playtest.Log is not { } log)
            menu.Add(column.Button("Start the playtest\nAll four in order, then one page of questions. About an hour", () => Playtest.Start(GetTree())));
        else
        {
            menu.Add(column.Button(log.Finished ? "Change my answers\nThe playtest is finished and saved"
                : log.Part >= parts.Length ? "Continue the playtest\nNext: the questions"
                : $"Continue the playtest\nNext: part {log.Part + 1} of {parts.Length}, {parts[log.Part].Title.ToLowerInvariant()}", () => Playtest.Continue(GetTree())));
            menu.Add(StartOver(column));
        }

        column.Text("Or play one on its own", 16, Ui.Faded);
        foreach (var part in parts)
            menu.Add(column.Button(part.Title, () => Prototypes.Show(GetTree(), Prototypes.All[part.Key].Make())));
        menu.Add(column.Button("Quit", () => GetTree().Quit()));
        column.Hint("Arrows and Enter, or the mouse", "D-pad  move      {A}  choose", colour: Ui.Faded);
        Ui.Loop([.. menu]);
        menu[0].GrabFocus();

        if (started) return;
        started = true;
        DevCapture.AttachIfRequested(GetTree());
        var wanted = DevCapture.Argument("scene") ?? "";
        if (wanted == "playtest") Callable.From(() => Playtest.Continue(GetTree())).CallDeferred();
        else if (Prototypes.All.TryGetValue(wanted, out var match)) Callable.From(() => Prototypes.Show(GetTree(), match.Make())).CallDeferred();
    }

    /// <summary>Asks for a second press, because it leaves the saved answers behind.</summary>
    private Button StartOver(Node column)
    {
        var sure = false;
        Button button = null!;
        button = column.Button("Start the playtest over", () =>
        {
            if (sure) Playtest.Start(GetTree());
            sure = true;
            button.Text = "Press again to start over and drop the saved progress";
        });
        button.FocusExited += () => (sure, button.Text) = (false, "Start the playtest over");
        return button;
    }
}
