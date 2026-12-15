// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using Verse;

namespace CropDomestication;

/// <summary>
/// VPE's red bell pepper can turn into a separate yellow bell pepper def at
/// maturity. Both defs belong to the same player-bred cultivar, so progression
/// and cultivar effects are looked up through the seedable red def.
/// </summary>
internal static class CultivarAliases
{
    private const string BellPepperName = "VCE_BellPepper";
    private const string YellowBellPepperName = "VCE_YellowBellPepper";

    private static bool lookedUp;
    private static ThingDef bellPepper;
    private static ThingDef yellowBellPepper;

    internal static bool IsVariant(ThingDef crop)
    {
        return crop?.defName == YellowBellPepperName && Resolve(crop) != crop;
    }

    internal static ThingDef Resolve(ThingDef crop)
    {
        if (crop?.defName != YellowBellPepperName)
        {
            return crop;
        }

        EnsureLookup();
        return bellPepper ?? crop;
    }

    internal static IEnumerable<ThingDef> CultivarDefs(ThingDef crop)
    {
        if (crop == null)
        {
            yield break;
        }

        ThingDef primary = Resolve(crop);
        yield return primary;

        if (primary?.defName == BellPepperName)
        {
            EnsureLookup();
            if (yellowBellPepper != null && yellowBellPepper != primary)
            {
                yield return yellowBellPepper;
            }
        }
    }

    private static void EnsureLookup()
    {
        if (lookedUp)
        {
            return;
        }

        bellPepper = DefDatabase<ThingDef>.GetNamedSilentFail(BellPepperName);
        if (bellPepper == null)
        {
            return;
        }

        yellowBellPepper = DefDatabase<ThingDef>.GetNamedSilentFail(YellowBellPepperName);
        lookedUp = true;
    }
}
