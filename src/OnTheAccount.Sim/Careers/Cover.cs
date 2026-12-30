namespace OnTheAccount.Sim;

public enum ShoreCover { Merchant, Fisherman, Envoy }
public enum ShoreWatch { Daylight, Night }
public enum ShoreBribe { None = 0, Discreet = 50, Generous = 120 }
public enum ShorePassage { Quay, BackLane }
public enum EscapePassage { Quay, WaitForRelief }
public enum ArrestChoice { Run, Ransom, Wait, PickLock }

public sealed record CoverPlan(string Harbour, double Exposure, double Delay, string? Blocked);
public sealed record ShoreArrest(double ChanceToEscape, int Ransom, int JailDays, int Seized, bool TriedToRun, bool Wounded = false);
public sealed record CoverPurchase(double Cost, string? Blocked);
public sealed record CoverDoor(string Place, bool Open, string Detail);
public sealed record CoverGuidance(
    string RiskBand,
    string WatchSummary,
    string RoutePreview,
    string CommitRule,
    string DiscoveryRule,
    IReadOnlyList<CoverDoor> Doors,
    string ExitHint);
