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
        DomesticationUi.PatchOptionalExpandedPlantInspect(harmony);
        BlightLetterPatch.Apply(harmony);
        OptionalCompatibility.Apply(harmony);
    }
}

public sealed class CropDomesticationGameComponent : GameComponent
{
    private Dictionary<string, CropProgress> progress = new();
    private List<string> progressKeys;
    private List<CropProgress> progressValues;
    private HashSet<int> playerSownPlants = new();
    private int notificationMigrationVersion = 1;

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

    internal void ForgetPlayerSownOnMap(Map map)
    {
        if (map?.listerThings == null)
        {
            return;
        }

        foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.Plant))
        {
            if (thing is Plant plant)
            {
                playerSownPlants.Remove(plant.thingIDNumber);
            }
        }
    }

    internal long GetPoints(ThingDef crop) => FindProgress(crop)?.Points ?? 0;
    internal int GetLevel(ThingDef crop, UpgradeKind kind) => FindProgress(crop)?.GetLevel(kind) ?? 0;

    internal int GetNextCost(ThingDef crop)
    {
        long totalLevels = FindProgress(crop)?.TotalLevels ?? 0;
        return UpgradeEffects.UpgradeCost(crop, totalLevels);
    }

    internal void OnSuccessfulHarvest(Plant plant)
    {
        ThingDef crop = CultivarAliases.Resolve(plant.def);
        if (!IsPlayerSown(plant) || crop?.plant?.Sowable != true)
        {
            return;
        }

        CropProgress cropProgress = GetOrCreateProgress(crop);
        if (cropProgress.Points < long.MaxValue)
        {
            cropProgress.Points++;
        }

        NotifyAffordable(crop, cropProgress);
    }

    private void NotifyAffordable(ThingDef crop, CropProgress cropProgress = null)
    {
        crop = CultivarAliases.Resolve(crop);
        cropProgress ??= FindProgress(crop);
        if (crop == null || cropProgress == null)
        {
            return;
        }

        int cost = GetNextCost(crop);
        if (cropProgress.Points < cost || cropProgress.NotifiedCost == cost)
        {
            return;
        }

        CropUpgradeLetter.Send(crop);
        cropProgress.NotifiedCost = cost;
    }

    internal void ReconcileUpgradeNotifications()
    {
        foreach (KeyValuePair<string, CropProgress> entry in progress)
        {
            ThingDef crop = DefDatabase<ThingDef>.GetNamedSilentFail(entry.Key);
            if (crop == null)
            {
                continue;
            }

            int cost = GetNextCost(crop);
            if (entry.Value.Points < cost)
            {
                CropUpgradeLetter.RemoveForCrop(crop);
                entry.Value.NotifiedCost = 0;
            }
            else
            {
                NotifyAffordable(crop, entry.Value);
            }
        }
    }

    public override void LoadedGame()
    {
        foreach (string key in new List<string>(progress.Keys))
        {
            ThingDef crop = DefDatabase<ThingDef>.GetNamedSilentFail(key);
            if (crop != null)
            {
                NotifyAffordable(crop, progress[key]);
            }
        }
    }

    internal bool TryUpgrade(ThingDef crop, UpgradeKind kind)
    {
        crop = CultivarAliases.Resolve(crop);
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
        if (level >= UpgradeEffects.MaxLevel(crop, kind))
        {
            return false;
        }

        int cost = GetNextCost(crop);
        if (cropProgress.Points < cost || !cropProgress.IncreaseLevel(kind))
        {
            return false;
        }

        cropProgress.Points -= cost;
        // The price cap can keep the next cost unchanged. Clearing the reminder
        // marker for this purchase ensures the next affordable level notifies again.
        cropProgress.NotifiedCost = 0;
        int newLevel = level + 1;
        ApplyLevelChange(crop, kind, level, newLevel);
        NotifyCapabilityUnlocked(crop, kind, level, newLevel);
        return true;
    }

    /// <summary>
    /// Developer-only ±1 level adjustment that never spends or refunds points.
    /// Availability and the Glow prerequisite still apply so the state remains
    /// a valid cultivar.
    /// </summary>
    internal bool TryDevAdjustLevel(ThingDef crop, UpgradeKind kind, int delta)
    {
        if (!Prefs.DevMode || (delta != 1 && delta != -1))
        {
            return false;
        }

        crop = CultivarAliases.Resolve(crop);
        if (crop == null || Array.IndexOf(DomesticationUi.Kinds, kind) < 0)
        {
            return false;
        }

        int level = GetLevel(crop, kind);
        if (delta > 0)
        {
            if (level >= UpgradeEffects.MaxLevel(crop, kind) || !UpgradeEffects.IsAvailable(crop, kind))
            {
                return false;
            }
        }
        else
        {
            if (level <= 0)
            {
                return false;
            }

            if (kind == UpgradeKind.Shade && level == 1
                && GetLevel(crop, UpgradeKind.Glow) > 0)
            {
                return false;
            }
        }

        CropProgress cropProgress = GetOrCreateProgress(crop);
        int newLevel = level + delta;
        cropProgress.SetLevel(kind, newLevel);
        cropProgress.NotifiedCost = 0;
        ApplyLevelChange(crop, kind, level, newLevel);
        return true;
    }

    private void ApplyLevelChange(ThingDef crop, UpgradeKind kind, int oldLevel, int newLevel)
    {
        CropDefinitionState.Apply(this, crop);

        if (kind == UpgradeKind.Hazard
            && UpgradeEffects.IsHazardImmune(newLevel) && !UpgradeEffects.IsHazardImmune(oldLevel))
        {
            CropDefinitionState.ClearExistingBlight(crop);
        }

        if (kind == UpgradeKind.Beauty)
        {
            PlantBeautyPatch.RefreshForCrop(crop);
        }

        if (kind == UpgradeKind.Glow)
        {
            PlantGlow.RefreshForCrop(crop);
        }
    }

    public override void FinalizeInit()
    {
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

            if (GetLevel(baseline.Crop, UpgradeKind.Glow) > 0)
            {
                PlantGlow.RefreshForCrop(baseline.Crop);
            }
        }

        RepairInvalidGrowerSelections();
    }

    private static void RepairInvalidGrowerSelections()
    {
        foreach (Map map in Find.Maps)
        {
            if (map?.listerBuildings == null)
            {
                continue;
            }

            foreach (Building building in map.listerBuildings.allBuildingsColonist)
            {
                if (building is not Building_PlantGrower grower)
                {
                    continue;
                }

                BuildingProperties buildingDef = grower.def.building;
                string sowTag = buildingDef?.sowTag;
                ThingDef selected = grower.GetPlantDefToGrow();
                if (sowTag.NullOrEmpty() || selected == null
                    || selected.plant?.sowTags?.Contains(sowTag) == true)
                {
                    continue;
                }

                ThingDef fallback = buildingDef.defaultPlantToGrow;
                if (fallback?.plant?.sowTags?.Contains(sowTag) == true)
                {
                    grower.SetPlantDefToGrow(fallback);
                }
            }
        }
    }

    private void NotifyCapabilityUnlocked(ThingDef crop, UpgradeKind kind, int oldLevel, int newLevel)
    {
        string message = null;
        if (kind == UpgradeKind.Hazard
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
        crop = CultivarAliases.Resolve(crop);
        return crop != null && progress.TryGetValue(crop.defName, out CropProgress entry) ? entry : null;
    }

    private CropProgress GetOrCreateProgress(ThingDef crop)
    {
        crop = CultivarAliases.Resolve(crop);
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
        Scribe_Values.Look(ref notificationMigrationVersion, "notificationMigrationVersion", 0);
        progress ??= new Dictionary<string, CropProgress>();
        playerSownPlants ??= new HashSet<int>();
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            foreach (CropProgress entry in progress.Values)
            {
                entry.MigrateAfterLoad();
            }

            if (notificationMigrationVersion < 1)
            {
                // Older builds kept NotifiedCost after a purchase. At the price
                // cap the next cost stayed the same, silencing all later letters.
                foreach (CropProgress entry in progress.Values)
                {
                    entry.NotifiedCost = 0;
                }

                notificationMigrationVersion = 1;
            }

            // Apply before maps load and Plant.PostMapInit runs. Otherwise cold
            // leaf loss and pollution can kill upgraded crops while their
            // definitions are still at vanilla values.
            CropDefinitionState.ApplyAll(this);
        }
    }

    private sealed class CropProgress : IExposable
    {
        private Dictionary<UpgradeKind, int> levels = new();
        public long Points;
        public long NotifiedCost;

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

        public void SetLevel(UpgradeKind kind, int level)
        {
            if (level <= 0)
            {
                levels.Remove(kind);
            }
            else
            {
                levels[kind] = level;
            }
        }

        public void MigrateAfterLoad()
        {
            // Refund Growth against the pre-merge level count. Legacy Cold/Heat
            // and Blight/Temperature can collapse into one canonical level, and
            // that cleanup must not reduce the refund for already-purchased Growth.
            long totalLevelsBeforeMerge = TotalLevels;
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

            RemoveGrowthAndRefund(totalLevelsBeforeMerge);
        }

        private void RemoveGrowthAndRefund(long purchasedLevels)
        {
            if (!levels.TryGetValue(UpgradeKind.Growth, out int growth) || growth <= 0)
            {
                levels.Remove(UpgradeKind.Growth);
                return;
            }

            // Total upgrade cost depends only on the number of levels bought.
            // Refund the last `growth` slots of the ladder, which restores the
            // same balance as if Growth had never been bought.
            DomesticationTuningDef tuning = UpgradeEffects.Tuning;
            long refund = 0;
            for (long level = purchasedLevels - growth; level < purchasedLevels; level++)
            {
                long cost = tuning.initialUpgradeCost + tuning.costIncrease * level;
                refund += Math.Clamp(cost, 1L, Math.Max(1, tuning.maximumUpgradeCost));
            }

            Points = refund > long.MaxValue - Points ? long.MaxValue : Points + refund;
            levels.Remove(UpgradeKind.Growth);
            NotifiedCost = 0;
        }

        private int TakeLevel(UpgradeKind kind)
        {
            return levels.TryGetValue(kind, out int level) && levels.Remove(kind) ? level : 0;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref Points, "points", 0L);
            Scribe_Values.Look(ref NotifiedCost, "notifiedCost", 0L);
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

[HarmonyPatch(typeof(Game), nameof(Game.DeinitAndRemoveMap))]
internal static class ForgetRemovedMapPlantsPatch
{
    private static void Prefix(Map map)
    {
        CropDomesticationGameComponent.Current?.ForgetPlayerSownOnMap(map);
    }
}
