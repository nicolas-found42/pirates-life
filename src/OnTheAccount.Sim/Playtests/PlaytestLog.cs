using System.Text;

namespace OnTheAccount.Sim;

/// <summary>One person's way through a <see cref="PlaytestGuide"/>. Saved as they go, so they can stop at any time.</summary>
public sealed class PlaytestLog
{
    public DateTime Started { get; init; }

    /// <summary>The part being played. Past the last one, only the questions are left.</summary>
    public int Part { get; set; }

    public bool Finished { get; set; }
    public Dictionary<string, PartLog> Parts { get; init; } = [];
    public string Notes { get; set; } = "";

    public PartLog Of(PlaytestPart part)
    {
        if (!Parts.TryGetValue(part.Key, out var log)) Parts[part.Key] = log = new PartLog();
        return log;
    }

    public bool Enough(PlaytestPart part) => part.Goals.All(g => Of(part).Counts.GetValueOrDefault(g.Key) >= g.Target);

    /// <summary>For example "Easing camera 3/5, Fade 0/5".</summary>
    public string Progress(PlaytestPart part) => string.Join(", ", part.Goals.Select(g =>
        $"{g.Label} {Math.Floor(Math.Min(Of(part).Counts.GetValueOrDefault(g.Key), g.Target))}/{g.Target}{g.Unit}"));

    /// <summary>What was played, to jog the memory. Counts that aren't goals, such as results, come last.</summary>
    public string Recap(PlaytestPart part)
    {
        var log = Of(part);
        if (log.Seconds < 1) return "Not played";
        var goals = part.Goals.Select(g => (g.Key, Text: $"{g.Label.ToLowerInvariant()} {Math.Floor(log.Counts.GetValueOrDefault(g.Key))}{g.Unit}")).ToArray();
        var results = log.Counts.Where(c => part.Goals.All(g => g.Key != c.Key)).OrderByDescending(c => c.Value).Select(c => $"{c.Key} {c.Value:0}");
        return $"Played for {Math.Max(1, Math.Round(log.Seconds / 60)):0} min: {string.Join(", ", [.. goals.Select(g => g.Text), .. results])}";
    }

    public int Unanswered(PlaytestGuide guide) => guide.Parts.Sum(p => p.Asks.Count(a => !Of(p).Answers.ContainsKey(a.Key)));

    /// <summary>The answers as Markdown, ready for an issue comment.</summary>
    public string Report(PlaytestGuide guide)
    {
        var page = new StringBuilder($"## Playtest answers, {Started:yyyy-MM-dd}\n");
        foreach (var (part, i) in guide.Parts.Select((p, i) => (p, i)))
        {
            var log = Of(part);
            page.Append($"\n### {i + 1}. {part.Title}\n\n");
            foreach (var ask in part.Asks)
                page.Append($"- {ask.Ask.TrimEnd('?')}: **{log.Answers.GetValueOrDefault(ask.Key, "not answered")}**\n");
            page.Append($"- {Recap(part)}\n");
            foreach (var (name, change) in log.Changes) page.Append($"- Changed with the sliders: {name}, {change}\n");
            Quote(page, log.Notes);
        }

        if (Notes.Trim() == "") return page.ToString();
        page.Append("\n### Anything else\n");
        Quote(page, Notes);
        return page.ToString();
    }

    private static void Quote(StringBuilder page, string notes)
    {
        if (notes.Trim() == "") return;
        page.Append('\n');
        foreach (var line in notes.Trim().ReplaceLineEndings("\n").Split('\n')) page.Append($"> {line}".TrimEnd()).Append('\n');
    }
}

public sealed class PartLog
{
    public double Seconds { get; set; }

    /// <summary>How often each thing happened, or for how many minutes.</summary>
    public Dictionary<string, double> Counts { get; init; } = [];

    public Dictionary<string, string> Answers { get; init; } = [];

    /// <summary>Numbers moved with the sliders, such as "5 to 7".</summary>
    public Dictionary<string, string> Changes { get; init; } = [];

    public string Notes { get; set; } = "";

    public void Count(string what, double by = 1) => Counts[what] = Counts.GetValueOrDefault(what) + by;
}
