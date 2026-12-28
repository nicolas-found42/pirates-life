namespace OnTheAccount.Sim;

/// <summary>
/// A scene of plain choices. Each choice either leads to another step or ends the scene with something to do.
/// </summary>
internal sealed class Decision(string title, SceneStep first, Func<string, (SceneStep? Next, Action? End)> choose) : IScene
{
    private Action? end;

    public string Title { get; } = title;
    public SceneStep? Now { get; private set; } = first;

    public void Choose(string choice)
    {
        var picked = Now?.Choices.FirstOrDefault(c => c.Key == choice) ?? throw new ArgumentException($"'{choice}' is not one of the choices now");
        if (picked.Closed is not null) throw new ArgumentException($"'{choice}' can't be chosen: {picked.Closed}");
        (Now, end) = choose(choice);
    }

    internal void Finish() => end?.Invoke();
}
