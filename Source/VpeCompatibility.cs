// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace CropDomestication;

/// <summary>
/// Some VPE crops calculate temperature from hard-coded curves instead of the
/// plant definition. Extend those curves outward by the cultivar temperature
/// step while retaining their original shape. VPE also stops cabbages from
/// growing in toxic fallout even when the cultivar can no longer be hurt by it.
/// </summary>
internal static class VpeCompatibility
{
    private const string WinterResistantType = "VanillaPlantsExpanded.Plant_WinterResistant";
    private const string HighTempAffectedType = "VanillaPlantsExpanded.Plant_HighTempAffected";

    internal static void Apply(Harmony harmony)
    {
        PatchPostfix(harmony, "VanillaPlantsExpanded.Plant_HighTempAffected",
            "GrowthRateFactor_TemperatureHot", nameof(HighTempPostfix));
        PatchPostfix(harmony, "VanillaPlantsExpanded.Plant_WinterResistant",
            "GrowthRateFactor_TemperatureCold", nameof(WinterPostfix));
        PatchPostfix(harmony, "VanillaPlantsExpanded.Plant_StopsGrowingInToxins",
            "GrowthRateFactor_Toxins", nameof(ToxinsPostfix));
        PatchLightDeathOverride(harmony);
        PatchBellPepperTransform(harmony);
    }

    private static void PatchLightDeathOverride(Harmony harmony)
    {
        Type type = AccessTools.TypeByName("VanillaPlantsExpandedMushrooms.Plant_HandlesLowLightAndReleasesRot");
        if (type == null)
        {
            return;
        }

        MethodInfo getter = AccessTools.PropertyGetter(type, nameof(Plant.DyingBecauseExposedToLight));
        if (getter == null)
        {
            Log.Warning("[CropDomestication] Could not find the stinker light-death getter.");
            return;
        }

        try
        {
            MethodInfo postfix = AccessTools.Method(typeof(VpeCompatibility), nameof(LightDeathPostfix));
            harmony.Patch(getter, postfix: new HarmonyMethod(postfix));
        }
        catch (Exception exception)
        {
            Log.Warning("[CropDomestication] Could not patch the stinker light-death getter: " + exception);
        }
    }

    private static void LightDeathPostfix(object __instance, ref bool __result)
    {
        if (__result && __instance is Plant plant
            && (CropDomesticationGameComponent.Current?.GetLevel(plant.def, UpgradeKind.Shade) ?? 0) > 0)
        {
            __result = false;
        }
    }

    private static void PatchBellPepperTransform(Harmony harmony)
    {
        Type transformType = AccessTools.TypeByName("VanillaPlantsExpandedMorePlants.Plant_TransformOnMaturity");
        if (transformType == null)
        {
            return;
        }

        MethodInfo tick = AccessTools.DeclaredMethod(transformType, "TickLong");
        if (tick == null)
        {
            Log.Warning("[CropDomestication] Could not find Plant_TransformOnMaturity.TickLong.");
            return;
        }

        try
        {
            MethodInfo prefix = AccessTools.Method(typeof(VpeCompatibility), nameof(TransformPrefix));
            MethodInfo postfix = AccessTools.Method(typeof(VpeCompatibility), nameof(TransformPostfix));
            harmony.Patch(tick,
                prefix: new HarmonyMethod(prefix),
                postfix: new HarmonyMethod(postfix));
        }
        catch (Exception exception)
        {
            Log.Warning("[CropDomestication] Could not patch bell pepper transformation: " + exception);
        }
    }

    private sealed class TransformOrigin
    {
        public Map Map;
        public IntVec3 Center;
        public HashSet<int> PlantIds;
        public bool WasPlayerSown;
        public bool WasSown;
    }

    private static void TransformPrefix(object __instance, out TransformOrigin __state)
    {
        __state = null;
        if (__instance is not Plant plant || plant.Map == null)
        {
            return;
        }

        bool wasPlayerSown = CropDomesticationGameComponent.Current?.IsPlayerSown(plant) == true;
        if (!plant.sown && !wasPlayerSown)
        {
            return;
        }

        var ids = new HashSet<int>();
        foreach (IntVec3 cell in CellRect.CenteredOn(plant.Position, 1).ClipInsideMap(plant.Map))
        {
            foreach (Thing thing in cell.GetThingList(plant.Map))
            {
                if (thing is Plant nearby)
                {
                    ids.Add(nearby.thingIDNumber);
                }
            }
        }

        __state = new TransformOrigin
        {
            Map = plant.Map,
            Center = plant.Position,
            PlantIds = ids,
            WasPlayerSown = wasPlayerSown,
            WasSown = plant.sown
        };
    }

    private static void TransformPostfix(object __instance, TransformOrigin __state)
    {
        if (__state == null)
        {
            return;
        }

        foreach (IntVec3 cell in CellRect.CenteredOn(__state.Center, 1).ClipInsideMap(__state.Map))
        {
            foreach (Thing thing in cell.GetThingList(__state.Map))
            {
                if (thing is Plant plant && plant.Spawned
                    && !__state.PlantIds.Contains(plant.thingIDNumber)
                    && CultivarAliases.IsVariant(plant.def))
                {
                    if (__state.WasSown || __state.WasPlayerSown)
                    {
                        plant.sown = true;
                    }

                    if (__state.WasPlayerSown)
                    {
                        CropDomesticationGameComponent.Current?.MarkPlayerSown(plant);
                    }

                    return;
                }
            }
        }
    }

    private static void PatchPostfix(Harmony harmony, string typeName, string propertyName, string postfixName)
    {
        Type type = AccessTools.TypeByName(typeName);
        if (type == null)
        {
            return;
        }

        MethodInfo getter = AccessTools.PropertyGetter(type, propertyName);
        if (getter == null)
        {
            Log.Warning("[CropDomestication] Could not find " + typeName + "." + propertyName + ".");
            return;
        }

        try
        {
            MethodInfo postfix = AccessTools.Method(typeof(VpeCompatibility), postfixName);
            harmony.Patch(getter, postfix: new HarmonyMethod(postfix));
        }
        catch (Exception exception)
        {
            Log.Warning("[CropDomestication] Could not patch " + typeName + "." + propertyName + ": " + exception);
        }
    }

    private static void HighTempPostfix(object __instance, ref float __result)
    {
        if (__instance is Plant plant && TryGetTemperature(plant, out float temperature))
        {
            int level = CropDomesticationGameComponent.Current?.GetLevel(plant.def, UpgradeKind.Temperature) ?? 0;
            if (level > 0)
            {
                __result = HighTempFactor(temperature, TemperatureShift(level));
            }
        }
    }

    private static void WinterPostfix(object __instance, ref float __result)
    {
        if (__instance is Plant plant && TryGetTemperature(plant, out float temperature))
        {
            int level = CropDomesticationGameComponent.Current?.GetLevel(plant.def, UpgradeKind.Temperature) ?? 0;
            if (level > 0)
            {
                __result = WinterFactor(temperature, TemperatureShift(level));
            }
        }
    }

    private static void ToxinsPostfix(object __instance, ref float __result)
    {
        if (__instance is Plant plant
            && CropDomesticationGameComponent.Current?.GetLevel(plant.def, UpgradeKind.Hazard) is int level
            && UpgradeEffects.IsHazardImmune(level))
        {
            __result = 1f;
        }
    }

    private static bool TryGetTemperature(Plant plant, out float temperature)
    {
        temperature = 0f;
        return plant?.Map != null
            && GenTemperature.TryGetTemperatureForCell(plant.Position, plant.Map, out temperature);
    }

    private static float TemperatureShift(int level)
    {
        return UpgradeEffects.Tuning.temperaturePerLevel * level;
    }

    // The constants below mirror the two VPE custom curves for the installed
    // VPE version. The shift expands the cold and hot ends without changing
    // the original curve at level zero.
    internal static float HighTempFactor(float temperature, float shift)
    {
        float coldFull = 10f - shift;
        if (temperature < coldFull)
        {
            return Mathf.InverseLerp(0f - shift, coldFull, temperature);
        }

        float hotDecline = 60f + shift;
        if (temperature > 37f && temperature < hotDecline)
        {
            return 1.3f;
        }

        if (temperature > hotDecline)
        {
            return Mathf.InverseLerp(70f + shift, hotDecline, temperature);
        }

        return 1f;
    }

    internal static float WinterFactor(float temperature, float shift)
    {
        float coldFull = 10f - shift;
        if (temperature < coldFull)
        {
            return Mathf.InverseLerp(-5f - shift, coldFull, temperature);
        }

        float hotOptimal = 42f + shift;
        if (temperature > hotOptimal)
        {
            return Mathf.InverseLerp(58f + shift, hotOptimal, temperature);
        }

        return 1f;
    }

    internal static float PreviewMinTemperature(CropBaseline baseline, int level)
    {
        // GrowthSeasonNow still gates planting and growth by the def's
        // minGrowthTemperature; the winter-resistant curve cannot bypass it.
        return UpgradeEffects.MinTemperature(baseline.MinGrowthTemperature, level);
    }

    internal static float PreviewMinOptimalTemperature(CropBaseline baseline, int level)
    {
        if (IsWinterResistant(baseline.Crop) || IsHighTempAffected(baseline.Crop))
        {
            // Both custom curves reach full growth at 10 °C, not at the
            // generic optimum field (6 °C).
            return 10f - TemperatureShift(level);
        }

        return UpgradeEffects.MinOptimalTemperature(baseline.MinOptimalGrowthTemperature, level);
    }

    internal static float PreviewMaxOptimalTemperature(CropBaseline baseline, int level)
    {
        if (IsHighTempAffected(baseline.Crop))
        {
            // VPE's heat bonus continues until its seasonal growth limit.
            return UpgradeEffects.MaxTemperature(baseline.MaxGrowthTemperature, level);
        }

        return UpgradeEffects.MaxOptimalTemperature(baseline.MaxOptimalGrowthTemperature, level);
    }

    internal static float PreviewMaxTemperature(CropBaseline baseline, int level)
    {
        return UpgradeEffects.MaxTemperature(baseline.MaxGrowthTemperature, level);
    }

    internal static bool IsWinterResistant(ThingDef crop) => HasBaseClass(crop, WinterResistantType);

    internal static bool IsHighTempAffected(ThingDef crop) => HasBaseClass(crop, HighTempAffectedType);

    internal static bool IgnoresLightInGrowth(ThingDef crop)
    {
        return HasBaseClass(crop, "VanillaPlantsExpandedMushrooms.Plant_IgnoresLight")
            || HasBaseClass(crop, "VanillaPlantsExpandedMushrooms.Plant_Thermoregulating")
            || HasBaseClass(crop, "VanillaPlantsExpandedMushrooms.Plant_Firefoam");
    }

    private static bool HasBaseClass(ThingDef crop, string fullName)
    {
        for (Type type = crop?.thingClass; type != null; type = type.BaseType)
        {
            if (type.FullName == fullName)
            {
                return true;
            }
        }

        return false;
    }
}
