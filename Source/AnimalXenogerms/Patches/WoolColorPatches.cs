using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// Wool from an animal with a hair color gene carries that color, the way vanilla's colored cloth from traders
    /// does (CompColorable). Vanilla already passes the dominant ingredient's color to crafted products that are
    /// colorable (all apparel), so wool sweaters come out in the coat color. This adds CompColorable to wool and to
    /// buildings made from fabric (armchairs, couches...), colors wool when sheared, keeps different colors in
    /// separate stacks, and passes the color to a building when its frame is finished.
    /// </summary>
    public static class WoolColor
    {
        private static readonly HashSet<ThingDef> woolDefs = new HashSet<ThingDef>();

        public static bool IsWool(ThingDef def) => woolDefs.Contains(def);

        /// <summary>Called once at startup.</summary>
        public static void Setup()
        {
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.race != null && AnimalGenes.IsGeneticAnimalRace(def.race))
                {
                    ThingDef wool = def.GetCompProperties<CompProperties_Shearable>()?.woolDef;
                    if (wool != null && woolDefs.Add(wool))
                    {
                        MakeColorable(wool);
                    }
                }
            }
            int buildings = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.category == ThingCategory.Building && def.MadeFromStuff && def.stuffCategories.Contains(StuffCategoryDefOf.Fabric))
                {
                    MakeColorable(def);
                    buildings++;
                }
            }
            Log.Message($"[Animal Xenogerms] Wool colors: {woolDefs.Count} wool types, {buildings} fabric furniture types.");
        }

        private static void MakeColorable(ThingDef def)
        {
            def.comps ??= new List<CompProperties>();
            if (!def.comps.Any(cp => typeof(CompColorable).IsAssignableFrom(cp.compClass)))
            {
                def.comps.Add(new CompProperties { compClass = typeof(CompColorable) });
            }
        }

        /// <summary>
        /// The gene's own color, without the per-animal brightness used for coats, so wool from a whole herd with
        /// the same gene stacks together.
        /// </summary>
        public static Color? For(Pawn pawn)
        {
            if (!AnimalGenes.IsAnimalWithGenes(pawn))
            {
                return null;
            }
            // A coat of the species' own palette leaves the wool as it is, so a herd in its natural shades still
            // gives one kind of wool.
            if (Coats.EntryFor(pawn) != null)
            {
                return null;
            }
            List<Gene> genes = pawn.genes.GenesListForReading;
            for (int i = genes.Count - 1; i >= 0; i--)
            {
                if (genes[i].Active && genes[i].def.hairColorOverride.HasValue && CoatColor.IsCoatColorGene(genes[i].def))
                {
                    return genes[i].def.hairColorOverride.Value.ClampToValueRange(GeneTuning.HairColorValueRange);
                }
            }
            return null;
        }

        /// <summary>Colors freshly sheared wool; inserted right after it is made, before it can merge into a stack.</summary>
        public static Thing ColorGathered(Thing thing, CompHasGatherableBodyResource comp)
        {
            if (comp is CompShearable && IsWool(thing.def) && comp.parent is Pawn pawn)
            {
                Color? color = For(pawn);
                if (color.HasValue)
                {
                    thing.SetColor(color.Value, reportFailure: false);
                }
            }
            return thing;
        }

        public static Color? ColorOf(Thing thing)
        {
            CompColorable comp = (thing as ThingWithComps)?.GetComp<CompColorable>();
            return comp != null && comp.Active ? comp.Color : null;
        }
    }

    [HarmonyPatch(typeof(CompHasGatherableBodyResource), nameof(CompHasGatherableBodyResource.Gathered))]
    public static class CompHasGatherableBodyResource_Gathered
    {
        private static readonly MethodInfo makeThing = AccessTools.Method(typeof(ThingMaker), nameof(ThingMaker.MakeThing), new[] { typeof(ThingDef), typeof(ThingDef) });

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            bool found = false;
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                if (instruction.Calls(makeThing))
                {
                    found = true;
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(WoolColor), nameof(WoolColor.ColorGathered)));
                }
            }
            if (!found)
            {
                Log.Warning("[Animal Xenogerms] CompHasGatherableBodyResource.Gathered changed; sheared wool won't be colored.");
            }
        }
    }

    /// <summary>
    /// CompColorable doesn't stop stacking, so colored wool would merge into plain wool and lose its color.
    /// Only for wool; vanilla colored cloth keeps its vanilla behaviour.
    /// </summary>
    [HarmonyPatch(typeof(ThingComp), nameof(ThingComp.AllowStackWith))]
    public static class ThingComp_AllowStackWith
    {
        public static void Postfix(ThingComp __instance, Thing other, ref bool __result)
        {
            if (!__result || __instance is not CompColorable || !WoolColor.IsWool(__instance.parent.def))
            {
                return;
            }
            Color? mine = WoolColor.ColorOf(__instance.parent);
            Color? theirs = WoolColor.ColorOf(other);
            if (mine.HasValue != theirs.HasValue || (mine.HasValue && !mine.Value.IndistinguishableFrom(theirs.Value)))
            {
                __result = false;
            }
        }
    }

    /// <summary>A building finished from colored wool takes the color of the wool it was built from.</summary>
    [HarmonyPatch(typeof(Frame), nameof(Frame.CompleteConstruction))]
    public static class Frame_CompleteConstruction
    {
        public struct State
        {
            public Color? color;
            public Map map;
            public IntVec3 position;
            public ThingDef built;
        }

        public static void Prefix(Frame __instance, out State __state)
        {
            __state = default;
            ThingDef stuff = __instance.Stuff;
            if (stuff == null || !WoolColor.IsWool(stuff))
            {
                return;
            }
            // Whichever color (or plain wool) makes up most of the frame, like the dominant ingredient of a bill.
            __state.color = __instance.resourceContainer
                .Where(t => t.def == stuff)
                .GroupBy(t => WoolColor.ColorOf(t))
                .OrderByDescending(g => g.Sum(t => t.stackCount))
                .Select(g => g.Key)
                .FirstOrDefault();
            __state.map = __instance.Map;
            __state.position = __instance.Position;
            __state.built = __instance.def.entityDefToBuild as ThingDef;
        }

        public static void Postfix(State __state)
        {
            if (!__state.color.HasValue || __state.map == null || __state.built == null)
            {
                return;
            }
            Thing building = __state.position.GetFirstThing(__state.map, __state.built);
            building?.SetColor(__state.color.Value, reportFailure: false);
        }
    }
}
