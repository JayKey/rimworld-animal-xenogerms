using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AnimalXenogerms
{
    /// <summary>
    /// End-to-end check of natural genes, the base correction and inheritance, driven from a live game. It only
    /// runs when the game is started with -axg_selftest (use it with -quicktest), writes its findings to the log
    /// with the prefix "[AXG selftest]" and then closes the game. Without that argument nothing here is patched in.
    /// </summary>
    internal static class SelfTest
    {
        private const string Tag = "[AXG selftest] ";

        private static readonly string[] Species =
        {
            "Muffalo", "Horse", "Chicken", "Warg", "Megaspider", "Thrumbo", "Cat", "Bear_Grizzly", "Rat", "Duck", "Dromedary", "Pig", "Iguana",
        };

        private static readonly string[] Stats =
        {
            "MoveSpeed", "ComfyTemperatureMin", "ComfyTemperatureMax", "ToxicResistance", "ToxicEnvironmentResistance",
            "CarryingCapacity", "ImmunityGainSpeed", "InjuryHealingFactor", "FilthRate", "VacuumResistance", "MeleeDamageFactor",
            "IncomingDamageFactor", "StaggerDurationFactor", "MaxNutrition",
        };

        private static int step;
        private static float stepRealTime = -1f;
        private static int failures;
        private static int checks;
        private static bool finished;
        private static Map map;
        private static IntVec3 root;

        public static void Init(Harmony harmony)
        {
            if (!GenCommandLine.CommandLineArgPassed("axg_selftest"))
            {
                return;
            }
            harmony.Patch(AccessTools.Method(typeof(Root_Play), nameof(Root_Play.Update)),
                postfix: new HarmonyMethod(typeof(SelfTest), nameof(Frame)));
            Log.Message(Tag + "armed");
        }

        private static void Frame()
        {
            if (finished)
            {
                return;
            }
            try
            {
                Run();
            }
            catch (Exception e)
            {
                Log.Error(Tag + "EXCEPTION in step " + step + ": " + e);
                failures++;
                Finish();
            }
        }

        private static void Run()
        {
            if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null)
            {
                return;
            }
            foreach (Window window in Find.WindowStack.Windows.ToList())
            {
                if (window.forcePause)
                {
                    window.Close(false);
                }
            }
            if (stepRealTime < 0f)
            {
                stepRealTime = RealTime.LastRealTime;
            }
            float waited = RealTime.LastRealTime - stepRealTime;
            switch (step)
            {
                case 0:
                    if (waited > 2f)
                    {
                        map = Find.CurrentMap;
                        root = map.Center;
                        scene = new[] { "coats", "recolor", "genes" }.FirstOrDefault(name => GenCommandLine.CommandLineArgPassed("axg_scene_" + name));
                        if (scene != null)
                        {
                            // Screenshot mode: no checks, just one clean scene (-axg_scene_coats, _recolor, _genes).
                            step = 4;
                            stepRealTime = RealTime.LastRealTime;
                            return;
                        }
                        Log.Message(Tag + "natural genes: " + NaturalGenes.Summary(false));
                        if (GenCommandLine.CommandLineArgPassed("axg_dumpgenes"))
                        {
                            foreach (GeneDef gene in DefDatabase<GeneDef>.AllDefsListForReading)
                            {
                                Log.Message(Tag + "GENE|" + gene.defName + "|" + (gene.modContentPack?.PackageId ?? "?") + "|" + AnimalGeneCompat.Incompatibility(gene)
                                    + "|" + (NaturalBaseline.CanBalance(gene) ? "balance" : "NOBALANCE") + "|arc" + gene.biostatArc);
                            }
                            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
                            {
                                if (def.race != null && def.category == ThingCategory.Pawn && AnimalGenes.IsGeneticAnimalRace(def.race) && def.race.FleshType != null && def.race.FleshType.defName.Contains("Insect"))
                                {
                                    Log.Message(Tag + "INSECT|" + def.defName + "|" + string.Join(", ", NaturalGenes.For(def).Select(g => g.defName)));
                                }
                            }
                        }
                        DumpColors();
                        Next();
                    }
                    break;
                case 1:
                    foreach (string name in Species)
                    {
                        PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(name);
                        if (kind != null)
                        {
                            CheckSpecies(kind);
                        }
                    }
                    Next();
                    break;
                case 2:
                    CheckBirths();
                    Next();
                    break;
                case 3:
                    CheckCoats();
                    CheckImplantable();
                    CheckLitters();
                    CheckMind();
                    Next();
                    break;
                case 4:
                    if (scene != null)
                    {
                        Scene();
                    }
                    else
                    {
                        Showcase();
                    }
                    Next();
                    break;
                case 5:
                    Find.CameraDriver.SetRootPosAndSize(showcaseCenter, showcaseSize);
                    if (inspected != null && waited > 1.5f)
                    {
                        Find.Selector.ClearSelection();
                        Find.Selector.Select(inspected, playSound: false, forceDesignatorDeselect: false);
                        InspectPaneUtility.OpenTab(typeof(ITab_Genes));
                        inspected = null;
                    }
                    if (waited > 25f)
                    {
                        Next();
                    }
                    break;
                default:
                    Finish();
                    break;
            }
        }

        private static Vector3 showcaseCenter;
        private static float showcaseSize = 13f;
        private static string scene;
        private static Pawn inspected;

        /// <summary>A cleared, sunlit patch of soil with nothing and nobody on it.</summary>
        private static void ClearStage(CellRect rect)
        {
            foreach (IntVec3 cell in rect.ClipInsideMap(map))
            {
                foreach (Thing thing in cell.GetThingList(map).ToList())
                {
                    if (thing is Pawn pawn)
                    {
                        pawn.DeSpawn();
                    }
                    else if (thing.def.destroyable)
                    {
                        thing.Destroy();
                    }
                }
                map.roofGrid.SetRoof(cell, null);
                map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                map.fogGrid.Unfog(cell);
            }
            int hour = GenLocalDate.HourOfDay(map);
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + ((12 - hour + 24) % 24) * 2500);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        }

        private static Pawn Place(string kind, IntVec3 cell, string gene = null, bool xenogene = false)
        {
            PawnKindDef kindDef = PawnKindDef.Named(kind);
            PawnGenerationRequest request = new PawnGenerationRequest(kindDef, Faction.OfPlayer, forceGenerateNewPawn: true,
                fixedBiologicalAge: kindDef.RaceProps.lifeExpectancy * 0.4f, fixedGender: Gender.Female);
            Pawn pawn = PawnGenerator.GeneratePawn(request);
            GenSpawn.Spawn(pawn, cell, map, Rot4.East);
            if (gene != null)
            {
                ForceCoat(pawn, Gene(gene), xenogene);
            }
            return pawn;
        }

        private static void HideInterface()
        {
            Traverse mode = Traverse.Create(Find.UIRoot).Field("screenshotMode");
            if (mode.FieldExists())
            {
                mode.Field("active").SetValue(true);
            }
        }

        /// <summary>One clean scene for a screenshot, without the checks: only the animals, in daylight.</summary>
        private static void Scene()
        {
            IntVec3 origin = root + new IntVec3(-9, 0, -4);
            ClearStage(CellRect.FromLimits(origin.x - 12, origin.z - 10, origin.x + 32, origin.z + 22));
            if (scene == "coats")
            {
                string[] muffalo = { "AXG_Hair_StormBlue", "AXG_Hair_SlateBlue", "AXG_Hair_MistBlue" };
                string[] horses = { "Hair_Gray", "Hair_ReddishBrown", "AXG_Hair_Dun", "AXG_Hair_SteelGray", "Hair_DarkBlack", "AXG_Hair_Tawny", "Hair_DarkReddish" };
                string[] guineaPigs = { "Hair_Gray", "AXG_Hair_Cream", "AXG_Hair_SteelGray", "AXG_Hair_Dun", "Hair_DarkBrown", "Hair_DarkBlack" };
                for (int i = 0; i < muffalo.Length; i++)
                {
                    Place("Muffalo", origin + new IntVec3(6 + i * 3, 0, 6), muffalo[i]);
                }
                for (int i = 0; i < horses.Length; i++)
                {
                    Place("Horse", origin + new IntVec3(i * 3, 0, 3), horses[i]);
                }
                for (int i = 0; i < guineaPigs.Length; i++)
                {
                    Place("GuineaPig", origin + new IntVec3(2 + i * 3, 0, 0) , guineaPigs[i]);
                }
                showcaseCenter = (origin + new IntVec3(9, 0, 3)).ToVector3Shifted();
                showcaseSize = 7.5f;
                HideInterface();
            }
            else if (scene == "recolor")
            {
                string[] colors = { null, "Hair_DarkBrown", "Hair_SnowWhite", "Hair_Blonde", "Hair_Pink", "Hair_LightTeal", "Hair_InkBlack" };
                for (int i = 0; i < colors.Length; i++)
                {
                    Place("Muffalo", origin + new IntVec3(i * 3, 0, 9), colors[i], xenogene: true);
                }
                string[] species = { "Bear_Grizzly", "Panther", "Cow", "Deer", "Pig", "Cat", "LabradorRetriever" };
                string[] rows = { null, "Hair_SnowWhite", "Hair_Blonde" };
                for (int row = 0; row < rows.Length; row++)
                {
                    for (int i = 0; i < species.Length; i++)
                    {
                        Place(species[i], origin + new IntVec3(i * 3, 0, 6 - row * 3), rows[row], xenogene: true);
                    }
                }
                showcaseCenter = (origin + new IntVec3(9, 0, 4)).ToVector3Shifted() + new Vector3(0f, 0f, 0.5f);
                showcaseSize = 8.5f;
                HideInterface();
            }
            else
            {
                Pawn pawn = Place("Muffalo", origin + new IntVec3(9, 0, 3), "AXG_Hair_StormBlue");
                foreach (string gene in new[] { "FireSpew", "Aggression_DeadCalm", "Learning_Fast", "Robust", "MoveSpeed_Quick", "Hair_Pink", "Skin_Blue" })
                {
                    GeneDef def = DefDatabase<GeneDef>.GetNamedSilentFail(gene);
                    if (def != null && AnimalGeneCompat.IsCompatible(def))
                    {
                        pawn.genes.AddGene(def, xenogene: true);
                    }
                }
                pawn.Drawer.renderer.SetAllGraphicsDirty();
                Place("Muffalo", origin + new IntVec3(13, 0, 4), "AXG_Hair_SlateBlue");
                Place("Muffalo", origin + new IntVec3(12, 0, 1), "AXG_Hair_MistBlue");
                inspected = pawn;
                Prefs.AdaptiveTrainingEnabled = false;   // no learning helper in the picture
                showcaseCenter = (origin + new IntVec3(4, 0, 1)).ToVector3Shifted() + new Vector3(0.3f, 0f, 0.4f);
                showcaseSize = 6f;
            }
            Log.Message(Tag + "showcase ready");
        }

        private static GeneDef Gene(string name) => DefDatabase<GeneDef>.GetNamed(name);

        private static void ForceCoat(Pawn pawn, GeneDef gene, bool xenogene = false)
        {
            foreach (Gene g in pawn.genes.GenesListForReading.ToList())
            {
                if (g.def.hairColorOverride.HasValue)
                {
                    pawn.genes.RemoveGene(g);
                }
            }
            pawn.genes.AddGene(gene, xenogene);
            pawn.Drawer.renderer.SetAllGraphicsDirty();
        }

        private static string Tally(IEnumerable<Pawn> pawns)
        {
            return string.Join(", ", pawns.GroupBy(p => Coats.ActiveColorGene(p)?.defName ?? "none").OrderBy(g => g.Key).Select(g => g.Key + " x" + g.Count()));
        }

        private static List<Pawn> Births(Pawn mother, Pawn father, int litters)
        {
            // The real path: mating (half of the time it takes), a pregnancy that knows the father, birth.
            HashSet<Pawn> before = new HashSet<Pawn>(map.mapPawns.AllPawnsSpawned);
            for (int i = 0; i < litters; i++)
            {
                Hediff_Pregnant pregnancy = null;
                for (int attempt = 0; attempt < 40 && pregnancy == null; attempt++)
                {
                    PawnUtility.Mated(father, mother);
                    pregnancy = mother.health.hediffSet.GetFirstHediff<Hediff_Pregnant>();
                }
                if (pregnancy == null)
                {
                    break;
                }
                Hediff_Pregnant.DoBirthSpawn(mother, pregnancy.Father);
                mother.health.RemoveHediff(pregnancy);
            }
            return map.mapPawns.AllPawnsSpawned.Where(p => !before.Contains(p) && p.def == mother.def).ToList();
        }

        private static void CheckCoats()
        {
            PawnKindDef horseKind = PawnKindDef.Named("Horse");
            CoatPaletteDef horsePalette = Coats.PaletteFor(horseKind.race);
            Check(horsePalette != null && horsePalette.coats.Count == 7, "horse palette: 7 coats");
            List<Pawn> horses = Enumerable.Range(0, 14).Select(_ => Spawn(horseKind)).ToList();
            Check(horses.All(h => Coats.EntryFor(h) != null), "every new horse has a coat of the palette");
            Check(horses.All(h => { CoatEntry e = Coats.EntryFor(h); return e != null && Coats.VanillaLook(h) == (e.original ? -1 : e.variant); }),
                "a horse's gene is the one of the look vanilla shows for it");
            Check(horses.All(h => h.GetGraphicIndex() == Coats.VanillaLook(h)), "so new horses look as vanilla draws them");
            Check(horses.All(h => !Patches.CoatColor.For(h).HasValue), "horses in palette coats are not repainted");
            Log.Message(Tag + "14 new horses: " + Tally(horses));
            Pawn horse = horses[0];
            foreach (CoatEntry coat in horsePalette.coats)
            {
                ForceCoat(horse, coat.gene);
                Check(horse.GetGraphicIndex() == (coat.original ? -1 : coat.variant), "horse with " + coat.gene.defName + " shows look " + (coat.original ? "base" : coat.variant.ToString()));
            }
            ForceCoat(horse, Gene("Hair_LightGreen"), xenogene: true);
            Check(horse.GetGraphicIndex() == -1 && Patches.CoatColor.For(horse).HasValue, "horse with a foreign color: base texture, repainted");

            Pawn mare = Spawn(horseKind, Gender.Female);
            Pawn stallion = Spawn(horseKind, Gender.Male);
            ForceCoat(mare, Gene("Hair_DarkBlack"));
            ForceCoat(stallion, Gene("Hair_ReddishBrown"));
            List<Pawn> foals = Births(mare, stallion, 12);
            Check(foals.Count > 0 && foals.All(f => { GeneDef g = Coats.ActiveColorGene(f); return g == Gene("Hair_DarkBlack") || g == Gene("Hair_ReddishBrown"); }),
                "foals of a black mare and a chestnut stallion are black or chestnut");
            Check(foals.All(f => f.genes.GenesListForReading.Count(g => g.Active && g.def.hairColorOverride.HasValue) == 1), "each foal has exactly one active coat gene");
            Log.Message(Tag + foals.Count + " foals: " + Tally(foals) + "; carrying two coat genes: " + foals.Count(f => f.genes.GenesListForReading.Count(g => g.def.hairColorOverride.HasValue) > 1));
            Check(foals.Select(f => Coats.ActiveColorGene(f)).Distinct().Count() == 2, "both parents' coats show up among the foals");
            Check(foals.All(f => f.GetGraphicIndex() == (Coats.ActiveColorGene(f) == Gene("Hair_DarkBlack") ? 3 : 0)), "each foal shows the look of its active gene");

            PawnKindDef muffaloKind = PawnKindDef.Named("Muffalo");
            List<Pawn> muffalo = Enumerable.Range(0, 24).Select(_ => Spawn(muffaloKind)).ToList();
            Check(muffalo.All(m => Coats.EntryFor(m) != null), "every new muffalo has a coat of the palette");
            Log.Message(Tag + "24 new muffalo: " + Tally(muffalo));
            Pawn m1 = muffalo[0];
            ForceCoat(m1, Gene("AXG_Hair_SlateBlue"));
            Check(!Patches.CoatColor.For(m1).HasValue, "muffalo in its own slate blue: vanilla texture");
            ForceCoat(m1, Gene("AXG_Hair_StormBlue"));
            Check(Patches.CoatColor.For(m1).HasValue, "muffalo in storm blue: repainted");
            Check(!Patches.WoolColor.For(m1).HasValue, "a natural shade leaves the wool plain");
            ForceCoat(m1, Gene("Hair_DarkBrown"), xenogene: true);
            Check(Patches.CoatColor.For(m1).HasValue && Patches.WoolColor.For(m1).HasValue, "a foreign color repaints and colors the wool");

            // An animal from an older save: no coat gene yet, gets the original when it spawns.
            Pawn old = muffalo[1];
            foreach (Gene g in old.genes.GenesListForReading.ToList())
            {
                if (g.def.hairColorOverride.HasValue)
                {
                    old.genes.RemoveGene(g);
                }
            }
            NaturalGenes.Ensure(old);
            Check(Coats.ActiveColorGene(old) == Gene("AXG_Hair_SlateBlue"), "muffalo from an older save gets the original coat");

            Pawn cow = Spawn(muffaloKind, Gender.Female);
            Pawn bull = Spawn(muffaloKind, Gender.Male);
            ForceCoat(cow, Gene("AXG_Hair_MistBlue"));
            ForceCoat(bull, Gene("AXG_Hair_StormBlue"));
            List<Pawn> calves = Births(cow, bull, 16);
            Check(calves.All(c => { GeneDef g = Coats.ActiveColorGene(c); return g == Gene("AXG_Hair_MistBlue") || g == Gene("AXG_Hair_StormBlue"); }),
                "calves of a mist cow and a storm bull are mist or storm");
            Log.Message(Tag + calves.Count + " calves: " + Tally(calves));
            Check(calves.Select(c => Coats.ActiveColorGene(c)).Distinct().Count() == 2, "both parents' shades show up among the calves");
            ForceCoat(bull, Gene("AXG_Hair_MistBlue"));
            List<Pawn> same = Births(cow, bull, 6);
            Check(same.All(c => Coats.ActiveColorGene(c) == Gene("AXG_Hair_MistBlue")), "two mist parents: every calf is mist");

            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Animal && p.Faction == Faction.OfPlayer).ToList())
            {
                p.Destroy();
            }
        }

        /// <summary>What animals carry by nature can be implanted in any animal, and does no harm there.</summary>
        private static void CheckImplantable()
        {
            List<string> refused = new List<string>();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.race != null && def.category == ThingCategory.Pawn && AnimalGenes.IsGeneticAnimalRace(def.race))
                {
                    refused.AddRange(NaturalGenes.For(def).Where(g => !AnimalGeneCompat.IsCompatible(g)).Select(g => g.defName));
                }
            }
            Check(refused.Count == 0, "every natural gene is animal-compatible" + (refused.Count == 0 ? "" : " (not: " + string.Join(", ", refused.Distinct()) + ")"));

            PawnKindDef muffaloKind = PawnKindDef.Named("Muffalo");
            Pawn cow = Spawn(muffaloKind, Gender.Female);
            Pawn bull = Spawn(muffaloKind, Gender.Male);
            cow.genes.AddGene(Gene("DarkVision"), xenogene: true);
            Check(cow.genes.HasXenogene(Gene("DarkVision")), "a muffalo takes Dark vision from a xenogerm");

            // Egg laying genes of other mods on a mammal: she lays eggs of her own species instead of giving birth.
            foreach (string name in new[] { "VRESaurids_Oviparous", "AG_EggLaying" })
            {
                GeneDef eggGene = DefDatabase<GeneDef>.GetNamedSilentFail(name);
                if (eggGene == null)
                {
                    continue;
                }
                Pawn mother = Spawn(muffaloKind, Gender.Female);
                mother.genes.AddGene(eggGene, xenogene: true);
                Check(mother.genes.HasXenogene(eggGene) && AnimalEggs.HasEggGene(mother), "a muffalo takes " + name + " from a xenogerm");
                Hediff_Pregnant pregnancy = null;
                for (int attempt = 0; attempt < 40 && pregnancy == null; attempt++)
                {
                    PawnUtility.Mated(bull, mother);
                    pregnancy = mother.health.hediffSet.GetFirstHediff<Hediff_Pregnant>();
                }
                if (pregnancy == null)
                {
                    Check(false, name + ": the muffalo got pregnant");
                    continue;
                }
                HashSet<Thing> before = new HashSet<Thing>(map.listerThings.AllThings);
                pregnancy.TickInterval(200);
                Check(mother.health.hediffSet.hediffs.Contains(pregnancy) && !map.listerThings.AllThings.Any(t => !before.Contains(t) && t.def.defName.ToLowerInvariant().Contains("egg")),
                    name + ": early in the pregnancy she carries, no egg yet");
                pregnancy.Severity = AnimalEggs.LayAtPregnancyProgress + 0.05f;
                pregnancy.TickInterval(200);
                List<Thing> eggs = map.listerThings.AllThings.Where(t => !before.Contains(t) && t.def.defName.ToLowerInvariant().Contains("egg")).ToList();
                Check(!mother.health.hediffSet.hediffs.Contains(pregnancy), name + ": laying ends the pregnancy");
                Check(eggs.Count == 1 && eggs[0].def == AnimalEggs.EggDef, name + ": she lays an animal egg and nothing else"
                    + " (" + string.Join(", ", eggs.Select(t => t.def.defName + " x" + t.stackCount)) + ")");
                if (eggs.Count == 0 || eggs[0].def != AnimalEggs.EggDef)
                {
                    continue;
                }
                Thing egg = eggs[0];
                CompHatcher hatcher = egg.TryGetComp<CompHatcher>();
                Check(hatcher.Props.hatcherPawn == muffaloKind && egg.Label.ToLowerInvariant().Contains("muffalo"), name + ": it is a muffalo egg (\"" + egg.Label + "\", " + hatcher.Props.hatcherDaystoHatch.ToString("0.#") + " days)");
                Check(hatcher.hatcheeParent == mother && hatcher.otherParent == bull, name + ": the egg knows both parents");
                // A litter of three, whatever she happened to lay: stacks split and every egg hatches.
                egg.stackCount = 3;
                if (egg.stackCount > 1)
                {
                    // Spawned on its own cell, well away: placed nearby it would simply rejoin the stack.
                    Thing piece = egg.SplitOff(1);
                    GenSpawn.Spawn(piece, CellFinder.RandomClosewalkCellNear(mother.Position + new IntVec3(12, 0, 0), map, 3), map);
                    Check(piece.stackCount == 1 && egg.stackCount == 2 && piece.TryGetComp<CompHatcher>().Props.hatcherPawn == muffaloKind,
                        name + ": an egg split off the stack is still a muffalo egg");
                    HashSet<Pawn> beforePiece = new HashSet<Pawn>(map.mapPawns.AllPawnsSpawned);
                    piece.TryGetComp<CompHatcher>().Hatch();
                    Check(map.mapPawns.AllPawnsSpawned.Count(p => !beforePiece.Contains(p) && p.def == mother.def) == 1, name + ": the single egg hatches one calf");
                }
                int expected = egg.stackCount;
                HashSet<Pawn> pawnsBefore = new HashSet<Pawn>(map.mapPawns.AllPawnsSpawned);
                hatcher.Hatch();
                List<Pawn> calves = map.mapPawns.AllPawnsSpawned.Where(p => !pawnsBefore.Contains(p)).ToList();
                Check(calves.Count == expected && calves.All(c => c.def == mother.def), name + ": " + calves.Count + " muffalo calf(s) hatch");
                Check(calves.All(c => c.relations.DirectRelationExists(PawnRelationDefOf.Parent, mother)), name + ": the calves are her children");
                Check(calves.All(c => { GeneDef coat = Coats.ActiveColorGene(c); return coat != null && (coat == Coats.ActiveColorGene(mother) || coat == Coats.ActiveColorGene(bull)); }),
                    name + ": the calves have a parent's coat");
            }
        }

        /// <summary>Big and Small's litter genes multiply an animal's litter, mammal eggs and fertilized clutches.</summary>
        private static void CheckLitters()
        {
            GeneDef litter = DefDatabase<GeneDef>.GetNamedSilentFail("BS_BirthLitter");
            if (litter == null)
            {
                return;
            }
            List<int> counts = LitterGenes.CountsOf(litter);
            Check(counts != null && AnimalGeneCompat.IsCompatible(litter), "litter offspring is animal-compatible (multiplier x" + (counts == null ? "?" : counts.Average().ToString("0.0")) + " on average)");
            PawnKindDef muffaloKind = PawnKindDef.Named("Muffalo");
            Pawn bull = Spawn(muffaloKind, Gender.Male);
            Pawn plain = Spawn(muffaloKind, Gender.Female);
            Pawn prolific = Spawn(muffaloKind, Gender.Female);
            prolific.genes.AddGene(litter, xenogene: true);
            Check(prolific.genes.HasXenogene(litter), "a muffalo takes litter offspring from a xenogerm");
            int plainYoung = Births(plain, bull, 8).Count;
            int prolificYoung = Births(prolific, bull, 8).Count;
            Check(plainYoung == 8, "8 births without the gene: " + plainYoung + " calves");
            Check(prolificYoung >= 16 && prolificYoung <= 64, "8 births with litter offspring: " + prolificYoung + " calves");

            PawnKindDef chicken = PawnKindDef.Named("Chicken");
            Pawn rooster = Spawn(chicken, Gender.Male);
            Pawn hen = Spawn(chicken, Gender.Female);
            hen.genes.AddGene(litter, xenogene: true);
            CompEggLayer layer = hen.TryGetComp<CompEggLayer>();
            Thing unfertilized = layer.ProduceEgg();
            Check(unfertilized != null && unfertilized.stackCount == 1, "an unfertilized egg stays one egg");
            int fertilized = 0;
            for (int i = 0; i < 8; i++)
            {
                layer.Fertilize(rooster);
                fertilized += layer.ProduceEgg()?.stackCount ?? 0;
            }
            Check(fertilized >= 16, "8 fertilized clutches with litter offspring: " + fertilized + " eggs");

            GeneDef oviparous = DefDatabase<GeneDef>.GetNamedSilentFail("VRESaurids_Oviparous") ?? DefDatabase<GeneDef>.GetNamedSilentFail("AG_EggLaying");
            if (oviparous != null && AnimalEggs.EggDef != null)
            {
                prolific.genes.AddGene(oviparous, xenogene: true);
                int eggs = 0;
                for (int i = 0; i < 8; i++)
                {
                    Hediff_Pregnant pregnancy = null;
                    for (int attempt = 0; attempt < 40 && pregnancy == null; attempt++)
                    {
                        PawnUtility.Mated(bull, prolific);
                        pregnancy = prolific.health.hediffSet.GetFirstHediff<Hediff_Pregnant>();
                    }
                    if (pregnancy == null)
                    {
                        break;
                    }
                    HashSet<Thing> before = new HashSet<Thing>(map.listerThings.ThingsOfDef(AnimalEggs.EggDef));
                    int stacked = map.listerThings.ThingsOfDef(AnimalEggs.EggDef).Sum(t => t.stackCount);
                    pregnancy.Severity = AnimalEggs.LayAtPregnancyProgress + 0.05f;
                    pregnancy.TickInterval(200);
                    eggs += map.listerThings.ThingsOfDef(AnimalEggs.EggDef).Sum(t => t.stackCount) - stacked;
                }
                Check(eggs >= 16 && eggs <= 64, "8 layings with egg laying and litter offspring: " + eggs + " muffalo eggs");
            }
        }

        private static Pawn Fresh(string kind, params string[] genes)
        {
            Pawn pawn = Spawn(PawnKindDef.Named(kind), Gender.Female);
            foreach (string name in genes)
            {
                pawn.genes.AddGene(Gene(name), xenogene: true);
            }
            return pawn;
        }

        private static bool Loaded(params string[] genes) => genes.All(g => DefDatabase<GeneDef>.GetNamedSilentFail(g) != null);

        /// <summary>Genes about the mind: training, taming, forgetting, trainability, pens, revenge.</summary>
        private static void CheckMind()
        {
            List<string> refused = DefDatabase<AnimalMindGeneDef>.AllDefsListForReading.Where(d => d.gene == null || !AnimalGeneCompat.IsCompatible(d.gene))
                .Select(d => d.gene == null ? d.defName + " (no gene)" : d.gene.defName + " (" + AnimalGeneCompat.Incompatibility(d.gene) + ")").ToList();
            Check(refused.Count == 0, DefDatabase<AnimalMindGeneDef>.DefCount + " mind genes are animal-compatible" + (refused.Count == 0 ? "" : ", not: " + string.Join(", ", refused)));
            Check(Toils_InterpersonalApplied(), "training chance and taming chance hooks are in place");

            // Training chance, through the same function the training toil now calls.
            Pawn quick = Fresh("Horse", "Learning_Fast");
            Pawn slow = Fresh("Horse", "Learning_Slow");
            Check(Mathf.Approximately(Patches.Toils_Interpersonal_TryTrain.Chance(0.4f, quick), 0.6f)
                && Mathf.Approximately(Patches.Toils_Interpersonal_TryTrain.Chance(0.4f, slow), 0.2f), "training chance 40%: quick study 60%, slow study 20%");

            // Forgetting.
            Pawn plainHorse = Fresh("Horse");
            int basePeriod = TrainableUtility.DegradationPeriodTicks(plainHorse);
            int quickPeriod = TrainableUtility.DegradationPeriodTicks(quick);
            int slowPeriod = TrainableUtility.DegradationPeriodTicks(slow);
            Check(Mathf.Abs(quickPeriod / (float)basePeriod - 1.5f) < 0.05f && Mathf.Abs(slowPeriod / (float)basePeriod - 0.5f) < 0.05f,
                "forgetting: every " + (basePeriod / 60000f).ToString("0.#") + " days, quick study " + (quickPeriod / 60000f).ToString("0.#") + ", slow study " + (slowPeriod / 60000f).ToString("0.#"));

            // Trainability.
            Pawn muffalo = Fresh("Muffalo");
            TrainabilityDef baseLevel = TrainableUtility.GetTrainability(muffalo);
            Check(TrainableUtility.GetTrainability(Fresh("Muffalo", "Learning_Fast")) == baseLevel, "quick study keeps the trainability level (" + baseLevel.defName + ")");
            if (Loaded("VRE_HighGreyMatter", "VRE_LowGreyMatter"))
            {
                Pawn smart = Fresh("Muffalo", "VRE_HighGreyMatter");
                Check(TrainableUtility.GetTrainability(smart).intelligenceOrder > baseLevel.intelligenceOrder
                    && smart.training.CanAssignToTrain(TrainableDefOf.Obedience).Accepted && !muffalo.training.CanAssignToTrain(TrainableDefOf.Obedience).Accepted,
                    "a muffalo with high grey matter: " + TrainableUtility.GetTrainability(smart).defName + ", can learn obedience");
                Pawn dog = Fresh("Husky");
                Pawn dumbDog = Fresh("Husky", "VRE_LowGreyMatter");
                Check(TrainableUtility.GetTrainability(dumbDog).intelligenceOrder < TrainableUtility.GetTrainability(dog).intelligenceOrder
                    && dog.training.CanAssignToTrain(DefDatabase<TrainableDef>.GetNamed("Rescue")).Accepted && !dumbDog.training.CanAssignToTrain(DefDatabase<TrainableDef>.GetNamed("Rescue")).Accepted,
                    "a husky with low grey matter: " + TrainableUtility.GetTrainability(dumbDog).defName + ", can't learn rescue");
            }

            // Learns nothing new, forgets nothing.
            string frozen = new[] { "VRE_SolidGreyMatter", "BS_Learning_None", "VRE_NoStudy" }.FirstOrDefault(g => Loaded(g));
            if (frozen != null)
            {
                Pawn horse = Fresh("Husky");
                horse.training.Train(TrainableDefOf.Obedience, null, complete: true);
                horse.genes.AddGene(Gene(frozen), xenogene: true);
                Check(horse.training.HasLearned(TrainableDefOf.Obedience) && horse.training.CanAssignToTrain(TrainableDefOf.Obedience).Accepted,
                    frozen + ": what the husky knew stays");
                Check(!horse.training.CanBeTrained(TrainableDefOf.Release) && !horse.training.CanAssignToTrain(TrainableDefOf.Release).Accepted,
                    frozen + ": it can't be trained further (\"" + horse.training.CanAssignToTrain(TrainableDefOf.Release).Reason + "\")");
                Check(TrainableUtility.DegradationPeriodTicks(horse) >= 500_000_000, frozen + ": it doesn't forget");
            }

            // Pens.
            Pawn roamer = Fresh("Muffalo");
            Pawn calm = Fresh("Muffalo", "Aggression_DeadCalm");
            Check(roamer.Roamer && !calm.Roamer, "dead calm: a muffalo doesn't roam");
            Check(AnimalPenUtility.NeedsToBeManagedByRope(roamer) && !AnimalPenUtility.NeedsToBeManagedByRope(calm), "dead calm: it needs no pen");

            // Revenge.
            float baseRevenge = PawnUtility.GetManhunterOnDamageChance(Fresh("Muffalo"));
            float aggressive = PawnUtility.GetManhunterOnDamageChance(Fresh("Muffalo", "Aggression_Aggressive"));
            float deadCalm = PawnUtility.GetManhunterOnDamageChance(Fresh("Muffalo", "Aggression_DeadCalm"));
            Check(baseRevenge > 0f && Mathf.Approximately(aggressive, Mathf.Min(1f, baseRevenge * 2f)) && deadCalm == 0f,
                "revenge chance: muffalo " + baseRevenge.ToStringPercent() + ", aggressive " + aggressive.ToStringPercent() + ", dead calm " + deadCalm.ToStringPercent());
            string explanation = PawnUtility.GetManhunterOnDamageChanceExplanation(ThingDef.Named("Muffalo"), Fresh("Muffalo", "Aggression_Aggressive"));
            Check(explanation.Contains("AXG_Mind_RevengeExplanation".Translate()), "the info card names the genes' factor");
        }

        private static bool Toils_InterpersonalApplied() => Patches.Toils_Interpersonal_TryTrain.Applied && Patches.InteractionWorker_RecruitAttempt_Interacted.Applied;

        private static void Showcase()
        {
            IntVec3 origin = root + new IntVec3(-9, 0, -4);
            foreach (IntVec3 cell in CellRect.FromLimits(origin.x - 2, origin.z - 3, origin.x + 22, origin.z + 18).ClipInsideMap(map))
            {
                foreach (Thing thing in cell.GetThingList(map).ToList())
                {
                    if (!(thing is Pawn))
                    {
                        thing.Destroy();
                    }
                }
                map.terrainGrid.SetTerrain(cell, TerrainDefOf.Concrete);
                map.fogGrid.Unfog(cell);
            }
            void Row(string kind, int z, params (string gene, bool xeno)[] coats)
            {
                PawnKindDef kindDef = PawnKindDef.Named(kind);
                List<string> names = new List<string>();
                for (int i = 0; i < coats.Length; i++)
                {
                    PawnGenerationRequest request = new PawnGenerationRequest(kindDef, Faction.OfPlayer, forceGenerateNewPawn: true,
                        fixedBiologicalAge: kindDef.RaceProps.lifeExpectancy * 0.4f, fixedGender: Gender.Female);
                    Pawn pawn = PawnGenerator.GeneratePawn(request);
                    GenSpawn.Spawn(pawn, origin + new IntVec3(i * 3, 0, z), map, Rot4.East);
                    if (coats[i].gene != null)
                    {
                        ForceCoat(pawn, Gene(coats[i].gene), coats[i].xeno);
                    }
                    names.Add(coats[i].gene ?? "vanilla");
                }
                Log.Message(Tag + "showcase row " + kind + " (left to right): " + string.Join(", ", names));
            }
            Row("Muffalo", 6, ("AXG_Hair_StormBlue", false), ("AXG_Hair_SlateBlue", false), ("AXG_Hair_MistBlue", false), ("Hair_DarkBrown", true), ("Hair_SnowWhite", true));
            Row("Horse", 3, ("Hair_Gray", false), ("Hair_ReddishBrown", false), ("AXG_Hair_Dun", false), ("AXG_Hair_SteelGray", false), ("Hair_DarkBlack", false), ("AXG_Hair_Tawny", false), ("Hair_DarkReddish", false));
            Row("GuineaPig", 0, ("Hair_Gray", false), ("AXG_Hair_Cream", false), ("AXG_Hair_SteelGray", false), ("AXG_Hair_Dun", false), ("Hair_DarkBrown", false), ("Hair_DarkBlack", false));
            // Species whose texture is gray and tinted by the species' color: as vanilla, then in white and in blonde.
            string[] tinted = { "Bear_Grizzly", "Panther", "Cat", "LabradorRetriever", "Cow", "Pig", "Deer" };
            string[] coatsForTinted = { null, "Hair_SnowWhite", "Hair_Blonde" };
            for (int line = 0; line < coatsForTinted.Length; line++)
            {
                for (int i = 0; i < tinted.Length; i++)
                {
                    PawnKindDef kindDef = PawnKindDef.Named(tinted[i]);
                    PawnGenerationRequest request = new PawnGenerationRequest(kindDef, Faction.OfPlayer, forceGenerateNewPawn: true,
                        fixedBiologicalAge: kindDef.RaceProps.lifeExpectancy * 0.4f, fixedGender: Gender.Female);
                    Pawn pawn = PawnGenerator.GeneratePawn(request);
                    GenSpawn.Spawn(pawn, origin + new IntVec3(i * 3, 0, 15 - line * 3), map, Rot4.East);
                    if (coatsForTinted[line] != null)
                    {
                        ForceCoat(pawn, Gene(coatsForTinted[line]), xenogene: true);
                    }
                }
            }
            // The coat color takes the place of the species' tint: the repainted graphic is drawn untinted.
            foreach (string name in tinted)
            {
                PawnKindDef kindDef = PawnKindDef.Named(name);
                Graphic species = kindDef.lifeStages[kindDef.lifeStages.Count - 1].bodyGraphicData.Graphic;
                Graphic repainted = CoatRecolor.TryGet(species, new Color(0.98f, 0.98f, 0.98f), Color.white);
                Check(repainted is Graphic_Multi multi && multi.MatEast.color.IndistinguishableFrom(Color.white) && multi.Color.IndistinguishableFrom(Color.white),
                    name + " (tint " + (Color32)species.Color + "): a repainted coat is drawn without the species' tint");
            }
            Log.Message(Tag + "showcase tinted species (left to right): " + string.Join(", ", tinted) + "; rows from the top: vanilla, snow-white, blonde");
            // Noon and paused, so the colors show in plain daylight and nobody wanders off.
            int hour = GenLocalDate.HourOfDay(map);
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + ((12 - hour + 24) % 24) * 2500);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            showcaseCenter = (origin + new IntVec3(9, 0, 7)).ToVector3Shifted();
            Find.CameraDriver.SetRootPosAndSize(showcaseCenter, 13f);
            Log.Message(Tag + "showcase ready");
        }

        private static void Next()
        {
            step++;
            stepRealTime = RealTime.LastRealTime;
        }

        private static void Check(bool ok, string what)
        {
            checks++;
            if (!ok)
            {
                failures++;
            }
            Log.Message(Tag + (ok ? "ok   " : "FAIL ") + what);
        }

        private static Pawn Spawn(PawnKindDef kind, Gender? gender = null)
        {
            PawnGenerationRequest request = new PawnGenerationRequest(kind, Faction.OfPlayer, forceGenerateNewPawn: true,
                fixedBiologicalAge: kind.RaceProps.lifeExpectancy * 0.4f, fixedGender: gender);
            Pawn pawn = PawnGenerator.GeneratePawn(request);
            GenSpawn.Spawn(pawn, CellFinder.RandomClosewalkCellNear(root, map, 8), map);
            return pawn;
        }

        private static Dictionary<string, float> Measure(Pawn pawn)
        {
            pawn.health.hediffSet.DirtyCache();
            pawn.health.capacities.Notify_CapacityLevelsDirty();
            Dictionary<string, float> values = new Dictionary<string, float>();
            foreach (string name in Stats)
            {
                StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(name);
                if (stat != null)
                {
                    values[name] = pawn.GetStatValue(stat, applyPostProcess: true, cacheStaleAfterTicks: -1);
                }
            }
            foreach (StatDef stat in DefDatabase<StatDef>.AllDefs.Where(s => s.defName.StartsWith("VEF_")))
            {
                values[stat.defName] = pawn.GetStatValue(stat, applyPostProcess: true, cacheStaleAfterTicks: -1);
            }
            values["cap:Moving"] = pawn.health.capacities.GetLevel(PawnCapacityDefOf.Moving);
            values["cap:Manipulation"] = pawn.health.capacities.GetLevel(PawnCapacityDefOf.Manipulation);
            values["pain"] = pawn.health.hediffSet.PainTotal;
            values["hunger"] = pawn.needs?.food == null ? 0f : pawn.needs.food.FoodFallPerTickAssumingCategory(HungerCategory.Fed) * 60000f;
            values["dmg:Frostbite"] = DamageFactor(pawn, DamageDefOf.Frostbite);
            return values;
        }

        private static float DamageFactor(Pawn pawn, DamageDef def)
        {
            DamageInfo dinfo = new DamageInfo(def, 10f);
            return pawn.health.hediffSet.FactorForDamage(dinfo) * (pawn.genes?.FactorForDamage(dinfo) ?? 1f);
        }

        private static string Differences(Dictionary<string, float> a, Dictionary<string, float> b)
        {
            List<string> different = new List<string>();
            foreach (KeyValuePair<string, float> pair in a)
            {
                float other = b[pair.Key];
                if (Mathf.Abs(pair.Value - other) > 0.0005f * Mathf.Max(1f, Mathf.Abs(other)))
                {
                    different.Add($"{pair.Key} {pair.Value:0.####} vs {other:0.####}");
                }
            }
            return string.Join("; ", different);
        }

        private static void CheckSpecies(PawnKindDef kind)
        {
            string name = kind.defName;
            Pawn pawn = Spawn(kind);
            List<GeneDef> natural = NaturalGenes.For(pawn.def);
            Log.Message(Tag + name + ": natural genes [" + string.Join(", ", natural.Select(g => g.defName)) + "], carries ["
                + string.Join(", ", pawn.genes.GenesListForReading.Select(g => g.def.defName + (g.Active ? "" : "(inactive)"))) + "]");
            Check(natural.All(g => pawn.genes.HasEndogene(g)), name + ": born with every natural gene");
            Check(pawn.genes.GenesListForReading.Where(g => natural.Contains(g.def)).All(g => g.Active), name + ": natural genes are active");

            bool needsCorrection = !NaturalBaseline.IsNothing(NaturalBaseline.StageFor(pawn));
            Hediff correction = pawn.health.hediffSet.GetFirstHediffOfDef(NaturalBaseline.Def);
            Check((correction != null) == needsCorrection, name + ": base correction " + (needsCorrection ? "present" : "not needed"));
            Check(correction == null || !correction.Visible, name + ": base correction is hidden");

            // A little pain, so a pain factor shows.
            pawn.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 3f));
            Dictionary<string, float> withGenes = Measure(pawn);

            // The correction really is carrying weight: without it the genes show on top of the base.
            if (correction != null)
            {
                pawn.health.RemoveHediff(correction);
                string stacked = Differences(Measure(pawn), withGenes);
                Check(stacked.Length > 0, name + ": genes act (without the correction: " + stacked + ")");
                NaturalBaseline.Sync(pawn);
                Check(Differences(Measure(pawn), withGenes).Length == 0, name + ": correction restored");
            }

            // The animal as vanilla has it: no genes, no correction.
            foreach (Gene gene in pawn.genes.GenesListForReading.ToList())
            {
                pawn.genes.RemoveGene(gene);
            }
            Check(pawn.health.hediffSet.GetFirstHediffOfDef(NaturalBaseline.Def) == null, name + ": correction leaves with the genes");
            Dictionary<string, float> vanilla = Measure(pawn);
            string difference = Differences(withGenes, vanilla);
            Check(difference.Length == 0, name + ": with natural genes equals vanilla" + (difference.Length == 0 ? "" : " (" + difference + ")"));
            Log.Message(Tag + name + ": " + string.Join(", ", vanilla.Where(v => v.Value != 0f && v.Value != 1f).Select(v => v.Key + "=" + v.Value.ToString("0.###"))));

            // Old saves: an animal without the genes gets them when it spawns.
            NaturalGenes.Ensure(pawn);
            Check(natural.All(g => pawn.genes.HasEndogene(g)), name + ": genes come back");
            Check(Differences(Measure(pawn), vanilla).Length == 0, name + ": still equals vanilla afterwards");
        }

        private static void CheckBirths()
        {
            PawnKindDef muffalo = PawnKindDef.Named("Muffalo");
            Pawn mother = Spawn(muffalo, Gender.Female);
            Pawn father = Spawn(muffalo, Gender.Male);
            List<Pawn> young = Births(mother, father, 4);
            HashSet<Pawn> before;
            Check(young.Count > 0, "muffalo births: " + young.Count + " young");
            List<GeneDef> natural = NaturalGenes.For(mother.def);
            Check(young.All(p => natural.All(g => p.genes.HasEndogene(g))), "muffalo young carry the natural genes");
            Check(young.All(p => NaturalBaseline.IsNothing(NaturalBaseline.StageFor(p)) == (p.health.hediffSet.GetFirstHediffOfDef(NaturalBaseline.Def) == null)),
                "muffalo young have the base correction");
            foreach (Pawn p in young)
            {
                Log.Message(Tag + "young " + p.LabelShort + ": [" + string.Join(", ", p.genes.GenesListForReading.Select(g => g.def.defName + (g.Active ? "" : "(inactive)"))) + "]");
            }

            PawnKindDef chicken = PawnKindDef.Named("Chicken");
            Pawn hen = Spawn(chicken, Gender.Female);
            Pawn rooster = Spawn(chicken, Gender.Male);
            CompEggLayer layer = hen.TryGetComp<CompEggLayer>();
            layer.Fertilize(rooster);
            Thing egg = layer.ProduceEgg();
            Check(egg != null, "hen lays a fertilized egg");
            if (egg != null)
            {
                GenSpawn.Spawn(egg, hen.Position, map);
                before = new HashSet<Pawn>(map.mapPawns.AllPawnsSpawned);
                egg.TryGetComp<CompHatcher>()?.Hatch();
                List<Pawn> chicks = map.mapPawns.AllPawnsSpawned.Where(p => !before.Contains(p)).ToList();
                Check(chicks.Count > 0, "egg hatches: " + chicks.Count + " chick");
                foreach (Pawn p in chicks)
                {
                    Log.Message(Tag + "chick " + p.LabelShort + ": [" + string.Join(", ", p.genes.GenesListForReading.Select(g => g.def.defName)) + "]");
                }
            }
        }

        /// <summary>Average color of every animal's adult body texture, for choosing coat colors close to vanilla.</summary>
        private static void DumpColors()
        {
            int count = 0;
            foreach (PawnKindDef kind in DefDatabase<PawnKindDef>.AllDefsListForReading)
            {
                if (kind.race?.race == null || !AnimalGenes.IsGeneticAnimalRace(kind.race.race) || kind.lifeStages.NullOrEmpty())
                {
                    continue;
                }
                try
                {
                    GraphicData data = kind.lifeStages[kind.lifeStages.Count - 1].bodyGraphicData;
                    if (data?.Graphic is not Graphic_Multi multi)
                    {
                        continue;
                    }
                    Color south = CoatRecolor.AverageColor(multi.MatSouth.mainTexture);
                    Color east = CoatRecolor.AverageColor(multi.MatEast.mainTexture);
                    Color average = (south + east) / 2f;
                    Color.RGBToHSV(average, out float h, out float s, out float v);
                    Log.Message(string.Format(CultureInfo.InvariantCulture, Tag + "COLOR|{0}|{1}|{2}|{3}|{4}|{5:0}|{6:0.00}|{7:0.00}|{8}|{9}|{10}",
                        kind.race.defName, kind.defName, Mathf.RoundToInt(average.r * 255f), Mathf.RoundToInt(average.g * 255f), Mathf.RoundToInt(average.b * 255f),
                        h * 360f, s, v, data.texPath, ColorUtility.ToHtmlStringRGB(data.color), kind.race.modContentPack?.PackageId ?? "?"));
                    count++;
                    if (!kind.alternateGraphics.NullOrEmpty())
                    {
                        for (int i = 0; i < kind.alternateGraphics.Count; i++)
                        {
                            if (kind.alternateGraphics[i].GetGraphic(multi) is Graphic_Multi variant)
                            {
                                Color c = (CoatRecolor.AverageColor(variant.MatSouth.mainTexture) + CoatRecolor.AverageColor(variant.MatEast.mainTexture)) / 2f * variant.color;
                                Log.Message(string.Format(CultureInfo.InvariantCulture, Tag + "VARIANT|{0}|{1}|{2}|{3}|{4}|{5}|w{6}|chance{7}",
                                    kind.defName, i, Mathf.RoundToInt(c.r * 255f), Mathf.RoundToInt(c.g * 255f), Mathf.RoundToInt(c.b * 255f),
                                    variant.path, kind.alternateGraphics[i].Weight, kind.alternateGraphicChance));
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.Message(Tag + "COLORFAIL|" + kind.defName + "|" + e.Message);
                }
            }
            Log.Message(Tag + "colors dumped: " + count);
        }

        private static void Finish()
        {
            finished = true;
            Log.Message(Tag + $"coat textures generated: {CoatRecolor.Generated} in {CoatRecolor.GeneratedMs:0.0} ms, slowest {CoatRecolor.SlowestMs:0.0} ms"
                + $" (reading {CoatRecolor.ReadMs:0.0} ms, painting {CoatRecolor.PaintMs:0.0} ms, upload {CoatRecolor.UploadMs:0.0} ms, {CoatRecolor.Pixels} pixels)");
            Log.Message(Tag + (failures == 0 ? "RESULT: ALL " + checks + " PASSED" : "RESULT: " + failures + " OF " + checks + " FAILED"));
            Root.Shutdown();
        }
    }
}
