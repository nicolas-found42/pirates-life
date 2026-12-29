namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private void Recover(Engagement fight)
    {
        if (Player.Fate != Fate.Afloat) return;
        var (men, barrels) = fight.Gather(Player, Berths);
        if (men > 0)
        {
            Player.Fit(crew: Player.Crew + men);
            CountShares();
            Note(LogKind.Crew, men == 1 ? "A sailor pulled from the sea joins the crew." : $"{men} rescued sailors join the crew.");
            World.Report(new WorldEvent.Recovered(FlotsamKind.Swimmer, men));
        }
        if (barrels > 0)
        {
            var gold = Flotsam.Gold * barrels;
            Company.Chest += gold;
            State.Deeds.Plunder += gold;
            Note(LogKind.Battle, $"Fished {gold} pesos from the wreckage.");
            World.Report(new WorldEvent.Recovered(FlotsamKind.Barrel, barrels));
        }
    }
}
