using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace AnimalXenogerms.Patches
{
    /// <summary>Trainability levels from mind genes, on top of the species' own (and vanilla's sentience catalyst).</summary>
    [HarmonyPatch(typeof(TrainableUtility), nameof(TrainableUtility.GetTrainability))]
    public static class TrainableUtility_GetTrainability
    {
        public static void Postfix(Pawn pawn, ref TrainabilityDef __result)
        {
            if (__result != null && pawn?.genes != null && !pawn.RaceProps.Humanlike)
            {
                __result = AnimalMind.Shift(__result, AnimalMind.Of(pawn).trainability);
            }
        }
    }

    /// <summary>How fast trained skills and tameness fade: vanilla waits this long between losses.</summary>
    [HarmonyPatch(typeof(TrainableUtility), nameof(TrainableUtility.DegradationPeriodTicks), new[] { typeof(Pawn) })]
    public static class TrainableUtility_DegradationPeriodTicks
    {
        // Far beyond any game's length, and still safe to add to the current tick.
        private const int Never = 1_000_000_000;

        public static void Postfix(Pawn pawn, ref int __result)
        {
            if (pawn?.genes == null || pawn.RaceProps.Humanlike)
            {
                return;
            }
            float speed = AnimalMind.Of(pawn).forgetSpeed;
            if (speed == 1f)
            {
                return;
            }
            __result = speed <= 0f ? Never : (int)Mathf.Min(Never, __result / speed);
        }
    }

    /// <summary>An animal that learns nothing new keeps what it knows but can't be trained further.</summary>
    [HarmonyPatch(typeof(Pawn_TrainingTracker), nameof(Pawn_TrainingTracker.CanBeTrained))]
    public static class Pawn_TrainingTracker_CanBeTrained
    {
        private static readonly AccessTools.FieldRef<Pawn_TrainingTracker, Pawn> pawnRef = AccessTools.FieldRefAccess<Pawn_TrainingTracker, Pawn>("pawn");

        public static void Postfix(Pawn_TrainingTracker __instance, ref bool __result)
        {
            if (__result && !AnimalMind.Of(pawnRef(__instance)).learnsNew)
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_TrainingTracker), nameof(Pawn_TrainingTracker.CanAssignToTrain),
        new[] { typeof(TrainableDef), typeof(ThingDef), typeof(bool), typeof(Pawn) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal })]
    public static class Pawn_TrainingTracker_CanAssignToTrain
    {
        public static void Postfix(TrainableDef td, Pawn pawn, ref AcceptanceReport __result)
        {
            if (__result.Accepted && pawn?.training != null && !pawn.training.HasLearned(td) && !AnimalMind.Of(pawn).learnsNew)
            {
                __result = new AcceptanceReport("AXG_Mind_CannotLearn".Translate(pawn.LabelShort));
            }
        }
    }

    /// <summary>
    /// The chance of a training attempt (Toils_Interpersonal.TryTrain). The chance is clamped to 0..1 right before
    /// the roll; the mind genes' factor goes in there, so the number shown on the mote is the real one.
    /// </summary>
    [HarmonyPatch]
    public static class Toils_Interpersonal_TryTrain
    {
        public static bool Applied;

        public static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (Type nested in typeof(Toils_Interpersonal).GetNestedTypes(AccessTools.all))
            {
                foreach (MethodInfo method in nested.GetMethods(AccessTools.all))
                {
                    if (method.Name.Contains("<TryTrain>") && method.ReturnType == typeof(void) && method.GetParameters().Length == 0)
                    {
                        yield return method;
                    }
                }
            }
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            int traineeLocal = -1;
            bool done = false;
            for (int i = 0; i < codes.Count; i++)
            {
                // The trainee: (Pawn)target.Thing stored in a local. stloc.1 and the like carry no operand, so the
                // local is taken by index.
                if (traineeLocal < 0 && codes[i].opcode == OpCodes.Castclass && (codes[i].operand as Type)?.FullName == typeof(Pawn).FullName
                    && i + 1 < codes.Count && codes[i + 1].IsStloc())
                {
                    traineeLocal = codes[i + 1].LocalIndex();
                    yield return codes[i];
                    continue;
                }
                // Matched by name: the game calls Mathf from its own Unity stubs.
                if (!done && traineeLocal >= 0 && codes[i].operand is MethodInfo called && called.Name == nameof(Mathf.Clamp01) && called.DeclaringType?.Name == nameof(Mathf))
                {
                    yield return CodeInstruction.LoadLocal(traineeLocal).MoveLabelsFrom(codes[i]);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Toils_Interpersonal_TryTrain), nameof(Chance)));
                    done = true;
                    continue;
                }
                yield return codes[i];
            }
            Applied |= done;
            if (!done)
            {
                Log.Warning("[Animal Xenogerms] Toils_Interpersonal.TryTrain changed; genes won't change animals' training chance.");
            }
        }

        public static float Chance(float chance, Pawn trainee) => Mathf.Clamp01(chance * AnimalMind.Of(trainee).trainChance);
    }

    /// <summary>The chance of a taming attempt: the mind genes' factor joins the wildness factor.</summary>
    [HarmonyPatch(typeof(InteractionWorker_RecruitAttempt), nameof(InteractionWorker_RecruitAttempt.Interacted))]
    public static class InteractionWorker_RecruitAttempt_Interacted
    {
        public static bool Applied;

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo curve = AccessTools.Field(typeof(InteractionWorker_RecruitAttempt), "TameChanceFactorCurve_Wildness");
            MethodInfo evaluate = AccessTools.Method(typeof(SimpleCurve), nameof(SimpleCurve.Evaluate));
            bool sawCurve = false;
            bool done = false;
            foreach (CodeInstruction code in instructions)
            {
                yield return code;
                if (code.LoadsField(curve))
                {
                    sawCurve = true;
                }
                else if (sawCurve && !done && code.Calls(evaluate))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_2);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(InteractionWorker_RecruitAttempt_Interacted), nameof(Factor)));
                    done = true;
                }
            }
            Applied |= done;
            if (!done)
            {
                Log.Warning("[Animal Xenogerms] InteractionWorker_RecruitAttempt.Interacted changed; genes won't change animals' taming chance.");
            }
        }

        public static float Factor(float wildnessFactor, Pawn recipient) => wildnessFactor * AnimalMind.Of(recipient).tameChance;
    }

    /// <summary>Calm animals don't roam, so they need no pen; vanilla does the same for a hediff with removeRoamMtb.</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.RoamMtbDays), MethodType.Getter)]
    public static class Pawn_RoamMtbDays
    {
        public static void Postfix(Pawn __instance, ref float? __result)
        {
            if (__result.HasValue && __instance.genes != null && AnimalMind.Of(__instance).noPen)
            {
                __result = null;
            }
        }
    }

    [HarmonyPatch(typeof(PawnUtility), nameof(PawnUtility.GetManhunterOnDamageChance), new[] { typeof(Pawn), typeof(Thing), typeof(float) })]
    public static class PawnUtility_GetManhunterOnDamageChance
    {
        public static void Postfix(Pawn pawn, ref float __result)
        {
            if (pawn?.genes != null && !pawn.RaceProps.Humanlike)
            {
                __result = Mathf.Clamp01(__result * AnimalMind.Of(pawn).revengeChance);
            }
        }
    }

    /// <summary>The revenge chance in the info card names the genes' factor; the final value already includes it.</summary>
    [HarmonyPatch(typeof(PawnUtility), nameof(PawnUtility.GetManhunterOnDamageChanceExplanation))]
    public static class PawnUtility_GetManhunterOnDamageChanceExplanation
    {
        public static void Postfix(Pawn pawn, ref string __result)
        {
            if (pawn?.genes == null || pawn.RaceProps.Humanlike)
            {
                return;
            }
            float factor = AnimalMind.Of(pawn).revengeChance;
            if (factor == 1f)
            {
                return;
            }
            string blank = Environment.NewLine + Environment.NewLine;
            int index = __result.LastIndexOf(blank, StringComparison.Ordinal);
            if (index < 0)
            {
                return;
            }
            string line = "AXG_Mind_RevengeExplanation".Translate() + ": x" + factor.ToString("0.##");
            __result = __result.Insert(index + Environment.NewLine.Length, line + Environment.NewLine);
        }
    }
}
