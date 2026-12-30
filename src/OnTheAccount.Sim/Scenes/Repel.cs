namespace OnTheAccount.Sim;

public enum RepelEnd
{
    /// <summary>They gave up and went back aboard.</summary>
    ThrownBack,
    CutFree,

    /// <summary>You followed them over their own rail.</summary>
    TookHer,
    ShipLost,
    GaveUp,
}

public sealed record RepelResult(RepelEnd End, int YourLosses, int TheirLosses, IReadOnlyList<string> Story);

/// <summary>
/// The other side of a <see cref="Boarding"/>: they come over your rail, and you hold, strike back or try to get clear.
/// </summary>
public sealed class Repel : IScene<RepelResult>
{
    /// <summary>What it is worth to fight behind your own rail.</summary>
    private const double Rail = 1.25;

    private readonly BoardingSide yours, theirs;
    private readonly BoardingTuning tuning;
    private readonly SimRandom random;
    private int yourLosses, theirLosses, tries;

    public Repel(string enemy, BoardingSide yours, BoardingSide theirs, BoardingTuning tuning, ulong seed,
        string? leader = null, string? venue = null, string? light = null)
    {
        (this.yours, this.theirs, this.tuning, random) = (yours, theirs, tuning, new SimRandom(seed));
        (Title, Venue, Light, YourMen, TheirMen) = ($"Boarders from the {enemy}", venue, light, yours.Crew, theirs.Crew);
        var lead = string.IsNullOrWhiteSpace(leader) ? "" : $" {leader} leads them over the side.";
        Now = Face($"Grapples come over the rail, and {TheirMen} men behind them.{lead} You have {YourMen}. Win {tuning.RoundsToWin} rounds or clear the deck to throw them back.");
    }

    public string Title { get; }
    public string? Venue { get; }
    public string? Light { get; }
    public SceneStep? Now { get; private set; }
    public RepelResult? Result { get; private set; }
    public int StartingYours => yours.Crew;
    public int StartingTheirs => theirs.Crew;
    public int YourMen { get; private set; }
    public int TheirMen { get; private set; }
    public int YourLosses => yourLosses;
    public int TheirLosses => theirLosses;
    public int CutTries => tries;
    public int RoundsToWin => tuning.RoundsToWin;
    public int RoundsWon { get; private set; }
    public int RoundsLost { get; private set; }

    private static double Strength(BoardingSide side, double men) => men * side.Morale * side.Officers * side.Condition;
    private double Ratio => Strength(yours, YourMen) / Math.Max(0.5, Strength(theirs, TheirMen));
    private double CutChance => Math.Min(0.9, 0.3 + 0.35 * Odds.FromRatio(Ratio) + 0.2 * tries + (RoundsWon > RoundsLost ? 0.2 : 0));

    private SceneStep Face(string story)
    {
        var figures = $"{YourMen} men against {TheirMen}, which comes to {Ratio:0.0} times their strength";
        var cutWorkings = $"Try {tries + 1}: 30% base + 35% × round odds ({Odds.FromRatio(Ratio):P0}) + {tries * 20}% prior tries{(RoundsWon > RoundsLost ? " + 20% ahead" : "")}, capped at 90%.";
        return new SceneStep(RoundsWon > RoundsLost ? "They are giving ground" : RoundsWon == RoundsLost ? "Hold your deck" : "They have half the deck", story,
        [
            new("hold", "Hold the rail", $"Fight behind your own rail (×{Rail:0.0#}). Win {tuning.RoundsToWin} rounds and they shear off.", Odds.FromRatio(Ratio * Rail), $"{figures}, and ×{Rail:0.0#} behind the rail."),
            new("counter", "Drive them back aboard", "Give up the rail bonus (×1.0) for a chance to carry their ship as a prize.", Odds.FromRatio(Ratio), $"{figures}."),
            new("cut", "Cut the grapples", $"Break away immediately (try {tries + 1}; each failed try raises odds by +20% up to 90%, but costs half-round losses and a round).", CutChance, cutWorkings),
            new("yield", "Strike your colours", "No further casualties today, but your flagship is surrendered."),
        ]);
    }

    public void Choose(string choice)
    {
        var picked = Now?.Choices.FirstOrDefault(c => c.Key == choice) ?? throw new ArgumentException($"'{choice}' is not one of the choices now");
        switch (picked.Key)
        {
            case "yield": Finish(RepelEnd.GaveUp, "You throw your sword on the deck."); break;
            case "cut": Cut(); break;
            default: Round(picked.Key == "counter"); break;
        }
    }

    private void Cut()
    {
        if (random.Chance(CutChance))
        {
            Finish(RepelEnd.CutFree, "The last line parts, and the water opens between you.");
            return;
        }

        tries++;
        Lose(tuning.LoserLosses * 0.5, tuning.WinnerLosses * 0.5);
        RoundsLost++;
        Next("They cut down the men with the axes.");
    }

    private void Round(bool counter)
    {
        var won = random.Chance(Odds.FromRatio(Ratio * (counter ? 1 : Rail)));
        Lose(won ? tuning.WinnerLosses : tuning.LoserLosses, won ? tuning.LoserLosses : tuning.WinnerLosses);
        if (won) RoundsWon++;
        else RoundsLost++;
        if (RoundsWon >= tuning.RoundsToWin || TheirMen <= 0)
        {
            Finish(counter ? RepelEnd.TookHer : RepelEnd.ThrownBack, counter ? "You follow them over their own rail, and she is yours." : "They break and scramble back to their own ship.");
            return;
        }

        Next(won ? counter ? "You push them back to the rail and over it." : "They come on twice, and twice your men throw them back." : "They gain the waist, and your men fall back to the quarterdeck.");
    }

    private void Next(string story)
    {
        if (RoundsLost >= tuning.RoundsToWin || YourMen <= 1) Finish(RepelEnd.ShipLost, "Your men throw down their arms. The deck is theirs.");
        else Now = Face(story);
    }

    private void Lose(double mine, double hers)
    {
        var yourToll = Math.Clamp((int)Math.Round(YourMen * mine * random.Range(0.7, 1.3)), 0, YourMen - 1);
        var theirToll = Math.Clamp((int)Math.Round(TheirMen * hers * random.Range(0.7, 1.3)), 0, TheirMen);
        (YourMen, TheirMen) = (YourMen - yourToll, TheirMen - theirToll);
        (yourLosses, theirLosses) = (yourLosses + yourToll, theirLosses + theirToll);
    }

    private void Finish(RepelEnd end, string line)
    {
        Now = null;
        Result = new RepelResult(end, yourLosses, theirLosses, [line, $"You lost {yourLosses} hands. They lost {theirLosses}."]);
    }
}
