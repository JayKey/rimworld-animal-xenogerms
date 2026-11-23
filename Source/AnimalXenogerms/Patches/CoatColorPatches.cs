using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// Hair color genes set an animal's coat color. By default the body texture is repainted in that color
    /// (CoatRecolor). With the setting off, or if repainting fails, the texture is multiplied by the color the way
    /// vanilla tints animals for hediffs, which can darken a coat but not lighten it.
    /// </summary>
    public static class CoatColor
    {
        /// <summary>A gene whose only visual effect is hair color; on animals it becomes the coat color.</summary>
        public static bool IsCoatColorGene(GeneDef g)
        {
            return g.hairColorOverride.HasValue && !g.skinColorBase.HasValue && !g.skinColorOverride.HasValue
                && !g.skinIsHairColor && !g.bodyType.HasValue && g.forcedHeadTypes.NullOrEmpty() && g.forcedHair == null
                && g.hairTagFilter == null && g.beardTagFilter == null && g.fur == null && g.renderNodeProperties.NullOrEmpty()
                && (g.endogeneCategory == EndogeneCategory.None || g.endogeneCategory == EndogeneCategory.HairColor);
        }

        /// <summary>
        /// The color a recolored coat is drawn with. The species' own tint (graphicData.color: brown on a grizzly's
        /// gray texture) gives way to the coat color, so this is white. If something else colors the animal, a
        /// hediff or rot, that color stays.
        /// </summary>
        public static Color DrawTint(Pawn pawn, Graphic drawn)
        {
            PawnKindLifeStage stage = pawn.ageTracker.CurKindLifeStage;
            GraphicData data = pawn.gender == Gender.Female && stage.femaleGraphicData != null ? stage.femaleGraphicData : stage.bodyGraphicData;
            Graphic species = data?.Graphic;
            if (species != null && pawn.TryGetAlternate(out AlternateGraphic alternate, out _))
            {
                species = alternate.GetGraphic(stage.bodyGraphicData.Graphic);
            }
            return species == null || drawn.Color.IndistinguishableFrom(species.Color) ? Color.white : drawn.Color;
        }

        /// <summary>
        /// Coat tint from the pawn's active hair color gene, or null. Also null when that gene is the species' own
        /// color or one of its vanilla looks (Coats.cs): the animal then shows vanilla's texture as it is.
        /// </summary>
        public static Color? For(Pawn pawn)
        {
            CoatEntry natural = Coats.EntryFor(pawn);
            if (natural != null && !natural.Repainted)
            {
                return null;
            }
            List<Gene> genes = pawn.genes.GenesListForReading;
            // Vanilla leaves one hair color gene active and overrides the rest; xenogenes come after endogenes.
            for (int i = genes.Count - 1; i >= 0; i--)
            {
                GeneDef def = genes[i].def;
                if (!genes[i].Active || !def.hairColorOverride.HasValue)
                {
                    continue;
                }
                Color color = def.hairColorOverride.Value;
                if (def.randomBrightnessFactor != 0f)
                {
                    // Per animal and stable across reloads, without storing anything.
                    color *= 1f + Rand.RangeSeeded(-def.randomBrightnessFactor, def.randomBrightnessFactor, pawn.thingIDNumber);
                }
                return color.ClampToValueRange(GeneTuning.HairColorValueRange);
            }
            return null;
        }
    }

    /// <summary>
    /// Vanilla draws some species in several looks and picks one by the animal's id. For an animal with a color
    /// gene the gene picks: the look that belongs to it, or the base texture for a color that gets repainted.
    /// </summary>
    [HarmonyPatch(typeof(PawnGraphicUtils), nameof(PawnGraphicUtils.TryGetAlternate))]
    public static class PawnGraphicUtils_TryGetAlternate
    {
        public static bool Prefix(Pawn pawn, ref AlternateGraphic ag, ref int index, ref bool __result)
        {
            if (!Coats.TryLook(pawn, out int variant))
            {
                return true;
            }
            ag = variant >= 0 ? pawn.kindDef.alternateGraphics[variant] : null;
            index = variant;
            __result = ag != null;
            return false;
        }
    }

    [HarmonyPatch(typeof(PawnRenderNode_AnimalPart), nameof(PawnRenderNode_AnimalPart.GraphicFor))]
    public static class PawnRenderNode_AnimalPart_GraphicFor
    {
        public static void Postfix(Pawn pawn, ref Graphic __result)
        {
            if (__result == null || !AnimalGenes.IsAnimalWithGenes(pawn)
                || pawn.Drawer.renderer.CurRotDrawMode == RotDrawMode.Dessicated)
            {
                return;
            }
            Color? coat = CoatColor.For(pawn);
            if (!coat.HasValue)
            {
                return;
            }
            Color tint = CoatColor.DrawTint(pawn, __result);
            Graphic repainted = AnimalXenogermsMod.Settings.repaintCoats ? CoatRecolor.TryGet(__result, coat.Value, tint) : null;
            __result = repainted ?? __result.GetColoredVersion(__result.Shader, tint * coat.Value, __result.ColorTwo * coat.Value);
        }
    }

    /// <summary>
    /// Vanilla stores the hair color in pawn.story, which animals don't have. Skip only that store; the rest of the
    /// method still runs, including overriding conflicting hair color genes so only one stays active.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_GeneTracker), "Notify_GenesChanged")]
    public static class Pawn_GeneTracker_Notify_GenesChanged
    {
        private static readonly MethodInfo setHairColor = AccessTools.PropertySetter(typeof(Pawn_StoryTracker), nameof(Pawn_StoryTracker.HairColor));

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int replaced = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(setHairColor))
                {
                    replaced++;
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Pawn_GeneTracker_Notify_GenesChanged), nameof(SetHairColor)))
                        .WithLabels(instruction.labels).WithBlocks(instruction.blocks);
                    continue;
                }
                yield return instruction;
            }
            if (replaced == 0)
            {
                Log.Warning("[Animal Xenogerms] Pawn_GeneTracker.Notify_GenesChanged no longer sets HairColor; hair color genes on animals may fail.");
            }
        }

        public static void SetHairColor(Pawn_StoryTracker story, Color color)
        {
            if (story != null)
            {
                story.HairColor = color;
            }
        }

        public static void Postfix(Pawn_GeneTracker __instance, GeneDef addedOrRemovedGene)
        {
            if (addedOrRemovedGene.hairColorOverride.HasValue && AnimalGenes.IsAnimalWithGenes(__instance.pawn))
            {
                __instance.pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            }
        }
    }

    /// <summary>Called right after the hair color store; it also writes pawn.story.</summary>
    [HarmonyPatch(typeof(Pawn_GeneTracker), "EnsureCorrectSkinColorOverride")]
    public static class Pawn_GeneTracker_EnsureCorrectSkinColorOverride
    {
        public static bool Prefix(Pawn_GeneTracker __instance) => __instance.pawn.story != null;
    }
}
