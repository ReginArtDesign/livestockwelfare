using System;

namespace livestockwelfare;

/// <summary>
/// Herbal medicine: every illness starts mild and still passes on its own in a clean, sheltered pen
/// (HygieneSettings.RecoveryChancePerDay). Left too long, or once the animal is badly weakened, it
/// turns serious, and a serious illness only heals with treatment: medicine fed by hand (sneak +
/// hold right click). Which items are medicine is set in code and item attributes (LivestockMedicine),
/// because the client must know it too. Only kept animals fall seriously ill.
/// </summary>
public class MedicineSettings
{
    /// <summary>Off: illness never turns serious, as before 0.19, and medicine is not needed.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>A mild illness turns serious after this many in-game days.</summary>
    public double SeriousAfterDays { get; set; } = 3;
    /// <summary>
    /// A mild illness turns serious once the animal's health drops below this fraction of its
    /// maximum. An animal that has collapsed (HygieneSettings.CollapseHealthFraction) is always serious.
    /// </summary>
    public double SeriousBelowHealthFraction { get; set; } = 0.6;
    /// <summary>
    /// Daily chance that a serious illness passes on its own in perfectly clean surroundings (scales
    /// down with filth and weather, like mild recovery). 0: it only heals with strong medicine.
    /// </summary>
    public double SeriousRecoveryChancePerDay { get; set; } = 0;

    /// <summary>
    /// A mild remedy (a medicinal herb) given for a serious illness doesn't cure it, but the animal
    /// loses no health for this many in-game hours. It takes the next herb only after that.
    /// </summary>
    public double MildRemedyReliefHours { get; set; } = 24;

    public void Sanitize()
    {
        if (SeriousAfterDays < 0) SeriousAfterDays = 0;
        SeriousBelowHealthFraction = Math.Clamp(SeriousBelowHealthFraction, 0, 1);
        SeriousRecoveryChancePerDay = Math.Clamp(SeriousRecoveryChancePerDay, 0, 1);
        if (MildRemedyReliefHours < 0) MildRemedyReliefHours = 0;
    }
}
