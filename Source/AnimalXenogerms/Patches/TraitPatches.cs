using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// Stat side of AnimalGeneTraits: an animal with a gene that forces a trait gets that trait's stat offsets and
    /// factors. Vanilla reads them from pawn.story.traits, which animals don't have. Offsets are added after the
    /// other offsets and factors instead of before them; for the stat-only traits this allows the difference is
    /// small.
    /// </summary>
    public static class GeneTraitStats
    {
        /// <summary>Calls <paramref name="visit"/> once per distinct trait forced by the pawn's active genes.</summary>
        public static bool ForEachTrait(Pawn pawn, System.Action<Gene, TraitDegreeData> visit)
        {
            List<Gene> genes = pawn.genes.GenesListForReading;
            bool any = false;
            for (int i = 0; i < genes.Count; i++)
            {
                Gene gene = genes[i];
                if (gene.def.forcedTraits == null || !gene.Active)
                {
                    continue;
                }
                List<TraitDegreeData> traits = AnimalGeneTraits.ForcedTraitData(gene.def);
                if (traits == null)
                {
                    continue;
                }
                for (int t = 0; t < traits.Count; t++)
                {
                    if (!ForcedByEarlierGene(genes, i, traits[t]))
                    {
                        visit(gene, traits[t]);
                        any = true;
                    }
                }
            }
            return any;
        }

        /// <summary>A trait forced by two genes counts once, as it would on a person.</summary>
        internal static bool ForcedByEarlierGene(List<Gene> genes, int index, TraitDegreeData data)
        {
            for (int j = 0; j < index; j++)
            {
                if (genes[j].def.forcedTraits != null && genes[j].Active
                    && AnimalGeneTraits.ForcedTraitData(genes[j].def)?.Contains(data) == true)
                {
                    return true;
                }
            }
            return false;
        }

        public static bool Applies(Pawn pawn) => pawn != null && pawn.story == null && AnimalGenes.IsAnimalWithGenes(pawn);
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValueUnfinalized))]
    public static class StatWorker_GetValueUnfinalized
    {
        // Hot path: plain loops, no closures or allocations.
        public static void Postfix(StatRequest req, StatDef ___stat, ref float __result)
        {
            Pawn pawn = req.Thing as Pawn;
            if (!GeneTraitStats.Applies(pawn))
            {
                return;
            }
            List<Gene> genes = pawn.genes.GenesListForReading;
            float offset = 0f;
            float factor = 1f;
            for (int i = 0; i < genes.Count; i++)
            {
                // Few genes force traits; that check first, so the others cost one field read.
                if (genes[i].def.forcedTraits == null || !genes[i].Active)
                {
                    continue;
                }
                List<TraitDegreeData> traits = AnimalGeneTraits.ForcedTraitData(genes[i].def);
                if (traits == null)
                {
                    continue;
                }
                for (int t = 0; t < traits.Count; t++)
                {
                    if (!GeneTraitStats.ForcedByEarlierGene(genes, i, traits[t]))
                    {
                        offset += traits[t].statOffsets.GetStatOffsetFromList(___stat);
                        factor *= traits[t].statFactors.GetStatFactorFromList(___stat);
                    }
                }
            }
            if (offset != 0f || factor != 1f)
            {
                __result = (__result + offset) * factor;
            }
        }
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetExplanationUnfinalized))]
    public static class StatWorker_GetExplanationUnfinalized
    {
        public static void Postfix(StatRequest req, StatDef ___stat, ref string __result)
        {
            Pawn pawn = req.Thing as Pawn;
            if (!GeneTraitStats.Applies(pawn))
            {
                return;
            }
            StringBuilder sb = null;
            GeneTraitStats.ForEachTrait(pawn, (gene, data) =>
            {
                float offset = data.statOffsets.GetStatOffsetFromList(___stat);
                float factor = data.statFactors.GetStatFactorFromList(___stat);
                if (offset == 0f && factor == 1f)
                {
                    return;
                }
                if (sb == null)
                {
                    sb = new StringBuilder();
                    sb.AppendLine("AXG_StatsReport_GeneTraits".Translate());
                }
                string label = "    " + data.LabelCap + " (" + gene.LabelCap + "): ";
                if (offset != 0f)
                {
                    sb.AppendLine(label + ___stat.Worker.ValueToString(offset, finalized: false, ToStringNumberSense.Offset));
                }
                if (factor != 1f)
                {
                    sb.AppendLine(label + factor.ToStringByStyle(ToStringStyle.PercentZero, ToStringNumberSense.Factor));
                }
            });
            if (sb != null)
            {
                __result = __result.TrimEndNewlines() + "\n\n" + sb.ToString();
            }
        }
    }
}
