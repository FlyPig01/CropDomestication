// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace CropDomestication;

/// <summary>
/// Installs the vanilla CompGlower used by the Glow upgrade. The radius is
/// carried by a CompProperties_Glower shared by every plant of the cultivar;
/// the vanilla GlowGrid handles the actual per-cell light.
/// </summary>
internal static class PlantGlow
{
    private static readonly FieldInfo CompsField = AccessTools.Field(typeof(ThingWithComps), "comps");
    private static readonly ColorInt White = new ColorInt(255, 255, 255, 0);

    internal static bool HasGlower(ThingDef def)
    {
        if (def?.comps == null)
        {
            return false;
        }

        for (int i = 0; i < def.comps.Count; i++)
        {
            if (def.comps[i] is CompProperties_Glower)
            {
                return true;
            }
        }

        return false;
    }

    internal static void ApplyDefinition(CropBaseline baseline, int level)
    {
        if (baseline == null || baseline.HasNativeGlower)
        {
            return;
        }

        float radius = UpgradeEffects.GlowRadius(level);
        if (radius <= 0f)
        {
            if (baseline.ManagedGlow != null)
            {
                baseline.Crop.comps?.Remove(baseline.ManagedGlow);
                baseline.ManagedGlow = null;
            }

            return;
        }

        if (baseline.ManagedGlow == null)
        {
            baseline.ManagedGlow = new CompProperties_Glower
            {
                glowRadius = radius,
                glowColor = White
            };
            baseline.Crop.comps ??= new List<CompProperties>();
            baseline.Crop.comps.Add(baseline.ManagedGlow);
        }
        else
        {
            baseline.ManagedGlow.glowRadius = radius;
        }
    }

    /// <summary>
    /// Adds the glower to plants that already exist, or refreshes its radius
    /// after a Glow level purchase. Newly spawned plants get the glower from
    /// their ThingDef without a scan.
    /// </summary>
    internal static void RefreshForCrop(ThingDef crop)
    {
        if (crop == null)
        {
            return;
        }

        foreach (ThingDef cultivarDef in CultivarAliases.CultivarDefs(crop))
        {
            CropBaseline baseline = CropDefinitionState.Get(cultivarDef);
            if (baseline?.ManagedGlow == null)
            {
                continue;
            }

            foreach (Map map in Find.Maps)
            {
                foreach (Thing thing in map.listerThings.ThingsOfDef(cultivarDef))
                {
                    if (thing is Plant { Spawned: true } plant)
                    {
                        EnsurePlantGlow(plant, baseline.ManagedGlow);
                    }
                }
            }
        }
    }

    private static void EnsurePlantGlow(Plant plant, CompProperties_Glower props)
    {
        CompGlower glower = plant.GetComp<CompGlower>();
        if (glower != null)
        {
            if (ReferenceEquals(glower.Props, props))
            {
                glower.ForceRegister(plant.Map);
            }

            return;
        }

        glower = new CompGlower
        {
            parent = plant
        };
        glower.Initialize(props);

        List<ThingComp> comps = CompsField.GetValue(plant) as List<ThingComp>;
        if (comps == null)
        {
            comps = new List<ThingComp>();
            CompsField.SetValue(plant, comps);
        }

        comps.Add(glower);
        glower.PostSpawnSetup(false);
    }
}
