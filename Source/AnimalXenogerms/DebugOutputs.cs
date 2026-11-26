using System.Linq;
using LudeonTK;
using Verse;

namespace AnimalXenogerms
{
    public static class DebugOutputs
    {
        /// <summary>Dev mode → Debug actions → Outputs → Animal Xenogerms: natural genes of every animal species.</summary>
        [DebugOutput("Animal Xenogerms", false)]
        public static void NaturalGenesBySpecies()
        {
            DebugTables.MakeTablesDialog(
                DefDatabase<ThingDef>.AllDefs.Where(d => d.race != null && d.category == ThingCategory.Pawn && AnimalGenes.IsGeneticAnimalRace(d.race)).OrderBy(d => d.defName),
                new TableDataGetter<ThingDef>("defName", d => d.defName),
                new TableDataGetter<ThingDef>("label", d => d.LabelCap),
                new TableDataGetter<ThingDef>("mod", d => d.modContentPack?.Name ?? "?"),
                new TableDataGetter<ThingDef>("genes", d => NaturalGenes.For(d).Count),
                new TableDataGetter<ThingDef>("natural genes (rule)", d => NaturalGenes.Describe(d)));
        }

        /// <summary>
        /// Dev mode → Debug actions → Outputs → Animal Xenogerms: what the mod has cost in this session, for
        /// performance reports. The per-tick cost itself is measured with tools/bench (see README, Performance).
        /// </summary>
        [DebugOutput("Animal Xenogerms", false)]
        public static void Performance()
        {
            int animals = 0;
            int genes = 0;
            int corrected = 0;
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
                {
                    if (AnimalGenes.IsAnimalWithGenes(pawn))
                    {
                        animals++;
                        genes += pawn.genes.GenesListForReading.Count;
                        if (NaturalBaseline.Def != null && pawn.health.hediffSet.HasHediff(NaturalBaseline.Def))
                        {
                            corrected++;
                        }
                    }
                }
            }
            Log.Message("[Animal Xenogerms] Performance in this session:\n"
                + $"  startup: {AnimalXenogermsStartup.StartupMs} ms\n"
                + $"  animals with a gene tracker on the maps: {animals}, carrying {genes} genes, {corrected} with a base correction\n"
                + $"  repainted coats: {CoatRecolor.Generated} generated in {CoatRecolor.GeneratedMs:0} ms, slowest {CoatRecolor.SlowestMs:0.0} ms "
                + $"(reading textures {CoatRecolor.ReadMs:0} ms, painting {CoatRecolor.PaintMs:0} ms, upload {CoatRecolor.UploadMs:0} ms)\n"
                + $"  textures kept in memory for repainting: {CoatRecolor.SourceCount} ({CoatRecolor.SourceBytes / 1024} KB)");
        }

        /// <summary>Dev mode → Debug actions → Outputs → Animal Xenogerms: verdict for every loaded gene.</summary>
        [DebugOutput("Animal Xenogerms", false)]
        public static void AnimalGeneCompatibility()
        {
            DebugTables.MakeTablesDialog(
                DefDatabase<GeneDef>.AllDefs.OrderBy(g => AnimalGeneCompat.Incompatibility(g)).ThenBy(g => g.defName),
                new TableDataGetter<GeneDef>("defName", g => g.defName),
                new TableDataGetter<GeneDef>("label", g => g.LabelCap),
                new TableDataGetter<GeneDef>("mod", g => g.modContentPack?.Name ?? "?"),
                new TableDataGetter<GeneDef>("animals", g => AnimalGeneCompat.IsCompatible(g) ? "YES" : ""),
                new TableDataGetter<GeneDef>("reason", g => AnimalGeneCompat.Incompatibility(g).ToString()),
                new TableDataGetter<GeneDef>("other mod fields", g => string.Join(", ", ForeignExtensions.UnsafeFields(g, AnimalGeneRulesDef.Rules))),
                new TableDataGetter<GeneDef>("forced traits", g => g.forcedTraits.NullOrEmpty() ? ""
                    : string.Join(", ", g.forcedTraits.Select(t => t.def?.defName ?? "?"))),
                new TableDataGetter<GeneDef>("override", g => g.GetModExtension<AnimalGeneExtension>() is { } e ? (e.allowed ? "allow" : "deny") : ""));
        }
    }
}
