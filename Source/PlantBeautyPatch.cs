// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CropDomestication;

[HarmonyPatch(typeof(StatWorker), nameof(StatWorker.FinalizeValue))]
internal static class PlantBeautyPatch
{
    [ThreadStatic]
    private static int suppressAbstractStat;

    private static void Postfix(StatRequest req, ref float val, StatDef ___stat)
    {
        if ((___stat != StatDefOf.Beauty && ___stat != StatDefOf.BeautyOutdoors)
            || CropDomesticationGameComponent.Current is not { } state)
        {
            return;
        }

        if (req.Thing is Plant plant)
        {
            int level = state.GetLevel(plant.def, UpgradeKind.Beauty);
            if (level > 0 && (___stat == StatDefOf.Beauty || plant.def.StatBaseDefined(___stat)))
            {
                // Apply after vanilla rounding so the compounded value retains its fractions.
                val = UpgradeEffects.Beauty(val, level);
            }

            return;
        }

        // Abstract stat requests (plant menus, info cards) have no Thing. They
        // still need to see the cultivar's current Beauty.
        if (req.Thing == null && suppressAbstractStat == 0 && req.Def is ThingDef crop
            && (___stat == StatDefOf.Beauty || crop.StatBaseDefined(___stat)))
        {
            int level = state.GetLevel(crop, UpgradeKind.Beauty);
            if (level > 0)
            {
                val = UpgradeEffects.Beauty(val, level);
            }
        }
    }

    internal static float GetUnmodifiedAbstractStat(ThingDef crop, StatDef stat)
    {
        suppressAbstractStat++;
        try
        {
            return crop.GetStatValueAbstract(stat);
        }
        finally
        {
            suppressAbstractStat--;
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

    internal static void RefreshForCrop(ThingDef crop)
    {
        if (crop == null)
        {
            return;
        }

        foreach (ThingDef cultivarDef in CultivarAliases.CultivarDefs(crop))
        {
            foreach (Map map in Find.Maps)
            {
                foreach (Thing thing in map.listerThings.ThingsOfDef(cultivarDef))
                {
                    if (thing is Plant plant)
                    {
                        NotifyChanged(plant);
                    }
                }
            }
        }
    }
}
