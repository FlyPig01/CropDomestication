// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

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
        var harmony = new Harmony("personal.cropdomestication");
        harmony.PatchAll(typeof(Bootstrap).Assembly);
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
        // Definitions are shared by the process. Clear any effects left by the
        // previously loaded save before the new save's levels are applied.
        CropDefinitionState.ResetAllToBaseline();
    }

    internal static CropDomesticationGameComponent Current => Verse.Current.Game?.GetComponent<CropDomesticationGameComponent>();

    internal bool IsPlayerSown(Plant plant) => plant != null && playerSownPlants.Contains(plant.thingIDNumber);

    internal void MarkPlayerSown(Plant plant)
    {
        if (plant != null)
        {
            playerSownPlants.Add(plant.thingIDNumber);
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
        if (crop == null || !UpgradeEffects.IsAvailable(crop, kind))
        {
            return false;
        }

        CropProgress cropProgress = FindProgress(crop);
        if (cropProgress == null)
        {
            return false;
        }

        int level = cropProgress.GetLevel(kind);
        if (level >= UpgradeEffects.MaxLevel(kind))
        {
            return false;
        }

        int cost = GetNextCost(crop);
        if (cropProgress.Points < cost || !cropProgress.IncreaseLevel(kind))
        {
            return false;
        }

        cropProgress.Points -= cost;
        int newLevel = level + 1;
        CropDefinitionState.Apply(this, crop);

        if (UpgradeEffects.IsHazardImmune(newLevel) && !UpgradeEffects.IsHazardImmune(level))
        {
            CropDefinitionState.ClearExistingBlight(crop);
        }

        if (kind == UpgradeKind.Beauty)
        {
            PlantBeautyPatch.RefreshForCrop(crop);
        }

        NotifyCapabilityUnlocked(crop, kind, level, newLevel);
        return true;
    }

    public override void FinalizeInit()
    {
        CropDefinitionState.ResetAllToBaseline();
        CropDefinitionState.ApplyAll(this);

        foreach (CropBaseline baseline in CropDefinitionState.AllBaselines)
        {
            if (UpgradeEffects.IsHazardImmune(GetLevel(baseline.Crop, UpgradeKind.Hazard)))
            {
                CropDefinitionState.ClearExistingBlight(baseline.Crop);
            }

            if (GetLevel(baseline.Crop, UpgradeKind.Beauty) > 0)
            {
                PlantBeautyPatch.RefreshForCrop(baseline.Crop);
            }
        }
    }

    private void NotifyCapabilityUnlocked(ThingDef crop, UpgradeKind kind, int oldLevel, int newLevel)
    {
        DomesticationTuningDef tuning = UpgradeEffects.Tuning;
        CropBaseline baseline = CropDefinitionState.Get(crop);
        if (baseline == null)
        {
            return;
        }

        string message = null;
        if (kind == UpgradeKind.Growth
            && tuning.regrowthUnlockLevel > 0 && oldLevel < tuning.regrowthUnlockLevel && newLevel >= tuning.regrowthUnlockLevel
            && Math.Max(baseline.HarvestAfterGrowth, tuning.regrowthFraction) > baseline.HarvestAfterGrowth)
        {
            message = "CD_UnlockedRegrowth".Translate(crop.LabelCap, tuning.regrowthUnlockLevel,
                tuning.regrowthFraction.ToStringPercent());
        }
        else if (kind == UpgradeKind.PoorSoil
            && tuning.hydroponicUnlockLevel > 0 && oldLevel < tuning.hydroponicUnlockLevel && newLevel >= tuning.hydroponicUnlockLevel
            && !baseline.IsTree && !baseline.SowTags.Contains(UpgradeEffects.HydroponicSowTag))
        {
            message = "CD_UnlockedHydroponic".Translate(crop.LabelCap, tuning.hydroponicUnlockLevel);
        }
        else if (kind == UpgradeKind.Hazard
            && oldLevel < UpgradeEffects.HazardImmunityLevel && newLevel >= UpgradeEffects.HazardImmunityLevel)
        {
            message = "CD_UnlockedHazardImmunity".Translate(crop.LabelCap, UpgradeEffects.HazardImmunityLevel);
        }

        if (message != null)
        {
            Messages.Message(message, MessageTypeDefOf.PositiveEvent);
        }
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
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            foreach (CropProgress entry in progress.Values)
            {
                entry.MigrateAfterLoad();
            }
        }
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

        public void MigrateAfterLoad()
        {
            int temperature = TakeLevel(UpgradeKind.Cold);
            temperature = Math.Max(temperature, TakeLevel(UpgradeKind.Heat));
            if (levels.TryGetValue(UpgradeKind.Temperature, out int existingTemperature))
            {
                temperature = Math.Max(temperature, existingTemperature);
            }

            if (temperature > 0)
            {
                levels[UpgradeKind.Temperature] = temperature;
            }
            else
            {
                levels.Remove(UpgradeKind.Temperature);
            }

            int hazard = TakeLevel(UpgradeKind.Blight);
            if (levels.TryGetValue(UpgradeKind.Hazard, out int existingHazard))
            {
                hazard = Math.Max(hazard, existingHazard);
            }

            hazard = Math.Min(hazard, UpgradeEffects.HazardImmunityLevel);
            if (hazard > 0)
            {
                levels[UpgradeKind.Hazard] = hazard;
            }
            else
            {
                levels.Remove(UpgradeKind.Hazard);
            }
        }

        private int TakeLevel(UpgradeKind kind)
        {
            return levels.TryGetValue(kind, out int level) && levels.Remove(kind) ? level : 0;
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
