using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// Flesh and leather genes from Vanilla Races Expanded and Alpha Genes (VEF's GeneExtension customMeatThingDef and
    /// customLeatherThingDef). VEF only swaps human meat and human leather, so on an animal they would do nothing;
    /// here the race's own meat and leather are swapped, the way Big and Small's meatOverride already works.
    /// </summary>
    public static class FleshGenes
    {
        private const string VefGeneExtension = "VEF.Genes.GeneExtension";

        private static readonly Dictionary<GeneDef, (ThingDef meat, ThingDef leather)> cache = new Dictionary<GeneDef, (ThingDef, ThingDef)>();

        public static (ThingDef meat, ThingDef leather) For(GeneDef gene)
        {
            if (cache.TryGetValue(gene, out var result))
            {
                return result;
            }
            if (gene.modExtensions != null)
            {
                foreach (DefModExtension ext in gene.modExtensions)
                {
                    if (ext.GetType().FullName == VefGeneExtension)
                    {
                        Traverse t = Traverse.Create(ext);
                        result.meat ??= t.Field("customMeatThingDef").GetValue() as ThingDef;
                        result.leather ??= t.Field("customLeatherThingDef").GetValue() as ThingDef;
                    }
                }
            }
            cache[gene] = result;
            return result;
        }

        public static bool AnyFor(GeneDef gene)
        {
            var (meat, leather) = For(gene);
            return meat != null || leather != null;
        }

        private static readonly Dictionary<GeneDef, ThingDef> bloodCache = new Dictionary<GeneDef, ThingDef>();

        /// <summary>The blood filth a blood gene gives (VEF customBloodThingDef), or null.</summary>
        public static ThingDef BloodFor(GeneDef gene)
        {
            if (bloodCache.TryGetValue(gene, out ThingDef blood))
            {
                return blood;
            }
            if (gene.modExtensions != null)
            {
                foreach (DefModExtension ext in gene.modExtensions)
                {
                    if (ext.GetType().FullName == VefGeneExtension)
                    {
                        blood ??= Traverse.Create(ext).Field("customBloodThingDef").GetValue() as ThingDef;
                    }
                }
            }
            bloodCache[gene] = blood;
            return blood;
        }

        /// <summary>
        /// True when the gene sets meat, leather or blood and the race already has exactly those, so on this race the
        /// gene only describes what is there (natural genes, NaturalGenes.cs).
        /// </summary>
        public static bool SameProducts(GeneDef gene, ThingDef race)
        {
            var (meat, leather) = For(gene);
            ThingDef blood = BloodFor(gene);
            if (meat == null && leather == null && blood == null)
            {
                return false;
            }
            RaceProperties props = race.race;
            return (meat == null || props.meatDef == meat) && (leather == null || props.leatherDef == leather)
                && (blood == null || props.BloodDef == blood);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.ButcherProducts))]
    public static class Pawn_ButcherProducts_Flesh
    {
        public static IEnumerable<Thing> Postfix(IEnumerable<Thing> __result, Pawn __instance)
        {
            ThingDef meat = null;
            ThingDef leather = null;
            if (AnimalGenes.IsAnimalWithGenes(__instance))
            {
                List<Gene> genes = __instance.genes.GenesListForReading;
                for (int i = 0; i < genes.Count; i++)
                {
                    if (genes[i].Active)
                    {
                        var products = FleshGenes.For(genes[i].def);
                        meat ??= products.meat;
                        leather ??= products.leather;
                    }
                }
            }
            ThingDef raceMeat = __instance.RaceProps.meatDef;
            ThingDef raceLeather = __instance.RaceProps.leatherDef;
            foreach (Thing thing in __result)
            {
                ThingDef swap = null;
                if (meat != null && thing.def == raceMeat)
                {
                    swap = meat;
                }
                else if (leather != null && thing.def == raceLeather)
                {
                    swap = leather;
                }
                if (swap == null || swap == thing.def)
                {
                    yield return thing;
                    continue;
                }
                Thing made = ThingMaker.MakeThing(swap, GenStuff.DefaultStuffFor(swap));
                made.stackCount = thing.stackCount;
                yield return made;
            }
        }
    }
}
