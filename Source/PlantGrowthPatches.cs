// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CropDomestication;

internal static class PlantGrowthPatches
{
    [HarmonyPatch(typeof(Designator_ZoneAdd_Growing), nameof(Designator_ZoneAdd_Growing.CanDesignateCell))]
    private static class PoorSoilZone
    {
        private static void Postfix(Designator_ZoneAdd_Growing __instance, IntVec3 c, ref AcceptanceReport __result)
        {
            CropDomesticationGameComponent state = CropDomesticationGameComponent.Current;
            Map map = __instance.Map;
            if (__result.Accepted || state == null || map == null || !c.InBounds(map)
                || map.zoneManager.ZoneAt(c) is Zone existing && existing.GetType() != typeof(Zone_Growing)
                || !Designator_ZoneAdd.IsZoneableCell(c, map).Accepted)
            {
                return;
            }

            // Only extend zoning to soil supported by a trained crop. Native
            // planting checks still handle terrain tags, pollution and obstructions.
            TerrainDef terrain = c.GetTerrain(map);
            float fertility = map.fertilityGrid.FertilityAt(c);
            if (terrain == null || !terrain.IsSoil || terrain.IsWater || fertility < 0f)
            {
                return;
            }

            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.plant?.Sowable != true || !def.plant.sowTags.Contains("Ground")
                    || state.GetLevel(def, UpgradeKind.PoorSoil) <= 0)
                {
                    continue;
                }

                if (fertility >= def.plant.fertilityMin
                    && def.CanEverPlantAt(c, map, canWipePlantsExceptTree: true, checkMapTemperature: true))
                {
                    __result = true;
                    return;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.GrowthRateFactor_Fertility), MethodType.Getter)]
    private static class FertilityGrowth
    {
        private static void Postfix(Plant __instance, ref float __result)
        {
            int level = CropDomesticationGameComponent.Current?.GetLevel(__instance.def, UpgradeKind.PoorSoil) ?? 0;
            if (level > 0)
            {
                __result = UpgradeEffects.ReduceFertilityLoss(__result, level);
            }
        }
    }

    [HarmonyPatch(typeof(Plant), "Resting", MethodType.Getter)]
    private static class NightRest
    {
        private static void Postfix(Plant __instance, ref bool __result)
        {
            if (__result
                && (CropDomesticationGameComponent.Current?.GetLevel(__instance.def, UpgradeKind.Shade) ?? 0) > 0)
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(Command_SetPlantToGrow), "WarnAsAppropriate")]
    private static class LightImmuneCavePlantWarning
    {
        private static void Prefix(ThingDef plantDef, out bool __state)
        {
            __state = false;
            CropBaseline baseline = CropDefinitionState.Get(plantDef);
            if (baseline?.DiesToLight != true)
            {
                return;
            }

            int shadeLevel = CropDomesticationGameComponent.Current?.GetLevel(plantDef, UpgradeKind.Shade) ?? 0;
            if (shadeLevel <= 0)
            {
                return;
            }

            // The original warning block also handles missing grower skill.
            // Only hide the light warning, after the skill warning has run.
            __state = plantDef.plant.cavePlant;
            if (__state)
            {
                plantDef.plant.cavePlant = false;
            }
        }

        private static void Postfix(ThingDef plantDef, bool __state)
        {
            if (__state)
            {
                plantDef.plant.cavePlant = true;
            }
        }

        private static Exception Finalizer(ThingDef plantDef, bool __state, Exception __exception)
        {
            if (__state && plantDef?.plant != null)
            {
                plantDef.plant.cavePlant = true;
            }

            return __exception;
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.CropBlighted))]
    private static class ContractBlight
    {
        private static bool Prefix(Plant __instance)
        {
            int level = CropDomesticationGameComponent.Current?.GetLevel(__instance.def, UpgradeKind.Hazard) ?? 0;
            bool infected;
            if (level <= 0)
            {
                infected = true;
            }
            else if (UpgradeEffects.IsHazardImmune(level))
            {
                infected = false;
            }
            else
            {
                infected = __instance.Blighted || Rand.Chance(UpgradeEffects.HazardRisk(level));
            }

            if (infected && !__instance.Blighted)
            {
                BlightIncidentGuard.RecordInfection();
            }

            return infected;
        }
    }

    [HarmonyPatch(typeof(GameCondition_ToxicFallout), nameof(GameCondition_ToxicFallout.DoCellSteadyEffects))]
    private static class ToxicDeathChance
    {
        private const float VanillaToxicKillChance = 0.0065f;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var result = new List<CodeInstruction>();
            bool replaced = false;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldc_R4 && instruction.operand is float value && value == VanillaToxicKillChance)
                {
                    // At this point vanilla has the random roll on the stack. Local 2
                    // is the Thing currently being checked in DoCellSteadyEffects.
                    result.Add(new CodeInstruction(OpCodes.Ldloc_2));
                    result.Add(new CodeInstruction(OpCodes.Call,
                        AccessTools.Method(typeof(ToxicDeathChance), nameof(AdjustedChance))));
                    replaced = true;
                }
                else
                {
                    result.Add(instruction);
                }
            }

            if (!replaced)
            {
                Log.Error("[CropDomestication] Could not patch GameCondition_ToxicFallout.DoCellSteadyEffects; toxic fallout resistance will not work.");
            }

            return result;
        }

        private static float AdjustedChance(Thing thing)
        {
            if (thing is not Plant plant)
            {
                return VanillaToxicKillChance;
            }

            int level = CropDomesticationGameComponent.Current?.GetLevel(plant.def, UpgradeKind.Hazard) ?? 0;
            return level <= 0 ? VanillaToxicKillChance : VanillaToxicKillChance * UpgradeEffects.HazardRisk(level);
        }
    }
}
