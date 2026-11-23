using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// ITab_Genes is already on every animal but hidden; vanilla only opens it from the humanlike
    /// character card. Show it for animals that carry genes.
    /// </summary>
    [HarmonyPatch(typeof(ITab_Genes), nameof(ITab_Genes.Hidden), MethodType.Getter)]
    public static class ITab_Genes_Hidden
    {
        public static void Postfix(ITab_Genes __instance, ref bool __result)
        {
            // Subclasses inherit this getter; ITab_GenesPregnancy must stay hidden (it's opened from the pregnancy).
            if (!__result || __instance.GetType() != typeof(ITab_Genes))
            {
                return;
            }
            Thing selected = Find.Selector.SingleSelectedThing;
            Pawn pawn = selected as Pawn ?? (selected as Corpse)?.InnerPawn;
            if (AnimalGenes.IsAnimalWithGenes(pawn) && pawn.genes.GenesListForReading.Count > 0)
            {
                __result = false;
            }
        }
    }

    /// <summary>Every gene tooltip and info card says whether the gene fits animals.</summary>
    [HarmonyPatch(typeof(GeneDef), nameof(GeneDef.DescriptionFull), MethodType.Getter)]
    public static class GeneDef_DescriptionFull
    {
        public static void Postfix(GeneDef __instance, ref string __result)
        {
            __result = __result + "\n\n" + AnimalGeneCompat.CompatibilityLine(__instance);
        }
    }

    /// <summary>Paw badge on compatible genes, in every gene view (assembler, gene bank, gene tabs).</summary>
    [HarmonyPatch(typeof(GeneUIUtility), "DrawGeneBasics")]
    public static class GeneUIUtility_DrawGeneBasics
    {
        private const float BadgeSize = 16f;

        public static void Postfix(GeneDef gene, Rect geneRect)
        {
            if (!AnimalXenogermsMod.Settings.showPawOnGenes || !AnimalGeneCompat.IsCompatible(gene))
            {
                return;
            }
            Rect badge = new Rect(geneRect.xMax - BadgeSize - 2f, geneRect.y + 2f, BadgeSize, BadgeSize);
            GUI.DrawTexture(badge, AnimalXenogermsStartup.PawIcon);
        }
    }

    /// <summary>The gene assembler shows, under the xenotype name, whether the xenogerm will fit animals.</summary>
    [HarmonyPatch(typeof(GeneCreationDialogBase), "PostXenotypeOnGUI")]
    public static class GeneCreationDialogBase_PostXenotypeOnGUI
    {
        private const float RowHeight = 24f;

        private static readonly Func<GeneCreationDialogBase, List<GeneDef>> selectedGenes =
            AccessTools.MethodDelegate<Func<GeneCreationDialogBase, List<GeneDef>>>(
                AccessTools.PropertyGetter(typeof(GeneCreationDialogBase), "SelectedGenes"));

        private static readonly AccessTools.FieldRef<GeneCreationDialogBase, float> postXenotypeHeight =
            AccessTools.FieldRefAccess<GeneCreationDialogBase, float>("postXenotypeHeight");

        public static void Postfix(GeneCreationDialogBase __instance, float curX, float curY)
        {
            if (__instance is not Dialog_CreateXenogerm)
            {
                return;
            }
            List<GeneDef> genes = selectedGenes(__instance);
            if (genes.NullOrEmpty())
            {
                return;
            }
            List<GeneDef> incompatible = AnimalGeneCompat.IncompatibleGenes(genes);
            string label = incompatible.Count == 0
                ? "AXG_AssemblerCompatible".Translate().ToString()
                : "AXG_AssemblerIncompatible".Translate(incompatible.Count).ToString();

            Rect row = new Rect(curX, curY + 6f, RowHeight + 4f + Text.CalcSize(label).x, RowHeight);
            GUI.color = incompatible.Count == 0 ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            GUI.DrawTexture(new Rect(row.x, row.y + 2f, RowHeight - 4f, RowHeight - 4f), AnimalXenogermsStartup.PawIcon);
            GUI.color = incompatible.Count == 0 ? ColoredText.ImpactColor : ColoredText.SubtleGrayColor;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(row.x + RowHeight + 4f, row.y, row.width - RowHeight - 4f, RowHeight), label);
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;

            if (Mouse.IsOver(row))
            {
                Widgets.DrawHighlight(row);
                string tip = incompatible.Count == 0
                    ? "AXG_AssemblerCompatible_Tip".Translate().ToString()
                    : "AXG_AssemblerIncompatible_Tip".Translate() + "\n" + string.Join("\n", incompatible
                        .Select(g => "  - " + g.LabelCap.ToString() + ": " + AnimalGeneCompat.ReasonText(AnimalGeneCompat.Incompatibility(g))));
                TooltipHandler.TipRegion(row, tip);
            }
            postXenotypeHeight(__instance) += RowHeight + 6f;
        }
    }

    /// <summary>Xenogerms and genepacks say in their inspect text whether they fit animals.</summary>
    [HarmonyPatch(typeof(GeneSetHolderBase), nameof(GeneSetHolderBase.GetInspectString))]
    public static class GeneSetHolderBase_GetInspectString
    {
        public static void Postfix(GeneSetHolderBase __instance, ref string __result)
        {
            List<GeneDef> genes = __instance.GeneSet?.GenesListForReading;
            if (genes.NullOrEmpty())
            {
                return;
            }
            int incompatible = AnimalGeneCompat.IncompatibleGenes(genes).Count;
            string line = incompatible == 0
                ? "AXG_InspectCompatible".Translate().ToString()
                : "AXG_InspectIncompatible".Translate(incompatible).ToString();
            __result = __result.NullOrEmpty() ? line : __result + "\n" + line;
        }
    }
}
