using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>
    /// What makes the one generic egg (AXG_AnimalEgg) the egg of a particular species. The egg hatches through
    /// vanilla's CompHatcher, whose species and incubation time normally come from the egg's def; here each egg
    /// carries its own, so one def serves every species.
    /// </summary>
    public class CompAnimalEgg : ThingComp
    {
        public PawnKindDef kind;
        public float daysToHatch = 5f;

        public void Setup(PawnKindDef species, float days)
        {
            kind = species;
            daysToHatch = days;
            Apply();
        }

        /// <summary>Points this egg's hatcher at its own species instead of the def's placeholder.</summary>
        private void Apply()
        {
            CompHatcher hatcher = parent.GetComp<CompHatcher>();
            if (hatcher != null && kind != null)
            {
                hatcher.props = new CompProperties_Hatcher { compClass = typeof(CompHatcher), hatcherPawn = kind, hatcherDaystoHatch = daysToHatch };
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Defs.Look(ref kind, "axgEggKind");
            Scribe_Values.Look(ref daysToHatch, "axgEggDays", 5f);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                Apply();
            }
        }

        public override void CompTick()
        {
            // The species is gone (its mod was removed): nothing sensible can hatch.
            if (kind == null && parent.IsHashIntervalTick(250))
            {
                parent.Destroy();
            }
        }

        public override string TransformLabel(string label)
        {
            return kind == null ? label : "AXG_AnimalEggLabel".Translate(kind.race.label).ToString();
        }

        public override bool AllowStackWith(Thing other)
        {
            CompAnimalEgg theirs = (other as ThingWithComps)?.GetComp<CompAnimalEgg>();
            return theirs != null && theirs.kind == kind && Mathf.Approximately(theirs.daysToHatch, daysToHatch);
        }

        public override void PostSplitOff(Thing piece)
        {
            base.PostSplitOff(piece);
            (piece as ThingWithComps)?.GetComp<CompAnimalEgg>()?.Setup(kind, daysToHatch);
        }
    }

    /// <summary>
    /// Egg laying genes on animals that bear live young. The mother carries for a short while, then lays eggs
    /// instead of giving birth: as many as the litter would have been, of her own species, with both parents' genes
    /// remembered like in any fertilized egg. The eggs incubate for the rest of the gestation time and need the
    /// temperature vanilla eggs need. Animals that lay eggs by nature are not affected; they never get pregnant.
    /// </summary>
    public static class AnimalEggs
    {
        /// <summary>Part of the gestation the mother carries before she lays.</summary>
        public const float LayAtPregnancyProgress = 0.2f;

        private static ThingDef eggDef;
        private static bool searched;

        public static ThingDef EggDef
        {
            get
            {
                if (!searched)
                {
                    searched = true;
                    eggDef = DefDatabase<ThingDef>.GetNamedSilentFail("AXG_AnimalEgg");
                }
                return eggDef;
            }
        }

        public static bool HasEggGene(Pawn pawn)
        {
            List<GeneDef> eggGenes = AnimalGeneRulesDef.Rules.eggLayingGenes;
            if (pawn?.genes == null || eggGenes.NullOrEmpty())
            {
                return false;
            }
            for (int i = 0; i < eggGenes.Count; i++)
            {
                if (eggGenes[i] != null && pawn.genes.HasActiveGene(eggGenes[i]))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Lays the eggs of this pregnancy and ends it. False when the animal can't lay here and now.</summary>
        public static bool TryLay(Pawn mother, Hediff_Pregnant pregnancy)
        {
            if (EggDef == null || !mother.Spawned || mother.kindDef == null)
            {
                return false;
            }
            int count = LitterGenes.LitterWithGenes(mother);
            Pawn father = pregnancy.Father;
            Thing egg = ThingMaker.MakeThing(EggDef);
            egg.stackCount = Mathf.Min(count, EggDef.stackLimit);
            float days = Mathf.Max(1f, mother.RaceProps.gestationPeriodDays * (1f - LayAtPregnancyProgress));
            egg.TryGetComp<CompAnimalEgg>()?.Setup(mother.kindDef, days);
            CompHatcher hatcher = egg.TryGetComp<CompHatcher>();
            if (hatcher != null)
            {
                hatcher.hatcheeFaction = mother.Faction;
                hatcher.hatcheeParent = mother;
                hatcher.otherParent = father;
            }
            Patches.CompEggGenes genes = (egg as ThingWithComps)?.GetComp<Patches.CompEggGenes>();
            if (genes != null)
            {
                genes.mother = ParentGenes.Of(mother);
                genes.father = ParentGenes.Of(father);
            }
            if (!GenPlace.TryPlaceThing(egg, mother.Position, mother.Map, ThingPlaceMode.Near))
            {
                egg.Destroy();
                return false;
            }
            mother.health.RemoveHediff(pregnancy);
            if (PawnUtility.ShouldSendNotificationAbout(mother))
            {
                Messages.Message("AXG_LaidEggs".Translate(mother.LabelShortCap, egg.LabelCap), egg, MessageTypeDefOf.PositiveEvent);
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Hediff_Pregnant), nameof(Hediff_Pregnant.TickInterval))]
    public static class Hediff_Pregnant_TickInterval_Eggs
    {
        public static void Postfix(Hediff_Pregnant __instance)
        {
            Pawn pawn = __instance.pawn;
            if (pawn == null || __instance.Severity < AnimalEggs.LayAtPregnancyProgress || pawn.RaceProps.Humanlike || !pawn.Spawned || pawn.Dead)
            {
                return;
            }
            if (!AnimalEggs.HasEggGene(pawn) || !pawn.health.hediffSet.hediffs.Contains(__instance))
            {
                return;
            }
            AnimalEggs.TryLay(pawn, __instance);
        }
    }
}
