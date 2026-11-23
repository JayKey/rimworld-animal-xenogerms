using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>
    /// Data for the automatic gene compatibility rules. There is one instance,
    /// AnimalXenogerms_Rules, and other mods can patch its lists.
    /// </summary>
    public class AnimalGeneRulesDef : Def
    {
        /// <summary>Stats that act on animals even though the game hides them on animals (showOnAnimals=false).</summary>
        public List<StatDef> animalEffectiveStats = new List<StatDef>();

        /// <summary>Stats shown on animals that only matter to humanlikes.</summary>
        public List<StatDef> humanlikeOnlyStats = new List<StatDef>();

        /// <summary>Gene classes known to be safe on animals. Genes with any other class are rejected.</summary>
        public List<Type> allowedGeneClasses = new List<Type>();

        /// <summary>Of the allowed classes, those whose own code is an effect (clotting, healing, ...).</summary>
        public List<Type> effectGeneClasses = new List<Type>();

        /// <summary>Other mods' gene extensions whose fields this mod understands (ForeignExtensions.cs).</summary>
        public List<ForeignExtensionRule> foreignExtensions = new List<ForeignExtensionRule>();

        /// <summary>Verb classes (full names) of gene abilities that work with an animal caster.</summary>
        public List<string> animalAbilityVerbs = new List<string>();

        /// <summary>Ability comp property classes (full names) that work with an animal caster.</summary>
        public List<string> animalAbilityComps = new List<string>();

        /// <summary>
        /// Genes that make a carrier lay eggs. An animal that bears live young and has one of them active lays eggs
        /// of its own species instead (AnimalEggs.cs).
        /// </summary>
        public List<GeneDef> eggLayingGenes = new List<GeneDef>();

        private static AnimalGeneRulesDef instance;

        public static AnimalGeneRulesDef Rules =>
            instance ??= DefDatabase<AnimalGeneRulesDef>.GetNamed("AnimalXenogerms_Rules");
    }

    /// <summary>
    /// Overrides the automatic rules for one gene. Add it with PatchOperationAddModExtension:
    /// &lt;li Class="AnimalXenogerms.AnimalGeneExtension"&gt;&lt;allowed&gt;false&lt;/allowed&gt;&lt;/li&gt;
    /// </summary>
    public class AnimalGeneExtension : DefModExtension
    {
        public bool allowed = true;
    }
}
