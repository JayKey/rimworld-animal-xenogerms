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
