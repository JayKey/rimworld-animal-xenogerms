using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// Drafting player animals through Vanilla Expanded Framework's draftable animals (the same mechanism Vanilla
    /// Genetics Expanded and Vanilla Animals Expanded use). An animal with genes is draftable while it has a pilot
    /// inside (Big and Small pilot genes). Gene abilities alone don't make an animal draftable (the user's choice).
    /// Without VEF nothing changes.
    /// </summary>
    public static class AnimalDraft
    {
        private static Action<Thing> addDraftable;
        private static Action<Thing> removeDraftable;
        private static Func<Pawn, bool> isDraftable;

        /// <summary>Animals this mod made draftable; any other source of draftability is left alone.</summary>
        private static readonly HashSet<Pawn> madeDraftable = new HashSet<Pawn>();

        public static bool CanDraft => addDraftable != null;

        public static void Setup()
        {
            Type vef = GenTypes.GetTypeInAnyAssembly("VEF.AnimalBehaviours.StaticCollectionsClass");
            if (vef == null)
            {
                return;
            }
            var add = AccessTools.Method(vef, "AddDraftableAnimalToList");
            var remove = AccessTools.Method(vef, "RemoveDraftableAnimalFromList");
            var check = AccessTools.Method(vef, "IsDraftableAnimal");
            if (add == null || remove == null || check == null)
            {
                Log.Warning("[Animal Xenogerms] Vanilla Expanded Framework's draftable animals changed; animals with pilots or gene abilities can't be drafted.");
                return;
            }
            addDraftable = AccessTools.MethodDelegate<Action<Thing>>(add);
            removeDraftable = AccessTools.MethodDelegate<Action<Thing>>(remove);
            isDraftable = AccessTools.MethodDelegate<Func<Pawn, bool>>(check);
        }

        public static bool ShouldBeDraftable(Pawn pawn) =>
            !pawn.Dead && pawn.Faction != null && pawn.Faction.IsPlayer
            && PilotPatches.HasPilotInside(pawn);

        public static void Sync(Pawn pawn)
        {
            if (addDraftable == null || pawn == null || !AnimalGenes.IsAnimalWithGenes(pawn))
            {
                return;
            }
            if (ShouldBeDraftable(pawn))
            {
                if (!madeDraftable.Contains(pawn))
                {
                    if (isDraftable(pawn))
                    {
                        return;
                    }
                    addDraftable(pawn);
                    madeDraftable.Add(pawn);
                }
                pawn.drafter ??= new Pawn_DraftController(pawn);
                pawn.equipment ??= new Pawn_EquipmentTracker(pawn);
            }
            else if (madeDraftable.Remove(pawn))
            {
                if (pawn.drafter != null && pawn.drafter.Drafted)
                {
                    pawn.drafter.Drafted = false;
                }
                removeDraftable(pawn);
            }
        }
    }

    /// <summary>
    /// VEF's draftable list isn't saved, so it is rebuilt when an animal spawns (also on load). Animals that got
    /// ability genes before they had an ability tracker get their abilities here too, and animals from saves made
    /// before natural genes existed get theirs.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup))]
    public static class Pawn_SpawnSetup_Draft
    {
        public static void Postfix(Pawn __instance)
        {
            if (AnimalGenes.IsAnimalWithGenes(__instance))
            {
                NaturalGenes.Ensure(__instance);
                AnimalAbilities.GrantMissing(__instance);
                AnimalDraft.Sync(__instance);
            }
        }
    }

    /// <summary>Picks up a faction change and the like while the animal is selected.</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Pawn_GetGizmos_Draft
    {
        public static void Prefix(Pawn __instance)
        {
            if (AnimalDraft.CanDraft && AnimalGenes.IsAnimalWithGenes(__instance))
            {
                AnimalDraft.Sync(__instance);
            }
        }
    }
}
