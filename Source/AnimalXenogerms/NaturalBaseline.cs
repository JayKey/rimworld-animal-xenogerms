using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>
    /// Keeps an animal with its natural genes exactly as strong as its species is without this mod. A species' own
    /// stats already hold what its natural genes describe (a muffalo's -55 °C is its cold tolerance), so the genes
    /// would count that twice. Each animal that carries natural genes therefore has one hidden hediff whose stage is
    /// the exact opposite of what those genes give: stat offsets and factors, capacity modifiers, pain and damage
    /// factors. Vanilla adds a hediff's and a gene's modifiers in the same sums and products, so the two cancel
    /// exactly and the genes stay fully active.
    ///
    /// The correction follows the genes the animal carries, active or not: if a xenogerm overrides a natural gene,
    /// the animal loses what that gene gave. The races' base stats themselves are not edited, because the game also
    /// reads them without a pawn (which animals can live in a biome's season, for one).
    /// </summary>
    public static class NaturalBaseline
    {
        private const string DefName = "AXG_NaturalBaseline";
        private const float NoMax = 999f;

        private static readonly HediffStage nothing = new HediffStage { becomeVisible = false };
        private static readonly Dictionary<ThingDef, HediffStage> fullByRace = new Dictionary<ThingDef, HediffStage>();
        private static HediffDef def;
        private static bool defSearched;

        public static HediffDef Def
        {
            get
            {
                if (!defSearched)
                {
                    defSearched = true;
                    def = DefDatabase<HediffDef>.GetNamedSilentFail(DefName);
                }
                return def;
            }
        }

        /// <summary>
        /// Whether everything numeric the gene gives can be undone by an opposite modifier: no factor of zero, no
        /// capacity cap, no forced trait (animals get a trait's stats another way, TraitPatches.cs).
        /// </summary>
        public static bool CanBalance(GeneDef gene)
        {
            if (!gene.forcedTraits.NullOrEmpty() || gene.painFactor == 0f)
            {
                return false;
            }
            if (gene.statFactors != null)
            {
                foreach (StatModifier factor in gene.statFactors)
                {
                    if (factor.value == 0f)
                    {
                        return false;
                    }
                }
            }
            if (gene.capMods != null)
            {
                foreach (PawnCapacityModifier mod in gene.capMods)
                {
                    if (mod.postFactor == 0f || mod.setMax < NoMax || mod.setMaxCurveOverride != null)
                    {
                        return false;
                    }
                }
            }
            if (gene.damageFactors != null)
            {
                foreach (DamageFactor factor in gene.damageFactors)
                {
                    if (factor.factor == 0f)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>The correction for this animal: the opposite of the natural genes it carries.</summary>
        public static HediffStage StageFor(Pawn pawn)
        {
            List<GeneDef> natural = NaturalGenes.For(pawn.def);
            if (natural.Count == 0 || pawn.genes == null)
            {
                return nothing;
            }
            List<GeneDef> carried = null;
            bool all = true;
            for (int i = 0; i < natural.Count; i++)
            {
                if (pawn.genes.GetGene(natural[i]) != null)
                {
                    (carried ??= new List<GeneDef>()).Add(natural[i]);
                }
                else
                {
                    all = false;
                }
            }
            if (carried == null)
            {
                return nothing;
            }
            if (!all)
            {
                return Build(carried);
            }
            if (!fullByRace.TryGetValue(pawn.def, out HediffStage full))
            {
                full = Build(natural);
                fullByRace[pawn.def] = full;
            }
            return full;
        }

        public static bool IsNothing(HediffStage stage) => stage == null || stage == nothing;

        private static HediffStage Build(List<GeneDef> genes)
        {
            Dictionary<StatDef, float> offsets = new Dictionary<StatDef, float>();
            Dictionary<StatDef, float> factors = new Dictionary<StatDef, float>();
            HediffStage stage = new HediffStage { becomeVisible = false };
            bool any = false;
            foreach (GeneDef gene in genes)
            {
                if (gene.statOffsets != null)
                {
                    foreach (StatModifier mod in gene.statOffsets)
                    {
                        if (mod.stat != null && mod.value != 0f)
                        {
                            offsets[mod.stat] = (offsets.TryGetValue(mod.stat, out float sum) ? sum : 0f) - mod.value;
                        }
                    }
                }
                if (gene.statFactors != null)
                {
                    foreach (StatModifier mod in gene.statFactors)
                    {
                        if (mod.stat != null && mod.value != 0f && mod.value != 1f)
                        {
                            factors[mod.stat] = (factors.TryGetValue(mod.stat, out float product) ? product : 1f) / mod.value;
                        }
                    }
                }
                if (gene.capMods != null)
                {
                    foreach (PawnCapacityModifier mod in gene.capMods)
                    {
                        if (mod.capacity == null || (mod.offset == 0f && mod.postFactor == 1f) || mod.postFactor == 0f)
                        {
                            continue;
                        }
                        stage.capMods.Add(new PawnCapacityModifier { capacity = mod.capacity, offset = -mod.offset, postFactor = 1f / mod.postFactor });
                        any = true;
                    }
                }
                if (gene.painFactor != 1f && gene.painFactor != 0f)
                {
                    stage.painFactor /= gene.painFactor;
                    any = true;
                }
                if (gene.painOffset != 0f)
                {
                    stage.painOffset -= gene.painOffset;
                    any = true;
                }
                if (gene.damageFactors != null)
                {
                    foreach (DamageFactor factor in gene.damageFactors)
                    {
                        if (factor.damageDef != null && factor.factor != 0f && factor.factor != 1f)
                        {
                            stage.damageFactors.Add(new DamageFactor { damageDef = factor.damageDef, factor = 1f / factor.factor });
                            any = true;
                        }
                    }
                }
            }
            foreach (KeyValuePair<StatDef, float> offset in offsets)
            {
                if (offset.Value != 0f)
                {
                    (stage.statOffsets ??= new List<StatModifier>()).Add(new StatModifier { stat = offset.Key, value = offset.Value });
                    any = true;
                }
            }
            foreach (KeyValuePair<StatDef, float> factor in factors)
            {
                if (factor.Value != 1f)
                {
                    (stage.statFactors ??= new List<StatModifier>()).Add(new StatModifier { stat = factor.Key, value = factor.Value });
                    any = true;
                }
            }
            return any ? stage : nothing;
        }

        /// <summary>Adds the correction to an animal that needs one, removes it from one that doesn't, refreshes it.</summary>
        public static void Sync(Pawn pawn)
        {
            if (Def == null || pawn?.health?.hediffSet == null || pawn.Dead)
            {
                return;
            }
            Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(Def);
            bool needed = !IsNothing(StageFor(pawn));
            if (needed && existing == null)
            {
                pawn.health.AddHediff(Def);
            }
            else if (!needed && existing != null)
            {
                pawn.health.RemoveHediff(existing);
            }
            else if (existing is Hediff_NaturalBaseline baseline)
            {
                baseline.Refresh();
            }
        }
    }

    /// <summary>The hidden hediff that carries an animal's base correction (NaturalBaseline).</summary>
    public class Hediff_NaturalBaseline : Hediff
    {
        private HediffStage stage;
        private int stageGeneCount = -1;

        public override HediffStage CurStage
        {
            get
            {
                // The gene count catches genes added or removed behind our back; Refresh covers the rest.
                int count = pawn?.genes == null ? 0 : pawn.genes.GenesListForReading.Count;
                if (stage == null || count != stageGeneCount)
                {
                    stageGeneCount = count;
                    stage = pawn == null ? null : NaturalBaseline.StageFor(pawn);
                }
                return stage;
            }
        }

        public override bool Visible => false;

        public override bool ShouldRemove => false;

        public void Refresh()
        {
            stage = null;
            pawn?.health?.hediffSet?.DirtyCache();
        }
    }
}
