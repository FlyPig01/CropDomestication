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
/// Nice Plants still has two fixed assumptions that ignore cultivar levels:
/// a -3 C frost test and an unconditional toxic-fallout failure. Its normal
/// temperature growth calculation already reads the modified plant definition.
/// </summary>
internal static class NicePlantsCompatibility
{
    private const float VanillaFrostLimit = -3f;

    internal static void Apply(Harmony harmony)
    {
        Type growUtility = AccessTools.TypeByName("NicePlantsMenu.GrowUtility");
        if (growUtility == null)
        {
            return;
        }

        PatchTranspiler(harmony, growUtility, "SimulateDay", nameof(PatchFrostLimit));
        PatchTranspiler(harmony, growUtility, "CalculateDaysToHarvest", nameof(PatchToxicCheck));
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
        CropDomesticationGameComponent state = CropDomesticationGameComponent.Current;
        if (state == null || plant?.plant == null)
        {
            return VanillaFrostLimit;
        }

        int level = state.GetLevel(plant, UpgradeKind.Temperature);
        return level <= 0 ? VanillaFrostLimit : VanillaFrostLimit - UpgradeEffects.Tuning.temperaturePerLevel * level;
    }

    private static bool ToxicStillBlocks(ThingDef plant)
    {
        CropDomesticationGameComponent state = CropDomesticationGameComponent.Current;
        return state == null
            || !UpgradeEffects.IsHazardImmune(state.GetLevel(plant, UpgradeKind.Hazard));
    }
}
