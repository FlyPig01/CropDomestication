// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: GPL-3.0-only

using HarmonyLib;
using RimWorld;
using Verse;

namespace CropDomestication;

[HarmonyPatch(typeof(StatWorker), nameof(StatWorker.FinalizeValue))]
internal static class PlantBeautyPatch
{
    private static void Postfix(StatRequest req, ref float val, StatDef ___stat)
    {
        if (req.Thing is not Plant plant || (___stat != StatDefOf.Beauty && ___stat != StatDefOf.BeautyOutdoors)
            || CropDomesticationGameComponent.Current is not { } state || !state.IsPlayerSown(plant))
        {
            return;
        }

        int level = state.GetLevel(plant.def, UpgradeKind.Beauty);
        if (level > 0 && (___stat == StatDefOf.Beauty || plant.def.StatBaseDefined(___stat)))
        {
            // Apply after vanilla rounding so the compounded value retains its fractions.
            val = UpgradeEffects.Beauty(val, level);
        }
    }

    internal static void NotifyChanged(Plant plant)
    {
        StatDefOf.Beauty.Worker.ClearCacheForThing(plant);
        if (plant.def.StatBaseDefined(StatDefOf.BeautyOutdoors))
        {
            StatDefOf.BeautyOutdoors.Worker.ClearCacheForThing(plant);
        }

        plant.GetRoom()?.Notify_ContainedThingSpawnedOrDespawned(plant);
    }
}
