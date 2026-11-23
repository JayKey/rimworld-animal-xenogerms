using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>
    /// Big and Small's "multiple offspring" and "litter offspring" genes on animals. On people the gene's
    /// babyBirthCount list is the number of babies, drawn at random; a person has one baby without it, so the
    /// number drawn is also by how much the gene multiplies a birth. Animals have litters of their own, so here
    /// the mother's litter is multiplied by the number drawn: a live birth, the eggs of a live-bearing animal with
    /// an egg laying gene, and the clutch of fertilized eggs of an egg layer. Only the mother's gene counts.
    /// </summary>
    public static class LitterGenes
    {
        private const string ExtensionClass = "BigAndSmall.PawnExtension";
        private const string CountField = "babyBirthCount";

        private static readonly Dictionary<GeneDef, List<int>> counts = new Dictionary<GeneDef, List<int>>();

        /// <summary>The numbers the gene draws from, or null for a gene that doesn't change births.</summary>
        public static List<int> CountsOf(GeneDef gene)
        {
            if (counts.TryGetValue(gene, out List<int> result))
            {
                return result;
            }
            if (gene.modExtensions != null)
            {
                foreach (DefModExtension ext in gene.modExtensions)
                {
                    if (ext.GetType().FullName == ExtensionClass && Traverse.Create(ext).Field(CountField).GetValue() is List<int> list && list.Count > 0)
                    {
                        result = list;
                    }
                }
            }
            counts[gene] = result;
            return result;
        }

        public static bool IsLitterGene(GeneDef gene) => CountsOf(gene) != null;

        /// <summary>By how much this mother's litter is multiplied this time; 1 without such a gene.</summary>
        public static int RollFactor(Pawn mother)
        {
            if (mother?.genes == null)
            {
                return 1;
            }
            List<Gene> genes = mother.genes.GenesListForReading;
            for (int i = genes.Count - 1; i >= 0; i--)
            {
                if (genes[i].Active)
                {
                    List<int> list = CountsOf(genes[i].def);
                    if (list != null)
                    {
                        return Mathf.Max(1, list.RandomElement());
                    }
                }
            }
            return 1;
        }

        /// <summary>The size of one natural litter of this animal, as vanilla draws it at birth.</summary>
        public static int NaturalLitter(Pawn mother)
        {
            SimpleCurve curve = mother.RaceProps.litterSizeCurve;
            return curve == null ? 1 : Mathf.Max(1, Mathf.RoundToInt(Rand.ByCurve(curve)));
        }

        /// <summary>The litter with the gene's multiplier: that many natural litters, each drawn on its own.</summary>
        public static int LitterWithGenes(Pawn mother)
        {
            int total = 0;
            int factor = RollFactor(mother);
            for (int i = 0; i < factor; i++)
            {
                total += NaturalLitter(mother);
            }
            return total;
        }
    }

    /// <summary>
    /// A live birth of an animal with a litter gene: vanilla's birth runs once per unit of the multiplier, each
    /// run with a litter of its own.
    /// </summary>
    [HarmonyPatch(typeof(Hediff_Pregnant), nameof(Hediff_Pregnant.DoBirthSpawn))]
    public static class Hediff_Pregnant_DoBirthSpawn_Litter
    {
        private static bool repeating;

        public static void Postfix(Pawn mother, Pawn father)
        {
            if (repeating || mother == null || mother.RaceProps.Humanlike)
            {
                return;
            }
            int factor = LitterGenes.RollFactor(mother);
            if (factor <= 1)
            {
                return;
            }
            repeating = true;
            try
            {
                for (int i = 1; i < factor; i++)
                {
                    Hediff_Pregnant.DoBirthSpawn(mother, father);
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Animal Xenogerms] Extra births from a litter gene failed: " + e, 7716042);
            }
            finally
            {
                repeating = false;
            }
        }
    }
}
