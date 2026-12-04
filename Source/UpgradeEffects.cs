// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: GPL-3.0-only

using System;
using RimWorld;
using Verse;

namespace CropDomestication;

internal enum UpgradeKind
{
    Cold,
    Heat,
    Yield,
    Lifespan,
    Shade,
    PoorSoil,
    Blight,
    Beauty
}

public sealed class DomesticationTuningDef : Def
{
    public int initialUpgradeCost = 100;
    public int costIncrease = 50;
    public int maximumUpgradeCost = 1000;
    public float temperaturePerLevel = 10f;
    public double yieldPerLevel = 0.05;
    public double lifespanPerLevel = 0.10;
    public float lightFactorPerLevel = 0.75f;
    public float minimumFertilityReduction = 0.10f;
    public float fertilityLossFactorPerLevel = 0.75f;
    public float blightRiskFactorPerLevel = 0.75f;
    public double beautyPerLevel = 0.10;
}

internal static class UpgradeEffects
{
    internal static DomesticationTuningDef Tuning => DefDatabase<DomesticationTuningDef>.GetNamed("CD_Tuning");

    internal static bool IsAvailable(ThingDef crop, UpgradeKind kind)
    {
        PlantProperties plant = crop?.plant;
        if (plant == null || !plant.Sowable)
        {
            return false;
        }

        return kind switch
        {
            UpgradeKind.Yield => plant.harvestedThingDef != null && plant.harvestYield > 0f,
            UpgradeKind.Lifespan => plant.LimitedLifespan,
            UpgradeKind.PoorSoil => !plant.completelyIgnoreFertility &&
                (plant.fertilityMin > 0f || PlantUtility.GrowthRateFactorFor_Fertility(crop, 0f) < 1f),
            UpgradeKind.Blight => plant.Blightable,
            UpgradeKind.Cold or UpgradeKind.Heat or UpgradeKind.Shade or UpgradeKind.Beauty => true,
            _ => false
        };
    }

    internal static float MinTemperature(ThingDef crop, int level) => crop.plant.minGrowthTemperature - Tuning.temperaturePerLevel * level;
    internal static float MinOptimalTemperature(ThingDef crop, int level) => crop.plant.minOptimalGrowthTemperature - Tuning.temperaturePerLevel * level;
    internal static float MaxTemperature(ThingDef crop, int level) => crop.plant.maxGrowthTemperature + Tuning.temperaturePerLevel * level;
    internal static float MaxOptimalTemperature(ThingDef crop, int level) => crop.plant.maxOptimalGrowthTemperature + Tuning.temperaturePerLevel * level;

    internal static double HarvestYield(double originalHarvest, int level)
    {
        if (level <= 0 || originalHarvest <= 0d)
        {
            return originalHarvest;
        }

        return CompoundIncrease(originalHarvest, Tuning.yieldPerLevel, level, int.MaxValue, wholeIncreases: true);
    }

    internal static double LifespanDays(ThingDef crop, int level)
    {
        double maximumDays = int.MaxValue / (double)GenDate.TicksPerDay;
        return level <= 0 ? crop.plant.LifespanDays : CompoundIncrease(
            crop.plant.LifespanDays, Tuning.lifespanPerLevel, level, maximumDays, wholeIncreases: true);
    }

    internal static float MinimumGlow(ThingDef crop, int level) => crop.plant.growMinGlow * MathF.Pow(Tuning.lightFactorPerLevel, level);
    internal static float OptimalGlow(ThingDef crop, int level) => crop.plant.growOptimalGlow * MathF.Pow(Tuning.lightFactorPerLevel, level);

    internal static float MinimumFertility(ThingDef crop, int level)
    {
        return MathF.Max(0f, crop.plant.fertilityMin - Tuning.minimumFertilityReduction * level);
    }

    internal static float FertilityMultiplier(ThingDef crop, float fertility, int level)
    {
        float original = PlantUtility.GrowthRateFactorFor_Fertility(crop, fertility);
        return original < 1f && level > 0
            ? 1f - (1f - original) * MathF.Pow(Tuning.fertilityLossFactorPerLevel, level)
            : original;
    }

    internal static float BlightRisk(int level) => MathF.Pow(Tuning.blightRiskFactorPerLevel, level);

    internal static float Beauty(float original, int level)
    {
        // Vanilla formats beauty through a signed integer, even when the stat has fractions.
        float maximum = MathF.BitDecrement((float)int.MaxValue);
        return level <= 0 ? original : (float)CompoundIncrease(
            original, Tuning.beautyPerLevel, level, maximum, wholeIncreases: false);
    }

    private static double CompoundIncrease(double current, double rate, int levels, double maximum, bool wholeIncreases)
    {
        if (current >= maximum)
        {
            return current;
        }

        if (!(rate > 0d))
        {
            return Math.Min(maximum, current + levels);
        }

        if (!wholeIncreases)
        {
            int minimumLevels = (int)Math.Clamp(Math.Ceiling(1d / rate - current), 0d, levels);
            current += minimumLevels;
            return Math.Min(maximum, current * Math.Pow(1d + rate, levels - minimumLevels));
        }

        while (levels > 0 && current < maximum)
        {
            double increase = Math.Max(1d, Math.Floor(current * rate));
            double nextThreshold = Math.Min(maximum, (increase + 1d) / rate);
            int steps = (int)Math.Clamp(Math.Ceiling((nextThreshold - current) / increase), 1d, levels);

            // Recheck the last level at the boundary to account for floating-point rounding.
            if (steps > 1 && Math.Floor((current + increase * (steps - 1)) * rate) > increase)
            {
                steps--;
            }

            current += increase * steps;
            levels -= steps;
        }

        return Math.Min(maximum, current);
    }
}
