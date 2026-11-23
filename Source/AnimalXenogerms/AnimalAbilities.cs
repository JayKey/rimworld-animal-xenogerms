using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>
    /// Abilities from genes (fire spew, foam spray, longjump, wings...) on animals. An ability is allowed when its
    /// verb and every comp are classes listed in the rules as working without a humanlike caster
    /// (animalAbilityVerbs, animalAbilityComps). Animals get a vanilla ability tracker, which vanilla 1.7 already
    /// shows for colony animals and which fighting animals' AI already uses.
    /// </summary>
    public static class AnimalAbilities
    {
        private static readonly Dictionary<AbilityDef, bool> cache = new Dictionary<AbilityDef, bool>();

        public static bool AllSafe(GeneDef gene, AnimalGeneRulesDef rules)
        {
            if (gene.abilities.NullOrEmpty())
            {
                return true;
            }
            foreach (AbilityDef ability in gene.abilities)
            {
                if (!IsSafe(ability, rules))
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsSafe(AbilityDef ability, AnimalGeneRulesDef rules)
        {
            if (!cache.TryGetValue(ability, out bool safe))
            {
                safe = Compute(ability, rules);
                cache[ability] = safe;
            }
            return safe;
        }

        private static bool Compute(AbilityDef ability, AnimalGeneRulesDef rules)
        {
            if (ability.abilityClass != typeof(Ability) || ability.IsPsycast)
            {
                return false;
            }
            Type verb = ability.verbProperties?.verbClass;
            if (verb == null || !rules.animalAbilityVerbs.Contains(verb.FullName))
            {
                return false;
            }
            if (ability.comps != null)
            {
                foreach (AbilityCompProperties comp in ability.comps)
                {
                    if (!rules.animalAbilityComps.Contains(comp.GetType().FullName) || comp.compClass != DefaultCompClass(comp))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>A def may point listed properties at its own comp class; only the class the properties come with is judged.</summary>
        private static Type DefaultCompClass(AbilityCompProperties comp)
        {
            try
            {
                return ((AbilityCompProperties)Activator.CreateInstance(comp.GetType())).compClass;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Whether an animal has any active gene with an ability.</summary>
        public static bool HasGeneAbilities(Pawn pawn)
        {
            if (pawn?.genes == null || pawn.abilities == null)
            {
                return false;
            }
            List<Gene> genes = pawn.genes.GenesListForReading;
            for (int i = 0; i < genes.Count; i++)
            {
                if (genes[i].Active && !genes[i].def.abilities.NullOrEmpty())
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Vanilla only gives humanlikes and mechanoids an ability tracker; gene abilities need one.</summary>
        public static void EnsureTracker(Pawn pawn)
        {
            if (pawn.abilities == null && AnimalGenes.IsAnimalWithGenes(pawn))
            {
                pawn.abilities = new Pawn_AbilityTracker(pawn);
            }
        }

        /// <summary>Animals that got ability genes before they had a tracker (older saves).</summary>
        public static void GrantMissing(Pawn pawn)
        {
            if (pawn?.genes == null)
            {
                return;
            }
            List<Gene> genes = pawn.genes.GenesListForReading;
            for (int i = 0; i < genes.Count; i++)
            {
                List<AbilityDef> abilities = genes[i].def.abilities;
                if (abilities.NullOrEmpty())
                {
                    continue;
                }
                EnsureTracker(pawn);
                if (pawn.abilities == null)
                {
                    return;
                }
                foreach (AbilityDef ability in abilities)
                {
                    if (pawn.abilities.GetAbility(ability, includeTemporary: true) == null)
                    {
                        pawn.abilities.GainAbility(ability);
                    }
                }
            }
        }
    }
}
