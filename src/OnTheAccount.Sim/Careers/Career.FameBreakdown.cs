namespace OnTheAccount.Sim;

public sealed record FameGain(Difficulty Difficulty, double BasePoints, double Multiplier);
public sealed record FameBreakdown(FameLine Line, double BaseProgress, IReadOnlyList<FameGain> Gains,
    double EarlierEarned, string Current, string Target);

public sealed partial class Career
{
    public IReadOnlyList<FameBreakdown> ExplainFame()
    {
        RecordFame();
        return FameSources().Select(source =>
        {
            var (label, credit, weight) = source;
            var gains = credit.BaseByDifficulty.OrderBy(entry => entry.Key)
                .Select(entry => new FameGain(entry.Key, entry.Value, MultiplierFor(entry.Key))).ToArray();
            var (current, target) = ExplainSource(label);
            return new FameBreakdown(new(label, credit.Earned, weight), credit.Progress * weight, gains,
                Math.Max(0, credit.Earned - gains.Sum(entry => entry.BasePoints * entry.Multiplier)), current, target);
        }).ToArray();
    }

    private (string Current, string Target) ExplainSource(string category) => category switch
    {
        "Wealth" => ($"Current progress {Math.Max(0, Company.Fortune - StartingFortune + LandEstateValue):N0} of 30,000 pesos · Current fortune {Company.Fortune:N0} pesos · Started with {StartingFortune:N0} · Current estate {TotalLandAcres:N0} acres ({LandEstateValue:N0} pesos at {PesosPerAcre:N0} pesos per acre).",
            "The highest value reached above starting funds counts, capped at 20 base points at 30,000 pesos of combined cash and estate. Protected savings are already part of fortune."),
        "Main story" => ($"Good Intent · {AccountPages} of {Signatories.Length} pages · {Book.Ending}.",
            "Each account page advances this category. Settling the account provides the last step."),
        "Rank" => (string.Join(" · ", State.Service.Select(entry => $"{Of(entry.Key)} rank {entry.Value.Rank}, {entry.Value.LandAcres:N0} acres")),
            $"Only your highest rank counts here, with {Rules.Data.Service.Ranks.Length} ranks to reach. Land from all crowns contributes to Wealth."),
        "Rivals" => ($"{State.Fame.SettledCaptains.Count} historical captains settled.",
            "A capture, killing, deal, alliance or recruitment settles a captain once. A joint cruise with an ally adds no extra credit. Five distinct historical captains earn the full base award."),
        "Treasure and legends" => ($"{State.Treasures.Count(t => t.Solved)} recoveries · {State.RivalCaches.Count(c => c.Hunt.Solved)} rival caches · {State.LostCities.Count(c => c.Discovered)} Lost Cities ({20.0 * State.LostCities.Count(c => c.Discovered) / TreasureHunt.Count:0.##} base points before the shared cap).",
            $"A recovery or cache earns one find. A Lost City earns two. The category caps at {TreasureHunt.Count} finds."),
        "Relationships and officers" => ($"Best active relationship {(State.Partners.Select(Bond).DefaultIfEmpty().Max()):P0} · {State.Officers.Count(o => o.Quest == OfficerQuest.Fulfilled)} fulfilled officer quests.",
            "Your strongest unbetrayed relationship provides half the progress. Up to three fulfilled officer quests provide the other half."),
        _ => (State.Hideout.Mark is null ? "No home cove." :
            $"Dock {State.Hideout.Dock} · Storehouse {State.Hideout.Storehouse} · Tavern {State.Hideout.Tavern} · Lookout {State.Hideout.Lookout} · Battery {State.Hideout.Battery}",
            "Found a home cove and improve its buildings. Founding earns one step and each building level earns another, up to 16 steps."),
    };
}
