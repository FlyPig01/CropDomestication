// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System;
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
    internal static void Apply(Harmony harmony)
    {
        PatchPostfix(harmony, "VanillaPlantsExpanded.Plant_HighTempAffected",
            "GrowthRateFactor_TemperatureHot", nameof(HighTempPostfix));
        PatchPostfix(harmony, "VanillaPlantsExpanded.Plant_WinterResistant",
            "GrowthRateFactor_TemperatureCold", nameof(WinterPostfix));
        PatchPostfix(harmony, "VanillaPlantsExpanded.Plant_StopsGrowingInToxins",
            "GrowthRateFactor_Toxins", nameof(ToxinsPostfix));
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
}
