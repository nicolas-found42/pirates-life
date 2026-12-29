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
        if (Career.Offing == victory.Port)
        {
            var refusal = Career.Refusal(victory.Port);
            Choice("Enter the harbour and use town services", Approach, refusal);
            if (refusal is not null)
                Choice("Seek a contact under cover", Approach);
        }
        else Write("Your flagship lies beyond the usual port entrance. Return to the buoys to use town services.", 17);
        Choice("Stay at sea", Back);
    }

    private void Approach()
    {
        Pile.Close(this);
        Stage.PutIntoPort();
    }
}
