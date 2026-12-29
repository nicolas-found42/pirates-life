namespace OnTheAccount.Sim;

public sealed partial class Career
{
    private bool HasSpecialty(Specialty specialty) => State.Profile.Specialty == specialty;

    private double SpecialtyBonus(Specialty specialty, double bonus) => HasSpecialty(specialty) ? bonus : 1;

    private double DifficultyPressure => State.Difficulty switch
    {
        Difficulty.Landsman => -.10,
        Difficulty.SeaDog => .08,
        Difficulty.Terror => .16,
        _ => 0,
    };

    private void ApplyCaptainEffects()
    {
        World.EnemyAccuracy = 1 + DifficultyPressure * 2;
        World.EnemyReloading = 1 + DifficultyPressure * 2;
        EquipFleet(refreshAll: true);
    }
}
