using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>
    /// What a gene about the mind (learning, memory, temper) does on an animal: training, taming, forgetting,
    /// trainability, roaming and revenge. One def per gene in Defs/AnimalMindGenes.xml; a def for a gene of a mod
    /// that isn't loaded carries MayRequire.
    /// </summary>
    public class AnimalMindGeneDef : Def
    {
        public GeneDef gene;

        /// <summary>Multiplies the chance of each training attempt.</summary>
        public float trainChance = 1f;

        /// <summary>Multiplies the chance of each taming attempt on this animal.</summary>
        public float tameChance = 1f;

        /// <summary>How fast trained skills and tameness fade: 2 twice as fast, 0.5 half as fast, 0 never.</summary>
        public float forgetSpeed = 1f;

        /// <summary>False: the animal learns nothing new; what it already knows stays.</summary>
        public bool learnsNew = true;

        /// <summary>Steps up or down the trainability levels (none, intermediate, advanced).</summary>
        public int trainability;

        /// <summary>The animal doesn't roam, so it needs no pen.</summary>
        public bool noPen;

        /// <summary>Multiplies the chance to turn on whoever hurts it.</summary>
        public float revengeChance = 1f;

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
            {
                yield return error;
            }
            if (gene == null)
            {
                yield return "no gene";
            }
        }
    }

    /// <summary>The combined effect of an animal's active mind genes.</summary>
    public struct MindEffects
    {
        public float trainChance;
        public float tameChance;
        public float forgetSpeed;
        public bool learnsNew;
        public int trainability;
        public bool noPen;
        public float revengeChance;
        public bool any;

        public static MindEffects None => new MindEffects { trainChance = 1f, tameChance = 1f, forgetSpeed = 1f, learnsNew = true, revengeChance = 1f };
    }

    public static class AnimalMind
    {
        // Indexed by GeneDef.index: the lookup runs for every gene of every animal about once a tick (roaming).
        private static AnimalMindGeneDef[] byGeneIndex;

        private static AnimalMindGeneDef[] Table
        {
            get
            {
                // Rebuilt if another mod added or removed genes after the first use, which renumbers them.
                if (byGeneIndex == null || byGeneIndex.Length != DefDatabase<GeneDef>.DefCount)
                {
                    AnimalMindGeneDef[] table = new AnimalMindGeneDef[DefDatabase<GeneDef>.DefCount];
                    foreach (AnimalMindGeneDef def in DefDatabase<AnimalMindGeneDef>.AllDefsListForReading)
                    {
                        if (def.gene != null && def.gene.index < table.Length)
                        {
                            table[def.gene.index] = def;
                        }
                    }
                    byGeneIndex = table;
                }
                return byGeneIndex;
            }
        }

        private static AnimalMindGeneDef Lookup(AnimalMindGeneDef[] table, GeneDef gene)
        {
            int index = gene.index;
            return index < table.Length ? table[index] : null;
        }

        public static AnimalMindGeneDef For(GeneDef gene) => gene == null ? null : Lookup(Table, gene);

        public static MindEffects Of(Pawn pawn)
        {
            MindEffects effects = MindEffects.None;
            if (pawn?.genes == null || pawn.RaceProps.Humanlike)
            {
                return effects;
            }
            AnimalMindGeneDef[] table = Table;
            List<Gene> genes = pawn.genes.GenesListForReading;
            for (int i = 0; i < genes.Count; i++)
            {
                AnimalMindGeneDef def = Lookup(table, genes[i].def);
                if (def == null || !genes[i].Active)
                {
                    continue;
                }
                effects.any = true;
                effects.trainChance *= def.trainChance;
                effects.tameChance *= def.tameChance;
                effects.forgetSpeed *= def.forgetSpeed;
                effects.learnsNew &= def.learnsNew;
                effects.trainability += def.trainability;
                effects.noPen |= def.noPen;
                effects.revengeChance *= def.revengeChance;
            }
            return effects;
        }

        /// <summary>Whether an active gene lets the animal live without a pen. Asked about once a tick per animal.</summary>
        public static bool NoPen(Pawn pawn)
        {
            if (pawn.genes == null || pawn.RaceProps.Humanlike)
            {
                return false;
            }
            AnimalMindGeneDef[] table = Table;
            List<Gene> genes = pawn.genes.GenesListForReading;
            for (int i = 0; i < genes.Count; i++)
            {
                AnimalMindGeneDef def = Lookup(table, genes[i].def);
                if (def != null && def.noPen && genes[i].Active)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>One line for the gene's tooltip: what it does on an animal.</summary>
        public static string Describe(AnimalMindGeneDef def)
        {
            List<string> parts = new List<string>();
            if (!def.learnsNew)
            {
                parts.Add("AXG_Mind_LearnsNothing".Translate());
            }
            else if (def.trainChance != 1f)
            {
                parts.Add("AXG_Mind_TrainChance".Translate(Signed(def.trainChance)));
            }
            if (def.tameChance != 1f)
            {
                parts.Add("AXG_Mind_TameChance".Translate(Signed(def.tameChance)));
            }
            if (def.forgetSpeed == 0f)
            {
                parts.Add("AXG_Mind_NeverForgets".Translate());
            }
            else if (def.forgetSpeed < 1f)
            {
                parts.Add("AXG_Mind_ForgetsSlower".Translate((1f / def.forgetSpeed).ToString("0.#")));
            }
            else if (def.forgetSpeed > 1f)
            {
                parts.Add("AXG_Mind_ForgetsFaster".Translate(def.forgetSpeed.ToString("0.#")));
            }
            if (def.trainability != 0)
            {
                parts.Add("AXG_Mind_Trainability".Translate(def.trainability.ToStringWithSign()));
            }
            if (def.noPen)
            {
                parts.Add("AXG_Mind_NoPen".Translate());
            }
            if (def.revengeChance == 0f)
            {
                parts.Add("AXG_Mind_NoRevenge".Translate());
            }
            else if (def.revengeChance != 1f)
            {
                parts.Add("AXG_Mind_Revenge".Translate("x" + def.revengeChance.ToString("0.##")));
            }
            return "AXG_Mind_OnAnimals".Translate(string.Join(", ", parts));
        }

        private static string Signed(float factor) => (factor - 1f).ToStringPercentSigned();

        private static List<TrainabilityDef> levels;

        /// <summary>The trainability <paramref name="steps"/> levels above (or below) <paramref name="from"/>.</summary>
        public static TrainabilityDef Shift(TrainabilityDef from, int steps)
        {
            if (from == null || steps == 0)
            {
                return from;
            }
            if (levels == null)
            {
                levels = new List<TrainabilityDef>(DefDatabase<TrainabilityDef>.AllDefsListForReading);
                levels.SortBy(t => t.intelligenceOrder);
            }
            int index = levels.IndexOf(from);
            return index < 0 ? from : levels[Mathf.Clamp(index + steps, 0, levels.Count - 1)];
        }
    }
}
