using OnTheAccount.Sim;

namespace OnTheAccount.Game;

public partial class TownAftermathSheet(CareerStage stage, TownVictory victory) : CareerSheet(stage)
{
    protected override string Title => $"Off {Career.PlaceName(victory.Port)}";
    protected override string Subtitle => "After the assault";
    protected override string Picture => PictureOf(Career.RulerOf(victory.Port));

    protected override void Fill()
    {
        Write($"{victory.Outcome}. {victory.Casualties} casualties ashore.", 22);
        if (victory.Landed > 0)
            Write($"{victory.Survivors} of {victory.Landed} returned · Garrison lost {victory.GarrisonLosses}; {victory.RemainingGarrison} remain · {OnTheAccount.Sim.Career.AssaultRecoveryDays}-day guard lock set.", 17, Ui.Faded);
        var refusal = Career.Refusal(victory.Port);
        if (Career.Offing == victory.Port)
        {
            Write(Career.HarbourTerms(victory.Port), 17, Ui.Faded);
            Choice("Enter the harbour and use town services", Approach, refusal);
            if (refusal is not null)
                Choice("Seek a contact under cover\nDirect entry is barred while the harbour is closed. Open cover and smuggling options off the harbour.", Approach);
        }
        else if (refusal is null)
        {
            Write($"The harbour is open to your flag, but your flagship lies beyond the anchorage buoys. Stay at sea and sail into the buoys off {Career.PlaceName(victory.Port)} to use town services.", 17);
            Choice("Enter the harbour and use town services", Approach, "Sail your flagship into the harbour buoys first.");
        }
        else
        {
            Write($"{refusal} Your flagship also lies beyond the anchorage buoys. Sail into the buoys off {Career.PlaceName(victory.Port)} to approach under cover or smuggle.", 17);
            Choice("Enter the harbour and use town services", Approach, refusal);
        }
        Choice("Stay at sea", Back);
    }

    private void Approach()
    {
        Pile.Close(this);
        Stage.PutIntoPort();
    }
}
