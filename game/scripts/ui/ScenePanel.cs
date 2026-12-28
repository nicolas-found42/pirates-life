using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>Shows any <see cref="IScene"/> as text and buttons. It knows nothing about what the scene is.</summary>
public partial class ScenePanel : VBoxContainer
{
    private readonly Label heading, story;
    private readonly GridContainer choices = new() { Columns = 2 };
    private readonly Action<string> choose;

    public ScenePanel(Action<string> choose)
    {
        this.choose = choose;
        AddThemeConstantOverride("separation", 10);
        heading = this.Text(size: 28);
        story = this.Text(size: 20);
        story.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        choices.AddThemeConstantOverride("h_separation", 8);
        choices.AddThemeConstantOverride("v_separation", 8);
        AddChild(choices);
    }

    public void Show(SceneStep step, bool figures)
    {
        (heading.Text, story.Text) = (step.Heading, step.Story);
        foreach (var old in choices.GetChildren())
        {
            choices.RemoveChild(old);
            old.QueueFree();
        }

        for (var i = 0; i < step.Choices.Count; i++)
        {
            var choice = step.Choices[i];
            var odds = choice.Closed is not null || choice.Odds is null ? "" : figures ? $":  {choice.Odds}, {choice.Chance:P0}" : $":  {choice.Odds}";
            var text = $"{i + 1}   {choice.Label}{odds}\n      {choice.Closed ?? choice.Detail}";
            if (figures && choice is { Closed: null, Workings: { } workings }) text += $"\n      {workings}";
            var button = choices.Button(text, () => choose(choice.Key), 18);
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.CustomMinimumSize = new Vector2(570, 0);
            button.SizeFlagsVertical = SizeFlags.Fill;
            button.Disabled = choice.Closed is not null;
        }

        choices.GetChildren().OfType<Button>().FirstOrDefault(b => !b.Disabled)?.GrabFocus();
    }
}
