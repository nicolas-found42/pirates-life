namespace OnTheAccount.Sim;

public sealed partial class CareerState
{
    public bool ImportedDocument { get; set; }
}

public sealed partial class Career
{
    public const double EmbarkationStanding = 5;

    public void AssignImportedCareer()
    {
        if (Retired) return;
        State.RecordId = Guid.NewGuid();
        State.ImportedDocument = true;
    }

    public string SaveNamespace => State.ImportedDocument && State.RecordId is { } id
        ? $"{State.Captain} - Imported {id:N}"
        : State.Captain;

    public static string EmbarkationPort(CareerRules rules, Nation nation, int year, bool homePort) =>
        homePort ? HomePort(rules, nation, year) : rules.Data.Start.Port;

    public (double Sailing, double Aiming, double Reloading) FlagshipModifiers =>
        (Player.Effects.Sailing, Player.Effects.Aiming, Player.Effects.Reloading);

    public double WoundRecoveryRate => RecoveryRate;
    public string BoardingCaptain => BoardingLeader?.Name ?? "a senior hand";

    public static double EnemyPerformanceFor(Difficulty difficulty) => 1 + 2 * PressureFor(difficulty);

    public static double PressureFor(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Landsman => -.10,
        Difficulty.SeaDog => .08,
        Difficulty.Terror => .16,
        _ => 0,
    };
}
