using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace AxgBench
{
    /// <summary>The game creates one of every GameComponent, so this needs no Harmony and no other mod.</summary>
    public class BenchComponent : GameComponent
    {
        public BenchComponent(Game game)
        {
        }

        public override void GameComponentUpdate()
        {
            if (DubsShowcase.Enabled)
            {
                DubsShowcase.Update();
            }
            else
            {
                Bench.Update();
            }
        }
    }

    /// <summary>With -axg_bench_load=name the game goes straight from startup into that save.</summary>
    [StaticConstructorOnStartup]
    public static class BenchStartup
    {
        static BenchStartup()
        {
            if (GenCommandLine.CommandLineArgPassed("axg_bench") && GenCommandLine.TryGetCommandLineArg("axg_bench_load", out string save))
            {
                LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame(save));
            }
        }
    }

    /// <summary>
    /// A fixed workload to compare the game with and without Animal Xenogerms (tools/bench/run.sh drives it).
    /// Active only with -axg_bench. Two modes:
    ///
    ///   -quicktest -axg_bench_prepare=name   fills the quicktest map with a herd and saves the game as "name".
    ///                                        Made once, without the mod, so every measured run starts from the
    ///                                        same map, the same animals and the same positions.
    ///   -axg_bench_load=name                 loads that save and measures:
    ///        1. single calls of the game functions the mod patches or makes heavier (nanoseconds per call),
    ///        2. ticks with the whole herd, with a small herd, and with no animals (milliseconds per tick),
    ///        3. generating animals (time and memory per animal).
    ///
    /// The game stays paused; ticks are run by hand with a fixed random seed and timed. Results go to the log and to
    /// -axg_bench_out=file as "key TAB number" lines ("#key TAB text" for notes).
    /// </summary>
    public static class Bench
    {
        // Grazers and farm animals only: predators hunting the herd would make two runs differ too much.
        private static readonly string[] Kinds =
        {
            "Muffalo", "Horse", "Cow", "Sheep", "Alpaca", "Deer", "Elk", "Ibex", "Dromedary", "Donkey",
            "Goat", "Chicken", "Duck", "Goose", "Pig", "Boomalope", "GuineaPig", "Hare", "Bison", "Yak"
        };

        private const int BatchTicks = 50;
        private const int Seed = 20261124;

        private static readonly bool enabled = GenCommandLine.CommandLineArgPassed("axg_bench");
        private static readonly List<string> lines = new List<string>();

        private static bool done;
        private static int frames;
        private static Map map;

        // Keeps the measured calls from being optimized away.
        private static float fsink;
        private static int isink;

        public static void Update()
        {
            if (!enabled || done)
            {
                return;
            }
            if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null || ++frames < 60)
            {
                return;
            }
            done = true;
            try
            {
                map = Find.CurrentMap;
                Find.TickManager.Pause();
                if (GenCommandLine.TryGetCommandLineArg("axg_bench_prepare", out string save))
                {
                    Prepare(save);
                }
                else
                {
                    MeasureAll();
                }
            }
            catch (Exception e)
            {
                Log.Error("[AXG bench] failed: " + e);
                Record("failed", 1);
            }
            Finish();
        }

        private static int Arg(string name, int fallback)
        {
            return GenCommandLine.TryGetCommandLineArg("axg_bench_" + name, out string text)
                && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;
        }

        private static void Record(string key, double value)
        {
            lines.Add(key + "\t" + value.ToString("R", CultureInfo.InvariantCulture));
            Log.Message("[AXG bench] " + key + " = " + value.ToString("0.####", CultureInfo.InvariantCulture));
        }

        private static void Note(string key, string text)
        {
            lines.Add("#" + key + "\t" + text);
            Log.Message("[AXG bench] " + key + ": " + text);
        }

        private static List<Pawn> Animals()
        {
            return map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Animal).OrderBy(p => p.thingIDNumber).ToList();
        }

        // ---------------------------------------------------------------- prepare

        private static void Prepare(string save)
        {
            float temperature = map.mapTemperature.OutdoorTemp;
            Note("biome", map.Biome.defName);
            Record("prepare.outdoor_temperature", temperature);
            // A green map above freezing: a herd freezing or starving would dominate the numbers.
            if (temperature < 0f || temperature > 35f || map.Biome.plantDensity < 0.3f)
            {
                Record("prepare.unsuitable_map", 1);
                return;
            }
            List<PawnKindDef> kinds = Kinds.Select(name => DefDatabase<PawnKindDef>.GetNamedSilentFail(name)).Where(k => k != null).ToList();
            int count = Arg("herd", 600);
            for (int i = 0; i < count; i++)
            {
                Rand.PushState(Seed + i);
                try
                {
                    Pawn pawn = PawnGenerator.GeneratePawn(kinds[i % kinds.Count], i % 2 == 0 ? Faction.OfPlayer : null);
                    IntVec3 cell = CellFinderLoose.RandomCellWith(c => c.Standable(map) && !c.Fogged(map), map);
                    GenSpawn.Spawn(pawn, cell, map);
                }
                finally
                {
                    Rand.PopState();
                }
            }
            Record("prepare.animals", Animals().Count);
            GameDataSaveLoader.SaveGame(save);
            Record("prepare.saved", 1);
        }

        // ---------------------------------------------------------------- measure

        private static void MeasureAll()
        {
            Record("mod_active", ModsConfig.IsActive("jk.animalxenogerms") ? 1 : 0);
            Record("mods", LoadedModManager.RunningModsListForReading.Count);
            Note("biome", map.Biome.defName);
            int profile = Arg("profile", 0);
            if (profile > 0)
            {
                Profile(profile);
                return;
            }
            int count = Arg("count", 0);
            if (count > 0)
            {
                Count(count);
                return;
            }
            Micro();
            Ticks("herd_large", Arg("warm", 1000), Arg("ticks", 5000));
            Keep(Arg("small", 150));
            Ticks("herd_small", Arg("warm", 1000), Arg("ticks", 5000));
            Keep(0);
            Ticks("no_animals", Arg("warm", 500), Arg("ticks", 2000));
            Generate(Arg("generate", 400));
        }

        /// <summary>Removes every animal but the first <paramref name="count"/> (lowest ids first).</summary>
        private static void Keep(int count)
        {
            List<Pawn> animals = Animals();
            for (int i = count; i < animals.Count; i++)
            {
                animals[i].Destroy();
            }
        }

        private static void Ticks(string name, int warm, int ticks)
        {
            // The same random numbers in every run: without and with the mod the herd then does the same things
            // until the mod itself changes something.
            Rand.Seed = Seed;
            TickManager ticker = Find.TickManager;
            List<Pawn> animals = Animals();
            int genes = 0;
            int hediffs = 0;
            foreach (Pawn animal in animals)
            {
                genes += animal.genes?.GenesListForReading.Count ?? 0;
                hediffs += animal.health.hediffSet.hediffs.Count;
            }
            string key = "ticks." + name;
            Record(key + ".animals", animals.Count);
            Record(key + ".genes_per_animal", animals.Count == 0 ? 0 : (double)genes / animals.Count);
            Record(key + ".hediffs_per_animal", animals.Count == 0 ? 0 : (double)hediffs / animals.Count);

            for (int i = 0; i < warm; i++)
            {
                ticker.DoSingleTick();
            }
            List<double> batches = new List<double>();
            long allocated = GC.GetTotalAllocatedBytes(false);
            int gen0 = GC.CollectionCount(0);
            long total = Stopwatch.GetTimestamp();
            for (int done = 0; done < ticks; done += BatchTicks)
            {
                long start = Stopwatch.GetTimestamp();
                for (int i = 0; i < BatchTicks; i++)
                {
                    ticker.DoSingleTick();
                }
                batches.Add((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency / BatchTicks);
            }
            total = Stopwatch.GetTimestamp() - total;
            allocated = GC.GetTotalAllocatedBytes(false) - allocated;
            batches.Sort();
            int measured = batches.Count * BatchTicks;
            Record(key + ".mean_ms", total * 1000.0 / Stopwatch.Frequency / measured);
            Record(key + ".median_ms", Percentile(batches, 0.5));
            Record(key + ".p10_ms", Percentile(batches, 0.1));
            Record(key + ".p90_ms", Percentile(batches, 0.9));
            Record(key + ".alloc_bytes_per_tick", (double)allocated / measured);
            Record(key + ".gen0_collections", GC.CollectionCount(0) - gen0);
            Record(key + ".animals_at_end", Animals().Count);
            // A fingerprint of where the herd ended up: equal in two runs means they simulated the same thing.
            long fingerprint = 0;
            foreach (Pawn animal in Animals())
            {
                fingerprint += animal.Position.x * 31 + animal.Position.z;
            }
            Record(key + ".position_fingerprint", fingerprint);
        }

        /// <summary>
        /// -axg_bench_profile=seconds: only ticks the whole herd for that long, for a sampling profiler to attach to
        /// (dotnet-trace collect -p pid). The log line "profile start" marks the moment.
        /// </summary>
        private static void Profile(int seconds)
        {
            Rand.Seed = Seed;
            TickManager ticker = Find.TickManager;
            for (int i = 0; i < 500; i++)
            {
                ticker.DoSingleTick();
            }
            Record("profile.animals", Animals().Count);
            Log.Message("[AXG bench] profile start");
            if (GenCommandLine.TryGetCommandLineArg("axg_bench_out", out string path))
            {
                File.WriteAllText(path + ".started", "started\n");
            }
            Stopwatch watch = Stopwatch.StartNew();
            int ticks = 0;
            while (watch.Elapsed.TotalSeconds < seconds)
            {
                for (int i = 0; i < BatchTicks; i++)
                {
                    ticker.DoSingleTick();
                }
                ticks += BatchTicks;
            }
            Record("profile.ticks", ticks);
            Record("profile.mean_ms", watch.Elapsed.TotalMilliseconds / ticks);
        }

        /// <summary>
        /// -axg_bench_count=ticks: counts how often the functions the mod patches are called while the whole herd
        /// ticks (needs Harmony in the mod list). Calls per tick times the extra nanoseconds per call from the
        /// normal run says where the mod's tick time goes.
        /// </summary>
        private static void Count(int ticks)
        {
            Rand.Seed = Seed;
            TickManager ticker = Find.TickManager;
            for (int i = 0; i < 500; i++)
            {
                ticker.DoSingleTick();
            }
            Record("count.animals", Animals().Count);
            Counters.Install();
            for (int i = 0; i < ticks; i++)
            {
                ticker.DoSingleTick();
            }
            foreach (KeyValuePair<string, long> pair in Counters.Totals().OrderByDescending(p => p.Value))
            {
                Record("calls_per_tick." + pair.Key, (double)pair.Value / ticks);
            }
        }

        private static double Percentile(List<double> sorted, double p)
        {
            return sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * p))];
        }

        private static void Generate(int count)
        {
            List<PawnKindDef> kinds = Kinds.Select(name => DefDatabase<PawnKindDef>.GetNamedSilentFail(name)).Where(k => k != null).ToList();
            // A few first, so one-time setup (caches, JIT) is not counted.
            for (int round = 0; round < 3; round++)
            {
                for (int i = 0; i < kinds.Count; i++)
                {
                    PawnGenerator.GeneratePawn(kinds[i], null).Destroy();
                }
            }
            List<Pawn> kept = new List<Pawn>(count);
            long memory = GC.GetTotalMemory(true);
            long allocated = GC.GetTotalAllocatedBytes(true);
            Stopwatch watch = Stopwatch.StartNew();
            for (int i = 0; i < count; i++)
            {
                Rand.PushState(Seed + i);
                try
                {
                    kept.Add(PawnGenerator.GeneratePawn(kinds[i % kinds.Count], null));
                }
                finally
                {
                    Rand.PopState();
                }
            }
            watch.Stop();
            Record("generate.us_per_animal", watch.Elapsed.TotalMilliseconds * 1000.0 / count);
            Record("generate.alloc_bytes_per_animal", (double)(GC.GetTotalAllocatedBytes(true) - allocated) / count);
            Record("generate.kept_bytes_per_animal", (double)(GC.GetTotalMemory(true) - memory) / count);
            GC.KeepAlive(kept);
        }

        // ---------------------------------------------------------------- single calls

        private static void Micro()
        {
            List<Pawn> animals = Animals();
            Pawn muffalo = animals.First(p => p.def.defName == "Muffalo" && p.Faction == Faction.OfPlayer);
            Pawn horse = animals.First(p => p.def.defName == "Horse");
            Pawn chicken = animals.First(p => p.def.defName == "Chicken");
            Pawn human = map.mapPawns.FreeColonistsSpawned.OrderBy(p => p.thingIDNumber).First();
            Thing steelA = Stack(ThingDefOf.Steel);
            Thing steelB = Stack(ThingDefOf.Steel);
            ThingDef wool = DefDatabase<ThingDef>.GetNamedSilentFail("WoolMuffalo");
            Thing woolA = wool == null ? null : Stack(wool);
            Thing woolB = wool == null ? null : Stack(wool);

            // The calls below that change the animal they run on (ticking its genes and health a million times) get
            // an extra muffalo that is removed again before the tick runs.
            Pawn scratch;
            Rand.PushState(Seed);
            try
            {
                scratch = PawnGenerator.GeneratePawn(muffalo.kindDef, Faction.OfPlayer);
            }
            finally
            {
                Rand.PopState();
            }
            GenSpawn.Spawn(scratch, human.Position, map);

            Record("subject.muffalo_genes", muffalo.genes?.GenesListForReading.Count ?? 0);
            Record("subject.horse_genes", horse.genes?.GenesListForReading.Count ?? 0);
            Record("subject.chicken_genes", chicken.genes?.GenesListForReading.Count ?? 0);
            Record("subject.human_genes", human.genes?.GenesListForReading.Count ?? 0);
            Record("subject.muffalo_hediffs", muffalo.health.hediffSet.hediffs.Count);

            StatWorker move = StatDefOf.MoveSpeed.Worker;
            StatWorker mass = StatDefOf.Mass.Worker;
            StatRequest muffaloRequest = StatRequest.For(muffalo);
            StatRequest chickenRequest = StatRequest.For(chicken);
            StatRequest humanRequest = StatRequest.For(human);
            StatRequest steelRequest = StatRequest.For(steelA);

            // StatWorker.GetValueUnfinalized: postfix for forced-trait stats, and vanilla now walks the animal's genes.
            Measure("stat_unfinalized.move_speed.muffalo", n => { for (int i = 0; i < n; i++) fsink += move.GetValueUnfinalized(muffaloRequest); });
            Measure("stat_unfinalized.move_speed.chicken", n => { for (int i = 0; i < n; i++) fsink += move.GetValueUnfinalized(chickenRequest); });
            Measure("stat_unfinalized.move_speed.human", n => { for (int i = 0; i < n; i++) fsink += move.GetValueUnfinalized(humanRequest); });
            Measure("stat_unfinalized.mass.item", n => { for (int i = 0; i < n; i++) fsink += mass.GetValueUnfinalized(steelRequest); });
            Measure("stat.move_speed.muffalo", n => { for (int i = 0; i < n; i++) fsink += muffalo.GetStatValue(StatDefOf.MoveSpeed); });
            Measure("stat.comfy_temp_min.muffalo", n => { for (int i = 0; i < n; i++) fsink += muffalo.GetStatValue(StatDefOf.ComfyTemperatureMin); });
            Measure("stat.move_speed.human", n => { for (int i = 0; i < n; i++) fsink += human.GetStatValue(StatDefOf.MoveSpeed); });

            // Need_Food: transpiled to skip the metabolism of natural genes.
            Measure("food_fall.muffalo", n => { for (int i = 0; i < n; i++) fsink += muffalo.needs.food.FoodFallPerTick; });
            Measure("food_fall.human", n => { for (int i = 0; i < n; i++) fsink += human.needs.food.FoodFallPerTick; });

            // Gene.Active: its age read is redirected. Called for every gene of every pawn, people included.
            Gene humanGene = human.genes?.GenesListForReading.FirstOrDefault();
            if (humanGene != null)
            {
                Measure("gene_active.human", n => { for (int i = 0; i < n; i++) isink += humanGene.Active ? 1 : 0; });
            }
            Gene animalGene = muffalo.genes?.GenesListForReading.FirstOrDefault();
            if (animalGene != null)
            {
                Measure("gene_active.muffalo", n => { for (int i = 0; i < n; i++) isink += animalGene.Active ? 1 : 0; });
            }

            // What every animal pays each tick for having genes and the hidden base-correction hediff.
            Measure("gene_tracker_tick.muffalo", n => { for (int i = 0; i < n; i++) scratch.genes?.GeneTrackerTick(); });
            Measure("gene_tracker_tick.human", n => { for (int i = 0; i < n; i++) human.genes?.GeneTrackerTick(); });
            Measure("health_tick.muffalo", n => { for (int i = 0; i < n; i++) scratch.health.HealthTick(); });

            Measure("bio_ticks_per_tick.muffalo", n => { for (int i = 0; i < n; i++) fsink += muffalo.ageTracker.BiologicalTicksPerTick; });
            Measure("bio_ticks_per_tick.human", n => { for (int i = 0; i < n; i++) fsink += human.ageTracker.BiologicalTicksPerTick; });
            Measure("roamer.muffalo", n => { for (int i = 0; i < n; i++) isink += muffalo.Roamer ? 1 : 0; });
            Measure("trainability.muffalo", n => { for (int i = 0; i < n; i++) isink += TrainableUtility.GetTrainability(muffalo) != null ? 1 : 0; });
            Measure("degradation_period.muffalo", n => { for (int i = 0; i < n; i++) isink += TrainableUtility.DegradationPeriodTicks(muffalo); });

            // Capacities: the hidden base-correction hediff and the genes both carry capacity modifiers.
            Measure("capacity_moving.muffalo", n => { for (int i = 0; i < n; i++) fsink += PawnCapacityUtility.CalculateCapacityLevel(muffalo.health.hediffSet, PawnCapacityDefOf.Moving); });
            Measure("capacity_moving.human", n => { for (int i = 0; i < n; i++) fsink += PawnCapacityUtility.CalculateCapacityLevel(human.health.hediffSet, PawnCapacityDefOf.Moving); });

            // Looks: prefix on TryGetAlternate, postfix on the body graphic and on every render node's scale.
            Measure("alternate_graphic.horse", n => { for (int i = 0; i < n; i++) isink += horse.TryGetAlternate(out _, out _) ? 1 : 0; });
            Measure("alternate_graphic.muffalo", n => { for (int i = 0; i < n; i++) isink += muffalo.TryGetAlternate(out _, out _) ? 1 : 0; });
            muffalo.Drawer.renderer.EnsureGraphicsInitialized();
            horse.Drawer.renderer.EnsureGraphicsInitialized();
            human.Drawer.renderer.EnsureGraphicsInitialized();
            Measure("render_prepare.muffalo", n => { for (int i = 0; i < n; i++) muffalo.Drawer.renderer.DynamicDrawPhaseAt(DrawPhase.ParallelPreDraw, muffalo.DrawPos); });
            Measure("render_prepare.horse", n => { for (int i = 0; i < n; i++) horse.Drawer.renderer.DynamicDrawPhaseAt(DrawPhase.ParallelPreDraw, horse.DrawPos); });
            Measure("render_prepare.human", n => { for (int i = 0; i < n; i++) human.Drawer.renderer.DynamicDrawPhaseAt(DrawPhase.ParallelPreDraw, human.DrawPos); });
            Measure("graphics_rebuild.muffalo", n => { for (int i = 0; i < n; i++) { muffalo.Drawer.renderer.SetAllGraphicsDirty(); muffalo.Drawer.renderer.EnsureGraphicsInitialized(); } });
            Measure("graphics_rebuild.horse", n => { for (int i = 0; i < n; i++) { horse.Drawer.renderer.SetAllGraphicsDirty(); horse.Drawer.renderer.EnsureGraphicsInitialized(); } });

            // Stacking: postfix on ThingComp.AllowStackWith for coloured wool.
            Measure("can_stack.steel", n => { for (int i = 0; i < n; i++) isink += steelA.CanStackWith(steelB) ? 1 : 0; });
            if (woolA != null)
            {
                Measure("can_stack.wool", n => { for (int i = 0; i < n; i++) isink += woolA.CanStackWith(woolB) ? 1 : 0; });
            }

            scratch.Destroy();
        }

        private static Thing Stack(ThingDef def)
        {
            Thing thing = ThingMaker.MakeThing(def);
            thing.stackCount = 10;
            return thing;
        }

        /// <summary>
        /// Nanoseconds per call: the loop size is grown until one run takes about 20 ms, the code is run for a while so
        /// the runtime compiles its optimized version, then the fastest of nine runs counts.
        /// </summary>
        private static void Measure(string name, Action<int> loop)
        {
            try
            {
                int n = 16;
                loop(n);
                while (n < 1 << 26)
                {
                    long start = Stopwatch.GetTimestamp();
                    loop(n);
                    if ((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency >= 20.0)
                    {
                        break;
                    }
                    n *= 4;
                }
                Stopwatch warm = Stopwatch.StartNew();
                while (warm.ElapsedMilliseconds < 300)
                {
                    loop(n);
                }
                double best = double.MaxValue;
                for (int run = 0; run < 9; run++)
                {
                    long start = Stopwatch.GetTimestamp();
                    loop(n);
                    best = Math.Min(best, (Stopwatch.GetTimestamp() - start) * 1e9 / Stopwatch.Frequency / n);
                }
                Record("call_ns." + name, best);
            }
            catch (Exception e)
            {
                Log.Warning("[AXG bench] " + name + " could not be measured: " + e);
            }
        }

        // ---------------------------------------------------------------- end

        private static void Finish()
        {
            Note("sink", (fsink + isink).ToString(CultureInfo.InvariantCulture));
            if (GenCommandLine.TryGetCommandLineArg("axg_bench_out", out string path))
            {
                File.WriteAllText(path, string.Join("\n", lines) + "\n");
            }
            Log.Message("[AXG bench] done");
            Root.Shutdown();
        }
    }
}
