using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// Big and Small code that assumes a humanlike, patched by reflection when the mod is loaded.
    /// GeneHelpers.RefreshAllGenes runs when one of its conditional genes switches on or off and walks
    /// pawn.story.traits without a null check; on an animal it threw every few ticks and never finished, so the
    /// same switch was retried forever. Here an animal gets an empty trait set to walk, and an ability tracker if a
    /// gene brings abilities.
    /// </summary>
    public static class BigAndSmallPatches
    {
        private static readonly FieldInfo storyField = AccessTools.Field(typeof(Pawn), nameof(Pawn.story));
        private static readonly FieldInfo traitsField = AccessTools.Field(typeof(Pawn_StoryTracker), nameof(Pawn_StoryTracker.traits));
        private static readonly FieldInfo abilitiesField = AccessTools.Field(typeof(Pawn), nameof(Pawn.abilities));

        private static readonly TraitSet noTraits = new TraitSet(null);

        public static void Apply(Harmony harmony)
        {
            Type helpers = GenTypes.GetTypeInAnyAssembly("BigAndSmall.GeneHelpers");
            if (helpers == null)
            {
                return;
            }
            MethodInfo refresh = AccessTools.Method(helpers, "RefreshAllGenes");
            if (refresh == null)
            {
                Log.Warning("[Animal Xenogerms] Big and Small's GeneHelpers.RefreshAllGenes not found; its conditional genes may throw errors on animals.");
                return;
            }
            harmony.Patch(refresh, transpiler: new HarmonyMethod(typeof(BigAndSmallPatches), nameof(RefreshTranspiler)));
        }

        public static IEnumerable<CodeInstruction> RefreshTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            int traits = 0;
            for (int i = 0; i < codes.Count; i++)
            {
                // pawn.story.traits -> TraitsOf(pawn)
                if (codes[i].LoadsField(storyField) && i + 1 < codes.Count && codes[i + 1].LoadsField(traitsField))
                {
                    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call, AccessTools.Method(typeof(BigAndSmallPatches), nameof(TraitsOf)))
                        .MoveLabelsFrom(codes[i]).MoveBlocksFrom(codes[i]);
                    i++;
                    traits++;
                }
                // pawn.abilities -> AbilitiesOf(pawn)
                else if (codes[i].LoadsField(abilitiesField))
                {
                    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call, AccessTools.Method(typeof(BigAndSmallPatches), nameof(AbilitiesOf)))
                        .MoveLabelsFrom(codes[i]).MoveBlocksFrom(codes[i]);
                }
                else
                {
                    yield return codes[i];
                }
            }
            if (traits == 0)
            {
                Log.Warning("[Animal Xenogerms] Big and Small's GeneHelpers.RefreshAllGenes changed; its conditional genes may throw errors on animals.");
            }
        }

        public static TraitSet TraitsOf(Pawn pawn) => pawn.story?.traits ?? noTraits;

        public static Pawn_AbilityTracker AbilitiesOf(Pawn pawn)
        {
            if (pawn.abilities == null)
            {
                AnimalAbilities.EnsureTracker(pawn);
            }
            return pawn.abilities;
        }
    }
}
