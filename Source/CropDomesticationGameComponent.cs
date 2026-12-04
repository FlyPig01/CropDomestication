// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CropDomestication;

[StaticConstructorOnStartup]
internal static class Bootstrap
{
    static Bootstrap()
    {
        new Harmony("personal.cropdomestication").PatchAll(typeof(Bootstrap).Assembly);
    }
}

public sealed class CropDomesticationGameComponent : GameComponent
{
    private Dictionary<string, CropProgress> progress = new();
    private List<string> progressKeys;
    private List<CropProgress> progressValues;
    private HashSet<int> playerSownPlants = new();

    public CropDomesticationGameComponent(Game game)
    {
    }

    internal static CropDomesticationGameComponent Current => Verse.Current.Game?.GetComponent<CropDomesticationGameComponent>();

    internal bool IsPlayerSown(Plant plant) => plant != null && playerSownPlants.Contains(plant.thingIDNumber);

    internal void MarkPlayerSown(Plant plant)
    {
        if (playerSownPlants.Add(plant.thingIDNumber) && GetLevel(plant.def, UpgradeKind.Beauty) > 0)
        {
            PlantBeautyPatch.NotifyChanged(plant);
        }
    }

    internal void ForgetPlayerSown(Plant plant)
    {
        playerSownPlants.Remove(plant.thingIDNumber);
    }

    internal long GetPoints(ThingDef crop) => FindProgress(crop)?.Points ?? 0;
    internal int GetLevel(ThingDef crop, UpgradeKind kind) => FindProgress(crop)?.GetLevel(kind) ?? 0;

    internal int GetNextCost(ThingDef crop)
    {
        DomesticationTuningDef tuning = UpgradeEffects.Tuning;
        long totalLevels = FindProgress(crop)?.TotalLevels ?? 0;
        long cost = tuning.initialUpgradeCost + tuning.costIncrease * totalLevels;
        return (int)Math.Clamp(cost, 1L, Math.Max(1, tuning.maximumUpgradeCost));
    }

    internal void OnSuccessfulHarvest(Plant plant)
    {
        if (!IsPlayerSown(plant) || !plant.def.plant.Sowable)
        {
            return;
        }

        int cost = GetNextCost(plant.def);
        CropProgress cropProgress = GetOrCreateProgress(plant.def);
        bool wasEligible = cropProgress.Points >= cost;
        if (cropProgress.Points < long.MaxValue)
        {
            cropProgress.Points++;
        }

        if (!wasEligible && cropProgress.Points >= cost)
        {
            CropUpgradeLetter.Send(plant.def);
        }
    }

    internal bool TryUpgrade(ThingDef crop, UpgradeKind kind)
    {
        CropProgress cropProgress = FindProgress(crop);
        if (cropProgress == null || !UpgradeEffects.IsAvailable(crop, kind))
        {
            return false;
        }

        int cost = GetNextCost(crop);
        if (cropProgress.Points < cost || !cropProgress.IncreaseLevel(kind))
        {
            return false;
        }

        cropProgress.Points -= cost;
        if (kind == UpgradeKind.Beauty)
        {
            foreach (Map map in Find.Maps)
            {
                foreach (Thing thing in map.listerThings.ThingsOfDef(crop))
                {
                    if (thing is Plant plant && IsPlayerSown(plant))
                    {
                        PlantBeautyPatch.NotifyChanged(plant);
                    }
                }
            }
        }

        return true;
    }

    private CropProgress FindProgress(ThingDef crop)
    {
        return crop != null && progress.TryGetValue(crop.defName, out CropProgress entry) ? entry : null;
    }

    private CropProgress GetOrCreateProgress(ThingDef crop)
    {
        if (!progress.TryGetValue(crop.defName, out CropProgress entry))
        {
            entry = new CropProgress();
            progress.Add(crop.defName, entry);
        }

        return entry;
    }

    public override void ExposeData()
    {
        Scribe_Collections.Look(ref progress, "cropProgress", LookMode.Value, LookMode.Deep, ref progressKeys, ref progressValues);
        Scribe_Collections.Look(ref playerSownPlants, "playerSownPlants", LookMode.Value);
        progress ??= new Dictionary<string, CropProgress>();
        playerSownPlants ??= new HashSet<int>();
    }

    private sealed class CropProgress : IExposable
    {
        private Dictionary<UpgradeKind, int> levels = new();
        public long Points;

        public long TotalLevels
        {
            get
            {
                long total = 0;
                foreach (int level in levels.Values)
                {
                    total += level;
                }

                return total;
            }
        }

        public int GetLevel(UpgradeKind kind) => levels.TryGetValue(kind, out int level) ? level : 0;

        public bool IncreaseLevel(UpgradeKind kind)
        {
            int level = GetLevel(kind);
            if (level == int.MaxValue)
            {
                return false;
            }

            levels[kind] = level + 1;
            return true;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref Points, "points", 0L);
            Scribe_Collections.Look(ref levels, "levels", LookMode.Value, LookMode.Value);
            levels ??= new Dictionary<UpgradeKind, int>();
        }
    }
}

[HarmonyPatch(typeof(Thing), nameof(Thing.Destroy))]
internal static class ForgetDestroyedPlantPatch
{
    private static void Postfix(Thing __instance)
    {
        if (__instance is Plant { Destroyed: true } plant)
        {
            CropDomesticationGameComponent.Current?.ForgetPlayerSown(plant);
        }
    }
}
