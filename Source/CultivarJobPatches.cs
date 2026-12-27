// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace CropDomestication;

/// <summary>
/// Growing jobs compare the plant's def with the growing zone's chosen crop.
/// A yellow bell pepper is the same cultivar as its red parent, so it must not
/// count as an unwanted plant to cut or be skipped when cutting is disallowed.
/// </summary>
[HarmonyPatch(typeof(WorkGiver_GrowerSow), nameof(WorkGiver_GrowerSow.JobOnCell))]
internal static class CultivarSowJobPatch
{
    private static bool Prefix(Pawn pawn, IntVec3 c, ref Job __result)
    {
        Plant plant = c.GetPlant(pawn.Map);
        if (plant == null || !CultivarAliases.IsVariant(plant.def))
        {
            return true;
        }

        ThingDef wanted = WorkGiver_Grower.CalculateWantedPlantDef(c, pawn.Map);
        if (wanted != null
            && !plant.Blighted
            && !plant.Dying
            && CultivarAliases.Resolve(wanted) == CultivarAliases.Resolve(plant.def))
        {
            __result = null;
            return false;
        }

        return true;
    }
}

[HarmonyPatch(typeof(WorkGiver_GrowerHarvest), nameof(WorkGiver_GrowerHarvest.HasJobOnCell))]
internal static class CultivarHarvestJobPatch
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        FieldInfo defField = AccessTools.Field(typeof(Thing), "def");
        FieldInfo wantedField = AccessTools.Field(typeof(WorkGiver_Grower), "wantedPlantDef");
        MethodInfo resolve = AccessTools.Method(typeof(CultivarAliases), nameof(CultivarAliases.Resolve));
        var result = new List<CodeInstruction>();
        bool patched = false;

        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Ldsfld && Equals(instruction.operand, wantedField)
                && result.Count > 0
                && result[result.Count - 1].opcode == OpCodes.Ldfld
                && Equals(result[result.Count - 1].operand, defField))
            {
                // The original comparison is plant.def == wantedPlantDef.
                // Resolve the plant's def to its cultivar's seedable def first.
                result.Add(new CodeInstruction(OpCodes.Call, resolve));
                patched = true;
            }

            result.Add(instruction);
        }

        if (!patched)
        {
            Log.Error("[CropDomestication] Could not make the harvest job recognize yellow bell pepper as its red cultivar.");
        }

        return result;
    }
}
