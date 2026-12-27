// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace CropDomestication;

public sealed class CropDomesticationMod : Mod
{
    internal static CropDomesticationSettings Settings { get; private set; }

    public CropDomesticationMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<CropDomesticationSettings>();
    }

    public override string SettingsCategory() => Content.Name;

    public override void DoSettingsWindowContents(Rect inRect)
    {
        float y = inRect.y;
        Widgets.Label(new Rect(inRect.x, y, inRect.width, 30f), "CD_SettingsCostMultiplier".Translate());
        y += 30f;
        Widgets.Label(new Rect(inRect.x, y, inRect.width, 56f), "CD_SettingsCostMultiplierDesc".Translate());
        y += 62f;

        foreach (UpgradeKind kind in DomesticationUi.Kinds)
        {
            Rect row = new(inRect.x, y, inRect.width, 30f);
            Widgets.Label(new Rect(row.x, row.y, 200f, row.height), DomesticationUi.UpgradeLabel(kind));

            float value = Settings.GetCostMultiplier(kind);
            float newValue = Widgets.HorizontalSlider(
                new Rect(row.x + 200f, row.y + 2f, row.width - 420f, 24f),
                value,
                CropDomesticationSettings.MinCostMultiplier,
                CropDomesticationSettings.MaxCostMultiplier,
                roundTo: 0.05f);
            if (!Mathf.Approximately(newValue, value))
            {
                Settings.SetCostMultiplier(kind, newValue);
                value = Settings.GetCostMultiplier(kind);
            }

            GameFont previousFont = Text.Font;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(row.xMax - 212f, row.y, 58f, row.height), value.ToStringPercent());
            Widgets.Label(new Rect(row.xMax - 145f, row.y, 145f, row.height),
                "CD_SettingsFirstLevelCost".Translate(
                    UpgradeEffects.UpgradeCost(0, kind).ToString("N0")));
            Text.Font = previousFont;
            y += 31f;
        }

        y += 8f;
        if (Widgets.ButtonText(new Rect(inRect.x, y, 270f, 30f), "CD_SettingsResetDefaults".Translate()))
        {
            Settings.ResetCostMultipliers();
        }
    }
}

public sealed class CropDomesticationSettings : ModSettings
{
    internal const float MinCostMultiplier = 0.25f;
    internal const float MaxCostMultiplier = 4f;

    private Dictionary<UpgradeKind, float> costMultipliers = new();

    internal float GetCostMultiplier(UpgradeKind kind)
    {
        if (costMultipliers == null || !costMultipliers.TryGetValue(kind, out float value))
        {
            return 1f;
        }

        return IsValidKind(kind) ? SnapAndClamp(value) : 1f;
    }

    internal void SetCostMultiplier(UpgradeKind kind, float value)
    {
        costMultipliers ??= new Dictionary<UpgradeKind, float>();
        if (IsValidKind(kind))
        {
            costMultipliers[kind] = SnapAndClamp(value);
        }
    }

    internal void ResetCostMultipliers()
    {
        costMultipliers ??= new Dictionary<UpgradeKind, float>();
        costMultipliers.Clear();
    }

    public override void ExposeData()
    {
        Scribe_Collections.Look(ref costMultipliers, "costMultipliers", LookMode.Value, LookMode.Value);
        costMultipliers ??= new Dictionary<UpgradeKind, float>();
        if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            NormalizeCostMultipliers();
        }
    }

    private static bool IsValidKind(UpgradeKind kind)
    {
        return Array.IndexOf(DomesticationUi.Kinds, kind) >= 0;
    }

    private static float SnapAndClamp(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            return 1f;
        }

        float clamped = Mathf.Clamp(value, MinCostMultiplier, MaxCostMultiplier);
        return Mathf.Round(clamped * 20f) / 20f;
    }

    private void NormalizeCostMultipliers()
    {
        if (costMultipliers.Count == 0)
        {
            return;
        }

        var normalized = new Dictionary<UpgradeKind, float>();
        foreach (KeyValuePair<UpgradeKind, float> entry in costMultipliers)
        {
            if (IsValidKind(entry.Key))
            {
                normalized[entry.Key] = SnapAndClamp(entry.Value);
            }
        }

        costMultipliers = normalized;
    }
}
