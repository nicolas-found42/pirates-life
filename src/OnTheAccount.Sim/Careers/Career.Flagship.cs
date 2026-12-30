namespace OnTheAccount.Sim;

public sealed partial class Career
{
    /// <summary>Remaining days at the current rate of recovery. A surgeon can be posted elsewhere mid-treatment.</summary>
    public int WoundDays => (int)Math.Ceiling(State.Wound / RecoveryRate);
    public string WoundStatusText => WoundDays > 0
        ? $"Wounded · About {WoundDays} {(WoundDays == 1 ? "day" : "days")} to recover at ×{WoundRecoveryRate:0.##}. Your acting captain, {BoardingCaptain}, leads boardings while you recover."
        : "Fit for duty · You can lead boardings in person.";
    public string PapersWoundText => WoundDays > 0
        ? $"You are wounded. Allow {WoundDays} more {(WoundDays == 1 ? "day" : "days")} to recover."
        : "";
    private double RecoveryRate => (Has(Job.Surgeon) ? 1.5 : 1) * SpecialtyBonus(Specialty.Medicine, 1.33) * (1 + .25 * Tier(Gear.Medicine));
    private Officer? BoardingLeader => State.Officers.Where(IsAboard).MaxBy(o => o.Skill);
    internal double BoardingStrength => BoardingFactor * (WoundDays == 0 ? 1 : .65 + .07 * (BoardingLeader?.Skill ?? 0));

    internal void BoardingLosses(int casualties, string how)
    {
        var saved = Math.Round(casualties * SurgeonFactor);
        if (saved > 0) Note(LogKind.Crew, $"{Aboard(Job.Surgeon)?.Name ?? "Your treatment"} saved {saved:0} men after the fight.");
        if (WoundDays == 0 && casualties >= Math.Max(5, Player.FightingCrew / 5)) WoundCaptain(how);
        LoseMen(casualties - saved, how);
    }

    private void WoundCaptain(string how)
    {
        var age = Math.Clamp((Date.Year - StartYear) / 32.0, 0, 1);
        State.Wound = Math.Round(30 * (1 + age));
        Note(LogKind.Crew, $"You were wounded {how}. About {WoundDays} {(WoundDays == 1 ? "day" : "days")} to recover. {BoardingLeader?.Name ?? "A senior hand"} leads boardings for now.");
    }

    public string? NavigatorWarning
    {
        get
        {
            if (Aboard(Job.Navigator) is not { } navigator || World.Weather?.Storm is not { } storm) return null;
            var offset = storm.Position - Player.Position;
            var edge = offset.Length - storm.Radius;
            if (edge > LookoutRange * (1 + navigator.Skill * .25)) return null;
            return edge > 0 ? $"{navigator.Name} sees a storm bearing {Angles.Wrap360(offset.Bearing):000}°, {edge:0} m to its edge."
                : $"{navigator.Name} calls for less sail in the storm.";
        }
    }

    private void TendFlagship()
    {
        if (State.Wound > 0)
        {
            State.Wound = Math.Max(0, State.Wound - RecoveryRate);
            if (State.Wound == 0)
                Note(LogKind.Crew, Tier(Gear.Medicine) > 0 ? "Your medicines helped the wound heal. You can lead the boarding party again."
                    : "Your wound has healed. You can lead the boarding party again.");
        }

        if (!AtSea || World.Engagement is not null || Player.Fate != Fate.Afloat) return;

        // Specialists can keep a ship going without the tools to refit her completely.
        const double patchLimit = .9;
        if (Player.Hull < patchLimit && Aboard(Job.Carpenter) is { } carpenter)
        {
            Player.Fit(hull: Math.Min(patchLimit, Player.Hull + OfficerRules.HullPatchPerSkill * carpenter.Skill));
            if (State.Calendar % 10 == 0)
                Note(LogKind.Crew, $"{carpenter.Name} is patching the {State.Flagship}'s hull. Hull {Player.Hull:P0}.");
        }
        if (Player.Sails < patchLimit && Aboard(Job.Sailmaker) is { } sailmaker)
        {
            Player.Fit(sails: Math.Min(patchLimit, Player.Sails + OfficerRules.SailPatchPerSkill * sailmaker.Skill));
            if (State.Calendar % 10 == 0)
                Note(LogKind.Crew, $"{sailmaker.Name} is mending the {State.Flagship}'s canvas. Sails {Player.Sails:P0}.");
        }
    }
}
