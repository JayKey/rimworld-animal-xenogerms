using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// Gene ages are written in human years (Ageless slows from 13, minAgeActive, Big and Small's growth curves).
    /// For animals with genes every such age is read in proportion to the race's life expectancy: a muffalo
    /// (15 years) at 7.5 counts as a human (80 years) at 40.
    /// </summary>
    public static class AnimalAge
    {
        private static readonly AccessTools.FieldRef<Pawn_AgeTracker, Pawn> pawnRef =
            AccessTools.FieldRefAccess<Pawn_AgeTracker, Pawn>("pawn");

        private static float humanLifeExpectancy = -1f;

        public static float HumanLifeExpectancy
        {
            get
            {
                if (humanLifeExpectancy < 0f)
                {
                    humanLifeExpectancy = ThingDefOf.Human.race.lifeExpectancy;
                }
                return humanLifeExpectancy;
            }
        }

        /// <summary>Animals whose gene ages are mapped.</summary>
        public static bool MapsAge(Pawn pawn) => pawn != null && pawn.genes != null && !pawn.RaceProps.Humanlike && AnimalGenes.IsGeneticAnimal(pawn);

        public static Pawn PawnOf(Pawn_AgeTracker tracker) => pawnRef(tracker);

        public static float HumanEquivalentAge(Pawn pawn)
        {
            float age = pawn.ageTracker.AgeBiologicalYearsFloat;
            float lifeExpectancy = pawn.RaceProps.lifeExpectancy;
            return lifeExpectancy > 0f ? age / lifeExpectancy * HumanLifeExpectancy : age;
        }

        /// <summary>Replacement for Pawn_AgeTracker.AgeBiologicalYearsFloat in gene code.</summary>
        public static float GeneAgeYearsFloat(Pawn_AgeTracker tracker)
        {
            Pawn pawn = pawnRef(tracker);
            return MapsAge(pawn) ? HumanEquivalentAge(pawn) : tracker.AgeBiologicalYearsFloat;
        }

        /// <summary>Replacement for Pawn_AgeTracker.AgeBiologicalYears in gene code.</summary>
        public static int GeneAgeYears(Pawn_AgeTracker tracker)
        {
            Pawn pawn = pawnRef(tracker);
            return MapsAge(pawn) ? (int)HumanEquivalentAge(pawn) : tracker.AgeBiologicalYears;
        }
    }

    /// <summary>
    /// Points code that reads a pawn's age for gene effects at AnimalAge. Applied to vanilla's minAgeActive check
    /// and, when those mods are loaded, to the size-by-age curves of Big and Small and VEF (including the lambdas
    /// the compiler generates for them).
    /// </summary>
    public static class GeneAgeReaders
    {
        private static readonly MethodInfo yearsFloat = AccessTools.PropertyGetter(typeof(Pawn_AgeTracker), nameof(Pawn_AgeTracker.AgeBiologicalYearsFloat));
        private static readonly MethodInfo years = AccessTools.PropertyGetter(typeof(Pawn_AgeTracker), nameof(Pawn_AgeTracker.AgeBiologicalYears));

        public static void Apply(Harmony harmony)
        {
            Patch(harmony, AccessTools.PropertyGetter(typeof(Gene), nameof(Gene.Active)));
            PatchWithLambdas(harmony, "BigAndSmall.BSCache", "CalculateSize");
            PatchWithLambdas(harmony, "VEF.AestheticScaling.CachedPawnData", "RegenerateCache");

            // Big and Small's Truly Ageless resets anyone older than 25 to exactly 25 years in ticks; for an animal
            // both ages are human-equivalent.
            Type trulyAgelessType = GenTypes.GetTypeInAnyAssembly("BigAndSmall.TrulyAgeless");
            MethodInfo trulyAgeless = trulyAgelessType == null ? null : AccessTools.Method(trulyAgelessType, "TickEvent");
            if (trulyAgeless != null)
            {
                harmony.Patch(trulyAgeless, prefix: new HarmonyMethod(typeof(GeneAgeReaders), nameof(TrulyAgelessPrefix)));
            }
        }

        private const float TrulyAgelessHumanAge = 25f;

        public static bool TrulyAgelessPrefix(Gene __instance)
        {
            Pawn pawn = __instance.pawn;
            if (!AnimalAge.MapsAge(pawn))
            {
                return true;
            }
            if (AnimalAge.HumanEquivalentAge(pawn) > TrulyAgelessHumanAge)
            {
                float years = TrulyAgelessHumanAge / AnimalAge.HumanLifeExpectancy * pawn.RaceProps.lifeExpectancy;
                pawn.ageTracker.AgeBiologicalTicks = (long)(years * GenDate.TicksPerYear);
            }
            return false;
        }

        private static void PatchWithLambdas(Harmony harmony, string typeName, string methodName)
        {
            Type type = GenTypes.GetTypeInAnyAssembly(typeName);
            if (type == null)
            {
                return;
            }
            int patched = 0;
            foreach (Type t in new[] { type }.Concat(type.GetNestedTypes(AccessTools.all)))
            {
                foreach (MethodInfo method in AccessTools.GetDeclaredMethods(t))
                {
                    bool named = method.Name == methodName || method.Name.StartsWith("<" + methodName + ">");
                    if (named && ReadsAge(method))
                    {
                        Patch(harmony, method);
                        patched++;
                    }
                }
            }
            if (patched == 0)
            {
                Log.Warning($"[Animal Xenogerms] {typeName}.{methodName} no longer reads the pawn's age; size-by-age genes on animals use raw age.");
            }
        }

        private static bool ReadsAge(MethodBase method)
        {
            try
            {
                return PatchProcessor.ReadMethodBody(method).Any(op => Equals(op.Value, yearsFloat) || Equals(op.Value, years));
            }
            catch
            {
                return false;
            }
        }

        private static void Patch(Harmony harmony, MethodBase method)
        {
            harmony.Patch(method, transpiler: new HarmonyMethod(typeof(GeneAgeReaders), nameof(Transpiler)));
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(yearsFloat))
                {
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(AnimalAge), nameof(AnimalAge.GeneAgeYearsFloat)))
                        .MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
                }
                else if (instruction.Calls(years))
                {
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(AnimalAge), nameof(AnimalAge.GeneAgeYears)))
                        .MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
                }
                else
                {
                    yield return instruction;
                }
            }
        }
    }

    /// <summary>Vanilla returns 1 for every non-humanlike before looking at genes.</summary>
    [HarmonyPatch(typeof(Pawn_AgeTracker), nameof(Pawn_AgeTracker.BiologicalTicksPerTick), MethodType.Getter)]
    public static class Pawn_AgeTracker_BiologicalTicksPerTick
    {
        public static void Postfix(Pawn_AgeTracker __instance, ref float __result)
        {
            Pawn pawn = AnimalAge.PawnOf(__instance);
            if (!AnimalAge.MapsAge(pawn))
            {
                return;
            }
            List<Gene> genes = pawn.genes.GenesListForReading;
            float humanAge = -1f;
            for (int i = 0; i < genes.Count; i++)
            {
                SimpleCurve curve = genes[i].def.biologicalAgeTickFactorFromAgeCurve;
                if (curve == null || !genes[i].Active)
                {
                    continue;
                }
                if (humanAge < 0f)
                {
                    humanAge = AnimalAge.HumanEquivalentAge(pawn);
                }
                __result *= curve.Evaluate(humanAge);
            }
        }
    }
}
