// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace CropDomestication;

internal static class PlantGrowthPatches
{
    [ThreadStatic]
    private static bool playerSowCheck;

    [ThreadStatic]
    private static ThingDef inspectedPlant;

    internal static bool BeginPlayerSowChecks(Pawn pawn)
    {
        return BeginPlayerSowChecks(pawn.Faction == Faction.OfPlayer);
    }

    private static bool BeginPlayerSowChecks(bool forPlayer)
    {
        bool previous = playerSowCheck;
        playerSowCheck = forPlayer;
        return previous;
    }

    [HarmonyPatch]
    private static class GrowerSeasonInspection
    {
        private static readonly string[] ExpandedZoneTypes =
        {
            "VanillaPlantsExpandedMorePlants.Zone_GrowingAquatic",
            "VanillaPlantsExpandedMorePlants.Zone_GrowingSandy",
            "VanillaPlantsExpandedMorePlants.Zone_GrowingFlowerGarden",
            "VanillaPlantsExpandedMushrooms.Zone_GrowingMushroom",
            "VanillaPlantsExpandedFlowers.Zone_BloomingFlowerZone"
        };

        private static IEnumerable<MethodBase> TargetMethods()
        {
            const string methodName = nameof(Zone_Growing.GetInspectString);
            yield return AccessTools.DeclaredMethod(typeof(Zone_Growing), methodName, Type.EmptyTypes);
            yield return AccessTools.DeclaredMethod(typeof(Building_PlantGrower), methodName, Type.EmptyTypes);

            foreach (string typeName in ExpandedZoneTypes)
            {
                Type type = AccessTools.TypeByName(typeName);
                if (type != null && AccessTools.DeclaredMethod(type, methodName, Type.EmptyTypes) is MethodInfo method)
                {
                    yield return method;
                }
            }
        }

        private static void Prefix(IPlantToGrowSettable __instance, out (bool sowCheck, ThingDef plant) __state)
        {
            bool previous = BeginPlayerSowChecks(__instance is Zone || __instance is Building_PlantGrower building
                && building.Faction == Faction.OfPlayer);
            __state = (previous, inspectedPlant);
            inspectedPlant = playerSowCheck ? __instance.GetPlantDefToGrow() : null;
        }

        private static Exception Finalizer(Exception __exception, (bool sowCheck, ThingDef plant) __state)
        {
            EndPlayerSowChecks(__state.sowCheck);
            inspectedPlant = __state.plant;
            return __exception;
        }
    }

    [HarmonyPatch]
    private static class AnnualSeasonEstimate
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            const string methodName = nameof(Zone_Growing.GrowingQuadrumsDescription);
            yield return AccessTools.DeclaredMethod(typeof(Zone_Growing), methodName, new[] { typeof(Map), typeof(ThingDef) });
            yield return AccessTools.DeclaredMethod(typeof(Zone_Growing), methodName, new[] { typeof(PlanetTile), typeof(ThingDef) });
        }

        private static void Prefix(ref ThingDef plantDef)
        {
            // VPE zone inspections pass null and otherwise show the default crop climate.
            if (plantDef == null && inspectedPlant != null && CropDomesticationGameComponent.Current is { } state
                && (state.GetLevel(inspectedPlant, UpgradeKind.Cold) > 0 || state.GetLevel(inspectedPlant, UpgradeKind.Heat) > 0))
            {
                plantDef = inspectedPlant;
            }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo minimum = AccessTools.Field(typeof(PlantProperties), nameof(PlantProperties.minOptimalGrowthTemperature));
            FieldInfo maximum = AccessTools.Field(typeof(PlantProperties), nameof(PlantProperties.maxOptimalGrowthTemperature));
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                if (instruction.LoadsField(minimum) || instruction.LoadsField(maximum))
                {
                    string helper = instruction.LoadsField(minimum) ? nameof(AdjustedMinimum) : nameof(AdjustedMaximum);
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(AnnualSeasonEstimate), helper));
                }
            }
        }

        private static float AdjustedMinimum(float original, ThingDef plant)
        {
            int level = playerSowCheck ? CropDomesticationGameComponent.Current?.GetLevel(plant, UpgradeKind.Cold) ?? 0 : 0;
            return level > 0 ? UpgradeEffects.MinOptimalTemperature(plant, level) : original;
        }

        private static float AdjustedMaximum(float original, ThingDef plant)
        {
            int level = playerSowCheck ? CropDomesticationGameComponent.Current?.GetLevel(plant, UpgradeKind.Heat) ?? 0 : 0;
            return level > 0 ? UpgradeEffects.MaxOptimalTemperature(plant, level) : original;
        }
    }

    internal static void EndPlayerSowChecks(bool previous)
    {
        playerSowCheck = previous;
    }

    private static int Level(Plant plant, UpgradeKind kind)
    {
        CropDomesticationGameComponent state = CropDomesticationGameComponent.Current;
        return state != null && (state.IsPlayerSown(plant) || PlantWorkPatches.IsPlayerSowing(plant))
            ? state.GetLevel(plant.def, kind)
            : 0;
    }

    private static int SowingLevel(ThingDef plant, IntVec3 cell, Map map, UpgradeKind kind)
    {
        CropDomesticationGameComponent state = CropDomesticationGameComponent.Current;
        if (state == null)
        {
            return 0;
        }
        if (playerSowCheck)
        {
            return state.GetLevel(plant, kind);
        }

        Plant onCell = cell.InBounds(map) ? cell.GetPlant(map) : null;
        return onCell?.def == plant ? Level(onCell, kind) : 0;
    }

    [HarmonyPatch]
    private static class PlayerSowChecks
    {
        private static readonly string[] ExpandedSowGivers =
        {
            "VanillaPlantsExpandedMorePlants.WorkGiver_GrowerSowAquatic",
            "VanillaPlantsExpandedMorePlants.WorkGiver_GrowerSowSandy",
            "VanillaPlantsExpandedMorePlants.WorkGiver_GrowerSowFlowerGarden",
            "VanillaPlantsExpandedMushrooms.WorkGiver_GrowerSowMushroom",
            "VanillaPlantsExpandedFlowers.WorkGiver_GrowerFlowers_Sow"
        };

        private static IEnumerable<MethodBase> TargetMethods()
        {
            const string methodName = nameof(WorkGiver_GrowerSow.JobOnCell);
            Type[] arguments = { typeof(Pawn), typeof(IntVec3), typeof(bool) };
            yield return AccessTools.DeclaredMethod(typeof(WorkGiver_GrowerSow), methodName, arguments);

            foreach (string typeName in ExpandedSowGivers)
            {
                Type type = AccessTools.TypeByName(typeName);
                if (type != null && AccessTools.DeclaredMethod(type, methodName, arguments) is MethodInfo method)
                {
                    yield return method;
                }
            }
        }

        private static void Prefix(Pawn __0, out bool __state)
        {
            __state = BeginPlayerSowChecks(__0);
        }

        private static Exception Finalizer(Exception __exception, bool __state)
        {
            EndPlayerSowChecks(__state);
            return __exception;
        }
    }

    [HarmonyPatch(typeof(PlantUtility), nameof(PlantUtility.GrowthSeasonNow),
        typeof(IntVec3), typeof(Map), typeof(ThingDef))]
    private static class SeasonCheck
    {
        private static void Postfix(IntVec3 c, Map map, ThingDef plantDef, ref bool __result)
        {
            if (__result || map == null || !c.InBounds(map))
            {
                return;
            }

            int cold = SowingLevel(plantDef, c, map, UpgradeKind.Cold);
            int heat = SowingLevel(plantDef, c, map, UpgradeKind.Heat);
            if ((cold > 0 || heat > 0) && c.GetRoomOrAdjacent(map, RegionType.Set_All) != null)
            {
                float temperature = c.GetTemperature(map);
                __result = temperature > UpgradeEffects.MinTemperature(plantDef, cold)
                    && temperature < UpgradeEffects.MaxTemperature(plantDef, heat);
            }
        }
    }

    [HarmonyPatch(typeof(PlantUtility), nameof(PlantUtility.CanEverPlantAt),
        new[] { typeof(ThingDef), typeof(IntVec3), typeof(Map), typeof(Thing), typeof(bool), typeof(bool), typeof(bool) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out,
            ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal })]
    private static class SowSiteCheck
    {
        private static readonly FieldInfo MinimumFertility = AccessTools.Field(typeof(PlantProperties), nameof(PlantProperties.fertilityMin));
        private static readonly FieldInfo MinimumTemperature = AccessTools.Field(typeof(PlantProperties), nameof(PlantProperties.minGrowthTemperature));
        private static readonly FieldInfo MaximumTemperature = AccessTools.Field(typeof(PlantProperties), nameof(PlantProperties.maxGrowthTemperature));

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                if (!instruction.LoadsField(MinimumFertility)
                    && !instruction.LoadsField(MinimumTemperature)
                    && !instruction.LoadsField(MaximumTemperature))
                {
                    continue;
                }

                string method = instruction.LoadsField(MinimumFertility)
                    ? nameof(AdjustedMinimumFertility)
                    : instruction.LoadsField(MinimumTemperature) ? nameof(AdjustedMinimumTemperature) : nameof(AdjustedMaximumTemperature);
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return new CodeInstruction(OpCodes.Ldarg_2);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SowSiteCheck), method));
            }
        }

        private static float AdjustedMinimumFertility(float original, ThingDef plant, IntVec3 cell, Map map)
        {
            int level = SowingLevel(plant, cell, map, UpgradeKind.PoorSoil);
            return level > 0 ? UpgradeEffects.MinimumFertility(plant, level) : original;
        }

        private static float AdjustedMinimumTemperature(float original, ThingDef plant, IntVec3 cell, Map map)
        {
            int level = SowingLevel(plant, cell, map, UpgradeKind.Cold);
            return level > 0 ? UpgradeEffects.MinTemperature(plant, level) : original;
        }

        private static float AdjustedMaximumTemperature(float original, ThingDef plant, IntVec3 cell, Map map)
        {
            int level = SowingLevel(plant, cell, map, UpgradeKind.Heat);
            return level > 0 ? UpgradeEffects.MaxTemperature(plant, level) : original;
        }
    }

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

            bool wasChecking = BeginPlayerSowChecks(true);
            try
            {
                foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
                {
                    if (def.plant?.Sowable != true || !def.plant.sowTags.Contains("Ground"))
                    {
                        continue;
                    }

                    int level = state.GetLevel(def, UpgradeKind.PoorSoil);
                    if (level > 0 && fertility >= UpgradeEffects.MinimumFertility(def, level)
                        && def.CanEverPlantAt(c, map, canWipePlantsExceptTree: true, checkMapTemperature: true))
                    {
                        __result = true;
                        return;
                    }
                }
            }
            finally
            {
                EndPlayerSowChecks(wasChecking);
            }
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.GrowthRateFactor_Temperature), MethodType.Getter)]
    private static class TemperatureGrowth
    {
        private static void Postfix(Plant __instance, ref float __result)
        {
            int cold = Level(__instance, UpgradeKind.Cold);
            int heat = Level(__instance, UpgradeKind.Heat);
            if ((cold == 0 && heat == 0)
                || !GenTemperature.TryGetTemperatureForCell(__instance.Position, __instance.Map, out float temperature))
            {
                return;
            }

            ThingDef def = __instance.def;
            if (cold > 0 && temperature < def.plant.minOptimalGrowthTemperature)
            {
                __result = Mathf.InverseLerp(UpgradeEffects.MinTemperature(def, cold),
                    UpgradeEffects.MinOptimalTemperature(def, cold), temperature);
            }
            else if (heat > 0 && temperature > def.plant.maxOptimalGrowthTemperature)
            {
                __result = Mathf.InverseLerp(UpgradeEffects.MaxTemperature(def, heat),
                    UpgradeEffects.MaxOptimalTemperature(def, heat), temperature);
            }
        }
    }

    [HarmonyPatch(typeof(Plant), "LeaflessTemperatureThresh", MethodType.Getter)]
    private static class FrostThreshold
    {
        private static void Postfix(Plant __instance, ref float __result)
        {
            int level = Level(__instance, UpgradeKind.Cold);
            if (level > 0)
            {
                __result += UpgradeEffects.MinTemperature(__instance.def, level) - __instance.def.plant.minGrowthTemperature;
            }
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.GrowthRateFactor_Fertility), MethodType.Getter)]
    private static class FertilityGrowth
    {
        private static void Postfix(Plant __instance, ref float __result)
        {
            int level = Level(__instance, UpgradeKind.PoorSoil);
            if (level > 0)
            {
                __result = UpgradeEffects.FertilityMultiplier(__instance.def,
                    __instance.Map.fertilityGrid.FertilityAt(__instance.Position), level);
            }
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.GrowthRateFactor_Light), MethodType.Getter)]
    private static class ShadeGrowth
    {
        private static void Postfix(Plant __instance, ref float __result)
        {
            int level = Level(__instance, UpgradeKind.Shade);
            if (level > 0)
            {
                float glow = __instance.Map.glowGrid.GroundGlowAt(__instance.Position);
                if (glow > 0f)
                {
                    __result = GenMath.InverseLerp(UpgradeEffects.MinimumGlow(__instance.def, level),
                        UpgradeEffects.OptimalGlow(__instance.def, level), glow);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Plant), "Resting", MethodType.Getter)]
    private static class NightRest
    {
        private static void Postfix(Plant __instance, ref bool __result)
        {
            if (__result && Level(__instance, UpgradeKind.Shade) > 0)
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.GetInspectString))]
    private static class LightRequirementText
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo minimumGlow = AccessTools.Field(typeof(PlantProperties), nameof(PlantProperties.growMinGlow));
            MethodInfo getGlow = AccessTools.Method(typeof(LightRequirementText), nameof(AdjustedMinimumGlow));
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                if (instruction.LoadsField(minimumGlow))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, getGlow);
                }
            }
        }

        private static float AdjustedMinimumGlow(float original, Plant plant)
        {
            int level = Level(plant, UpgradeKind.Shade);
            return level > 0 ? UpgradeEffects.MinimumGlow(plant.def, level) : original;
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.CurrentDyingDamagePerTick), MethodType.Getter)]
    private static class LifespanCheck
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo lifespan = AccessTools.PropertyGetter(typeof(PlantProperties), nameof(PlantProperties.LifespanTicks));
            MethodInfo adjustedLifespan = AccessTools.Method(typeof(LifespanCheck), nameof(AdjustedLifespan));
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(lifespan))
                {
                    var loadPlant = new CodeInstruction(OpCodes.Ldarg_0);
                    loadPlant.labels.AddRange(instruction.labels);
                    loadPlant.blocks.AddRange(instruction.blocks);
                    yield return loadPlant;
                    yield return new CodeInstruction(OpCodes.Call, adjustedLifespan);
                }
                else
                {
                    yield return instruction;
                }
            }
        }

        private static int AdjustedLifespan(PlantProperties properties, Plant plant)
        {
            int level = Level(plant, UpgradeKind.Lifespan);
            if (level == 0)
            {
                return properties.LifespanTicks;
            }

            double ticks = UpgradeEffects.LifespanDays(plant.def, level) * GenDate.TicksPerDay;
            return ticks >= int.MaxValue ? int.MaxValue : (int)ticks;
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.CropBlighted))]
    private static class ContractBlight
    {
        private static bool Prefix(Plant __instance)
        {
            int level = Level(__instance, UpgradeKind.Blight);
            return level == 0 || __instance.Blighted || Rand.Chance(UpgradeEffects.BlightRisk(level));
        }
    }
}
