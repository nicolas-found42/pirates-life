namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private const double WorstDefenceLoss = .5;
    private const double DailyDefenceRecovery = .003;

    private double DefenceReadiness(string port) => 1 - State.Ports[port].DefenceLoss;

    private static double DefenceWeight(Consignment purpose) => purpose switch
    {
        Consignment.Soldiers => .18,
        Consignment.Supplies or Consignment.Payroll => .16,
        _ => 0,
    };

    private static void MissDefence(Port port, Consignment purpose, double fraction = 1) =>
        port.DefenceLoss = Math.Min(WorstDefenceLoss, port.DefenceLoss + DefenceWeight(purpose) * fraction);

    private static void RestoreDefence(Port port, double amount) =>
        port.DefenceLoss = Math.Max(0, port.DefenceLoss - amount);
}
