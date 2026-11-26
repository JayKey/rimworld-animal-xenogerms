using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AnimalXenogerms
{
    public class AnimalXenogermsSettings : ModSettings
    {
        public bool showPawOnGenes = true;
        public bool repaintCoats = true;
        public bool naturalGenes = true;

        // Sprite growth for animals whose body size genes changed: sprite = (size ratio)^exponent.
        // 0.35 is what Big and Small and VEF already do; 1 makes the sprite grow as much as the body size.
        public float animalSizeVisualExponent = 0.7f;

        // Vanilla Psycasts Expanded: animals can't meditate, so a psylinked animal regains psyfocus on its own,
        // as a fraction of its meditation rate (MeditationFocusGain).
        public float psyfocusAwakeFactor = 0.15f;
        public float psyfocusAsleepFactor = 0.6f;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref showPawOnGenes, "showPawOnGenes", true);
            Scribe_Values.Look(ref repaintCoats, "repaintCoats", true);
            Scribe_Values.Look(ref naturalGenes, "naturalGenes", true);
            Scribe_Values.Look(ref animalSizeVisualExponent, "animalSizeVisualExponent", 0.7f);
            Scribe_Values.Look(ref psyfocusAwakeFactor, "psyfocusAwakeFactor", 0.15f);
            Scribe_Values.Look(ref psyfocusAsleepFactor, "psyfocusAsleepFactor", 0.6f);
        }
    }

    public class AnimalXenogermsMod : Mod
    {
        public static AnimalXenogermsSettings Settings;

        public AnimalXenogermsMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<AnimalXenogermsSettings>();
        }

        public override string SettingsCategory() => "Animal Xenogerms";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);
            listing.CheckboxLabeled("AXG_Setting_ShowPaw".Translate(), ref Settings.showPawOnGenes, "AXG_Setting_ShowPaw_Desc".Translate());
            listing.CheckboxLabeled("AXG_Setting_RepaintCoats".Translate(), ref Settings.repaintCoats, "AXG_Setting_RepaintCoats_Desc".Translate());
            listing.CheckboxLabeled("AXG_Setting_NaturalGenes".Translate(), ref Settings.naturalGenes, "AXG_Setting_NaturalGenes_Desc".Translate());
            listing.Label("AXG_Setting_SizeVisual".Translate(
                    (Patches.AnimalSizeVisuals.SpriteScale(1.15f, Settings.animalSizeVisualExponent) - 1f).ToStringPercent(),
                    (Patches.AnimalSizeVisuals.SpriteScale(1.5f, Settings.animalSizeVisualExponent) - 1f).ToStringPercent()),
                tooltip: "AXG_Setting_SizeVisual_Desc".Translate());
            Settings.animalSizeVisualExponent = listing.Slider(Settings.animalSizeVisualExponent, Patches.AnimalSizeVisuals.FrameworkExponent, 1f);
            if (ModsConfig.IsActive("VanillaExpanded.VPsycastsE"))
            {
                listing.GapLine();
                listing.Label("AXG_Setting_PsyfocusHeader".Translate(), tooltip: "AXG_Setting_PsyfocusHeader_Desc".Translate());
                listing.Label("AXG_Setting_PsyfocusAsleep".Translate(Settings.psyfocusAsleepFactor.ToStringPercent()));
                Settings.psyfocusAsleepFactor = listing.Slider(Settings.psyfocusAsleepFactor, 0f, 2f);
                listing.Label("AXG_Setting_PsyfocusAwake".Translate(Settings.psyfocusAwakeFactor.ToStringPercent()));
                Settings.psyfocusAwakeFactor = listing.Slider(Settings.psyfocusAwakeFactor, 0f, 1f);
            }
            listing.End();
        }
    }

    [StaticConstructorOnStartup]
    public static class AnimalXenogermsStartup
    {
        public static readonly Texture2D PawIcon = ContentFinder<Texture2D>.Get("UI/AnimalXenogerms/AnimalCompatible");

        /// <summary>Milliseconds this mod added to the game's loading (shown in the log and in the debug output).</summary>
        public static long StartupMs { get; private set; }

        static AnimalXenogermsStartup()
        {
            if (!ModsConfig.BiotechActive)
            {
                Log.Warning("[Animal Xenogerms] Biotech is not active; the mod does nothing.");
                return;
            }
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            Harmony harmony = new Harmony("jk.animalxenogerms");
            harmony.PatchAll(typeof(AnimalXenogermsStartup).Assembly);
            Patches.GeneAgeReaders.Apply(harmony);
            SelfTest.Init(harmony);
            Patches.PilotPatches.Apply(harmony);
            Patches.BigAndSmallPatches.Apply(harmony);
            Patches.EggGenePatches.Apply(harmony);
            Patches.AnimalDraft.Setup();
            Patches.WoolColor.Setup();
            int eggs = Patches.EggGenes.Setup();
            Log.Message($"[Animal Xenogerms] Gene inheritance: {eggs} fertilized egg types remember their parents' genes.");
            if (ModsConfig.IsActive("RedMattis.BetterGeneInheritance"))
            {
                Log.Warning("[Animal Xenogerms] Better Gene Inheritance is active. Both mods replace how people inherit genes; "
                    + "for people its rules may win. Animals use this mod's rules either way.");
            }
            int count = AddImplantRecipeToAnimals();
            Log.Message($"[Animal Xenogerms] Xenogerm implanting enabled for {count} animal races.");
            long setupMs = watch.ElapsedMilliseconds;
            // After every mod's startup code, so stats other mods change at startup are final.
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                watch.Restart();
                Log.Message("[Animal Xenogerms] Natural genes: " + NaturalGenes.Summary(GenCommandLine.CommandLineArgPassed("axgnaturalgenes")));
                // What the mod adds to the game's loading time; with many gene mods this is the number to watch.
                StartupMs = setupMs + watch.ElapsedMilliseconds;
                Log.Message($"[Animal Xenogerms] Startup took {StartupMs} ms "
                    + $"(patches and setup {setupMs} ms, natural genes of all species {watch.ElapsedMilliseconds} ms).");
            });
        }

        /// <summary>
        /// Vanilla gives the ImplantXenogerm surgery only to humans (Races_Humanlike.xml). Adding it in code
        /// also reaches modded animals that don't inherit AnimalThingBase.
        /// </summary>
        private static int AddImplantRecipeToAnimals()
        {
            RecipeDef recipe = RecipeDefOf.ImplantXenogerm;
            AccessTools.FieldRef<ThingDef, List<RecipeDef>> allRecipesCached =
                AccessTools.FieldRefAccess<ThingDef, List<RecipeDef>>("allRecipesCached");
            int count = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.race == null || !AnimalGenes.IsGeneticAnimalRace(def.race))
                {
                    continue;
                }
                def.recipes ??= new List<RecipeDef>();
                if (!def.recipes.Contains(recipe))
                {
                    def.recipes.Add(recipe);
                }
                allRecipesCached(def) = null;
                count++;
            }
            return count;
        }
    }

    public static class AnimalGenes
    {
        public static bool IsGeneticAnimalRace(RaceProperties race) => race.Animal && race.IsFlesh;

        /// <summary>Animals this mod gives a gene tracker to.</summary>
        public static bool IsGeneticAnimal(Pawn pawn) => pawn?.RaceProps != null && IsGeneticAnimalRace(pawn.RaceProps);

        public static bool IsAnimalWithGenes(Pawn pawn) => pawn?.genes != null && IsGeneticAnimal(pawn);
    }
}
