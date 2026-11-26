using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AxgBench
{
    /// <summary>Call counters for -axg_bench_count. Only touched in that mode, so the other modes need no Harmony.</summary>
    public static class Counters
    {
        private static readonly Dictionary<string, long> counts = new Dictionary<string, long>();
        private static readonly Dictionary<StatDef, long> animalStats = new Dictionary<StatDef, long>();

        public static void Install()
        {
            Harmony harmony = new Harmony("jk.animalxenogerms.bench");
            Patch(harmony, AccessTools.Method(typeof(StatWorker), nameof(StatWorker.GetValueUnfinalized)), nameof(Stat));
            Patch(harmony, AccessTools.PropertyGetter(typeof(Gene), nameof(Gene.Active)), nameof(GeneActive));
            Patch(harmony, AccessTools.PropertyGetter(typeof(Pawn), nameof(Pawn.RoamMtbDays)), nameof(Roam));
            Patch(harmony, AccessTools.Method(typeof(PawnCapacityUtility), nameof(PawnCapacityUtility.CalculateCapacityLevel)), nameof(Capacity));
            Patch(harmony, AccessTools.Method(typeof(TrainableUtility), nameof(TrainableUtility.GetTrainability)), nameof(Trainability));
            Patch(harmony, AccessTools.Method(typeof(TrainableUtility), nameof(TrainableUtility.DegradationPeriodTicks), new[] { typeof(Pawn) }), nameof(Degradation));
            Patch(harmony, AccessTools.Method(typeof(Need_Food), nameof(Need_Food.FoodFallPerTickAssumingCategory)), nameof(FoodFall));
            Patch(harmony, AccessTools.PropertyGetter(typeof(Pawn_AgeTracker), nameof(Pawn_AgeTracker.BiologicalTicksPerTick)), nameof(BioTicks));
            Patch(harmony, AccessTools.Method(typeof(PawnGraphicUtils), nameof(PawnGraphicUtils.TryGetAlternate)), nameof(Alternate));
            Patch(harmony, AccessTools.Method(typeof(ThingComp), nameof(ThingComp.AllowStackWith)), nameof(AllowStack));
            Patch(harmony, AccessTools.Method(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.HealthTick)), nameof(HealthTick));
            Patch(harmony, AccessTools.Method(typeof(Pawn_GeneTracker), nameof(Pawn_GeneTracker.GeneTrackerTick)), nameof(GeneTick));
            Patch(harmony, AccessTools.Method(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) }), nameof(Generated));
        }

        private static void Patch(Harmony harmony, System.Reflection.MethodBase method, string prefix)
        {
            if (method == null)
            {
                Log.Warning("[AXG bench] no method for counter " + prefix);
                return;
            }
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(Counters), prefix));
        }

        public static Dictionary<string, long> Totals()
        {
            Dictionary<string, long> result = new Dictionary<string, long>(counts);
            foreach (KeyValuePair<StatDef, long> pair in animalStats)
            {
                result["stat_animal." + pair.Key.defName] = pair.Value;
            }
            return result;
        }

        private static void Add(string key)
        {
            counts.TryGetValue(key, out long value);
            counts[key] = value + 1;
        }

        private static bool IsAnimal(Thing thing) => thing is Pawn pawn && pawn.RaceProps.Animal;

        public static void Stat(StatRequest req, StatDef ___stat)
        {
            Add("stat.all");
            if (IsAnimal(req.Thing))
            {
                Add("stat.animal");
                animalStats.TryGetValue(___stat, out long value);
                animalStats[___stat] = value + 1;
            }
            else if (req.Thing is Pawn)
            {
                Add("stat.other_pawn");
            }
        }

        public static void GeneActive(Gene __instance) => Add(IsAnimal(__instance.pawn) ? "gene_active.animal" : "gene_active.other");

        public static void Roam(Pawn __instance) => Add(IsAnimal(__instance) ? "roam_mtb.animal" : "roam_mtb.other");

        public static void Capacity(HediffSet diffSet) => Add(IsAnimal(diffSet.pawn) ? "capacity.animal" : "capacity.other");

        public static void Trainability() => Add("trainability");

        public static void Degradation() => Add("degradation_period");

        public static void FoodFall() => Add("food_fall");

        public static void BioTicks() => Add("bio_ticks_per_tick");

        public static void Alternate() => Add("alternate_graphic");

        public static void AllowStack() => Add("allow_stack_with");

        public static void HealthTick() => Add("health_tick");

        public static void GeneTick() => Add("gene_tracker_tick");

        public static void Generated() => Add("pawn_generated");
    }
}
