using System;
using System.Collections.Generic;

namespace livestockwelfare;

/// <summary>
/// Riding animals (horses, donkeys, bison, elk; see EntityBehaviorLivestockRiding): they tire and
/// sweat when ridden hard, sooner in the heat; a sweaty one left unrubbed is stressed and, in the
/// cold or rain, can fall ill. A wild one has to be tamed before it can be broken in.
/// </summary>
public class RidingSettings
{
    public bool Enabled { get; set; } = true;

    /// <summary>Real seconds of the fastest gait, in mild weather, until the animal is exhausted.</summary>
    public double ExhaustedAfterSeconds { get; set; } = 180;

    /// <summary>Real seconds of standing or walking for an exhausted animal to get its strength back.</summary>
    public double RecoverSeconds { get; set; } = 120;

    /// <summary>An exhausted animal goes fast again once its tiredness is below this (0..1).</summary>
    public double RestedBelow { get; set; } = 0.4;

    /// <summary>Above this temperature (°C) work tires and heats the animal faster...</summary>
    public double HeatAboveC { get; set; } = 15;

    /// <summary>...by this much more per degree (0.06: at 25 °C 1.6 times as fast).</summary>
    public double HeatFactorPerDegree { get; set; } = 0.06;

    /// <summary>Extra factor in the strong sun, out from under a roof.</summary>
    public double HotSunFactor { get; set; } = 0.3;

    /// <summary>Real seconds of the fastest gait, in mild weather, until the animal is soaked with sweat.</summary>
    public double SweatAfterSeconds { get; set; } = 150;

    /// <summary>In-game hours for a fully sweaty animal to dry by itself in mild weather (not in the rain).</summary>
    public double SweatDryHours { get; set; } = 4;

    /// <summary>Stress a soaked animal is pulled towards while it is not ridden (scaled by how sweaty it is).</summary>
    public double SweatStress { get; set; } = 0.3;

    /// <summary>Below this temperature (°C), or in the rain, a sweaty animal gets chilled...</summary>
    public double ChillBelowC { get; set; } = 10;

    /// <summary>...which multiplies its sweat stress...</summary>
    public double ChillStressFactor { get; set; } = 2;

    /// <summary>...and gives it this daily chance of falling ill (soaked; less when only a bit sweaty).</summary>
    public double ChillSicknessChancePerDay { get; set; } = 0.6;

    /// <summary>Sweat rubbed off per grooming stroke (brush or dry grass), only under a roof.</summary>
    public double RubDownPerStroke { get; set; } = 0.35;

    /// <summary>
    /// Generation a wild-born animal needs (by taming it by hand, see TreatSettings.Taming) before it
    /// lets anyone on its back to be broken in. Raised, bought or bred ones can be broken in anyway.
    /// </summary>
    public int BreakMinGeneration { get; set; } = 2;

    /// <summary>
    /// Wild kinds that can't be ridden at all, turned into the kind that can be broken in once they are
    /// tame enough (BreakMinGeneration). {variant} placeholders are filled from the animal.
    /// </summary>
    public Dictionary<string, string> TamedConversions { get; set; } = new()
    {
        ["feverstonewilds:horse-wild-*"] = "feverstonewilds:taminghorse-wild-{gender}-{type}"
    };

    public void Sanitize()
    {
        ExhaustedAfterSeconds = Math.Clamp(ExhaustedAfterSeconds, 5, 36000);
        RecoverSeconds = Math.Clamp(RecoverSeconds, 1, 36000);
        RestedBelow = Math.Clamp(RestedBelow, 0, 0.99);
        HeatFactorPerDegree = Math.Clamp(HeatFactorPerDegree, 0, 1);
        HotSunFactor = Math.Clamp(HotSunFactor, 0, 10);
        SweatAfterSeconds = Math.Clamp(SweatAfterSeconds, 5, 36000);
        SweatDryHours = Math.Clamp(SweatDryHours, 0.1, 1000);
        SweatStress = Math.Clamp(SweatStress, 0, 1);
        ChillStressFactor = Math.Clamp(ChillStressFactor, 0, 10);
        ChillSicknessChancePerDay = Math.Clamp(ChillSicknessChancePerDay, 0, 1);
        RubDownPerStroke = Math.Clamp(RubDownPerStroke, 0.01, 1);
        BreakMinGeneration = Math.Clamp(BreakMinGeneration, 0, 10);
        TamedConversions ??= new();
    }
}
