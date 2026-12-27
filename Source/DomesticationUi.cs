// SPDX-FileCopyrightText: 2026 chenyifei
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace CropDomestication;

public sealed class CropUpgradeLetter : ChoiceLetter
{
    private ThingDef crop;

    internal static void Send(ThingDef crop)
    {
        LetterStack stack = Find.LetterStack;
        if (stack.LettersListForReading.OfType<CropUpgradeLetter>().Any(letter => letter.crop == crop))
        {
            return;
        }

        LetterDef def = DefDatabase<LetterDef>.GetNamed("CD_CropUpgradeAvailable");
        var letter = (CropUpgradeLetter)LetterMaker.MakeLetter(
            "CD_LetterLabel".Translate(crop.LabelCap), "CD_LetterText".Translate(crop.LabelCap), def);
        letter.crop = crop;
        stack.ReceiveLetter(letter);
    }

    internal static void RemoveForCrop(ThingDef crop)
    {
        LetterStack stack = Find.LetterStack;
        if (stack == null || crop == null)
        {
            return;
        }

        foreach (CropUpgradeLetter letter in stack.LettersListForReading
                     .OfType<CropUpgradeLetter>().Where(letter => letter.crop == crop).ToList())
        {
            stack.RemoveLetter(letter);
        }
    }

    public override IEnumerable<DiaOption> Choices
    {
        get
        {
            if (crop != null)
            {
                yield return new DiaOption("CD_OpenUpgrades".Translate())
                {
                    action = () =>
                    {
                        Find.LetterStack.RemoveLetter(this);
                        Find.WindowStack.Add(new CropUpgradeWindow(crop));
                    },
                    resolveTree = true
                };
            }

            yield return Option_Postpone;
            yield return Option_Close;
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Defs.Look(ref crop, "crop");
    }
}

internal sealed class CropUpgradeWindow : Window
{
    private static readonly Color PanelColor = new(0.107f, 0.135f, 0.146f);
    private static readonly Color RowColor = new(0.145f, 0.176f, 0.187f);
    private static readonly Color CurrentColumnColor = new(0.191f, 0.231f, 0.252f);
    private static readonly Color DividerColor = new(0.228f, 0.273f, 0.284f);
    private static readonly Color SelectedColor = new(0.153f, 0.251f, 0.226f);
    private static readonly Color AccentColor = new(0.65f, 0.86f, 0.78f);
    private static readonly Color MutedColor = new(0.72f, 0.77f, 0.78f);

    private readonly ThingDef crop;
    private UpgradeKind[] available;
    private UpgradeKind? selected;

    internal CropUpgradeWindow(ThingDef crop)
    {
        this.crop = CultivarAliases.Resolve(crop);
        RefreshAvailable();
        doCloseX = true;
        absorbInputAroundWindow = true;
    }

    private void RefreshAvailable()
    {
        available = DomesticationUi.Kinds.Where(kind => UpgradeEffects.IsAvailable(crop, kind)).ToArray();
    }

    public override Vector2 InitialSize => new(900f, 640f);

    public override void DoWindowContents(Rect inRect)
    {
        CropDomesticationGameComponent state = CropDomesticationGameComponent.Current;
        if (state == null)
        {
            return;
        }

        int cost = state.GetNextCost(crop);
        long points = state.GetPoints(crop);
        Widgets.DefIcon(new Rect(0f, 4f, 42f, 42f), crop);
        Label(new Rect(54f, 0f, inRect.width - 84f, 36f), "CD_WindowTitle".Translate(crop.LabelCap), Color.white, GameFont.Medium);
        Label(new Rect(55f, 37f, inRect.width - 85f, 24f), DomesticationUi.Progress(crop, state), MutedColor);
        Label(new Rect(55f, 62f, inRect.width - 85f, 38f), "CD_ScopeNote".Translate(), MutedColor, GameFont.Tiny,
            TextAnchor.UpperLeft);
        Widgets.DrawBoxSolid(new Rect(0f, 102f, inRect.width, 3f), DividerColor);
        float progressWidth = inRect.width * (float)Math.Clamp(points / (double)cost, 0d, 1d);
        if (progressWidth > 0f)
        {
            Widgets.DrawBoxSolid(new Rect(0f, 102f, progressWidth, 3f), AccentColor);
        }

        const float bodyTop = 114f;
        float listWidth = inRect.width * 0.34f;
        DrawChoices(new Rect(0f, bodyTop, listWidth, inRect.height - bodyTop), state);
        Rect details = new(listWidth + 16f, bodyTop, inRect.width - listWidth - 16f, inRect.height - bodyTop);
        Widgets.DrawBoxSolid(details, PanelColor);

        if (selected is UpgradeKind kind)
        {
            DrawPreview(details.ContractedBy(17f), kind, state.GetLevel(crop, kind), cost, points);
        }
        else
        {
            Label(details.ContractedBy(24f), "CD_SelectUpgrade".Translate(), MutedColor, anchor: TextAnchor.MiddleCenter);
        }
    }

    private void DrawChoices(Rect list, CropDomesticationGameComponent state)
    {
        float y = list.y;
        foreach (UpgradeKind kind in available)
        {
            int level = state.GetLevel(crop, kind);
            int max = UpgradeEffects.MaxLevel(crop, kind);
            Rect row = new(list.x, y, list.width, 44f);
            bool isSelected = selected == kind;
            Widgets.DrawBoxSolid(row, isSelected ? SelectedColor : RowColor);
            Widgets.DrawHighlightIfMouseover(row);
            if (isSelected)
            {
                Widgets.DrawBoxSolid(new Rect(row.x, row.y, 3f, row.height), AccentColor);
            }

            Label(new Rect(row.x + 12f, row.y, row.width - 96f, row.height), DomesticationUi.UpgradeLabel(kind),
                isSelected ? AccentColor : Color.white);
            string levelText = max == int.MaxValue
                ? (string)"CD_ListLevel".Translate(level)
                : (string)"CD_ListLevelCapped".Translate(level, max);
            Label(new Rect(row.xMax - 80f, row.y, 70f, row.height), levelText, MutedColor, GameFont.Tiny, TextAnchor.MiddleRight);
            if (Widgets.ButtonInvisible(row))
            {
                selected = kind;
            }

            y += 50f;
        }
    }

    private void DrawPreview(Rect area, UpgradeKind kind, int level, int cost, long points)
    {
        int max = UpgradeEffects.MaxLevel(crop, kind);
        bool complete = level >= max;
        int next = complete ? level : level + 1;
        string name = DomesticationUi.UpgradeLabel(kind);
        Label(new Rect(area.x, area.y, area.width, 34f), name, Color.white, GameFont.Medium);
        Label(new Rect(area.x, area.y + 39f, area.width, 100f), DomesticationUi.Description(kind), MutedColor,
            anchor: TextAnchor.UpperLeft);

        ComparisonRow[] metrics = ComparisonRows(kind);
        const float rowHeight = 42f;
        Rect comparison = new(area.x, area.y + 147f, area.width, rowHeight * (1 + metrics.Length));
        DrawComparison(comparison, metrics, level, next, complete);

        float footerY = area.yMax - 35f;
        if (Prefs.DevMode)
        {
            DrawDeveloperControls(area, kind, level, max, footerY);
        }

        Widgets.DrawBoxSolid(new Rect(area.x, footerY - 10f, area.width, 1f), DividerColor);
        if (complete)
        {
            Label(new Rect(area.x, footerY, area.width, 34f), "CD_UpgradeComplete".Translate(), MutedColor);
        }
        else
        {
            Label(new Rect(area.x, footerY, area.width * 0.38f, 34f), "CD_UpgradeCost".Translate(cost.ToString("N0")), Color.white);
            if (points < cost)
            {
                Label(new Rect(area.x + area.width * 0.40f, footerY, area.width * 0.60f, 34f),
                    "CD_PointsShort".Translate((cost - points).ToString("N0")), MutedColor, anchor: TextAnchor.MiddleRight);
            }
            else if (Widgets.ButtonText(new Rect(area.xMax - 124f, footerY, 124f, 34f), "CD_Upgrade".Translate()))
            {
                Confirm(kind, name, cost);
            }
        }
    }

    private void DrawDeveloperControls(Rect area, UpgradeKind kind, int level, int max, float footerY)
    {
        const float height = 30f;
        Rect row = new(area.x, footerY - 46f, area.width, height);
        bool blocked = kind == UpgradeKind.Shade && level == 1
            && (CropDomesticationGameComponent.Current?.GetLevel(crop, UpgradeKind.Glow) ?? 0) > 0;
        string caption = blocked ? "CD_DevGlowNeedsNoGlow".Translate() : "CD_DevFreeAdjust".Translate();
        Label(new Rect(row.x, row.y, row.width - 170f, row.height), caption,
            new Color(0.96f, 0.78f, 0.45f), GameFont.Tiny);

        Rect minus = new(row.xMax - 166f, row.y, 78f, row.height);
        Rect plus = new(row.xMax - 84f, row.y, 78f, row.height);
        bool canMinus = level > 0 && !blocked;
        bool canPlus = level < max;

        if (Widgets.ButtonText(minus, (string)"CD_DevMinusOne".Translate(), active: canMinus)
            && canMinus
            && CropDomesticationGameComponent.Current?.TryDevAdjustLevel(crop, kind, -1) == true)
        {
            RefreshAvailable();
        }

        if (Widgets.ButtonText(plus, (string)"CD_DevPlusOne".Translate(), active: canPlus)
            && canPlus
            && CropDomesticationGameComponent.Current?.TryDevAdjustLevel(crop, kind, 1) == true)
        {
            RefreshAvailable();
        }
    }

    private static void DrawComparison(Rect table, ComparisonRow[] metrics, int level, int next, bool complete)
    {
        float labelWidth = table.width * 0.34f;
        float rowHeight = table.height / (1 + metrics.Length);
        float columnWidth = (table.width - labelWidth) / 3f;
        float x = table.x + labelWidth;
        for (int i = 0; i < metrics.Length; i++)
        {
            Rect name = new(table.x, table.y + (i + 1) * rowHeight, labelWidth - 7f, rowHeight);
            Label(name, metrics[i].Label, MutedColor, GameFont.Tiny);
        }

        DrawColumn(new Rect(x, table.y, columnWidth - 5f, table.height), rowHeight, "CD_BaseColumn".Translate(),
            0, metrics, RowColor, MutedColor);
        x += columnWidth;
        DrawColumn(new Rect(x, table.y, columnWidth - 5f, table.height), rowHeight, "CD_CurrentColumn".Translate(level),
            level, metrics, CurrentColumnColor, Color.white);
        x += columnWidth;
        string nextHeading = complete
            ? (string)"CD_MaxColumn".Translate()
            : (string)"CD_NextColumn".Translate(next);
        DrawColumn(new Rect(x, table.y, columnWidth - 5f, table.height), rowHeight, nextHeading,
            next, metrics, SelectedColor, AccentColor);
    }

    private static void DrawColumn(Rect column, float rowHeight, string heading, int level, ComparisonRow[] metrics, Color fill, Color ink)
    {
        Widgets.DrawBoxSolid(column, fill);
        Label(new Rect(column.x + 4f, column.y, column.width - 8f, rowHeight), heading, ink, anchor: TextAnchor.MiddleCenter);
        for (int i = 0; i < metrics.Length; i++)
        {
            float y = column.y + (i + 1) * rowHeight;
            Widgets.DrawBoxSolid(new Rect(column.x, y, column.width, 1f), DividerColor);
            Label(new Rect(column.x + 4f, y, column.width - 8f, rowHeight), metrics[i].Value(level), ink,
                GameFont.Tiny, TextAnchor.MiddleCenter);
        }
    }

    private void Confirm(UpgradeKind kind, string label, int cost)
    {
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("CD_ConfirmUpgrade".Translate(cost, label), () =>
        {
            if (CropDomesticationGameComponent.Current?.TryUpgrade(crop, kind) == true)
            {
                Close();
            }
        }));
    }

    private ComparisonRow[] ComparisonRows(UpgradeKind kind)
    {
        CropBaseline baseline = CropDefinitionState.Get(crop);
        if (baseline == null)
        {
            return [];
        }

        return kind switch
        {
            UpgradeKind.Temperature =>
            [
                new("CD_StatMinTemp".Translate(), level => VpeCompatibility.PreviewMinTemperature(baseline, level).ToStringTemperature()),
                new("CD_StatMinOptimalTemp".Translate(), level => VpeCompatibility.PreviewMinOptimalTemperature(baseline, level).ToStringTemperature()),
                new("CD_StatMaxOptimalTemp".Translate(), level => VpeCompatibility.PreviewMaxOptimalTemperature(baseline, level).ToStringTemperature()),
                new("CD_StatMaxTemp".Translate(), level => VpeCompatibility.PreviewMaxTemperature(baseline, level).ToStringTemperature())
            ],
            UpgradeKind.Yield =>
            [
                new("CD_StatHarvestYield".Translate(crop.plant.harvestedThingDef.LabelCap),
                    level => UpgradeEffects.HarvestYield(baseline.HarvestYield, level).ToString("0.##"))
            ],
            UpgradeKind.Lifespan =>
            [
                new("CD_StatLifespan".Translate(), level => UpgradeEffects.LifespanDays(baseline.LifespanDays, level).ToString("0.##"))
            ],
            UpgradeKind.Shade =>
            [
                new("CD_StatMinGlow".Translate(), level => Percent(UpgradeEffects.MinimumGlow(baseline.GrowMinGlow, level))),
                new("CD_StatOptimalGlow".Translate(), level => Percent(UpgradeEffects.OptimalGlow(baseline.GrowOptimalGlow, level))),
                new("CD_StatNightRest".Translate(), level => (level > 0 ? "CD_KeepsGrowing" : "CD_RestsAtNight").Translate())
            ],
            UpgradeKind.Glow =>
            [
                new("CD_StatGlowRadius".Translate(), level => level > 0
                    ? UpgradeEffects.GlowRadius(level).ToString("0.#")
                    : (string)"CD_NoGlow".Translate())
            ],
            UpgradeKind.PoorSoil =>
            [
                new("CD_StatMinFertility".Translate(), level => Percent(UpgradeEffects.MinimumFertility(baseline.FertilityMin, level))),
                new("CD_StatZeroFertilityGrowth".Translate(), level => Percent(UpgradeEffects.FertilityMultiplier(crop, 0f, level)))
            ],
            UpgradeKind.Hazard => HazardRows(baseline),
            UpgradeKind.Beauty => crop.StatBaseDefined(StatDefOf.BeautyOutdoors)
                ? [BeautyRow("CD_Stat_Beauty", baseline.Beauty), BeautyRow("CD_Stat_BeautyOutdoors", baseline.BeautyOutdoors)]
                : [BeautyRow("CD_Stat_Beauty", baseline.Beauty)],
            _ => []
        };
    }

    private static ComparisonRow[] HazardRows(CropBaseline baseline)
    {
        var rows = new List<ComparisonRow>();
        if (baseline.Blightable)
        {
            rows.Add(new ComparisonRow("CD_StatBlightChance".Translate(), HazardRiskText));
        }

        if (baseline.DieFromToxicFallout)
        {
            rows.Add(new ComparisonRow("CD_StatToxicChance".Translate(), HazardRiskText));
        }

        return rows.ToArray();
    }

    private static string HazardRiskText(int level)
    {
        return UpgradeEffects.IsHazardImmune(level)
            ? (string)"CD_FullyImmune".Translate()
            : Percent(UpgradeEffects.HazardRisk(level));
    }

    private static ComparisonRow BeautyRow(string labelKey, float original)
    {
        return new(labelKey.Translate(), level => UpgradeEffects.Beauty(original, level).ToString("0.##"));
    }

    private static string Percent(float value) => value.ToStringPercent("0.#");

    private static void Label(Rect rect, string text, Color ink, GameFont font = GameFont.Small, TextAnchor anchor = TextAnchor.MiddleLeft)
    {
        Color previousColor = GUI.color;
        GameFont previousFont = Text.Font;
        TextAnchor previousAnchor = Text.Anchor;
        GUI.color = ink;
        Text.Font = font;
        Text.Anchor = anchor;
        Widgets.Label(rect, text);
        Text.Anchor = previousAnchor;
        Text.Font = previousFont;
        GUI.color = previousColor;
    }

    private sealed record ComparisonRow(string Label, Func<int, string> Value);
}

[StaticConstructorOnStartup]
internal static class DomesticationUi
{
    private static readonly Texture2D ViewCultivarIcon = ContentFinder<Texture2D>.Get("UI/Commands/CropDomestication/ViewCultivar");

    internal static readonly UpgradeKind[] Kinds =
    {
        UpgradeKind.Temperature,
        UpgradeKind.Yield,
        UpgradeKind.Lifespan,
        UpgradeKind.Shade,
        UpgradeKind.Glow,
        UpgradeKind.PoorSoil,
        UpgradeKind.Hazard,
        UpgradeKind.Beauty
    };

    internal static string UpgradeLabel(UpgradeKind kind) => ("CD_Upgrade_" + kind).Translate();

    internal static string Description(UpgradeKind kind)
    {
        DomesticationTuningDef tuning = UpgradeEffects.Tuning;
        return kind switch
        {
            UpgradeKind.Hazard => (string)"CD_Description_Hazard".Translate(tuning.hazardImmunityLevel),
            _ => (string)("CD_Description_" + kind).Translate()
        };
    }

    internal static string Progress(ThingDef crop, CropDomesticationGameComponent state)
    {
        long points = state.GetPoints(crop);
        int cost = state.GetNextCost(crop);
        return "CD_Progress".Translate(points.ToString("N0"), cost.ToString("N0"),
            Math.Min(1d, points / (double)cost).ToString("P0"));
    }

    private static string AppendProgress(string original, ThingDef crop, CropDomesticationGameComponent state)
    {
        string progress = Progress(crop, state);
        string levels = string.Join(" · ", Kinds.Where(kind => state.GetLevel(crop, kind) > 0)
            .Select(kind => (string)"CD_CurrentLevel".Translate(UpgradeLabel(kind), state.GetLevel(crop, kind))));
        string previous = original?.TrimEnd();
        return (string.IsNullOrEmpty(previous) ? string.Empty : previous + "\n")
            + progress + (levels.Length > 0 ? "\n" + levels : string.Empty);
    }

    private static void AppendPlayerProgress(Plant plant, CropDomesticationGameComponent state, ref string inspectString)
    {
        if (state?.IsPlayerSown(plant) == true
            && inspectString?.Contains(Progress(plant.def, state), StringComparison.Ordinal) != true)
        {
            inspectString = AppendProgress(inspectString, plant.def, state);
        }
    }

    private static Gizmo UpgradeGizmo(ThingDef crop) => new Command_Action
    {
        defaultLabel = "CD_ViewUpgrades".Translate(),
        defaultDesc = "CD_ViewUpgradesDescription".Translate(),
        icon = ViewCultivarIcon,
        action = () => Find.WindowStack.Add(new CropUpgradeWindow(crop))
    };

    [HarmonyPatch(typeof(Plant), nameof(Plant.GetInspectString))]
    private static class PlantInspect
    {
        private static void Postfix(Plant __instance, ref string __result)
        {
            AppendPlayerProgress(__instance, CropDomesticationGameComponent.Current, ref __result);
        }
    }

    private static class ExpandedPlantInspect
    {
        internal static void Apply(Harmony harmony)
        {
            MethodInfo postfix = AccessTools.Method(typeof(ExpandedPlantInspect), nameof(Postfix));
            foreach (MethodBase method in TargetMethods())
            {
                harmony.Patch(method, postfix: new HarmonyMethod(postfix));
            }
        }

        private static IEnumerable<MethodBase> TargetMethods()
        {
            string[] typeNames =
            {
                "VanillaPlantsExpanded.Plant_WinterResistant",
                "VanillaPlantsExpanded.Plant_HighTempAffected",
                "VanillaPlantsExpandedMorePlants.Plant_BenefitsFromApiary",
                "VanillaPlantsExpandedMorePlants.Plant_GrowsInTandem",
                "VanillaPlantsExpandedMushrooms.ZapcapPlant"
            };

            foreach (string typeName in typeNames)
            {
                Type type = AccessTools.TypeByName(typeName);
                MethodInfo method = type == null
                    ? null
                    : AccessTools.DeclaredMethod(type, nameof(Plant.GetInspectString));
                if (method != null && method.DeclaringType == type)
                {
                    yield return method;
                }
            }
        }

        private static void Postfix(Plant __instance, ref string __result)
        {
            AppendPlayerProgress(__instance, CropDomesticationGameComponent.Current, ref __result);
        }
    }

    internal static void PatchOptionalExpandedPlantInspect(Harmony harmony)
    {
        ExpandedPlantInspect.Apply(harmony);
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.GetGizmos))]
    private static class PlantGizmos
    {
        private static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> gizmos, Plant __instance)
        {
            foreach (Gizmo gizmo in gizmos)
            {
                yield return gizmo;
            }

            if (CropDomesticationGameComponent.Current?.IsPlayerSown(__instance) == true)
            {
                yield return UpgradeGizmo(__instance.def);
            }
        }
    }

    [HarmonyPatch]
    private static class GrowingSiteInspect
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(Zone), nameof(Zone.GetInspectString));
            yield return AccessTools.DeclaredMethod(typeof(Zone_Growing), nameof(Zone_Growing.GetInspectString));
            yield return AccessTools.DeclaredMethod(typeof(Building_PlantGrower), nameof(Building_PlantGrower.GetInspectString));

            string[] expandedZoneTypes =
            {
                "VanillaPlantsExpandedMorePlants.Zone_GrowingAquatic",
                "VanillaPlantsExpandedMorePlants.Zone_GrowingSandy",
                "VanillaPlantsExpandedMorePlants.Zone_GrowingFlowerGarden",
                "VanillaPlantsExpandedMushrooms.Zone_GrowingMushroom",
                "VanillaPlantsExpandedFlowers.Zone_BloomingFlowerZone"
            };
            foreach (string name in expandedZoneTypes)
            {
                Type type = AccessTools.TypeByName(name);
                if (type != null && AccessTools.DeclaredMethod(type, nameof(Zone.GetInspectString)) is MethodInfo method)
                {
                    yield return method;
                }
            }
        }

        private static void Postfix(object __instance, MethodBase __originalMethod, ref string __result)
        {
            // Other mods append the fertile-count suffix to the base size line.
            if (__instance is Zone_Growing && __originalMethod.DeclaringType == typeof(Zone))
            {
                return;
            }

            CropDomesticationGameComponent state = CropDomesticationGameComponent.Current;
            if (state != null && __instance is IPlantToGrowSettable grower && grower.GetPlantDefToGrow() is ThingDef crop
                && __result?.Contains(Progress(crop, state), StringComparison.Ordinal) != true)
            {
                __result = AppendProgress(__result, crop, state);
            }
        }
    }

    [HarmonyPatch(typeof(Zone), nameof(Zone.GetGizmos))]
    private static class ZoneGizmos
    {
        private static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> gizmos, Zone __instance)
        {
            foreach (Gizmo gizmo in gizmos)
            {
                yield return gizmo;
            }

            if (__instance is IPlantToGrowSettable grower && grower.GetPlantDefToGrow() is ThingDef crop)
            {
                yield return UpgradeGizmo(crop);
            }
        }
    }

    [HarmonyPatch(typeof(Building_PlantGrower), nameof(Building_PlantGrower.GetGizmos))]
    private static class PlantGrowerGizmos
    {
        private static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> gizmos, Building_PlantGrower __instance)
        {
            foreach (Gizmo gizmo in gizmos)
            {
                yield return gizmo;
            }

            if (__instance.Faction == Faction.OfPlayer && __instance.GetPlantDefToGrow() is ThingDef crop)
            {
                yield return UpgradeGizmo(crop);
            }
        }
    }
}
