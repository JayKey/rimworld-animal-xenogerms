using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>Vanilla creates Pawn_GeneTracker only in the Humanlike branch.</summary>
    [HarmonyPatch(typeof(PawnComponentsUtility), nameof(PawnComponentsUtility.CreateInitialComponents))]
    public static class PawnComponentsUtility_CreateInitialComponents
    {
        public static void Postfix(Pawn pawn)
        {
            if (pawn.genes == null && AnimalGenes.IsGeneticAnimal(pawn))
            {
                pawn.genes = new Pawn_GeneTracker(pawn);
            }
        }
    }

    /// <summary>Animals from saves made without this mod have no tracker yet. Saved trackers load by themselves.</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.ExposeData))]
    public static class Pawn_ExposeData
    {
        public static void Postfix(Pawn __instance)
        {
            if (Scribe.mode == LoadSaveMode.PostLoadInit && __instance.genes == null && AnimalGenes.IsGeneticAnimal(__instance))
            {
                __instance.genes = new Pawn_GeneTracker(__instance);
            }
        }
    }

    /// <summary>
    /// The single gate every gene goes through (xenogerm implant, dev tools, other mods).
    /// Incompatible genes would crash on an animal (they touch pawn.story / pawn.skills) or do nothing.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_GeneTracker), nameof(Pawn_GeneTracker.AddGene), new[] { typeof(GeneDef), typeof(bool) })]
    public static class Pawn_GeneTracker_AddGene
    {
        private static readonly HashSet<GeneDef> warned = new HashSet<GeneDef>();

        public static bool Prefix(Pawn_GeneTracker __instance, GeneDef geneDef, ref Gene __result)
        {
            Pawn pawn = __instance.pawn;
            if (pawn.RaceProps.Humanlike)
            {
                return true;
            }
            // Genes natural to the species are allowed even when they do nothing new on an animal (NaturalGenes.cs).
            if (NaturalGenes.Allowed(pawn.def, geneDef))
            {
                // Vanilla grants the gene's abilities only when the pawn has an ability tracker.
                if (!geneDef.abilities.NullOrEmpty())
                {
                    AnimalAbilities.EnsureTracker(pawn);
                }
                return true;
            }
            if (warned.Add(geneDef))
            {
                Log.Warning($"[Animal Xenogerms] Skipped gene {geneDef.defName} on {pawn.LabelShort} ({pawn.def.defName}): "
                    + AnimalGeneCompat.Incompatibility(geneDef));
            }
            __result = null;
            return false;
        }
    }

    /// <summary>Debug_AddAllGenes bypasses AddGene and would add appearance genes, which crash on animals.</summary>
    [HarmonyPatch(typeof(Pawn_GeneTracker), nameof(Pawn_GeneTracker.Debug_AddAllGenes))]
    public static class Pawn_GeneTracker_Debug_AddAllGenes
    {
        public static bool Prefix(Pawn_GeneTracker __instance, bool xenogene)
        {
            if (__instance.pawn.RaceProps.Humanlike)
            {
                return true;
            }
            foreach (GeneDef gene in DefDatabase<GeneDef>.AllDefsListForReading)
            {
                if (AnimalGeneCompat.IsCompatible(gene) && !__instance.HasXenogene(gene) && !__instance.HasEndogene(gene))
                {
                    __instance.AddGene(gene, xenogene);
                }
            }
            return false;
        }
    }

    /// <summary>
    /// An animal whose genes happen to match a saved custom xenotype would stop counting as baseliner,
    /// and its description would turn into "A person of the X xenotype".
    /// </summary>
    [HarmonyPatch(typeof(Pawn_GeneTracker), nameof(Pawn_GeneTracker.CustomXenotype), MethodType.Getter)]
    public static class Pawn_GeneTracker_CustomXenotype
    {
        public static bool Prefix(Pawn_GeneTracker __instance, ref CustomXenotype __result)
        {
            if (__instance.pawn.RaceProps.Humanlike)
            {
                return true;
            }
            __result = null;
            return false;
        }
    }

    /// <summary>A reimplanter could otherwise absorb an animal's xenogenes through the float menu.</summary>
    [HarmonyPatch(typeof(FloatMenuOptionProvider_Xenogerm), "GetSingleOptionFor")]
    public static class FloatMenuOptionProvider_Xenogerm_GetSingleOptionFor
    {
        public static bool Prefix(Pawn clickedPawn, ref FloatMenuOption __result)
        {
            if (clickedPawn == null || clickedPawn.RaceProps.Humanlike)
            {
                return true;
            }
            __result = null;
            return false;
        }
    }
}
