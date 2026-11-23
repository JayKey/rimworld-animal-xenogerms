using HarmonyLib;
using RimWorld;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// Longjump legs and piercing spine cost hemogen. An animal without a hemogen gene pays the same share of its
    /// food bar instead (0.08 hemogen = 8% of the food bar), so it gets hungry rather than being unable to cast.
    /// </summary>
    public static class HemogenAsFood
    {
        public static Need_Food FoodFor(Pawn pawn)
        {
            if (pawn == null || !AnimalGenes.IsAnimalWithGenes(pawn) || pawn.genes.GetFirstGeneOfType<Gene_Hemogen>() != null)
            {
                return null;
            }
            return pawn.needs?.food;
        }
    }

    [HarmonyPatch(typeof(CompAbilityEffect_HemogenCost), nameof(CompAbilityEffect_HemogenCost.GizmoDisabled))]
    public static class CompAbilityEffect_HemogenCost_GizmoDisabled
    {
        public static bool Prefix(CompAbilityEffect_HemogenCost __instance, ref bool __result, ref string reason)
        {
            Need_Food food = HemogenAsFood.FoodFor(__instance.parent.pawn);
            if (food == null)
            {
                return true;
            }
            if (food.CurLevelPercentage < __instance.Props.hemogenCost)
            {
                reason = "AXG_AbilityTooHungry".Translate(__instance.parent.pawn.Named("PAWN"));
                __result = true;
            }
            else
            {
                reason = null;
                __result = false;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(CompAbilityEffect_HemogenCost), nameof(CompAbilityEffect_HemogenCost.AICanTargetNow))]
    public static class CompAbilityEffect_HemogenCost_AICanTargetNow
    {
        public static bool Prefix(CompAbilityEffect_HemogenCost __instance, ref bool __result)
        {
            Need_Food food = HemogenAsFood.FoodFor(__instance.parent.pawn);
            if (food == null)
            {
                return true;
            }
            // The AI keeps a reserve so a fight doesn't starve the animal.
            __result = food.CurLevelPercentage >= __instance.Props.hemogenCost + 0.25f;
            return false;
        }
    }

    [HarmonyPatch(typeof(CompAbilityEffect_HemogenCost), nameof(CompAbilityEffect_HemogenCost.Apply), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class CompAbilityEffect_HemogenCost_Apply
    {
        public static void Postfix(CompAbilityEffect_HemogenCost __instance)
        {
            Need_Food food = HemogenAsFood.FoodFor(__instance.parent.pawn);
            if (food != null)
            {
                food.CurLevel -= __instance.Props.hemogenCost * food.MaxLevel;
            }
        }
    }
}
