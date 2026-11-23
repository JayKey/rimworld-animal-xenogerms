using HarmonyLib;
using UnityEngine;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// Big and Small and VEF draw a resized animal at about (body size ratio)^0.35: a square root, then the 0.7 power
    /// they use for adults. That is realistic (mass grows with volume) but leaves Large (+15%) about 5% bigger on
    /// screen. For animals with genes this adds the missing part so the sprite grows as ratio^exponent, with the
    /// exponent from the mod settings.
    /// </summary>
    public static class AnimalSizeVisuals
    {
        /// <summary>What Big and Small and VEF already apply to animals.</summary>
        public const float FrameworkExponent = 0.35f;

        public static float SpriteScale(float bodySizeRatio, float exponent) => Mathf.Pow(bodySizeRatio, exponent);
    }

    [HarmonyPatch(typeof(PawnRenderNodeWorker), nameof(PawnRenderNodeWorker.ScaleFor))]
    [HarmonyPriority(Priority.Last)]
    public static class PawnRenderNodeWorker_ScaleFor
    {
        // Runs on render worker threads: reads only, no allocations.
        public static void Postfix(ref Vector3 __result, PawnDrawParms parms)
        {
            Pawn pawn = parms.pawn;
            float exponent = AnimalXenogermsMod.Settings.animalSizeVisualExponent;
            if (exponent <= AnimalSizeVisuals.FrameworkExponent || !AnimalGenes.IsAnimalWithGenes(pawn))
            {
                return;
            }
            float normal = pawn.ageTracker.CurLifeStage.bodySizeFactor * pawn.RaceProps.baseBodySize;
            if (normal <= 0f)
            {
                return;
            }
            float ratio = pawn.BodySize / normal;
            if (Mathf.Abs(ratio - 1f) < 0.01f)
            {
                return;
            }
            float extra = Mathf.Pow(ratio, exponent - AnimalSizeVisuals.FrameworkExponent);
            __result.x *= extra;
            __result.z *= extra;
        }
    }
}
