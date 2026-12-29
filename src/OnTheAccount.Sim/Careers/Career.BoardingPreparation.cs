namespace OnTheAccount.Sim;

public enum BoardingPreparation { Standard, Quick, Guarded }

public sealed partial class CareerState
{
    public BoardingPreparation BoardingPreparation { get; set; }
}

public sealed partial class Career
{
    public BoardingPreparation DeckPreparation => State.BoardingPreparation;

    public Reply PrepareBoarding(BoardingPreparation preparation)
    {
        if (Retired || Scene is not null || Spoils is not null || !Enum.IsDefined(preparation))
            return Reply.No("There is no time to rearrange the boarding party now.");
        State.BoardingPreparation = preparation;
        return Reply.Yes(preparation switch
        {
            BoardingPreparation.Quick => "A light party is ready to rush when their line opens.",
            BoardingPreparation.Guarded => "Your leads are ready to brace the rail against a rush.",
            _ => "Your crew will keep to the usual boarding orders.",
        });
    }
}
