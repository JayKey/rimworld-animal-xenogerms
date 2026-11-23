using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>The genes one parent can pass on, split into endogenes and xenogenes.</summary>
    public class ParentGenes : IExposable
    {
        public List<GeneDef> endogenes = new List<GeneDef>();
        public List<GeneDef> xenogenes = new List<GeneDef>();

        public bool Empty => endogenes.Count == 0 && xenogenes.Count == 0;

        public static ParentGenes Of(Pawn pawn)
        {
            ParentGenes result = new ParentGenes();
            if (pawn?.genes != null)
            {
                result.endogenes.AddRange(pawn.genes.Endogenes.Select(g => g.def));
                result.xenogenes.AddRange(pawn.genes.Xenogenes.Select(g => g.def));
            }
            return result;
        }

        public bool Carries(GeneDef gene) => endogenes.Contains(gene) || xenogenes.Contains(gene);

        public bool SameAs(ParentGenes other) =>
            other != null && SameSet(endogenes, other.endogenes) && SameSet(xenogenes, other.xenogenes);

        private static bool SameSet(List<GeneDef> a, List<GeneDef> b) => a.Count == b.Count && !a.Except(b).Any();

        public ParentGenes Copy() => new ParentGenes { endogenes = endogenes.ToList(), xenogenes = xenogenes.ToList() };

        public void ExposeData()
        {
            Scribe_Collections.Look(ref endogenes, "endogenes", LookMode.Def);
            Scribe_Collections.Look(ref xenogenes, "xenogenes", LookMode.Def);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                endogenes ??= new List<GeneDef>();
                xenogenes ??= new List<GeneDef>();
                endogenes.RemoveAll(g => g == null);
                xenogenes.RemoveAll(g => g == null);
            }
        }
    }

    /// <summary>
    /// Gene inheritance for people and animals (the user's rule):
    /// a gene both parents carry, as endogene or xenogene in any mix, always passes on;
    /// an endogene of one parent passes on half the time (as in vanilla);
    /// a xenogene of one parent doesn't pass on.
    /// The child gets every inherited gene as an endogene. As in vanilla, archite genes and melanin genes aren't
    /// inherited, genes missing their prerequisite are dropped, and the draw is repeated (up to 50 times) until the
    /// metabolism total is within the normal range.
    /// </summary>
    public static class GeneInheritance
    {
        public const float SharedChance = 1f;
        public const float OneParentEndogeneChance = 0.5f;
        public const float OneParentXenogeneChance = 0f;

        private const int MaxTries = 50;

        /// <param name="freeGenes">Genes that cost the child no metabolism (natural genes of its species).</param>
        public static List<GeneDef> Roll(ParentGenes father, ParentGenes mother, out bool success, HashSet<GeneDef> freeGenes = null)
        {
            father ??= new ParentGenes();
            mother ??= new ParentGenes();
            Dictionary<GeneDef, float> chances = new Dictionary<GeneDef, float>();
            foreach (GeneDef gene in father.endogenes.Concat(father.xenogenes).Concat(mother.endogenes).Concat(mother.xenogenes))
            {
                if (chances.ContainsKey(gene) || gene.endogeneCategory == EndogeneCategory.Melanin || gene.biostatArc > 0)
                {
                    continue;
                }
                chances[gene] = ChanceFor(gene, father, mother);
            }
            List<GeneDef> candidates = chances.Where(kv => kv.Value > 0f).Select(kv => kv.Key).ToList();

            List<GeneDef> result = new List<GeneDef>();
            int tries = 0;
            do
            {
                result.Clear();
                candidates.Shuffle();
                foreach (GeneDef gene in candidates)
                {
                    if (Rand.Chance(chances[gene]))
                    {
                        result.Add(gene);
                    }
                }
                result.RemoveAll(g => g.prerequisite != null && !result.Contains(g.prerequisite));
                int metabolism = result.NonOverriddenGenes(xenogene: false)
                    .Sum(g => freeGenes != null && freeGenes.Contains(g) ? 0 : g.biostatMet);
                if (metabolism >= GeneTuning.BiostatRange.min && metabolism <= GeneTuning.BiostatRange.max)
                {
                    break;
                }
                tries++;
            }
            while (tries < MaxTries);
            success = tries < MaxTries;
            return result;
        }

        public static float ChanceFor(GeneDef gene, ParentGenes father, ParentGenes mother)
        {
            bool fromFather = father.Carries(gene);
            bool fromMother = mother.Carries(gene);
            if (fromFather && fromMother)
            {
                return SharedChance;
            }
            ParentGenes parent = fromFather ? father : mother;
            return parent.endogenes.Contains(gene) ? OneParentEndogeneChance : OneParentXenogeneChance;
        }

        /// <summary>Inherited genes for an animal of the given species, limited to genes it can carry.</summary>
        public static List<GeneDef> RollForAnimal(ParentGenes father, ParentGenes mother, ThingDef childRace)
        {
            List<GeneDef> natural = NaturalGenes.For(childRace);
            List<GeneDef> genes = Roll(father, mother, out _, natural.Count == 0 ? null : new HashSet<GeneDef>(natural));
            genes.RemoveAll(g => !NaturalGenes.Allowed(childRace, g));
            return genes;
        }

        /// <summary>Gives a newborn animal its inherited genes as endogenes; call before it spawns.</summary>
        public static void Apply(Pawn child, IEnumerable<GeneDef> genes)
        {
            if (child?.genes == null)
            {
                return;
            }
            foreach (GeneDef gene in genes)
            {
                if (NaturalGenes.Allowed(child.def, gene) && !child.genes.HasEndogene(gene))
                {
                    child.genes.AddGene(gene, xenogene: false);
                }
            }
        }
    }
}
