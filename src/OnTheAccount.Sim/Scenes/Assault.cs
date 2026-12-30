namespace OnTheAccount.Sim;

internal enum LandingEvent { Relief, Barricade, Surrender }
internal enum TownTerms { Withdraw, Plunder, Ransom, NewRuler }

internal readonly record struct LandingParty(int Walls, int Treasury, int Retreat)
{
    public int Total => Walls + Treasury + Retreat;
}

internal readonly record struct LandingResult(LandingParty Party, int Casualties, int GarrisonLosses, bool Won, bool Withdrew = false)
{
    public int Survivors => Party.Total - Casualties;

    // The town's initial muster sets the bar. Shortages and casualties make
    // victory easier but do not turn a small landing party into an occupation force.
    public bool Decisive(int originalGarrison) => Won && 2L * Survivors >= 3L * originalGarrison;
}

internal readonly record struct LandingReaction(string Key, string Label, string Detail, double WallStrength, double Protection, double Treasury);

/// <summary>Chooses where the hands go, then makes one decision after coming ashore.</summary>
internal sealed class TownLanding(
    string town, int garrison, double readiness, int hands, double strength, bool plans, SimRandom random, Action landed,
    Func<LandingResult, double, SceneStep> terms, Func<string, TownTerms> pickTerms, Action<LandingResult, TownTerms, string, double> finish,
    bool byLand = false, bool liveFort = false)
{
    private LandingParty party;
    private LandingEvent eventAtShore;
    private const string Leave = "leave";

    internal Decision Open() => new("Taking the town", byLand && garrison <= 12 ? WeakWatch() : AssignWalls(), Choose);

    private SceneStep WeakWatch()
    {
        var walls = hands * 2 / 3;
        var stores = (hands - walls) / 2;
        var retreat = hands - walls - stores;
        var shortcut = new LandingParty(walls, stores, retreat);
        var winLoss = Resolve(shortcut, true, .58, false).Casualties;
        var failLoss = Resolve(shortcut, false, .58, false).Casualties;
        var rec = Math.Clamp(.72 * stores / Math.Max(6, garrison * 0.27), 0, 1);
        var fortNote = byLand && liveFort ? " (includes +18% overland resistance while the battery stands)" : "";
        return current = new("The keeper at the gate",
            $"At the landward gate of {town}, only {garrison} watch at {readiness:P0} readiness{fortNote} hold the barrier against your {hands} hands. You can demand the keys here without deploying the whole party: {walls} forward (×1.30 attack), {stores} for stores, {retreat} guarding the retreat.",
            [
                new("demand-watch", "Demand the keys",
                    $"Put your party in sight and offer safe conduct to the watch. Winning opens town terms; failure forces a retreat. Expected losses: {(garrison == 0 ? "0" : $"{winLoss} on victory / {failLoss} on rout")} · Treasury recovery {rec:P0}.",
                    Chance(walls, 1.3), Workings(walls, 1.3)),
                new(Leave, "Leave the keeper and return to the ship", "The garrison keeps its post. Funds, hands, standing and cooldown remain untouched.")
            ]);
    }
    private SceneStep current = null!;

    private SceneStep AssignWalls()
    {
        var options = new[] { 0.4, 0.6, 0.8 }.Select(share => (Share: share, Walls: (int)Math.Round(hands * share)))
            .DistinctBy(item => item.Walls).Select(item =>
            new SceneChoice($"walls-{item.Walls}", $"{item.Walls} to the walls ({item.Share:P0})",
                $"{hands - item.Walls} left to secure the treasury and the way back. Nothing is committed until you send the boats.",
                Chance(item.Walls, 1), Workings(item.Walls, 1))).ToList();
        options.Add(new(Leave, "Stay aboard", "The men keep to the ships. Funds, hands, standing and cooldown remain untouched."));
        var approach = byLand
            ? liveFort
                ? "You have reached the town on foot past a live harbour battery (+18% defender resistance)."
                : "You have reached the town on foot."
            : "The harbour guns are silent.";
        return current = new("Take the walls", $"{approach} {hands} hands can land at {town}. The garrison numbers {garrison} and is at {readiness:P0} readiness. How many go to the walls?", options);
    }

    private SceneStep AssignTreasury(int walls)
    {
        var remaining = hands - walls;
        var options = new[] { 0.25, 0.5, 0.75 }.Select(share => (Share: share, Treasury: (int)Math.Round(remaining * share)))
            .DistinctBy(item => item.Treasury).Select(item =>
            new SceneChoice($"treasury-{item.Treasury}", $"{item.Treasury} for the treasury ({item.Share:P0}) · {remaining - item.Treasury} to guard the retreat",
                $"{walls} keep to the walls. {GuardDescription(remaining - item.Treasury)}")).ToList();
        options.Add(new("back-walls", "Change the party at the walls", "Go back to wall shares with funds and hands untouched."));
        options.Add(new(Leave, "Stay aboard", "The men keep to the ships. Funds, hands, standing and cooldown remain untouched."));
        return current = new("Secure the treasury and the boats", "More hands at the treasury can carry out more money and cargo. More hands at the boats will bring more of your people back should the assault go wrong.", options);
    }

    private SceneStep Confirm(LandingParty division) => current = new("Give the order", $"{division.Walls} to the walls, {division.Treasury} to the treasury and {division.Retreat} guarding the retreat. {GuardDescription(division.Retreat)}",
    [
        new("land", "Send the boats", "Commits the landing and alerts the crown. You can respond once when you see what waits ashore.", Chance(division.Walls, 1), Workings(division.Walls, 1)),
        new("back-treasury", "Change the assignments", "Go back to treasury and retreat shares without committing."),
        new(Leave, "Stay aboard", "The men keep to the ships. Funds, hands, standing and cooldown remain untouched."),
    ]);

    private SceneStep Event()
    {
        eventAtShore = garrison == 0 ? LandingEvent.Surrender : (LandingEvent)(random.NextULong() % 3);
        var (heading, story) = eventAtShore switch
        {
            LandingEvent.Relief => ("A relief column", "A column of soldiers is marching for the square. The men at the boats have spotted a second lane that leads straight back to shore."),
            LandingEvent.Barricade => ("The street is blocked", "The defenders have dragged carts across the street to the treasury. You can take the barricade or seek a way around it."),
            _ when garrison == 0 => ("A white cloth at the gate", "The town has no garrison left. A messenger brings the keys and asks you to spare the people."),
            _ => ("A white cloth at the gate", "The garrison offers to open the gate if your people hold back. Some soldiers have already laid down their arms. The others are looking for a way to slip away."),
        };
        var options = Reactions(eventAtShore).Select(reaction =>
        {
            var winLoss = Resolve(party, true, reaction.Protection, false).Casualties;
            var failLoss = Resolve(party, false, reaction.Protection, false).Casualties;
            var rec = Recovery(reaction.Treasury);
            var detail = garrison == 0 && eventAtShore == LandingEvent.Surrender
                ? reaction.Key == "accept"
                    ? $"Take the offered keys peacefully. Expected losses: 0 · Treasury recovery {rec:P0} (×{reaction.Treasury:0.00} factor)."
                    : $"Demand the treasury keys as well. No garrison remains to resist. Expected losses: 0 · Treasury recovery {rec:P0} (×{reaction.Treasury:0.00} factor)."
                : $"{reaction.Detail} Expected losses: {winLoss} on victory / {failLoss} on rout · Treasury recovery {rec:P0} (×{reaction.Treasury:0.00}).";
            var workings = $"{Workings(party.Walls, reaction.WallStrength)} Expected losses: {(garrison == 0 ? "0" : $"{winLoss} win / {failLoss} rout")}. Recovery {rec:P0}.";
            return new SceneChoice(reaction.Key, reaction.Label, detail, Chance(party.Walls, reaction.WallStrength), workings);
        }).ToList();
        var withdrawLoss = Resolve(party, false, 0.58, true).Casualties;
        options.Add(new("withdraw", "Pull back to the boats",
            $"Give up the town. {GuardDescription(party.Retreat)} Expected casualties: {withdrawLoss}. Returns without arrest; sets a 90-day guard lock.",
            Workings: $"Estimated casualties {withdrawLoss} · 1 day lost · 90-day guard lock · no arrest."));
        return current = new(heading, story, options);
    }

    private (SceneStep? Next, Action? End) Choose(string key)
    {
        if (key == Leave) return (null, null);
        if (key == "demand-watch")
        {
            landed();
            var walls = hands * 2 / 3;
            var stores = (hands - walls) / 2;
            party = new(walls, stores, hands - walls - stores);
            Settle(Resolve(party, random.Chance(Chance(walls, 1.3)), .58, false), .72, withdrew: false);
            return (current, null);
        }
        if (key.StartsWith("walls-", StringComparison.Ordinal))
        {
            party = new(int.Parse(key.AsSpan(6), System.Globalization.CultureInfo.InvariantCulture), 0, 0);
            return (AssignTreasury(party.Walls), null);
        }
        if (key.StartsWith("treasury-", StringComparison.Ordinal))
        {
            var treasury = int.Parse(key.AsSpan(9), System.Globalization.CultureInfo.InvariantCulture);
            party = party with { Treasury = treasury, Retreat = hands - party.Walls - treasury };
            return (Confirm(party), null);
        }
        if (key == "back-walls") return (AssignWalls(), null);
        if (key == "back-treasury") return (AssignTreasury(party.Walls), null);
        if (key == "land")
        {
            landed();
            return (Event(), null);
        }
        var reaction = Reactions(eventAtShore).FirstOrDefault(option => option.Key == key);
        if (reaction.Key is not null)
        {
            var result = Resolve(party, random.Chance(Chance(party.Walls, reaction.WallStrength)), reaction.Protection, false);
            Settle(result, reaction.Treasury, withdrew: false);
            return (current, null);
        }
        if (key == "withdraw")
        {
            Settle(Resolve(party, false, 0.58, true), 0, withdrew: true);
            return (current, null);
        }
        return (null, () => finish(settled, pickTerms(key), key, recovery));
    }

    private LandingResult settled;
    private double recovery;

    private double Recovery(double treasuryFactor) =>
        Math.Clamp(treasuryFactor * party.Treasury / Math.Max(6, garrison * 0.27), 0, 1);

    private void Settle(LandingResult result, double treasuryFactor, bool withdrew)
    {
        settled = result;
        recovery = Recovery(treasuryFactor);
        var defendersLeft = Math.Max(0, garrison - result.GarrisonLosses);
        var escapeRule = withdrew
            ? $"You broke off the landing at {town}. The boats return with {result.Survivors} of the {party.Total} who landed (no capture — your flagship and sailing crew waited offshore)."
            : result.Survivors == 1
                ? $"The garrison still holds {town}. The assault broke, leaving only 1 of the {party.Total} who landed to reach the waiting boats (guaranteed survivor rule: losses cap at party size minus one and your flagship stays offshore, so there is no arrest)."
                : $"The garrison still holds {town}. The boats return with {result.Survivors} of the {party.Total} who landed (no capture — losses cap at party size minus one and your flagship waits offshore).";
        current = result.Won ? terms(result, recovery)
            : new("Back to the ships", escapeRule,
                [new("return", "Count the cost and make sail",
                    $"{result.Casualties} casualties ashore; {result.GarrisonLosses} defenders fell ({defendersLeft} remain). 1 day lost, 90-day guard lock, no payment and no change of ruler.")]);
    }

    private static LandingReaction[] Reactions(LandingEvent what) => what switch
    {
        LandingEvent.Relief =>
        [
            new("hold", "Hold the square", "Keep the treasury party at work, even as the soldiers come up. Higher wall strength and recovery, heavier exposure.", 1.12, 1.18, 1.05),
            new("cover", "Cover the boats", "Send some of the wall party back to the retreat. Lower wall strength and recovery, fewer expected losses.", 0.83, 0.54, 0.86),
        ],
        LandingEvent.Barricade =>
        [
            new("rush", "Take the barricade", "The wall party rushes the carts. Stronger assault and fuller recovery, heavier exposure.", 1.16, 1.28, 1),
            new("flank", "Go round by the alleys", "Detour around the carts. Lower wall strength, fewer casualties and lower treasury recovery.", 0.94, 0.72, 0.86),
        ],
        _ =>
        [
            new("accept", "Accept the offer", "The defenders can leave unharmed. Higher odds and fewer losses, lower treasury recovery.", 1.20, 0.49, 0.62),
            new("press", "Demand the treasury keys too", "The garrison may resist, raising exposure, but more of the treasury is within reach.", 0.93, 0.97, 1.24),
        ],
    };

    private double Defence => Math.Max(1, garrison * readiness);
    private double WallStrength(int walls, double reaction) => walls * strength * reaction * (plans ? 1.16 : 1);
    private double Chance(int walls, double reaction) => garrison == 0 ? 1 : Odds.FromRatio(WallStrength(walls, reaction) / Defence);
    private string Workings(int walls, double reaction) =>
        garrison == 0 ? "There are no defenders left." : $"{WallStrength(walls, reaction):0} effective attackers against {Defence:0} effective defenders. {Chance(walls, reaction):P0} chance to take the walls.{(plans ? " Harbour plans add +16% wall strength." : "")}{(byLand && liveFort ? " Live battery adds +18% overland resistance." : "")}";

    private double Cover(int guards) => Math.Clamp(guards / Math.Max(3, (hands - guards) * 0.28), 0, 1.2);

    private string GuardDescription(int guards) => Cover(guards) switch
    {
        >= 1 => "The retreat is well guarded.",
        >= 0.55 => "The boats have some cover.",
        _ => "The retreat is thinly guarded.",
    };

    private LandingResult Resolve(LandingParty division, bool won, double protection, bool withdrew)
    {
        if (garrison == 0) return new(division, 0, 0, won, withdrew);
        var cover = Cover(division.Retreat);
        var pressure = Math.Clamp(Defence / Math.Max(1, division.Walls * strength), 0, 1.8);
        var exposed = division.Walls + division.Treasury * 0.65;
        var losses = exposed * pressure * protection * (won ? 0.12 - cover * 0.05 : 0.35 - cover * 0.16);
        var casualties = Math.Clamp((int)Math.Round(losses), won ? 0 : 1, division.Total - 1);
        var theirLosses = Math.Min(garrison, (int)Math.Round(division.Walls * (won ? 0.24 : withdrew ? 0.04 : 0.08) / Math.Max(0.5, protection)));
        return new(division, casualties, theirLosses, won, withdrew);
    }
}
