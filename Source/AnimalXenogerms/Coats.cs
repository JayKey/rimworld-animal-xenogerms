using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>One coat of a species: the color gene, and what an animal of that species looks like with it.</summary>
    public class CoatEntry
    {
        public GeneDef gene;

        /// <summary>How common the coat is among newly generated animals (palettes without vanilla variants).</summary>
        public float weight = 1f;

        /// <summary>The species' own texture, unchanged: this gene is the color the species has in vanilla.</summary>
        public bool original;

        /// <summary>Index into the kind's alternateGraphics: one of the looks vanilla already has for the species.</summary>
        public int variant = -1;

        /// <summary>Neither the original nor a vanilla variant: the texture is repainted in the gene's color.</summary>
        public bool Repainted => !original && variant < 0;
    }

    /// <summary>
    /// The natural coats of a species (Defs/CoatPalettes.xml). Every coat is an ordinary hair color gene, so it is
    /// inherited like one and, with several, one is active. Where vanilla already draws a species in several looks
    /// (horses, guinea pigs), each look belongs to a gene and the active gene picks the look, instead of vanilla's
    /// pick by the animal's id. Other coats repaint the texture the way any hair color gene does on an animal.
    /// </summary>
    public class CoatPaletteDef : Def
    {
        public List<ThingDef> races = new List<ThingDef>();
        public List<CoatEntry> coats = new List<CoatEntry>();

        public bool UsesVariants => coats.Any(c => c.variant >= 0);

        public CoatEntry EntryFor(GeneDef gene)
        {
            for (int i = 0; i < coats.Count; i++)
            {
                if (coats[i].gene == gene)
                {
                    return coats[i];
                }
            }
            return null;
        }

        public CoatEntry Original
        {
            get
            {
                for (int i = 0; i < coats.Count; i++)
                {
                    if (coats[i].original)
                    {
                        return coats[i];
                    }
                }
                return null;
            }
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }
            coats.RemoveAll(c => c.gene == null);   // genes of mods that aren't loaded
            foreach (CoatEntry coat in coats)
            {
                if (!coat.gene.hairColorOverride.HasValue)
                {
                    yield return coat.gene.defName + " is not a hair color gene";
                }
            }
        }
    }

    public static class Coats
    {
        private static Dictionary<ThingDef, CoatPaletteDef> byRace;

        public static CoatPaletteDef PaletteFor(ThingDef race)
        {
            if (byRace == null)
            {
                byRace = new Dictionary<ThingDef, CoatPaletteDef>();
                foreach (CoatPaletteDef palette in DefDatabase<CoatPaletteDef>.AllDefsListForReading)
                {
                    palette.coats.RemoveAll(c => c.gene == null);
                    foreach (ThingDef def in palette.races)
                    {
                        if (def != null && palette.coats.Count > 0)
                        {
                            byRace[def] = palette;
                        }
                    }
                }
            }
            return race != null && byRace.TryGetValue(race, out CoatPaletteDef result) ? result : null;
        }

        /// <summary>The hair color gene that shows on the animal: the active one, xenogenes before endogenes.</summary>
        public static GeneDef ActiveColorGene(Pawn pawn)
        {
            if (pawn?.genes == null)
            {
                return null;
            }
            List<Gene> genes = pawn.genes.GenesListForReading;
            for (int i = genes.Count - 1; i >= 0; i--)
            {
                if (genes[i].Active && genes[i].def.hairColorOverride.HasValue)
                {
                    return genes[i].def;
                }
            }
            return null;
        }

        public static bool HasColorGene(Pawn pawn)
        {
            List<Gene> genes = pawn.genes.GenesListForReading;
            for (int i = 0; i < genes.Count; i++)
            {
                if (genes[i].def.hairColorOverride.HasValue)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The animal's coat as its species knows it, or null: no palette, no color gene, or a foreign color.</summary>
        public static CoatEntry EntryFor(Pawn pawn)
        {
            if (pawn == null || !AnimalGenes.IsAnimalWithGenes(pawn))
            {
                return null;
            }
            CoatPaletteDef palette = PaletteFor(pawn.def);
            if (palette == null)
            {
                return null;
            }
            GeneDef gene = ActiveColorGene(pawn);
            return gene == null ? null : palette.EntryFor(gene);
        }

        /// <summary>
        /// Which of vanilla's looks the animal's genes pick: -1 for the base texture, otherwise the index of the
        /// alternate graphic. False when the genes have no say (no color gene) and vanilla picks by the animal's id.
        /// </summary>
        public static bool TryLook(Pawn pawn, out int variant)
        {
            variant = -1;
            if (pawn?.kindDef == null || pawn.kindDef.alternateGraphics.NullOrEmpty() || !AnimalGenes.IsAnimalWithGenes(pawn))
            {
                return false;
            }
            if (ActiveColorGene(pawn) == null)
            {
                return false;
            }
            // A color from outside the palette repaints the base texture, like a repainted coat of the palette.
            CoatEntry entry = EntryFor(pawn);
            if (entry != null && entry.variant >= 0 && entry.variant < pawn.kindDef.alternateGraphics.Count)
            {
                variant = entry.variant;
            }
            return true;
        }

        /// <summary>The look vanilla gives this animal by its id: -1 for the base texture, or an alternate's index.</summary>
        public static int VanillaLook(Pawn pawn)
        {
            PawnKindDef kind = pawn.kindDef;
            if (kind == null || kind.alternateGraphics.NullOrEmpty())
            {
                return -1;
            }
            int index = -1;
            Rand.PushState(pawn.thingIDNumber ^ 0xB415);
            if (Rand.Chance(kind.alternateGraphicChance) && kind.alternateGraphics.TryRandomElementByWeight(x => x.Weight, out AlternateGraphic ag))
            {
                index = kind.alternateGraphics.IndexOf(ag);
            }
            Rand.PopState();
            return index;
        }

        /// <summary>
        /// Gives an animal without a color gene one of its species' coats. With vanilla variants it is the gene of the
        /// look vanilla shows for this animal, so nothing changes on screen. Otherwise a new animal draws by weight
        /// and an animal from an older save gets the original coat.
        /// </summary>
        public static void Ensure(Pawn pawn, bool fresh)
        {
            if (pawn?.genes == null || pawn.Dead || !NaturalGenes.Enabled || !AnimalGenes.IsGeneticAnimal(pawn) || HasColorGene(pawn))
            {
                return;
            }
            CoatPaletteDef palette = PaletteFor(pawn.def);
            if (palette == null)
            {
                return;
            }
            CoatEntry entry = null;
            if (palette.UsesVariants)
            {
                int look = VanillaLook(pawn);
                foreach (CoatEntry coat in palette.coats)
                {
                    if (look < 0 ? coat.original : coat.variant == look)
                    {
                        entry = coat;
                        break;
                    }
                }
            }
            else if (fresh)
            {
                Rand.PushState(pawn.thingIDNumber ^ 0x51A7);
                palette.coats.TryRandomElementByWeight(c => c.weight, out entry);
                Rand.PopState();
            }
            entry ??= palette.Original ?? palette.coats[0];
            pawn.genes.AddGene(entry.gene, xenogene: false);
        }

        /// <summary>A newborn's coat comes from its parents: drop the one it was generated with.</summary>
        public static void ClearGenerated(Pawn pawn)
        {
            if (PaletteFor(pawn.def) == null)
            {
                return;
            }
            foreach (Gene gene in pawn.genes.Endogenes.ListFullCopy())
            {
                if (gene.def.hairColorOverride.HasValue)
                {
                    pawn.genes.RemoveGene(gene);
                }
            }
        }

        /// <summary>
        /// After the inheritance draw: a young that drew no coat takes the germline coat of one parent, as vanilla does
        /// with people's hair color; with no parent coat it gets one as a new animal would.
        /// </summary>
        public static void AfterInheritance(Pawn pawn, ParentGenes father, ParentGenes mother)
        {
            if (PaletteFor(pawn.def) == null || HasColorGene(pawn))
            {
                return;
            }
            List<GeneDef> candidates = new List<GeneDef>();
            foreach (ParentGenes parent in new[] { father, mother })
            {
                if (parent == null)
                {
                    continue;
                }
                foreach (GeneDef gene in parent.endogenes)
                {
                    if (gene.hairColorOverride.HasValue && NaturalGenes.Allowed(pawn.def, gene))
                    {
                        candidates.Add(gene);
                    }
                }
            }
            if (candidates.TryRandomElement(out GeneDef inherited))
            {
                pawn.genes.AddGene(inherited, xenogene: false);
            }
            else
            {
                Ensure(pawn, fresh: true);
            }
        }
    }
}
