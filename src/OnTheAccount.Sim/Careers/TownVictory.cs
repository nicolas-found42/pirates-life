namespace OnTheAccount.Sim;

public sealed record TownVictory(string Port, string Outcome, int Casualties, int GarrisonLosses = 0, int RemainingGarrison = 0, int Survivors = 0, int Landed = 0);
