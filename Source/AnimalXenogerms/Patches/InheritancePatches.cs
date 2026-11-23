using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// People: vanilla's gene draw at conception, with the inheritance rule of GeneInheritance. Skin color (melanin),
    /// the hair color fallback and Inbred are added afterwards as in vanilla.
    /// </summary>
    [HarmonyPatch(typeof(PregnancyUtility), nameof(PregnancyUtility.GetInheritedGenes), new[] { typeof(Pawn), typeof(Pawn), typeof(bool) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
    public static class PregnancyUtility_GetInheritedGenes
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(Pawn father, Pawn mother, ref bool success, ref List<GeneDef> __result)
        {
            if ((father != null && !father.RaceProps.Humanlike) || (mother != null && !mother.RaceProps.Humanlike))
            {
                return true;
            }
            List<GeneDef> genes = GeneInheritance.Roll(ParentGenes.Of(father), ParentGenes.Of(mother), out success);

            if (PawnSkinColors.SkinColorsFromParents(father, mother).TryRandomElement(out GeneDef melanin))
            {
                genes.Add(melanin);
            }
            if (!genes.Any(g => g.endogeneCategory == EndogeneCategory.HairColor))
            {
                GeneDef fromFather = father?.genes?.GetFirstEndogeneByCategory(EndogeneCategory.HairColor);
                GeneDef fromMother = mother?.genes?.GetFirstEndogeneByCategory(EndogeneCategory.HairColor);
                if (fromFather != null && fromMother != null)
                {
                    genes.Add(Rand.Bool ? fromMother : fromFather);
                }
                else if (fromFather != null || fromMother != null)
                {
                    genes.Add(fromFather ?? fromMother);
                }
                else if (DefDatabase<GeneDef>.AllDefs.Where(g => g.endogeneCategory == EndogeneCategory.HairColor)
                    .TryRandomElementByWeight(g => g.selectionWeight, out GeneDef random))
                {
                    genes.Add(random);
                }
            }
            if (!genes.Contains(GeneDefOf.Inbred) && Rand.Value < PregnancyUtility.InbredChanceFromParents(mother, father, out _))
            {
                genes.Add(GeneDefOf.Inbred);
            }
            __result = genes;
            return false;
        }
    }

    /// <summary>
    /// Animal live birth: genes are drawn at conception and kept on the pregnancy, like for people
    /// (vanilla leaves geneSet empty for animals). No Inbred for animals.
    /// </summary>
    [HarmonyPatch(typeof(PawnUtility), nameof(PawnUtility.Mated))]
    public static class PawnUtility_Mated
    {
        public static void Postfix(Pawn male, Pawn female)
        {
            if (female?.RaceProps == null || female.RaceProps.Humanlike || !AnimalGenes.IsGeneticAnimal(female))
            {
                return;
            }
            ParentGenes father = ParentGenes.Of(male);
            ParentGenes mother = ParentGenes.Of(female);
            if (father.Empty && mother.Empty)
            {
                return;
            }
            foreach (Hediff hediff in female.health.hediffSet.hediffs)
            {
                if (hediff is Hediff_Pregnant pregnancy && pregnancy.geneSet == null && pregnancy.Father == male)
                {
                    GeneSet set = new GeneSet();
                    foreach (GeneDef gene in GeneInheritance.RollForAnimal(father, mother, female.def))
                    {
                        set.AddGene(gene);
                    }
                    pregnancy.geneSet = set;
                }
            }
        }
    }

    /// <summary>
    /// The one place every newborn and hatchling goes through before it spawns. The young already has its species'
    /// natural genes from generation; what it inherits comes on top. The first young of a pregnancy gets
    /// the genes drawn at conception, its littermates draw their own; a hatchling draws from the parents' genes the
    /// egg remembered when it was laid (CompEggGenes).
    /// </summary>
    [HarmonyPatch(typeof(PawnUtility), nameof(PawnUtility.TrySpawnHatchedOrBornPawn))]
    public static class PawnUtility_TrySpawnHatchedOrBornPawn
    {
        private static readonly ConditionalWeakTable<Hediff, object> usedGeneSets = new ConditionalWeakTable<Hediff, object>();

        public static void Prefix(Pawn pawn, Thing motherOrEgg)
        {
            if (pawn?.genes == null || pawn.RaceProps.Humanlike || !AnimalGenes.IsGeneticAnimal(pawn))
            {
                return;
            }
            if (!TryInherit(pawn, motherOrEgg, out List<GeneDef> genes, out ParentGenes fromFather, out ParentGenes fromMother))
            {
                return;
            }
            // The coat the young was generated with gives way to its parents' (Coats.cs).
            Coats.ClearGenerated(pawn);
            GeneInheritance.Apply(pawn, genes);
            Coats.AfterInheritance(pawn, fromFather, fromMother);
        }

        private static bool TryInherit(Pawn pawn, Thing motherOrEgg, out List<GeneDef> genes, out ParentGenes fromFather, out ParentGenes fromMother)
        {
            genes = null;
            fromFather = null;
            fromMother = null;
            if (motherOrEgg is Pawn mother)
            {
                Hediff_Pregnant pregnancy = mother.health?.hediffSet?.GetFirstHediff<Hediff_Pregnant>();
                Pawn father = pregnancy?.Father;
                fromMother = ParentGenes.Of(mother);
                fromFather = ParentGenes.Of(father);
                if (pregnancy?.geneSet != null && !usedGeneSets.TryGetValue(pregnancy, out _))
                {
                    usedGeneSets.Add(pregnancy, null);
                    genes = pregnancy.geneSet.GenesListForReading.ToList();
                }
                else if (father?.genes == null && pregnancy?.geneSet != null)
                {
                    // The father is gone: littermates share the genes drawn at conception.
                    genes = pregnancy.geneSet.GenesListForReading.ToList();
                }
                else
                {
                    genes = GeneInheritance.RollForAnimal(fromFather, fromMother, pawn.def);
                }
                return true;
            }
            CompEggGenes eggGenes = (motherOrEgg as ThingWithComps)?.GetComp<CompEggGenes>();
            if (eggGenes != null && eggGenes.HasGenes)
            {
                fromFather = eggGenes.father;
                fromMother = eggGenes.mother;
                genes = GeneInheritance.RollForAnimal(fromFather, fromMother, pawn.def);
                return true;
            }
            // Eggs laid before this feature: the parents, if they are still around.
            CompHatcher hatcher = (motherOrEgg as ThingWithComps)?.GetComp<CompHatcher>();
            if (hatcher != null)
            {
                fromMother = ParentGenes.Of(hatcher.hatcheeParent);
                fromFather = ParentGenes.Of(hatcher.otherParent);
                if (!fromFather.Empty || !fromMother.Empty)
                {
                    genes = GeneInheritance.RollForAnimal(fromFather, fromMother, pawn.def);
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>A fertilized egg remembers the parents' genes when it is laid.</summary>
    [HarmonyPatch(typeof(CompEggLayer), nameof(CompEggLayer.ProduceEgg))]
    public static class CompEggLayer_ProduceEgg
    {
        private static readonly AccessTools.FieldRef<CompEggLayer, Pawn> fertilizedBy =
            AccessTools.FieldRefAccess<CompEggLayer, Pawn>("fertilizedBy");

        public static void Postfix(CompEggLayer __instance, Thing __result)
        {
            // A litter gene multiplies a clutch of fertilized eggs (LitterGenes.cs); eggs for eating stay as they are.
            if (__result != null && __result.TryGetComp<CompHatcher>() != null && __instance.parent is Pawn layer)
            {
                int factor = LitterGenes.RollFactor(layer);
                if (factor > 1)
                {
                    __result.stackCount = UnityEngine.Mathf.Min(__result.def.stackLimit, __result.stackCount * factor);
                }
            }
            CompEggGenes comp = (__result as ThingWithComps)?.GetComp<CompEggGenes>();
            if (comp == null || __result.TryGetComp<CompHatcher>() == null)
            {
                return;
            }
            ParentGenes mother = ParentGenes.Of(__instance.parent as Pawn);
            ParentGenes father = ParentGenes.Of(fertilizedBy(__instance));
            if (!mother.Empty || !father.Empty)
            {
                comp.mother = mother;
                comp.father = father;
            }
        }
    }

    /// <summary>
    /// The parents' genes on a fertilized egg, so hatching doesn't depend on the parents still being alive. Eggs
    /// with different parent genes don't stack (vanilla stacks eggs of any parents and keeps one stack's parents).
    /// </summary>
    public class CompEggGenes : ThingComp
    {
        public ParentGenes mother;
        public ParentGenes father;

        public bool HasGenes => (mother != null && !mother.Empty) || (father != null && !father.Empty);

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Deep.Look(ref mother, "axgMotherGenes");
            Scribe_Deep.Look(ref father, "axgFatherGenes");
        }

        public override bool AllowStackWith(Thing other)
        {
            CompEggGenes theirs = (other as ThingWithComps)?.GetComp<CompEggGenes>();
            if (theirs == null)
            {
                return !HasGenes;
            }
            if (!HasGenes || !theirs.HasGenes)
            {
                return HasGenes == theirs.HasGenes;
            }
            return Same(mother, theirs.mother) && Same(father, theirs.father);
        }

        private static bool Same(ParentGenes a, ParentGenes b) =>
            (a == null || a.Empty) ? (b == null || b.Empty) : a.SameAs(b);

        public override void PostSplitOff(Thing piece)
        {
            base.PostSplitOff(piece);
            CompEggGenes comp = (piece as ThingWithComps)?.GetComp<CompEggGenes>();
            if (comp != null)
            {
                comp.mother = mother?.Copy();
                comp.father = father?.Copy();
            }
        }

        public override string CompInspectStringExtra()
        {
            if (!HasGenes)
            {
                return null;
            }
            IEnumerable<GeneDef> carried = (mother?.endogenes ?? new List<GeneDef>()).Concat(mother?.xenogenes ?? new List<GeneDef>())
                .Concat(father?.endogenes ?? new List<GeneDef>()).Concat(father?.xenogenes ?? new List<GeneDef>()).Distinct();
            return "AXG_EggParentGenes".Translate(string.Join(", ", carried.Select(g => g.label)));
        }
    }

    public static class EggGenes
    {
        /// <summary>Adds CompEggGenes to fertilized eggs of animals that can carry genes. Called once at startup.</summary>
        public static int Setup()
        {
            int count = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                ThingDef hatchee = def.GetCompProperties<CompProperties_Hatcher>()?.hatcherPawn?.race;
                if (hatchee?.race == null || !AnimalGenes.IsGeneticAnimalRace(hatchee.race))
                {
                    continue;
                }
                def.comps ??= new List<CompProperties>();
                if (!def.comps.Any(c => c.compClass == typeof(CompEggGenes)))
                {
                    def.comps.Add(new CompProperties { compClass = typeof(CompEggGenes) });
                    count++;
                }
            }
            return count;
        }
    }
}
