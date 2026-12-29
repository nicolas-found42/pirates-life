namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private bool HasSpecialty(Specialty specialty) => State.Profile.Specialty == specialty;

    private double SpecialtyBonus(Specialty specialty, double bonus) => HasSpecialty(specialty) ? bonus : 1;

    private double DifficultyPressure => PressureFor(State.Difficulty);

    private void ApplyCaptainEffects()
    {
        World.EnemyAccuracy = EnemyPerformanceFor(State.Difficulty);
        World.EnemyReloading = EnemyPerformanceFor(State.Difficulty);
        EquipFleet(refreshAll: true);
    }
}
