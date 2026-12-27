// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace CropDomestication;

internal enum UpgradeKind
{
    // These names and positions are part of the save format. Keep them so that
    // old saves can still be read and migrated to Temperature/Hazard.
    Cold,
    Heat,
    Yield,
    Lifespan,
    Shade,
    PoorSoil,
    Blight,
    Beauty,

    // Canonical kinds added in 1.1. Growth is retired, but keeps its enum
    // value so old saves can be read and refunded.
    Temperature,
    Hazard,
    Growth,
    Glow
}

public sealed class DomesticationTuningDef : Def
{
    public int initialUpgradeCost = 50;
    public int costIncrease = 50;
    public int maximumUpgradeCost = 1000;
    public float temperaturePerLevel = 10f;
    public double yieldPerLevel = 0.20;
    public double lifespanPerLevel = 0.10;
    public float lightFactorPerLevel = 0.75f;
    public float minimumFertilityReduction = 0.10f;
    public float fertilityLossFactorPerLevel = 0.75f;
    public float hazardRiskFactorPerLevel = 0.75f;
    public int hazardImmunityLevel = 5;
    public double beautyPerLevel = 0.10;
    public float glowRadiusInitial = 2.9f;
    public float glowRadiusPerLevel = 0.6f;
}

internal static class UpgradeEffects
{
    internal static DomesticationTuningDef Tuning => DefDatabase<DomesticationTuningDef>.GetNamed("CD_Tuning");

    internal static int HazardImmunityLevel => Math.Max(1, Tuning.hazardImmunityLevel);

    internal static bool IsHazardImmune(int level) => level >= HazardImmunityLevel;

    internal static int GlowMaxLevel
    {
        get
        {
            float perLevel = Tuning.glowRadiusPerLevel;
            if (!(perLevel > 0f))
            {
                return 1;
            }

            return 1 + (int)MathF.Ceiling(
                MathF.Max(0f, GlowGrid.MaxLightRadius - Tuning.glowRadiusInitial) / perLevel);
        }
    }

    internal static int MaxLevel(ThingDef crop, UpgradeKind kind)
    {
        if (kind == UpgradeKind.Glow)
        {
            return GlowMaxLevel;
        }

        if (kind == UpgradeKind.Hazard)
        {
            return HazardImmunityLevel;
        }

        if (kind == UpgradeKind.Shade)
        {
            CropBaseline baseline = CropDefinitionState.Get(crop);
            if (baseline != null
                && (baseline.GrowMinGlow <= 0f && baseline.GrowOptimalGlow <= 0f
                    || VpeCompatibility.IgnoresLightInGrowth(crop)))
            {
                // Level 1 removes resting at night. Plants that already accept
                // darkness, or whose growth ignores light, get no further benefit.
                return 1;
            }
        }

        return int.MaxValue;
    }

    internal static bool IsAvailable(ThingDef crop, UpgradeKind kind)
    {
        CropBaseline baseline = CropDefinitionState.Get(crop);
        if (baseline == null)
        {
            return false;
        }

        return kind switch
        {
            UpgradeKind.Yield => baseline.HarvestYield > 0f,
            UpgradeKind.Lifespan => baseline.LifespanDaysPerGrowDays > 0f,
            UpgradeKind.PoorSoil => !baseline.CompletelyIgnoreFertility &&
                (baseline.FertilityMin > 0f || baseline.FertilitySensitivity > 0f),
            UpgradeKind.Hazard => baseline.Blightable || baseline.DieFromToxicFallout,
            UpgradeKind.Glow => !baseline.HasNativeGlower
                && (CropDomesticationGameComponent.Current?.GetLevel(crop, UpgradeKind.Shade) ?? 0) > 0,
            UpgradeKind.Temperature or UpgradeKind.Shade or UpgradeKind.Beauty => true,
            _ => false
        };
    }

    internal static float MinTemperature(float baseline, int level) => baseline - Tuning.temperaturePerLevel * level;
    internal static float MinOptimalTemperature(float baseline, int level) => baseline - Tuning.temperaturePerLevel * level;
    internal static float MaxTemperature(float baseline, int level) => baseline + Tuning.temperaturePerLevel * level;
    internal static float MaxOptimalTemperature(float baseline, int level) => baseline + Tuning.temperaturePerLevel * level;

    internal static double HarvestYield(double originalHarvest, int level)
    {
        if (level <= 0 || originalHarvest <= 0d)
        {
            return originalHarvest;
        }

        return CompoundCeilIncrease(originalHarvest, Tuning.yieldPerLevel, level, int.MaxValue);
    }

    internal static double LifespanDays(double originalDays, int level)
    {
        double maximumDays = int.MaxValue / (double)GenDate.TicksPerDay;
        return level <= 0 ? originalDays : CompoundIncrease(
            originalDays, Tuning.lifespanPerLevel, level, maximumDays, wholeIncreases: true);
    }

    internal static float MinimumGlow(float original, int level) => original * MathF.Pow(Tuning.lightFactorPerLevel, level);
    internal static float OptimalGlow(float original, int level) => original * MathF.Pow(Tuning.lightFactorPerLevel, level);

    internal static float MinimumFertility(float original, int level)
    {
        return MathF.Max(0f, original - Tuning.minimumFertilityReduction * level);
    }

    internal static float FertilityMultiplier(ThingDef crop, float fertility, int level)
    {
        return ReduceFertilityLoss(
            PlantUtility.GrowthRateFactorFor_Fertility(crop, fertility), level);
    }

    internal static float ReduceFertilityLoss(float fertilityFactor, int level)
    {
        return fertilityFactor < 1f && level > 0
            ? 1f - (1f - fertilityFactor) * MathF.Pow(Tuning.fertilityLossFactorPerLevel, level)
            : fertilityFactor;
    }

    internal static float HazardRisk(int level)
    {
        if (level <= 0)
        {
            return 1f;
        }

        if (IsHazardImmune(level))
        {
            return 0f;
        }

        return MathF.Pow(Tuning.hazardRiskFactorPerLevel, level);
    }

    internal static float Beauty(float original, int level)
    {
        // Vanilla formats beauty through a signed integer, even when the stat has fractions.
        float maximum = MathF.BitDecrement((float)int.MaxValue);
        return level <= 0 ? original : (float)CompoundIncrease(
            original, Tuning.beautyPerLevel, level, maximum, wholeIncreases: false);
    }

    internal static float GlowRadius(int level)
    {
        if (level <= 0)
        {
            return 0f;
        }

        return MathF.Min(
            GlowGrid.MaxLightRadius,
            Tuning.glowRadiusInitial + Tuning.glowRadiusPerLevel * (level - 1));
    }

    internal static int UpgradeCost(ThingDef crop, long totalLevels)
    {
        float multiplier = CropDomesticationMod.Settings?.GetCostMultiplier(crop) ?? 1f;
        return UpgradeCost(totalLevels, multiplier);
    }

    internal static int UpgradeCost(long totalLevels, float multiplier)
    {
        DomesticationTuningDef tuning = Tuning;
        long baseCost = tuning.initialUpgradeCost + tuning.costIncrease * totalLevels;
        baseCost = Math.Clamp(baseCost, 1L, Math.Max(1L, tuning.maximumUpgradeCost));
        // Settings are stored in 5% steps. Convert to an integer percentage before
        // ceiling so binary float noise cannot turn an exact price such as 5 into 6.
        int percent = Math.Clamp(
            (int)Math.Round(multiplier * 100d, MidpointRounding.AwayFromZero), 1, 100);
        long scaled = (baseCost * percent + 99L) / 100L;
        return scaled >= int.MaxValue ? int.MaxValue : (int)Math.Max(1L, scaled);
    }

    private static double CompoundCeilIncrease(double current, double rate, int levels, double maximum)
    {
        if (current >= maximum)
        {
            return current;
        }

        if (!(rate > 0d))
        {
            return Math.Min(maximum, current + levels);
        }

        while (levels > 0 && current < maximum)
        {
            double scaled = current * rate;
            double tolerance = 1e-9d * Math.Max(1d, Math.Abs(scaled));
            double increase = Math.Max(1d, Math.Ceiling(scaled - tolerance));
            double next = current + increase;
            if (!(next > current))
            {
                return maximum;
            }

            current = Math.Min(maximum, next);
            levels--;
        }

        return Math.Min(maximum, current);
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
