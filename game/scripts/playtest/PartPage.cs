using Godot;

namespace OnTheAccount.Game;

/// <summary>Shown before each part of the playtest: what it asks, what to try and how to play it.</summary>
public partial class PartPage : Control
{
    public override void _Ready()
    {
        var (part, log) = (Playtest.Now, Playtest.Log!);
        var prototype = Prototypes.All[part.Key];
        var begun = log.Of(part).Seconds > 0;

        var column = this.Page(LayoutPreset.Center);
        column.CustomMinimumSize = new Vector2(860, 0);
        column.Text($"Part {log.Part + 1} of {Playtest.Guide.Parts.Length}", 18, Ui.Faded);
        column.Text(part.Title, 40);
        column.Text(part.Question, 24, Ui.Red);
        column.Text(part.Goal, 20);
        foreach (var hint in part.Tries)
        {
            var line = column.Text($"•  {hint}");
            line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }

        column.AddChild(new HSeparator());
        column.Hint(prototype.Keys, prototype.Pad, 18);
        column.AddChild(new HSeparator());
        if (begun) column.Text($"So far: {log.Progress(part)}", 18, Ui.Faded);

        List<Button> menu = [column.Button(begun ? "Carry on" : "Start", () => Playtest.Play(GetTree()))];
        if (begun) menu.Add(column.Button(Playtest.NextName, () => Playtest.Next(GetTree())));
        if (log.Part > 0) menu.Add(column.Button($"Go back to part {log.Part}", () => Playtest.GoTo(GetTree(), log.Part - 1)));
        menu.Add(column.Button("Save and stop for now", () => GetTree().ChangeSceneToFile("res://main.tscn")));
        Ui.Loop([.. menu]);
        menu[0].GrabFocus();
    }
}
