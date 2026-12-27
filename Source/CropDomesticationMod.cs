// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace CropDomestication;

public sealed class CropDomesticationMod : Mod
{
    private const float CropRowHeight = 31f;
    private const float ScrollBarWidth = 16f;
    private static readonly Color DividerColor = new(0.28f, 0.31f, 0.33f);

    internal static CropDomesticationSettings Settings { get; private set; }

    private List<ThingDef> crops;
    private string cropSearch = string.Empty;
    private Vector2 scrollPosition;

    public CropDomesticationMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<CropDomesticationSettings>();
    }

    public override void WriteSettings()
    {
        base.WriteSettings();
        CropDomesticationGameComponent.Current?.ReconcileUpgradeNotifications();
    }

    public override string SettingsCategory() => Content.Name;

    private List<ThingDef> Crops
    {
        get
        {
            if (crops != null)
            {
                return crops;
            }

            crops = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(def => def?.plant?.Sowable == true && CultivarAliases.Resolve(def) == def)
                .OrderBy(def => def.LabelCap.ToString(), StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(def => def.defName, StringComparer.Ordinal)
                .ToList();
            return crops;
        }
    }

    public override void DoSettingsWindowContents(Rect inRect)
    {
        float y = inRect.y;
        Widgets.Label(new Rect(inRect.x, y, inRect.width, 30f), "CD_SettingsCostMultiplier".Translate());
        y += 28f;

        string description = "CD_SettingsCostMultiplierDesc".Translate();
        float descriptionHeight = Text.CalcHeight(description, inRect.width);
        Widgets.Label(new Rect(inRect.x, y, inRect.width, descriptionHeight), description);
        y += descriptionHeight + 8f;

        DrawDefaultMultiplier(new Rect(inRect.x, y, inRect.width, 30f));
        y += 38f;
        Widgets.DrawBoxSolid(new Rect(inRect.x, y, inRect.width, 1f), DividerColor);
        y += 10f;

        Widgets.Label(new Rect(inRect.x, y, inRect.width, 28f), "CD_SettingsCropMultipliers".Translate());
        y += 27f;

        Widgets.Label(new Rect(inRect.x, y + 2f, 150f, 24f), "CD_SettingsSearchCrops".Translate());
        string newSearch = Widgets.TextField(
            new Rect(inRect.x + 150f, y + 2f, Mathf.Min(380f, inRect.width - 150f), 24f), cropSearch);
        if (!string.Equals(newSearch, cropSearch, StringComparison.Ordinal))
        {
            cropSearch = newSearch ?? string.Empty;
            scrollPosition = Vector2.zero;
        }

        y += 32f;
        float footerY = inRect.yMax - 30f;
        if (Widgets.ButtonText(new Rect(inRect.x, footerY, 270f, 30f), "CD_SettingsResetDefaults".Translate()))
        {
            Settings.ResetCostMultipliers();
            scrollPosition = Vector2.zero;
        }

        Rect listRect = new(inRect.x, y, inRect.width, Mathf.Max(0f, footerY - y - 8f));
        List<ThingDef> visible = Crops.Where(MatchesSearch).ToList();
        if (visible.Count == 0)
        {
            Widgets.Label(listRect, "CD_SettingsNoMatchingCrops".Translate());
            return;
        }

        Rect viewRect = new(0f, 0f, listRect.width - ScrollBarWidth, visible.Count * CropRowHeight);
        Widgets.BeginScrollView(listRect, ref scrollPosition, viewRect);
        float rowY = 0f;
        foreach (ThingDef crop in visible)
        {
            if (rowY + CropRowHeight >= scrollPosition.y && rowY <= scrollPosition.y + listRect.height)
            {
                DrawCropRow(new Rect(0f, rowY, viewRect.width, CropRowHeight), crop);
            }

            rowY += CropRowHeight;
        }

        Widgets.EndScrollView();
    }

    private void DrawDefaultMultiplier(Rect row)
    {
        float labelWidth = Mathf.Min(260f, row.width * 0.34f);
        Widgets.Label(new Rect(row.x, row.y, labelWidth, row.height), "CD_SettingsDefaultMultiplier".Translate());

        float value = Settings.DefaultCostMultiplier;
        float sliderWidth = Mathf.Max(80f, row.width - labelWidth - 240f);
        float newValue = Widgets.HorizontalSlider(
            new Rect(row.x + labelWidth, row.y + 3f, sliderWidth, 24f),
            value,
            CropDomesticationSettings.MinCostMultiplier,
            CropDomesticationSettings.MaxCostMultiplier,
            roundTo: 0.05f);
        if (!Mathf.Approximately(newValue, value))
        {
            Settings.SetDefaultCostMultiplier(newValue);
            value = Settings.DefaultCostMultiplier;
        }

        GameFont previousFont = Text.Font;
        Text.Font = GameFont.Tiny;
        Widgets.Label(new Rect(row.xMax - 205f, row.y, 60f, row.height), value.ToStringPercent());
        Widgets.Label(new Rect(row.xMax - 140f, row.y, 140f, row.height),
            "CD_SettingsFirstLevelCost".Translate(UpgradeEffects.UpgradeCost(0, value).ToString("N0")));
        Text.Font = previousFont;
    }

    private void DrawCropRow(Rect row, ThingDef crop)
    {
        bool overridden = Settings.HasCropOverride(crop);
        bool newOverridden = overridden;
        Widgets.Checkbox(new Vector2(row.x, row.y + 3f), ref newOverridden);
        if (newOverridden != overridden)
        {
            if (newOverridden)
            {
                Settings.SetCropCostMultiplier(crop, Settings.GetCostMultiplier(crop));
            }
            else
            {
                Settings.RemoveCropCostMultiplier(crop);
            }
        }

        float labelWidth = Mathf.Min(240f, Mathf.Max(150f, row.width * 0.32f));
        Widgets.Label(new Rect(row.x + 30f, row.y, labelWidth - 30f, row.height), crop.LabelCap);

        float value = Settings.GetCostMultiplier(crop);
        float percentWidth = 62f;
        float sliderWidth = Mathf.Max(60f, row.width - labelWidth - percentWidth - 14f);
        float newValue = Widgets.HorizontalSlider(
            new Rect(row.x + labelWidth, row.y + 3f, sliderWidth, 24f),
            value,
            CropDomesticationSettings.MinCostMultiplier,
            CropDomesticationSettings.MaxCostMultiplier,
            roundTo: 0.05f);
        if (!Mathf.Approximately(newValue, value))
        {
            Settings.SetCropCostMultiplier(crop, newValue);
            value = Settings.GetCostMultiplier(crop);
        }

        GameFont previousFont = Text.Font;
        Text.Font = GameFont.Tiny;
        Widgets.Label(new Rect(row.xMax - percentWidth, row.y, percentWidth, row.height), value.ToStringPercent());
        Text.Font = previousFont;
    }

    private bool MatchesSearch(ThingDef crop)
    {
        string filter = cropSearch?.Trim();
        if (string.IsNullOrEmpty(filter))
        {
            return true;
        }

        return crop.LabelCap.ToString().IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
            || crop.defName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}

public sealed class CropDomesticationSettings : ModSettings
{
    internal const float MinCostMultiplier = 0.10f;
    internal const float MaxCostMultiplier = 1f;

    private float defaultCostMultiplier = 1f;
    private Dictionary<string, float> cropCostMultipliers = new();

    internal float DefaultCostMultiplier => ClampMultiplier(defaultCostMultiplier);

    internal void SetDefaultCostMultiplier(float value)
    {
        defaultCostMultiplier = ClampMultiplier(value);
    }

    internal float GetCostMultiplier(ThingDef crop)
    {
        ThingDef primary = CultivarAliases.Resolve(crop);
        string defName = primary?.defName;
        if (!string.IsNullOrEmpty(defName)
            && cropCostMultipliers != null
            && cropCostMultipliers.TryGetValue(defName, out float overrideValue))
        {
            return ClampMultiplier(overrideValue);
        }

        return DefaultCostMultiplier;
    }

    internal bool HasCropOverride(ThingDef crop)
    {
        ThingDef primary = CultivarAliases.Resolve(crop);
        return primary != null
            && cropCostMultipliers != null
            && cropCostMultipliers.ContainsKey(primary.defName);
    }

    internal void SetCropCostMultiplier(ThingDef crop, float value)
    {
        ThingDef primary = CultivarAliases.Resolve(crop);
        if (primary == null)
        {
            return;
        }

        cropCostMultipliers ??= new Dictionary<string, float>();
        cropCostMultipliers[primary.defName] = ClampMultiplier(value);
    }

    internal void RemoveCropCostMultiplier(ThingDef crop)
    {
        ThingDef primary = CultivarAliases.Resolve(crop);
        cropCostMultipliers?.Remove(primary?.defName ?? string.Empty);
    }

    internal void ResetCostMultipliers()
    {
        defaultCostMultiplier = 1f;
        cropCostMultipliers ??= new Dictionary<string, float>();
        cropCostMultipliers.Clear();
    }

    public override void ExposeData()
    {
        Scribe_Values.Look(ref defaultCostMultiplier, "defaultCostMultiplier", 1f);
        Scribe_Collections.Look(ref cropCostMultipliers, "cropCostMultipliers", LookMode.Value, LookMode.Value);
        cropCostMultipliers ??= new Dictionary<string, float>();
        if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            Normalize();
        }
    }

    private static float ClampMultiplier(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            return 1f;
        }

        float clamped = Mathf.Clamp(value, MinCostMultiplier, MaxCostMultiplier);
        return Mathf.Round(clamped * 20f) / 20f;
    }

    private void Normalize()
    {
        defaultCostMultiplier = ClampMultiplier(defaultCostMultiplier);
        if (cropCostMultipliers.Count == 0)
        {
            return;
        }

        var normalized = new Dictionary<string, float>();
        foreach (KeyValuePair<string, float> entry in cropCostMultipliers)
        {
            if (!string.IsNullOrEmpty(entry.Key))
            {
                normalized[entry.Key] = ClampMultiplier(entry.Value);
            }
        }

        cropCostMultipliers = normalized;
    }
}
