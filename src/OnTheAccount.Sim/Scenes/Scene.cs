namespace OnTheAccount.Sim;

/// <summary>
/// A scene ashore or on a deck: a situation goes in, the player makes choices and a result comes out.
/// Any display can run one. It shows <see cref="Now"/>, reports a choice and repeats until that is null.
/// </summary>
public interface IScene
{
    string Title { get; }

    /// <summary>What the player faces now. Null when the scene is over.</summary>
    SceneStep? Now { get; }

    /// <param name="choice">Key of one of the open choices in <see cref="Now"/>.</param>
    void Choose(string choice);
}

public interface IScene<out TResult> : IScene where TResult : class
{
    /// <summary>Null until the scene is over.</summary>
    TResult? Result { get; }
}

public sealed record SceneStep(string Heading, string Story, IReadOnlyList<SceneChoice> Choices);

/// <param name="Chance">Chance that it works, when there is one worth telling.</param>
/// <param name="Workings">How the chance came about, for players who want the figures.</param>
/// <param name="Closed">Why it can't be chosen now. Null when it can.</param>
public sealed record SceneChoice(string Key, string Label, string Detail, double? Chance = null, string? Workings = null, string? Closed = null)
{
    public string? Odds => Chance is { } chance ? Sim.Odds.InWords(chance) : null;
}

public static class Odds
{
    /// <summary>Chance to win against an enemy, given your strength as a multiple of theirs.</summary>
    public static double FromRatio(double ratio)
    {
        var weight = Math.Pow(Math.Max(0, ratio), 2.2);
        return weight / (1 + weight);
    }

    public static string InWords(double chance) => chance switch
    {
        < 0.1 => "hopeless",
        < 0.3 => "long odds",
        < 0.45 => "risky",
        < 0.56 => "even",
        < 0.72 => "fair",
        < 0.88 => "good",
        _ => "near certain",
    };
}
