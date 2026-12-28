using OnTheAccount.Sim;

namespace OnTheAccount.Tests;

/// <summary>A fixed way of playing a boarding: an approach, a number of men and a rule for what comes next.</summary>
public sealed record Boarder(string Approach, string Men, string Then)
{
    public static readonly string[] Approaches = ["broadside", "bow", "surprise", "demand"];
    public static readonly string[] Shares = ["third", "most", "all"];

    /// <summary>"careful" stops when the odds turn against it. "terms" also offers terms when ahead. "bold" never stops.</summary>
    public static readonly string[] Rules = ["careful", "terms", "bold"];

    public static IEnumerable<Boarder> All =>
        from a in Approaches from m in Shares from r in Rules select new Boarder(a, m, r);

    public BoardingResult Play(Boarding scene)
    {
        while (scene.Now is { } now)
        {
            SceneChoice? Open(string key) => now.Choices.FirstOrDefault(c => c.Key == key && c.Closed is null);
            var pick = Open(Approach) ?? Open("broadside") ?? Open(Men) ?? Respond(Open, scene);
            scene.Choose(pick.Key);
        }

        return scene.Result!;
    }

    private SceneChoice Respond(Func<string, SceneChoice?> open, Boarding scene)
    {
        var press = open("press")!;
        if (Then == "terms" && scene.RoundsWon > scene.RoundsLost && open("terms") is { } terms) return terms;
        if (Then == "bold") return open("reserve") ?? press;
        return press.Chance < 0.42 ? open("withdraw")! : press;
    }

    /// <summary>What a result is worth to a captain who has to pay for lost men. A whole prize is 100.</summary>
    public static double Worth(BoardingResult result) =>
        result.Prize - result.YourLosses * 1.2 - (result.End == BoardingEnd.ShipLost ? 250 : 0);
}
