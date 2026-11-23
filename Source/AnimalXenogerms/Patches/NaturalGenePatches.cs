using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>Every generated animal gets its species' natural genes (NaturalGenes.cs).</summary>
    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
    public static class PawnGenerator_GeneratePawn_NaturalGenes
    {
        public static void Postfix(Pawn __result)
        {
            NaturalGenes.Ensure(__result, fresh: true);
        }
    }

    /// <summary>
    /// Natural genes cost the species they are natural to no metabolism: its hunger rate already includes them.
    /// Vanilla adds up biostatMet of the pawn's genes in two places, the hunger rate and its explanation in the info
    /// card; both read the value through NaturalGenes here. Without this every animal would eat far more: each point
    /// of metabolism is a quarter more food.
    /// </summary>
    [HarmonyPatch]
    public static class NaturalGenes_Metabolism
    {
        private static readonly FieldInfo geneDef = AccessTools.Field(typeof(Gene), nameof(Gene.def));
        private static readonly FieldInfo biostatMet = AccessTools.Field(typeof(GeneDef), nameof(GeneDef.biostatMet));

        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Need_Food), nameof(Need_Food.FoodFallPerTickAssumingCategory));
            yield return AccessTools.Method(typeof(RaceProperties), nameof(RaceProperties.NutritionEatenPerDayExplanation));
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            int replaced = 0;
            for (int i = 0; i < codes.Count; i++)
            {
                // gene.def.biostatMet -> MetabolismOf(gene)
                if (codes[i].LoadsField(geneDef) && i + 1 < codes.Count && codes[i + 1].LoadsField(biostatMet))
                {
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(NaturalGenes_Metabolism), nameof(MetabolismOf)))
                        .MoveLabelsFrom(codes[i]).MoveBlocksFrom(codes[i]);
                    i++;
                    replaced++;
                }
                else
                {
                    yield return codes[i];
                }
            }
            if (replaced == 0)
            {
                Log.Warning($"[Animal Xenogerms] {original.DeclaringType?.Name}.{original.Name} changed; natural genes of animals will count towards their hunger.");
            }
        }

        public static int MetabolismOf(Gene gene) => NaturalGenes.NaturalHere(gene) ? 0 : gene.def.biostatMet;
    }

    /// <summary>When an animal's genes change, the correction of its base follows (NaturalBaseline.cs).</summary>
    [HarmonyPatch]
    public static class Pawn_GeneTracker_Changed_NaturalBaseline
    {
        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Pawn_GeneTracker), nameof(Pawn_GeneTracker.AddGene), new[] { typeof(GeneDef), typeof(bool) });
            yield return AccessTools.Method(typeof(Pawn_GeneTracker), nameof(Pawn_GeneTracker.RemoveGene));
        }

        public static void Postfix(Pawn_GeneTracker __instance)
        {
            Pawn pawn = __instance.pawn;
            if (pawn != null && !pawn.RaceProps.Humanlike)
            {
                NaturalBaseline.Sync(pawn);
            }
        }
    }

    /// <summary>The metabolism total under an animal's Genes tab, without its natural genes.</summary>
    [HarmonyPatch(typeof(GeneUIUtility), "RecacheGenes")]
    public static class GeneUIUtility_RecacheGenes_NaturalGenes
    {
        private static readonly AccessTools.FieldRef<int> met = AccessTools.StaticFieldRefAccess<int>(AccessTools.Field(typeof(GeneUIUtility), "met"));

        public static void Postfix(Thing target)
        {
            if (target is Pawn pawn && NaturalGenes.Metabolism(pawn, out _, out int natural))
            {
                met() -= natural;
            }
        }
    }

    /// <summary>Says on the gene itself that it belongs to the species.</summary>
    [HarmonyPatch(typeof(GeneUIUtility), nameof(GeneUIUtility.DrawGene))]
    public static class GeneUIUtility_DrawGene_NaturalGenes
    {
        public static void Postfix(Gene gene, Rect geneRect)
        {
            Pawn pawn = gene?.pawn;
            if (pawn == null || pawn.RaceProps.Humanlike || !Mouse.IsOver(geneRect) || !NaturalGenes.IsNaturalFor(pawn.def, gene.def))
            {
                return;
            }
            TooltipHandler.TipRegion(geneRect, new TipSignal("AXG_NaturalGene".Translate(pawn.def.label), 7716001 ^ gene.def.shortHash));
        }
    }
}
