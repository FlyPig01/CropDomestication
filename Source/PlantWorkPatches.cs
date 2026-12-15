// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace CropDomestication;

internal static class PlantWorkPatches
{
    [HarmonyPatch(typeof(JobDriver_PlantSow), "MakeNewToils")]
    private static class SowToils
    {
        private static IEnumerable<Toil> Postfix(IEnumerable<Toil> toils, JobDriver_PlantSow __instance)
        {
            foreach (Toil toil in toils)
            {
                if (toil.defaultCompleteMode == ToilCompleteMode.Never && toil.tickIntervalAction != null && toil.initAction != null)
                {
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
    }

    [HarmonyPatch(typeof(QuestManager), nameof(QuestManager.Notify_PlantHarvested))]
    private static class SuccessfulHarvest
    {
        // The game calls this once per positive main harvest, after all vanilla yield rolls.
        private static void Prefix(Pawn worker, Thing harvested)
        {
            if (worker.jobs?.curDriver is not JobDriver_PlantWork
                || worker.jobs.curDriver.job.targetA.Thing is not Plant { HarvestableNow: true } plant
                || harvested.stackCount <= 0 || harvested.def != plant.def.plant.harvestedThingDef)
            {
                return;
            }

            CropDomesticationGameComponent state = CropDomesticationGameComponent.Current;
            if (state == null || !state.IsPlayerSown(plant))
            {
                return;
            }

            state.OnSuccessfulHarvest(plant);
        }
    }
}
