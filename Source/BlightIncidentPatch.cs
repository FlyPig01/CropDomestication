// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CropDomestication;

internal static class BlightIncidentGuard
{
    [ThreadStatic]
    private static int activeDepth;

    [ThreadStatic]
    private static int infections;

    internal static void Begin()
    {
        if (activeDepth == 0)
        {
            infections = 0;
        }

        activeDepth++;
    }

    internal static bool End()
    {
        activeDepth = Math.Max(0, activeDepth - 1);
        return activeDepth == 0 && infections == 0;
    }

    internal static void Abort()
    {
        activeDepth = 0;
        infections = 0;
    }

    internal static void RecordInfection()
    {
        if (activeDepth > 0 && infections < int.MaxValue)
        {
            infections++;
        }
    }

    internal static bool ShouldSuppressLetter => activeDepth > 0 && infections == 0;
}

/// <summary>
/// Tracks whether a blight incident actually infected a plant. Vanilla still
/// sends the negative letter when every blight roll was resisted.
/// </summary>
[HarmonyPatch(typeof(IncidentWorker_CropBlight), "TryExecuteWorker")]
internal static class BlightIncidentScopePatch
{
    private static void Prefix()
    {
        BlightIncidentGuard.Begin();
    }

    private static void Postfix(ref bool __result)
    {
        if (BlightIncidentGuard.End())
        {
            __result = false;
        }
    }

    private static Exception Finalizer(Exception __exception)
    {
        if (__exception != null)
        {
            BlightIncidentGuard.Abort();
        }

        return __exception;
    }
}

internal static class BlightLetterPatch
{
    internal static void Apply(Harmony harmony)
    {
        MethodInfo target = AccessTools.Method(
            typeof(IncidentWorker),
            "SendStandardLetter",
            new[]
            {
                typeof(TaggedString), typeof(TaggedString), typeof(LetterDef),
                typeof(IncidentParms), typeof(LookTargets), typeof(NamedArgument[])
            });
        if (target == null)
        {
            Log.Error("[CropDomestication] Could not find IncidentWorker.SendStandardLetter; empty blight incidents may still send letters.");
            return;
        }

        try
        {
            MethodInfo prefix = AccessTools.Method(typeof(BlightLetterPatch), nameof(Prefix));
            harmony.Patch(target, prefix: new HarmonyMethod(prefix));
        }
        catch (Exception exception)
        {
            Log.Warning("[CropDomestication] Could not patch IncidentWorker.SendStandardLetter: " + exception);
        }
    }

    private static bool Prefix()
    {
        return !BlightIncidentGuard.ShouldSuppressLetter;
    }
}
