// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using RimWorld;
using Verse;

namespace CropDomestication;

internal sealed class CropBaseline
{
    public ThingDef Crop;
    public float MinGrowthTemperature;
    public float MaxGrowthTemperature;
    public float MinOptimalGrowthTemperature;
    public float MaxOptimalGrowthTemperature;
    public float GrowDays;
    public float HarvestYield;
    public float LifespanDays;
    public float LifespanDaysPerGrowDays;
    public float GrowMinGlow;
    public float GrowOptimalGlow;
    public float Beauty;
    public float BeautyOutdoors;
    public float FertilityMin;
    public float FertilitySensitivity;
    public float HarvestAfterGrowth;
    public bool Sowable;
    public bool DiesToLight;
    public Pollution Pollution;
    public bool Blightable;
    public bool DieFromToxicFallout;
    public bool NeverBlightable;
    public bool IsTree;
    public bool CompletelyIgnoreFertility;
    public bool HasNativeGlower;
    public CompProperties_Glower ManagedGlow;
    public List<string> SowTags;
}

/// <summary>
/// Keeps the unmodified plant properties and applies the current cultivar levels
/// back to each crop's ThingDef. Vanilla/Nice Plants read these fields directly.
/// </summary>
internal static class CropDefinitionState
{
    private static Dictionary<ThingDef, CropBaseline> baselines;

    internal static IEnumerable<CropBaseline> AllBaselines
    {
        get
        {
            EnsureInitialized();
            return baselines.Values;
        }
    }

    internal static void EnsureInitialized()
    {
        if (baselines != null)
        {
            return;
        }

        baselines = new Dictionary<ThingDef, CropBaseline>();
        foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (def.plant?.Sowable == true || CultivarAliases.IsVariant(def))
            {
                baselines[def] = Capture(def);
            }
        }
    }

    internal static CropBaseline Get(ThingDef crop)
    {
        EnsureInitialized();
        if (crop?.plant == null || (crop.plant.Sowable != true && !CultivarAliases.IsVariant(crop)))
        {
            return null;
        }

        if (!baselines.TryGetValue(crop, out CropBaseline baseline))
        {
            baseline = Capture(crop);
            baselines.Add(crop, baseline);
        }

        return baseline;
    }

    internal static void ResetAllToBaseline()
    {
        EnsureInitialized();
        foreach (CropBaseline baseline in baselines.Values)
        {
            ApplyFields(baseline, null);
        }
    }

    internal static void ApplyAll(CropDomesticationGameComponent state)
    {
        EnsureInitialized();
        foreach (CropBaseline baseline in baselines.Values)
        {
            ApplyFields(baseline, state);
        }
    }

    internal static void Apply(CropDomesticationGameComponent state, ThingDef crop)
    {
        foreach (ThingDef cultivarDef in CultivarAliases.CultivarDefs(crop))
        {
            CropBaseline baseline = Get(cultivarDef);
            if (baseline != null)
            {
                ApplyFields(baseline, state);
            }
        }
    }

    internal static void ClearExistingBlight(ThingDef crop)
    {
        if (crop == null)
        {
            return;
        }

        foreach (ThingDef cultivarDef in CultivarAliases.CultivarDefs(crop))
        {
            ClearExistingBlightForDef(cultivarDef);
        }
    }

    private static void ClearExistingBlightForDef(ThingDef crop)
    {
        foreach (Map map in Find.Maps)
        {
            foreach (Thing thing in map.listerThings.ThingsOfDef(crop))
            {
                if (thing is not Plant { Spawned: true } plant)
                {
                    continue;
                }

                List<Thing> things = plant.Position.GetThingList(map);
                for (int i = things.Count - 1; i >= 0; i--)
                {
                    if (things[i] is Blight blight && !blight.Destroyed)
                    {
                        blight.Destroy();
                    }
                }
            }
        }
    }

    private static CropBaseline Capture(ThingDef def)
    {
        PlantProperties plant = def.plant;
        return new CropBaseline
        {
            Crop = def,
            MinGrowthTemperature = plant.minGrowthTemperature,
            MaxGrowthTemperature = plant.maxGrowthTemperature,
            MinOptimalGrowthTemperature = plant.minOptimalGrowthTemperature,
            MaxOptimalGrowthTemperature = plant.maxOptimalGrowthTemperature,
            GrowDays = plant.growDays,
            HarvestYield = plant.harvestYield,
            LifespanDays = plant.LifespanDays,
            LifespanDaysPerGrowDays = plant.lifespanDaysPerGrowDays,
            GrowMinGlow = plant.growMinGlow,
            GrowOptimalGlow = plant.growOptimalGlow,
            Beauty = PlantBeautyPatch.GetUnmodifiedAbstractStat(def, StatDefOf.Beauty),
            BeautyOutdoors = def.StatBaseDefined(StatDefOf.BeautyOutdoors)
                ? PlantBeautyPatch.GetUnmodifiedAbstractStat(def, StatDefOf.BeautyOutdoors)
                : 0f,
            FertilityMin = plant.fertilityMin,
            FertilitySensitivity = plant.fertilitySensitivity,
            HarvestAfterGrowth = plant.harvestAfterGrowth,
            Sowable = plant.Sowable,
            DiesToLight = plant.diesToLight,
            Pollution = plant.pollution,
            Blightable = plant.Blightable,
            DieFromToxicFallout = plant.dieFromToxicFallout,
            NeverBlightable = plant.neverBlightable,
            IsTree = plant.IsTree,
            CompletelyIgnoreFertility = plant.completelyIgnoreFertility,
            HasNativeGlower = PlantGlow.HasGlower(def),
            SowTags = plant.sowTags != null ? new List<string>(plant.sowTags) : new List<string>()
        };
    }

    private static void ApplyFields(CropBaseline baseline, CropDomesticationGameComponent state)
    {
        ThingDef crop = baseline.Crop;
        PlantProperties plant = crop.plant;

        int temperatureLevel = GetLevel(state, crop, UpgradeKind.Temperature);
        int yieldLevel = GetLevel(state, crop, UpgradeKind.Yield);
        int lifespanLevel = GetLevel(state, crop, UpgradeKind.Lifespan);
        int shadeLevel = GetLevel(state, crop, UpgradeKind.Shade);
        int poorSoilLevel = GetLevel(state, crop, UpgradeKind.PoorSoil);
        int hazardLevel = GetLevel(state, crop, UpgradeKind.Hazard);

        plant.minGrowthTemperature = UpgradeEffects.MinTemperature(baseline.MinGrowthTemperature, temperatureLevel);
        plant.maxGrowthTemperature = UpgradeEffects.MaxTemperature(baseline.MaxGrowthTemperature, temperatureLevel);
        plant.minOptimalGrowthTemperature = UpgradeEffects.MinOptimalTemperature(baseline.MinOptimalGrowthTemperature, temperatureLevel);
        plant.maxOptimalGrowthTemperature = UpgradeEffects.MaxOptimalTemperature(baseline.MaxOptimalGrowthTemperature, temperatureLevel);

        plant.growDays = baseline.GrowDays;
        if (baseline.LifespanDaysPerGrowDays > 0f)
        {
            // growDays is also part of vanilla's lifespan calculation. Recompute
            // lifespanDaysPerGrowDays from the baseline growth time.
            double lifespanDays = UpgradeEffects.LifespanDays(baseline.LifespanDays, lifespanLevel);
            plant.lifespanDaysPerGrowDays = (float)(lifespanDays / baseline.GrowDays);
        }
        else
        {
            plant.lifespanDaysPerGrowDays = 0f;
        }

        plant.harvestYield = (float)UpgradeEffects.HarvestYield(baseline.HarvestYield, yieldLevel);
        plant.growMinGlow = UpgradeEffects.MinimumGlow(baseline.GrowMinGlow, shadeLevel);
        plant.growOptimalGlow = UpgradeEffects.OptimalGlow(baseline.GrowOptimalGlow, shadeLevel);
        plant.diesToLight = baseline.DiesToLight && shadeLevel <= 0;
        plant.fertilityMin = UpgradeEffects.MinimumFertility(baseline.FertilityMin, poorSoilLevel);

        plant.harvestAfterGrowth = baseline.HarvestAfterGrowth;

        plant.sowTags = baseline.SowTags != null
            ? new List<string>(baseline.SowTags)
            : new List<string>();

        bool hazardImmune = UpgradeEffects.IsHazardImmune(hazardLevel);
        plant.neverBlightable = baseline.NeverBlightable || hazardImmune;
        plant.dieFromToxicFallout = baseline.DieFromToxicFallout && !hazardImmune;
        plant.pollution = hazardImmune ? Pollution.Any : baseline.Pollution;

        PlantGlow.ApplyDefinition(baseline, GetLevel(state, crop, UpgradeKind.Glow));
    }

    private static int GetLevel(CropDomesticationGameComponent state, ThingDef crop, UpgradeKind kind)
    {
        return state?.GetLevel(crop, kind) ?? 0;
    }
}
