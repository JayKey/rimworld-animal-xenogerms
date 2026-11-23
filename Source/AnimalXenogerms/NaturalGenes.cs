using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>
    /// One rule of the natural genome: animals that match every condition carry the gene by nature.
    /// See Defs/NaturalGenes.xml. Other mods can add rules or patch these.
    /// </summary>
    public class NaturalGeneRuleDef : Def
    {
        /// <summary>Alternatives for one trait, best first. The first that is loaded and fits is used.</summary>
        public List<GeneDef> genes = new List<GeneDef>();

        /// <summary>Give every gene of the list that fits, not just the first.</summary>
        public bool allGenes;

        /// <summary>Rules with a higher priority pick first; a gene that conflicts with one already picked is dropped.</summary>
        public float priority;

        /// <summary>
        /// What the rule describes (toxin resistance, armor, eyesight...). Once a rule has given a species a gene,
        /// later rules that share a slot with it are skipped for that species, so a species gets one gene per
        /// subject: the insect-specific one where it applies, otherwise the general one.
        /// </summary>
        public List<string> slots;

        // Conditions. All that are set must hold.
        public List<ThingDef> races;
        public List<ThingDef> excludedRaces;
        public List<FleshTypeDef> fleshTypes;
        public List<StatModifier> statAtLeast;
        public List<StatModifier> statAtMost;
        public List<StatModifier> statAbove;
        public List<StatModifier> statBelow;
        public bool laysEggs;
        public bool swims;
        public bool eatsCorpses;
        public bool packAnimal;
        public float minBodySize = -1f;

        /// <summary>Full class names of comp properties; the species must have at least one of them.</summary>
        public List<string> compClasses;

        /// <summary>
        /// For flesh, leather and blood genes: the animal must already yield exactly what the gene would make it
        /// yield, so the gene describes the animal and changes nothing.
        /// </summary>
        public bool sameProducts;

        public bool Matches(ThingDef race)
        {
            RaceProperties props = race.race;
            if (races != null && !races.Contains(race))
            {
                return false;
            }
            if (excludedRaces != null && excludedRaces.Contains(race))
            {
                return false;
            }
            if (fleshTypes != null && !fleshTypes.Contains(props.FleshType))
            {
                return false;
            }
            if (laysEggs && race.GetCompProperties<CompProperties_EggLayer>() == null)
            {
                return false;
            }
            if (swims && !props.waterCellCost.HasValue)
            {
                return false;
            }
            if (eatsCorpses && (props.foodType & FoodTypeFlags.Corpse) == 0)
            {
                return false;
            }
            if (packAnimal && !props.packAnimal)
            {
                return false;
            }
            if (minBodySize >= 0f && props.baseBodySize < minBodySize)
            {
                return false;
            }
            if (compClasses != null && (race.comps == null || !race.comps.Any(c => compClasses.Contains(c.GetType().FullName))))
            {
                return false;
            }
            return StatsHold(race, statAtLeast, (value, limit) => value >= limit)
                && StatsHold(race, statAtMost, (value, limit) => value <= limit)
                && StatsHold(race, statAbove, (value, limit) => value > limit)
                && StatsHold(race, statBelow, (value, limit) => value < limit);
        }

        private static bool StatsHold(ThingDef race, List<StatModifier> limits, Func<float, float, bool> test)
        {
            if (limits == null)
            {
                return true;
            }
            foreach (StatModifier limit in limits)
            {
                if (limit.stat == null || !test(race.GetStatValueAbstract(limit.stat), limit.value))
                {
                    return false;
                }
            }
            return true;
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }
            if (races == null && excludedRaces == null && fleshTypes == null && statAtLeast == null && statAtMost == null
                && statAbove == null && statBelow == null && !laysEggs && !swims && !eatsCorpses && !packAnimal
                && minBodySize < 0f && !sameProducts && compClasses == null)
            {
                yield return "has no condition, so it would give its genes to every animal";
            }
        }
    }

    /// <summary>
    /// The natural genome: genes an animal species carries from birth, as endogenes, because they describe what the
    /// species already is (birds lay eggs, a muffalo stands the cold). They are ordinary, active genes: they act,
    /// they are inherited, a xenogerm can override them. So that an animal with its natural genes is exactly as
    /// strong as the species is without this mod, the species' base is corrected by what those genes give
    /// (NaturalBaseline.cs), and on the species they are natural to they cost no metabolism (its hunger rate already
    /// includes them). A gene with no effect on animals is allowed on the species it is natural to (egg laying on
    /// a bird).
    /// </summary>
    public static class NaturalGenes
    {
        private static readonly Dictionary<ThingDef, List<GeneDef>> byRace = new Dictionary<ThingDef, List<GeneDef>>();
        private static readonly Dictionary<ThingDef, HashSet<GeneDef>> setByRace = new Dictionary<ThingDef, HashSet<GeneDef>>();
        private static readonly List<GeneDef> none = new List<GeneDef>();
        private static readonly HashSet<GeneDef> noneSet = new HashSet<GeneDef>();
        private static readonly HashSet<string> reportedErrors = new HashSet<string>();
        private static List<NaturalGeneRuleDef> rules;

        public static bool Enabled => AnimalXenogermsMod.Settings == null || AnimalXenogermsMod.Settings.naturalGenes;

        private static List<NaturalGeneRuleDef> Rules =>
            rules ??= DefDatabase<NaturalGeneRuleDef>.AllDefsListForReading
                .OrderByDescending(r => r.priority).ThenBy(r => r.defName).ToList();

        /// <summary>Natural genes of a species, whether or not the setting gives them to new animals.</summary>
        public static List<GeneDef> For(ThingDef race)
        {
            if (race?.race == null)
            {
                return none;
            }
            if (!byRace.TryGetValue(race, out List<GeneDef> result))
            {
                result = Compute(race, null);
                byRace[race] = result;
                setByRace[race] = result.Count == 0 ? noneSet : new HashSet<GeneDef>(result);
            }
            return result;
        }

        private static HashSet<GeneDef> ruleGenes;

        /// <summary>
        /// A gene some rule gives to animals. Such a gene counts as animal-compatible even when the compatibility
        /// rules see no effect in it (its effect is in its mod's code, or it only describes): what animals carry by
        /// nature can be implanted in animals.
        /// </summary>
        public static bool IsRuleGene(GeneDef gene)
        {
            if (ruleGenes == null)
            {
                ruleGenes = new HashSet<GeneDef>();
                foreach (NaturalGeneRuleDef rule in DefDatabase<NaturalGeneRuleDef>.AllDefsListForReading)
                {
                    if (rule.genes != null)
                    {
                        ruleGenes.UnionWith(rule.genes.Where(g => g != null));
                    }
                }
            }
            return ruleGenes.Contains(gene);
        }

        public static bool IsNaturalFor(ThingDef race, GeneDef gene)
        {
            if (race == null || gene == null)
            {
                return false;
            }
            if (!setByRace.TryGetValue(race, out HashSet<GeneDef> set))
            {
                For(race);
                set = setByRace.TryGetValue(race, out HashSet<GeneDef> computed) ? computed : noneSet;
            }
            return set.Contains(gene);
        }

        /// <summary>
        /// A gene this animal may carry: one that works on animals, or one natural to its species (which also covers a
        /// natural gene another mod's rule gave and the compatibility rules would refuse).
        /// </summary>
        public static bool Allowed(ThingDef race, GeneDef gene) => AnimalGeneCompat.IsCompatible(gene) || IsNaturalFor(race, gene);

        private static List<GeneDef> Compute(ThingDef race, List<string> trace)
        {
            if (!AnimalGenes.IsGeneticAnimalRace(race.race) || race.race.IsAnomalyEntity)
            {
                return none;
            }
            List<GeneDef> result = new List<GeneDef>();
            HashSet<string> usedSlots = null;
            foreach (NaturalGeneRuleDef rule in Rules)
            {
                if (rule.genes.NullOrEmpty() || !rule.Matches(race))
                {
                    continue;
                }
                if (rule.slots != null && usedSlots != null && rule.slots.Any(usedSlots.Contains))
                {
                    continue;
                }
                bool gave = false;
                foreach (GeneDef gene in rule.genes)
                {
                    if (!Fits(gene, race, rule, result))
                    {
                        continue;
                    }
                    result.Add(gene);
                    gave = true;
                    trace?.Add($"{gene.defName} ({rule.defName})");
                    if (!rule.allGenes)
                    {
                        break;
                    }
                }
                if (gave && rule.slots != null)
                {
                    (usedSlots ??= new HashSet<string>()).UnionWith(rule.slots);
                }
            }
            return result.Count == 0 ? none : result;
        }

        private static bool Fits(GeneDef gene, ThingDef race, NaturalGeneRuleDef rule, List<GeneDef> picked)
        {
            // Archite genes aren't inherited, so they can't be part of a species.
            if (gene == null || gene.biostatArc > 0 || picked.Contains(gene))
            {
                return false;
            }
            GeneIncompatibility verdict = AnimalGeneCompat.Incompatibility(gene);
            if (verdict != GeneIncompatibility.None && verdict != GeneIncompatibility.NoEffectOnAnimals)
            {
                return false;
            }
            if (gene.prerequisite != null && !picked.Contains(gene.prerequisite))
            {
                return false;
            }
            // The species' base is corrected by what the gene gives; a gene that can't be undone that way isn't used.
            if (!NaturalBaseline.CanBalance(gene))
            {
                return false;
            }
            if (rule.sameProducts && !Patches.FleshGenes.SameProducts(gene, race))
            {
                return false;
            }
            foreach (GeneDef other in picked)
            {
                if (gene.ConflictsWith(other))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Gives an animal the natural genes it is missing (new animals, and animals from older saves) and keeps the
        /// correction of its base in step with the natural genes it carries.
        /// </summary>
        public static void Ensure(Pawn pawn, bool fresh = false)
        {
            if (pawn?.genes == null || pawn.Dead || !AnimalGenes.IsGeneticAnimal(pawn))
            {
                return;
            }
            List<GeneDef> natural = For(pawn.def);
            if (Enabled)
            {
                for (int i = 0; i < natural.Count; i++)
                {
                    GeneDef gene = natural[i];
                    if (pawn.genes.HasEndogene(gene))
                    {
                        continue;
                    }
                    try
                    {
                        pawn.genes.AddGene(gene, xenogene: false);
                    }
                    catch (Exception e)
                    {
                        if (reportedErrors.Add(pawn.def.defName + "/" + gene.defName))
                        {
                            Log.Error($"[Animal Xenogerms] Natural gene {gene.defName} failed on {pawn.def.defName}: {e}");
                        }
                    }
                }
            }
            try
            {
                Coats.Ensure(pawn, fresh);
            }
            catch (Exception e)
            {
                if (reportedErrors.Add(pawn.def.defName + "/coat"))
                {
                    Log.Error($"[Animal Xenogerms] Natural coat failed on {pawn.def.defName}: {e}");
                }
            }
            try
            {
                NaturalBaseline.Sync(pawn);
            }
            catch (Exception e)
            {
                if (reportedErrors.Add(pawn.def.defName + "/baseline"))
                {
                    Log.Error($"[Animal Xenogerms] Base correction for natural genes failed on {pawn.def.defName}: {e}");
                }
            }
        }

        /// <summary>A gene on an animal of the species it is natural to.</summary>
        public static bool NaturalHere(Gene gene)
        {
            Pawn pawn = gene.pawn;
            return pawn != null && pawn.def.race != null && !pawn.def.race.Humanlike && IsNaturalFor(pawn.def, gene.def);
        }

        /// <summary>
        /// Metabolism of the pawn's active genes: the total, and the part from genes natural to its species, which
        /// doesn't count on that species.
        /// </summary>
        public static bool Metabolism(Pawn pawn, out int total, out int natural)
        {
            total = 0;
            natural = 0;
            if (pawn?.genes == null || pawn.RaceProps.Humanlike || For(pawn.def).Count == 0)
            {
                return false;
            }
            HashSet<GeneDef> set = setByRace[pawn.def];
            List<Gene> genes = pawn.genes.GenesListForReading;
            for (int i = 0; i < genes.Count; i++)
            {
                if (genes[i].Overridden)
                {
                    continue;
                }
                total += genes[i].def.biostatMet;
                if (set.Contains(genes[i].def))
                {
                    natural += genes[i].def.biostatMet;
                }
            }
            return natural != 0;
        }

        /// <summary>For the startup log and the debug table.</summary>
        public static string Describe(ThingDef race)
        {
            List<string> trace = new List<string>();
            Compute(race, trace);
            return string.Join(", ", trace);
        }

        public static string Summary(bool full)
        {
            int races = 0;
            int withGenes = 0;
            Dictionary<GeneDef, int> counts = new Dictionary<GeneDef, int>();
            StringBuilder lines = new StringBuilder();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                // Corpse defs carry their animal's race properties too.
                if (def.race == null || def.category != ThingCategory.Pawn || !AnimalGenes.IsGeneticAnimalRace(def.race))
                {
                    continue;
                }
                races++;
                List<GeneDef> genes = For(def);
                if (genes.Count > 0)
                {
                    withGenes++;
                }
                foreach (GeneDef gene in genes)
                {
                    counts[gene] = counts.TryGetValue(gene, out int n) ? n + 1 : 1;
                }
                if (full)
                {
                    lines.Append("\n  ").Append(def.defName).Append(": ").Append(string.Join(", ", genes.Select(g => g.defName)));
                }
            }
            string perGene = string.Join(", ", counts.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key.defName} x{kv.Value}"));
            return $"{withGenes} of {races} animal species have natural genes ({Rules.Count} rules). {perGene}{lines}";
        }
    }
}
