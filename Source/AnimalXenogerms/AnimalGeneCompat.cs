using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace AnimalXenogerms
{
    public enum GeneIncompatibility
    {
        None,
        ExplicitlyDenied,
        Appearance,
        Voice,
        Skills,
        Traits,
        Abilities,
        WorkTypes,
        Needs,
        Mind,
        Resource,
        SpecialMechanics,
        OtherModMechanics,
        NoEffectOnAnimals,
    }

    /// <summary>
    /// Decides which genes may exist on an animal. A gene is compatible when nothing in it
    /// assumes a humanlike body or mind (those crash or silently do nothing on animals) and
    /// at least one of its effects works on an animal. See docs/audit-tracker.md.
    /// </summary>
    public static class AnimalGeneCompat
    {
        private static readonly Dictionary<GeneDef, GeneIncompatibility> cache = new Dictionary<GeneDef, GeneIncompatibility>();

        private static readonly HashSet<EndogeneCategory> AppearanceCategories = new HashSet<EndogeneCategory>
        {
            EndogeneCategory.Melanin, EndogeneCategory.HairColor, EndogeneCategory.Ears, EndogeneCategory.Nose,
            EndogeneCategory.Jaw, EndogeneCategory.Hands, EndogeneCategory.Headbone, EndogeneCategory.Head,
            EndogeneCategory.BodyType, EndogeneCategory.Voice,
        };

        public static bool IsCompatible(GeneDef gene) => Incompatibility(gene) == GeneIncompatibility.None;

        public static GeneIncompatibility Incompatibility(GeneDef gene)
        {
            if (!cache.TryGetValue(gene, out GeneIncompatibility result))
            {
                result = Compute(gene);
                cache[gene] = result;
            }
            return result;
        }

        public static bool AllCompatible(IEnumerable<GeneDef> genes) => genes.All(IsCompatible);

        public static List<GeneDef> IncompatibleGenes(IEnumerable<GeneDef> genes) => genes.Where(g => !IsCompatible(g)).ToList();

        public static string ReasonText(GeneIncompatibility reason) => ("AXG_Reason_" + reason).Translate();

        /// <summary>Gene views and debug output: one line that says whether the gene fits animals and why not.</summary>
        public static string CompatibilityLine(GeneDef gene)
        {
            GeneIncompatibility reason = Incompatibility(gene);
            if (reason == GeneIncompatibility.None)
            {
                string line = "AXG_GeneCompatible".Translate().Colorize(ColoredText.ImpactColor);
                if (!gene.forcedTraits.NullOrEmpty() && AnimalMind.For(gene) == null)
                {
                    line += " " + "AXG_GeneTraitsAsStats".Translate().Colorize(ColoredText.SubtleGrayColor);
                }
                if (gene.minAgeActive > 0f || gene.biologicalAgeTickFactorFromAgeCurve != null)
                {
                    line += " " + "AXG_GeneAgeScaled".Translate().Colorize(ColoredText.SubtleGrayColor);
                }
                if (Patches.CoatColor.IsCoatColorGene(gene))
                {
                    line += " " + "AXG_GeneCoatColor".Translate().Colorize(ColoredText.SubtleGrayColor);
                }
                var (meat, leather) = Patches.FleshGenes.For(gene);
                if (meat != null || leather != null)
                {
                    string products = string.Join(", ", new[] { meat, leather }.Where(d => d != null).Select(d => d.label));
                    line += " " + "AXG_GeneButcherProducts".Translate(products).Colorize(ColoredText.SubtleGrayColor);
                }
                if (!gene.abilities.NullOrEmpty())
                {
                    line += " " + "AXG_GeneAbilities".Translate().Colorize(ColoredText.SubtleGrayColor);
                }
                AnimalMindGeneDef mindDef = AnimalMind.For(gene);
                if (mindDef != null)
                {
                    line += " " + AnimalMind.Describe(mindDef).Colorize(ColoredText.SubtleGrayColor);
                }
                List<int> litter = LitterGenes.CountsOf(gene);
                if (litter != null)
                {
                    line += " " + "AXG_GeneLitter".Translate(((float)litter.Average()).ToString("0.#")).Colorize(ColoredText.SubtleGrayColor);
                }
                if (AnimalGeneRulesDef.Rules.eggLayingGenes.Contains(gene))
                {
                    line += " " + "AXG_GeneLaysEggs".Translate().Colorize(ColoredText.SubtleGrayColor);
                }
                if (NaturalGenes.IsRuleGene(gene))
                {
                    line += " " + "AXG_GeneNaturalSomewhere".Translate().Colorize(ColoredText.SubtleGrayColor);
                }
                if (Patches.AnimalDraft.CanDraft && Patches.PilotPatches.IsPilotGene(gene))
                {
                    line += " " + "AXG_GenePilotDraftable".Translate().Colorize(ColoredText.SubtleGrayColor);
                }
                return line;
            }
            return "AXG_GeneIncompatible".Translate(ReasonText(reason)).Colorize(ColoredText.SubtleGrayColor);
        }

        private static GeneIncompatibility Compute(GeneDef g)
        {
            AnimalGeneExtension ext = g.GetModExtension<AnimalGeneExtension>();
            if (ext != null)
            {
                return ext.allowed ? GeneIncompatibility.None : GeneIncompatibility.ExplicitlyDenied;
            }

            // Genes about the mind (learning, memory, temper) have their own effect on animals (AnimalMind.cs). Their
            // forced traits, work tags, needs and mental breaks are humanlike things that do nothing on an animal;
            // each such gene was checked to be harmless there before it got an AnimalMindGeneDef.
            bool mind = AnimalMind.For(g) != null;

            // Properties that dereference pawn.story / pawn.skills / pawn.style or only draw on humanlikes.
            // Hair color alone is the exception: it becomes the coat color (Patches/CoatColorPatches.cs).
            bool coatColor = Patches.CoatColor.IsCoatColorGene(g);
            if (!coatColor && (g.skinColorBase.HasValue || g.skinColorOverride.HasValue || g.hairColorOverride.HasValue || g.skinIsHairColor
                || g.bodyType.HasValue || !g.forcedHeadTypes.NullOrEmpty() || g.forcedHair != null || g.hairTagFilter != null
                || g.beardTagFilter != null || g.fur != null || !g.renderNodeProperties.NullOrEmpty()
                || AppearanceCategories.Contains(g.endogeneCategory)))
            {
                return GeneIncompatibility.Appearance;
            }
            if (g.soundCall != null || g.soundDeath != null || g.soundWounded != null)
            {
                return GeneIncompatibility.Voice;
            }
            if (g.passionMod != null || !g.aptitudes.NullOrEmpty())
            {
                return GeneIncompatibility.Skills;
            }
            // Forced traits are applied to animals as stats (AnimalGeneTraits). Suppressed traits do nothing on an
            // animal, which has no traits to suppress.
            if (!mind && !g.forcedTraits.NullOrEmpty() && !AnimalGeneTraits.ForcedTraitsWork(g))
            {
                return GeneIncompatibility.Traits;
            }
            // Abilities whose verb and comps all work without a humanlike caster (AnimalAbilities.cs).
            if (!AnimalAbilities.AllSafe(g, AnimalGeneRulesDef.Rules))
            {
                return GeneIncompatibility.Abilities;
            }
            if (!mind && g.disabledWorkTags != WorkTags.None)
            {
                return GeneIncompatibility.WorkTypes;
            }
            if (!mind && (!g.enablesNeeds.NullOrEmpty() || !g.disablesNeeds.NullOrEmpty()))
            {
                return GeneIncompatibility.Needs;
            }
            if (!mind && (g.mentalBreakDef != null || g.deathHistoryEvent != null))
            {
                return GeneIncompatibility.Mind;
            }
            if (!g.resourceLabel.NullOrEmpty() || typeof(Gene_Resource).IsAssignableFrom(g.geneClass))
            {
                return GeneIncompatibility.Resource;
            }
            AnimalGeneRulesDef rules = AnimalGeneRulesDef.Rules;
            if (g.geneClass != typeof(Gene) && !rules.allowedGeneClasses.Contains(g.geneClass))
            {
                return GeneIncompatibility.SpecialMechanics;
            }
            if (!ForeignExtensions.AllSafe(g, rules))
            {
                return GeneIncompatibility.OtherModMechanics;
            }
            // A gene animals carry by nature (NaturalGenes.cs) can be implanted in animals, effect or not.
            return mind || HasAnimalEffect(g, rules) || NaturalGenes.IsRuleGene(g) ? GeneIncompatibility.None : GeneIncompatibility.NoEffectOnAnimals;
        }

        private static bool HasAnimalEffect(GeneDef g, AnimalGeneRulesDef rules)
        {
            if (AnyAnimalStat(g.statOffsets, rules) || AnyAnimalStat(g.statFactors, rules))
            {
                return true;
            }
            if (g.conditionalStatAffecters != null)
            {
                foreach (ConditionalStatAffecter affecter in g.conditionalStatAffecters)
                {
                    if (AnyAnimalStat(affecter.statOffsets, rules) || AnyAnimalStat(affecter.statFactors, rules))
                    {
                        return true;
                    }
                }
            }
            return !g.capMods.NullOrEmpty() || !g.damageFactors.NullOrEmpty() || !g.makeImmuneTo.NullOrEmpty()
                || !g.hediffGiversCannotGive.NullOrEmpty() || g.preventPermanentWounds || g.sterilize
                || g.waterCellCost.HasValue || g.immuneToVacuumBurns || g.biologicalAgeTickFactorFromAgeCurve != null
                || g.dislikesSunlight || g.painOffset != 0f || g.painFactor != 1f
                || g.foodPoisoningChanceFactor != 1f || g.addictionChanceFactor != 1f
                || g.overdoseChanceFactor != 1f || g.toleranceBuildupFactor != 1f
                || rules.effectGeneClasses.Contains(g.geneClass)
                || AnimalGeneTraits.AnyTraitAffectsAnimals(g, rules)
                || Patches.CoatColor.IsCoatColorGene(g)
                || ForeignExtensions.AnyEffect(g, rules)
                || !g.abilities.NullOrEmpty()
                || rules.eggLayingGenes.Contains(g);
        }

        internal static bool AnyAnimalStat(List<StatModifier> mods, AnimalGeneRulesDef rules)
        {
            if (mods == null)
            {
                return false;
            }
            foreach (StatModifier mod in mods)
            {
                if (StatAffectsAnimals(mod.stat, rules))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool StatAffectsAnimals(StatDef stat, AnimalGeneRulesDef rules)
        {
            if (rules.humanlikeOnlyStats.Contains(stat))
            {
                return false;
            }
            return stat.showOnAnimals || rules.animalEffectiveStats.Contains(stat);
        }
    }
}
