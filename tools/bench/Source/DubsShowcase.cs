using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AxgBench
{
    /// <summary>
    /// -axg_bench_dubs=folder: lets the loaded save run at speed 3 with Dubs Performance Analyzer open and shows its
    /// views one after another (tools/bench/dubs.sh drives it). For each view it waits until the Analyzer's averages
    /// have settled, pauses the Analyzer so the numbers hold still, writes them to folder/tag-N-key.tsv and asks for a
    /// screenshot by writing folder/tag-N-key.request; the script takes it and answers with folder/tag-N-key.done.
    ///
    ///   -axg_bench_dubs_tag=with|without     names the files of this run
    ///   -axg_bench_dubs_entries=key,key      Analyzer entries by their translation key (default below)
    ///   -axg_bench_dubs_seconds=45           how long each view runs before it is captured
    ///   -axg_bench_dubs_zoom=18              camera size over the herd
    ///
    /// Dubs Performance Analyzer is only reached through reflection, so this mod still loads without it.
    /// </summary>
    public static class DubsShowcase
    {
        private static readonly string folder;
        public static readonly bool Enabled = GenCommandLine.CommandLineArgPassed("axg_bench")
            && GenCommandLine.TryGetCommandLineArg("axg_bench_dubs", out folder);

        private static readonly string[] DefaultEntries =
        {
            "entry.update.harmonypatches", "entry.tick.pawn", "entry.tick.stats", "entry.tick.thingcomp"
        };

        private enum Step { Waiting, Setup, OpenEntry, Running, Settling, Capturing, Finished }

        private static Step step = Step.Waiting;
        private static int frames;
        private static int index;
        private static float stepStarted;
        private static string[] entries;
        private static string tag;
        private static int seconds;
        private static int ticksAtStart;
        private static Window window;
        private static string current;

        private static Type guiController;
        private static Type analyzer;
        private static Type panelLogs;
        private static Type tps;

        public static void Update()
        {
            try
            {
                Advance();
            }
            catch (Exception e)
            {
                Log.Error("[AXG dubs] failed: " + e);
                File.WriteAllText(Path.Combine(folder, (tag ?? "run") + ".failed"), e + "\n");
                step = Step.Finished;
                Root.Shutdown();
            }
        }

        private static void Advance()
        {
            float now = Time.realtimeSinceStartup;
            if (step > Step.Setup && step < Step.Finished)
            {
                Messages.Clear();
            }
            switch (step)
            {
                case Step.Waiting:
                    if (Current.ProgramState == ProgramState.Playing && Find.CurrentMap != null && ++frames >= 60)
                    {
                        step = Step.Setup;
                    }
                    break;

                case Step.Setup:
                    Setup();
                    step = Step.OpenEntry;
                    break;

                case Step.OpenEntry:
                    if (index >= entries.Length)
                    {
                        File.WriteAllText(Path.Combine(folder, tag + ".finished"), "finished\n");
                        Log.Message("[AXG dubs] finished");
                        step = Step.Finished;
                        Root.Shutdown();
                        return;
                    }
                    current = (index + 1) + "-" + entries[index].Replace("entry.", "").Replace('.', '_');
                    string name = entries[index].Translate();
                    Log.Message("[AXG dubs] showing " + name);
                    SetPaused(false);
                    AccessTools.Method(guiController, "SwapToEntry").Invoke(null, new object[] { name });
                    ticksAtStart = Find.TickManager.TicksGame;
                    stepStarted = now;
                    step = Step.Running;
                    break;

                case Step.Running:
                    if (Find.TickManager.Paused)
                    {
                        Log.Message("[AXG dubs] the game paused itself; resuming");
                        Find.TickManager.CurTimeSpeed = TimeSpeed.Superfast;
                    }
                    if (now - stepStarted >= seconds)
                    {
                        SetPaused(true);
                        stepStarted = now;
                        step = Step.Settling;
                    }
                    break;

                case Step.Settling:
                    // A few frames so the window shows the held numbers before the screenshot.
                    if (now - stepStarted >= 2f)
                    {
                        Dump(now);
                        File.WriteAllText(Path.Combine(folder, tag + "-" + current + ".request"), "shot\n");
                        stepStarted = now;
                        step = Step.Capturing;
                    }
                    break;

                case Step.Capturing:
                    string done = Path.Combine(folder, tag + "-" + current + ".done");
                    if (File.Exists(done) || now - stepStarted > 120f)
                    {
                        index++;
                        step = Step.OpenEntry;
                    }
                    break;
            }
        }

        private static void Setup()
        {
            guiController = AccessTools.TypeByName("Analyzer.Profiling.GUIController");
            analyzer = AccessTools.TypeByName("Analyzer.Profiling.Analyzer");
            panelLogs = AccessTools.TypeByName("Analyzer.Profiling.Panel_Logs");
            tps = AccessTools.TypeByName("Analyzer.GUIElement_TPS");
            Type windowType = AccessTools.TypeByName("Analyzer.Window_Analyzer");
            if (guiController == null || analyzer == null || windowType == null)
            {
                throw new InvalidOperationException("Dubs Performance Analyzer is not loaded");
            }
            tag = GenCommandLine.TryGetCommandLineArg("axg_bench_dubs_tag", out string t) ? t : "run";
            entries = GenCommandLine.TryGetCommandLineArg("axg_bench_dubs_entries", out string list)
                ? list.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray()
                : DefaultEntries;
            seconds = Arg("seconds", 45);

            Map map = Find.CurrentMap;
            foreach (Window open in Find.WindowStack.Windows.ToList())
            {
                if (!(open is ImmediateWindow))
                {
                    Find.WindowStack.TryRemove(open, false);
                }
            }
            // The camera over the densest part of the herd, shown on the left of the screen next to the Analyzer window.
            List<Pawn> animals = map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Animal).ToList();
            Vector3 center = map.Center.ToVector3Shifted();
            int best = -1;
            foreach (Pawn animal in animals)
            {
                int near = animals.Count(other => (other.Position - animal.Position).LengthHorizontalSquared <= 100);
                if (near > best)
                {
                    best = near;
                    center = animal.Position.ToVector3Shifted();
                }
            }
            float zoom = Arg("zoom", 18);
            Find.CameraDriver.SetRootPosAndSize(center + new Vector3(zoom * 1.2f, 0f, 0f), zoom);
            // Helpers for a clean, steady picture. They use the Analyzer's own Harmony id, because the Analyzer leaves
            // its own patches out of its "Harmony Patches" view: these belong to the test tool, not to any mod.
            //  - no hover effects or mouse readouts: the real mouse is somewhere else, and the game would show
            //    whatever its last known position points at;
            //  - no storyteller: raids and other events would pause the game or change the herd between views.
            Harmony harmony = new Harmony("Dubwise.DubsProfiler");
            harmony.Patch(AccessTools.Method(typeof(Mouse), nameof(Mouse.IsOver)), new HarmonyMethod(typeof(DubsShowcase), nameof(NoHover)));
            harmony.Patch(AccessTools.PropertyGetter(typeof(MouseoverReadout), "ShouldShow"), new HarmonyMethod(typeof(DubsShowcase), nameof(NoHover)));
            harmony.Patch(AccessTools.Method(typeof(Storyteller), nameof(Storyteller.StorytellerTick)), new HarmonyMethod(typeof(DubsShowcase), nameof(Skip)));
            Find.Selector.ClearSelection();
            Find.TickManager.CurTimeSpeed = TimeSpeed.Superfast;

            window = (Window)Activator.CreateInstance(windowType);
            Find.WindowStack.Add(window);
            float width = Mathf.Min(1300f, UI.screenWidth - 80f);
            float height = UI.screenHeight - 120f;
            window.windowRect = new Rect(UI.screenWidth - width - 20f, 20f, width, height);
            Log.Message("[AXG dubs] set up: " + animals.Count + " animals, " + LoadedModManager.RunningModsListForReading.Count + " mods");
        }

        private static bool Skip() => false;

        private static bool NoHover(ref bool __result)
        {
            __result = false;
            return false;
        }

        private static int Arg(string name, int fallback)
        {
            return GenCommandLine.TryGetCommandLineArg("axg_bench_dubs_" + name, out string text)
                && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;
        }

        private static void SetPaused(bool paused)
        {
            AccessTools.PropertySetter(analyzer, "CurrentlyPaused").Invoke(null, new object[] { paused });
        }

        private static string Num(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);

        private static void Dump(float now)
        {
            StringBuilder text = new StringBuilder();
            Map map = Find.CurrentMap;
            int ticks = Find.TickManager.TicksGame - ticksAtStart;
            float elapsed = now - stepStarted + seconds;
            text.Append("#entry\t").Append(entries[index].Translate()).Append('\n');
            text.Append("#mod_active\t").Append(ModsConfig.IsActive("jk.animalxenogerms") ? 1 : 0).Append('\n');
            text.Append("#mods\t").Append(LoadedModManager.RunningModsListForReading.Count).Append('\n');
            text.Append("#animals\t").Append(map.mapPawns.AllPawnsSpawned.Count(p => p.RaceProps.Animal)).Append('\n');
            text.Append("#ticks_run\t").Append(ticks).Append('\n');
            text.Append("#seconds_run\t").Append(Num(elapsed)).Append('\n');
            if (tps != null)
            {
                text.Append("#analyzer_tps\t").Append(AccessTools.PropertyGetter(tps, "TPS").Invoke(null, null)).Append('\n');
                text.Append("#analyzer_fps\t").Append(AccessTools.PropertyGetter(tps, "FPS").Invoke(null, null)).Append('\n');
            }
            text.Append("mod\tlabel\taverage_ms\tself_ms\tpercent\tmax_ms\ttotal_ms\tcalls\tentries\tseen_in\tmethod\n");

            object sync = AccessTools.PropertyGetter(analyzer, "LogicLock").Invoke(null, null);
            MethodInfo modOf = panelLogs == null ? null : AccessTools.Method(panelLogs, "ModOf");
            Monitor.Enter(sync);
            try
            {
                foreach (object log in (IEnumerable)AccessTools.PropertyGetter(analyzer, "Logs").Invoke(null, null))
                {
                    Traverse row = Traverse.Create(log);
                    MethodBase meth = row.Field("meth").GetValue<MethodBase>();
                    string mod = modOf != null ? (string)modOf.Invoke(null, new[] { log }) : "";
                    text.Append(mod).Append('\t')
                        .Append(row.Field("label").GetValue<string>()?.Replace('\t', ' ')).Append('\t')
                        .Append(Num(row.Field("average").GetValue<double>())).Append('\t')
                        .Append(Num(row.Field("self").GetValue<double>())).Append('\t')
                        .Append(Num(row.Field("percent").GetValue<float>())).Append('\t')
                        .Append(Num(row.Field("max").GetValue<float>())).Append('\t')
                        .Append(Num(row.Field("total").GetValue<float>())).Append('\t')
                        .Append(Num(row.Field("calls").GetValue<float>())).Append('\t')
                        .Append(row.Field("entries").GetValue<int>()).Append('\t')
                        .Append(row.Field("seenIn").GetValue<int>()).Append('\t')
                        .Append(meth == null ? "" : meth.DeclaringType?.FullName + "::" + meth.Name).Append('\n');
                }
            }
            finally
            {
                Monitor.Exit(sync);
            }
            File.WriteAllText(Path.Combine(folder, tag + "-" + current + ".tsv"), text.ToString());
        }
    }
}
