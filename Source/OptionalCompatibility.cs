// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using HarmonyLib;

namespace CropDomestication;

internal static class OptionalCompatibility
{
    internal static void Apply(Harmony harmony)
    {
        NicePlantsCompatibility.Apply(harmony);
        VpeCompatibility.Apply(harmony);
    }
}
