using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>
    /// Genes that force traits (Large from Big and Small, Tough, Delicate, ...) work on animals without giving the
    /// animal a trait: animals have no story tracker, and creating one would make many systems treat them as
    /// humanlikes. Instead the forced trait's stat offsets and factors are applied as if the trait were there
    /// (see Patches/TraitPatches.cs). A trait qualifies only when stats are its whole effect; anything that acts on
    /// the mind, skills, needs or looks keeps the gene off animals, so nothing is silently half-applied.
    /// </summary>
    public static class AnimalGeneTraits
    {
        private static readonly Dictionary<GeneDef, List<TraitDegreeData>> traitsByGene = new Dictionary<GeneDef, List<TraitDegreeData>>();

        /// <summary>Data of the traits the gene forces, or null when it forces none or any of them won't work on animals.</summary>
        public static List<TraitDegreeData> ForcedTraitData(GeneDef gene)
        {
            if (!traitsByGene.TryGetValue(gene, out List<TraitDegreeData> result))
            {
                result = Compute(gene);
                traitsByGene[gene] = result;
            }
            return result;
        }

        /// <summary>The gene forces traits and every one of them works on animals.</summary>
        public static bool ForcedTraitsWork(GeneDef gene) => ForcedTraitData(gene) != null;

        public static bool AnyTraitAffectsAnimals(GeneDef gene, AnimalGeneRulesDef rules)
        {
            List<TraitDegreeData> traits = ForcedTraitData(gene);
            if (traits == null)
            {
                return false;
            }
            foreach (TraitDegreeData data in traits)
            {
                if (AnimalGeneCompat.AnyAnimalStat(data.statOffsets, rules) || AnimalGeneCompat.AnyAnimalStat(data.statFactors, rules))
                {
                    return true;
                }
            }
            return false;
        }

        private static List<TraitDegreeData> Compute(GeneDef gene)
        {
            if (gene.forcedTraits.NullOrEmpty())
            {
                return null;
            }
            List<TraitDegreeData> result = new List<TraitDegreeData>();
            foreach (GeneticTraitData forced in gene.forcedTraits)
            {
                TraitDegreeData data = forced.def?.DataAtDegree(forced.degree);
                if (data == null || !StatsOnly(data))
                {
                    return null;
                }
                result.Add(data);
            }
            return result;
        }

        /// <summary>
        /// True when the trait degree does nothing an animal can't do: only stat changes, plus fields that matter only
        /// when a trait is generated or used by people (possessions, market value, social fights, work tags).
        /// </summary>
        private static bool StatsOnly(TraitDegreeData d)
        {
            return d.thinkTree == null && d.randomMentalState == null && d.forcedMentalState == null
                && d.disallowedMentalStates.NullOrEmpty() && d.theOnlyAllowedMentalBreaks.NullOrEmpty()
                && d.mentalStateGiverClass == typeof(TraitMentalStateGiver)
                && d.disallowedThoughts.NullOrEmpty() && d.disallowedThoughtsFromIngestion.NullOrEmpty()
                && d.extraThoughtsFromIngestion.NullOrEmpty() && d.ingestibleModifiers.NullOrEmpty()
                && d.disallowedInspirations.NullOrEmpty() && d.mentalBreakInspirationGainSet.NullOrEmpty()
                && d.allowedMeditationFocusTypes.NullOrEmpty() && d.disallowedMeditationFocusTypes.NullOrEmpty()
                && d.skillGains.NullOrEmpty() && d.aptitudes.NullOrEmpty() && d.abilities.NullOrEmpty()
                && d.enablesNeeds.NullOrEmpty() && d.disablesNeeds.NullOrEmpty()
                && !d.HasDefinedGraphicProperties
                // Body effects vanilla reads from pawn.story; not wired up for animals yet.
                && d.painOffset == 0f && d.painFactor == 1f && d.hungerRateFactor == 1f && d.randomDiseaseMtbDays <= 0f;
        }
    }
}
