// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CropDomestication;

/// <summary>
/// Nice Plants Menu's maturity forecast ignores several cultivar effects.
/// Patch its frost death test, toxic-fallout check, fertility growth factor,
/// and VPE's custom temperature curves.
/// </summary>
internal static class NicePlantsCompatibility
{
    internal static void Apply(Harmony harmony)
    {
        Type growUtility = AccessTools.TypeByName("NicePlantsMenu.GrowUtility");
        if (growUtility == null)
        {
            return;
        }

        PatchTranspiler(harmony, growUtility, "SimulateDay", nameof(PatchFrostLimit));
        PatchTranspiler(harmony, growUtility, "SimulateDay", nameof(PatchTemperatureFactorCalls));
        PatchTranspiler(harmony, growUtility, "CalculateDaysToHarvest", nameof(PatchToxicCheck));
        PatchTranspiler(harmony, growUtility, "CalculateDaysToHarvest", nameof(PatchFertilityCalls));
        PatchTranspiler(harmony, growUtility, "CalculateHydroponics", nameof(PatchFertilityCalls));
    }

    private static void PatchTranspiler(Harmony harmony, Type growUtility, string methodName, string transpilerName)
    {
        MethodInfo target = AccessTools.DeclaredMethod(growUtility, methodName);
        if (target == null)
        {
            Log.Warning("[CropDomestication] NicePlantsMenu.GrowUtility." + methodName + " was not found.");
            return;
        }

        try
        {
            MethodInfo transpiler = AccessTools.Method(typeof(NicePlantsCompatibility), transpilerName);
            harmony.Patch(target, transpiler: new HarmonyMethod(transpiler));
        }
        catch (Exception exception)
        {
            Log.Warning("[CropDomestication] Could not patch NicePlantsMenu.GrowUtility." + methodName + ": " + exception);
        }
    }

    private static IEnumerable<CodeInstruction> PatchFrostLimit(IEnumerable<CodeInstruction> instructions)
    {
        Type growUtility = AccessTools.TypeByName("NicePlantsMenu.GrowUtility");
        FieldInfo minTempAllowed = growUtility == null ? null : AccessTools.Field(growUtility, "minTempAllowed");
        MethodInfo frostLimit = AccessTools.Method(typeof(NicePlantsCompatibility), nameof(FrostLimit));
        var result = new List<CodeInstruction>();
        bool replaced = false;

        foreach (CodeInstruction instruction in instructions)
        {
            if (minTempAllowed != null && instruction.opcode == OpCodes.Ldsfld
                && Equals(instruction.operand, minTempAllowed))
            {
                // SimulateDay's plant argument is arg 2. Replace the fixed field
                // load with a cultivar-aware frost limit and keep stack structure.
                instruction.opcode = OpCodes.Ldarg_2;
                instruction.operand = null;
                result.Add(instruction);
                result.Add(new CodeInstruction(OpCodes.Call, frostLimit));
                replaced = true;
            }
            else
            {
                result.Add(instruction);
            }
        }

        if (!replaced)
        {
            Log.Error("[CropDomestication] Could not patch NicePlantsMenu's frost limit; upgraded cold resistance may not be predicted correctly.");
        }

        return result;
    }

    private static IEnumerable<CodeInstruction> PatchToxicCheck(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo toxicStillBlocks = AccessTools.Method(typeof(NicePlantsCompatibility), nameof(ToxicStillBlocks));
        var result = new List<CodeInstruction>();
        bool replaced = false;

        foreach (CodeInstruction instruction in instructions)
        {
            result.Add(instruction);

            if (instruction.operand is MethodInfo method
                && (method.Name == nameof(GameConditionManager.ConditionIsActive))
                && method.DeclaringType == typeof(GameConditionManager)
                && (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt))
            {
                // After ConditionIsActive has pushed its bool, combine it with
                // "is this crop still vulnerable to toxic fallout?".
                result.Add(new CodeInstruction(OpCodes.Ldarg_1));
                result.Add(new CodeInstruction(OpCodes.Call, toxicStillBlocks));
                result.Add(new CodeInstruction(OpCodes.And));
                replaced = true;
            }
        }

        if (!replaced)
        {
            Log.Error("[CropDomestication] Could not patch NicePlantsMenu's toxic-fallout check; immune crops may still be predicted not to mature.");
        }

        return result;
    }

    private static float FrostLimit(ThingDef plant)
    {
        if (plant?.plant == null)
        {
            return -3f;
        }

        // Vanilla's per-plant frost threshold is minGrowthTemperature plus
        // Rand.RangeSeeded(-18, -10, thingID ^ const). A forecast cannot know
        // the future plant's ID, so use the least cold-hardy possible threshold.
        // Below it, freezing is possible; above it, every plant survives.
        return plant.plant.minGrowthTemperature - 10f;
    }

    private static bool ToxicStillBlocks(ThingDef plant)
    {
        CropDomesticationGameComponent state = CropDomesticationGameComponent.Current;
        return state == null
            || !UpgradeEffects.IsHazardImmune(state.GetLevel(plant, UpgradeKind.Hazard));
    }

    private static IEnumerable<CodeInstruction> PatchFertilityCalls(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo original = AccessTools.Method(typeof(PlantUtility), nameof(PlantUtility.GrowthRateFactorFor_Fertility),
            new[] { typeof(ThingDef), typeof(float) });
        MethodInfo replacement = AccessTools.Method(typeof(NicePlantsCompatibility), nameof(AdjustedFertility));
        var result = new List<CodeInstruction>();
        bool replaced = false;

        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Call && Equals(instruction.operand, original))
            {
                instruction.operand = replacement;
                replaced = true;
            }

            result.Add(instruction);
        }

        if (!replaced)
        {
            Log.Error("[CropDomestication] Could not patch NicePlantsMenu's fertility growth factor.");
        }

        return result;
    }

    private static float AdjustedFertility(ThingDef plant, float fertility)
    {
        CropDomesticationGameComponent state = CropDomesticationGameComponent.Current;
        int level = state != null && plant != null ? state.GetLevel(plant, UpgradeKind.PoorSoil) : 0;
        return level <= 0
            ? PlantUtility.GrowthRateFactorFor_Fertility(plant, fertility)
            : UpgradeEffects.FertilityMultiplier(plant, fertility, level);
    }

    private static IEnumerable<CodeInstruction> PatchTemperatureFactorCalls(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo original = AccessTools.Method(typeof(PlantUtility), nameof(PlantUtility.GrowthRateFactorFor_Temperature),
            new[] { typeof(ThingDef), typeof(float) });
        MethodInfo replacement = AccessTools.Method(typeof(NicePlantsCompatibility), nameof(AdjustedTemperatureFactor));
        var result = new List<CodeInstruction>();
        bool replaced = false;

        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Call && Equals(instruction.operand, original))
            {
                instruction.operand = replacement;
                replaced = true;
            }

            result.Add(instruction);
        }

        if (!replaced)
        {
            Log.Error("[CropDomestication] Could not patch NicePlantsMenu's temperature growth factor.");
        }

        return result;
    }

    private static float AdjustedTemperatureFactor(ThingDef plant, float temperature)
    {
        if (plant?.plant == null)
        {
            return PlantUtility.GrowthRateFactorFor_Temperature(plant, temperature);
        }

        bool winterResistant = VpeCompatibility.IsWinterResistant(plant);
        bool highTempAffected = VpeCompatibility.IsHighTempAffected(plant);
        if (!winterResistant && !highTempAffected)
        {
            return PlantUtility.GrowthRateFactorFor_Temperature(plant, temperature);
        }

        // VPE calls GrowthSeasonNow before applying its temperature curve.
        // Reproduce that gate with the forecast's average daily temperature.
        bool inSeason = temperature > plant.plant.minGrowthTemperature
            && temperature < plant.plant.maxGrowthTemperature;
        if (!inSeason)
        {
            return winterResistant ? 0.1f : 0f;
        }

        int level = CropDomesticationGameComponent.Current?.GetLevel(plant, UpgradeKind.Temperature) ?? 0;
        float shift = UpgradeEffects.Tuning.temperaturePerLevel * level;
        return winterResistant
            ? VpeCompatibility.WinterFactor(temperature, shift)
            : VpeCompatibility.HighTempFactor(temperature, shift);
    }
}
