using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AnimalXenogerms.Patches
{
    public static class XenogermCompat
    {
        public static bool FitsAnimals(Xenogerm xenogerm) =>
            xenogerm.GeneSet != null && AnimalGeneCompat.AllCompatible(xenogerm.GeneSet.GenesListForReading);
    }

    /// <summary>For an animal, the surgery is only offered when an animal-compatible xenogerm is available.</summary>
    [HarmonyPatch(typeof(Recipe_ImplantXenogerm), nameof(Recipe_ImplantXenogerm.AvailableOnNow))]
    public static class Recipe_ImplantXenogerm_AvailableOnNow
    {
        public static void Postfix(Thing thing, ref bool __result)
        {
            if (!__result || thing is not Pawn pawn || pawn.RaceProps.Humanlike)
            {
                return;
            }
            if (pawn.genes == null)
            {
                __result = false;
                return;
            }
            foreach (Thing item in pawn.Map.listerThings.ThingsOfDef(ThingDefOf.Xenogerm))
            {
                if (!item.IsForbidden(Faction.OfPlayer) && !item.Position.Fogged(pawn.Map) && XenogermCompat.FitsAnimals((Xenogerm)item))
                {
                    return;
                }
            }
            __result = false;
        }
    }

    /// <summary>Main filter: the selection dialog lists only xenogerms whose genes all fit animals.</summary>
    [HarmonyPatch(typeof(Dialog_SelectXenogerm), MethodType.Constructor,
        new[] { typeof(Pawn), typeof(Map), typeof(Xenogerm), typeof(System.Action<Xenogerm>) })]
    public static class Dialog_SelectXenogerm_Ctor
    {
        private static readonly AccessTools.FieldRef<Dialog_SelectXenogerm, List<Xenogerm>> xenogermsRef =
            AccessTools.FieldRefAccess<Dialog_SelectXenogerm, List<Xenogerm>>("xenogerms");

        private static readonly AccessTools.FieldRef<Dialog_SelectXenogerm, Xenogerm> selectedRef =
            AccessTools.FieldRefAccess<Dialog_SelectXenogerm, Xenogerm>("selected");

        public static void Postfix(Dialog_SelectXenogerm __instance, Pawn pawn)
        {
            if (pawn == null || pawn.RaceProps.Humanlike)
            {
                return;
            }
            xenogermsRef(__instance).RemoveAll(x => !XenogermCompat.FitsAnimals(x));
            Xenogerm selected = selectedRef(__instance);
            if (selected != null && !XenogermCompat.FitsAnimals(selected))
            {
                selectedRef(__instance) = null;
            }
        }
    }

    /// <summary>Last guard before a bill is created, for any other way a xenogerm gets targeted at an animal.</summary>
    [HarmonyPatch(typeof(Xenogerm), nameof(Xenogerm.SetTargetPawn))]
    public static class Xenogerm_SetTargetPawn
    {
        public static bool Prefix(Xenogerm __instance, Pawn newTarget)
        {
            if (newTarget == null || newTarget.RaceProps.Humanlike)
            {
                return true;
            }
            if (newTarget.genes != null && XenogermCompat.FitsAnimals(__instance))
            {
                return true;
            }
            Messages.Message("AXG_CannotImplantInAnimal".Translate(newTarget.Named("PAWN")), newTarget, MessageTypeDefOf.RejectInput, historical: false);
            return false;
        }
    }
}
