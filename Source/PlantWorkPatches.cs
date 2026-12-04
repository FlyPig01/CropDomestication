// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace CropDomestication;

internal static class PlantWorkPatches
{
    [ThreadStatic]
    private static JobDriver_PlantSow creatingSeedling;

    internal static bool IsPlayerSowing(Plant plant)
    {
        Map map = plant.Map;
        JobDriver_PlantSow sow = creatingSeedling;
        if (sow != null && sow.pawn.Map == map && sow.job.targetA.Cell == plant.Position
            && sow.job.plantDefToSow == plant.def)
        {
            return true;
        }

        return plant.sown && plant.LifeStage == PlantLifeStage.Sowing && map != null
            && map.reservationManager.TryGetReserver(plant, Faction.OfPlayer, out Pawn owner)
            && owner.CurJob?.targetA.Thing == plant && owner.jobs.curDriver is JobDriver_PlantSow;
    }

    [HarmonyPatch(typeof(JobDriver_PlantSow), "MakeNewToils")]
    private static class SowToils
    {
        private static IEnumerable<Toil> Postfix(IEnumerable<Toil> toils, JobDriver_PlantSow __instance)
        {
            foreach (Toil toil in toils)
            {
                for (int i = 0; i < toil.endConditions.Count; i++)
                {
                    Func<JobCondition> check = toil.endConditions[i];
                    toil.endConditions[i] = () => CheckSowCondition(__instance, check);
                }

                if (toil.defaultCompleteMode == ToilCompleteMode.Never && toil.tickIntervalAction != null && toil.initAction != null)
                {
                    Action init = toil.initAction;
                    toil.initAction = () => InitializeSeedling(__instance, init);
                    toil.AddFinishAction(() =>
                    {
                        if (__instance.pawn.Faction == Faction.OfPlayer
                            && __instance.job.targetA.Thing is Plant { Spawned: true, sown: true } plant
                            && plant.LifeStage != PlantLifeStage.Sowing)
                        {
                            CropDomesticationGameComponent.Current?.MarkPlayerSown(plant);
                        }
                    });
                }

                yield return toil;
            }
        }

        private static JobCondition CheckSowCondition(JobDriver_PlantSow driver, Func<JobCondition> check)
        {
            bool previous = PlantGrowthPatches.BeginPlayerSowChecks(driver.pawn);
            try
            {
                return check();
            }
            finally
            {
                PlantGrowthPatches.EndPlayerSowChecks(previous);
            }
        }

        private static void InitializeSeedling(JobDriver_PlantSow driver, Action init)
        {
            JobDriver_PlantSow previous = creatingSeedling;
            creatingSeedling = driver.pawn.Faction == Faction.OfPlayer ? driver : null;
            try
            {
                init();
            }
            finally
            {
                creatingSeedling = previous;
            }
        }
    }

    [HarmonyPatch(typeof(QuestManager), nameof(QuestManager.Notify_PlantHarvested))]
    private static class SuccessfulHarvest
    {
        // The game calls this once per positive main harvest, after all vanilla yield rolls.
        private static void Prefix(Pawn worker, Thing harvested)
        {
            if (worker.jobs?.curDriver is not JobDriver_PlantWork driver
                || driver.job.targetA.Thing is not Plant { HarvestableNow: true } plant
                || harvested.stackCount <= 0 || harvested.def != plant.def.plant.harvestedThingDef)
            {
                return;
            }

            CropDomesticationGameComponent state = CropDomesticationGameComponent.Current;
            if (state == null || !state.IsPlayerSown(plant))
            {
                return;
            }

            int level = state.GetLevel(plant.def, UpgradeKind.Yield);
            harvested.stackCount = (int)UpgradeEffects.HarvestYield(harvested.stackCount, level);
            state.OnSuccessfulHarvest(plant);
        }
    }
}
