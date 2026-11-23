using System;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// Egg laying genes of other mods on animals. Birds and other egg layers carry them as natural genes, and like
    /// every natural gene they can be implanted in any animal. Both genes are written for people: they turn a
    /// vanilla pregnancy into a human egg. An animal that gets pregnant with such a gene would lay a human egg, so
    /// for animals those two steps are skipped and the pregnancy runs as usual. On an animal the gene is then only
    /// a description; an egg layer lays its eggs through its own comp, without a pregnancy.
    /// </summary>
    public static class EggGenePatches
    {
        public static void Apply(Harmony harmony)
        {
            // Vanilla Races Expanded - Saurid, Oviparous: its prefix on Hediff_Pregnant.TickInterval lays the egg.
            Patch(harmony, "VRESaurids.Patch_Hediff_Pregnant_TickInterval", "Prefix", nameof(SkipSauridForAnimals));
            // Vanilla Expanded Framework, HediffComp_HumanEggLayer (Alpha Genes' Egg laying): its postfix on
            // Hediff_Pregnant.PostAdd fertilizes the egg and cancels the pregnancy.
            Patch(harmony, "VEF.Genes.VanillaExpandedFramework_Hediff_Pregnant_PostAdd_Patch", "CauseEggFertilization", nameof(SkipVefForAnimals));
        }

        private static void Patch(Harmony harmony, string typeName, string methodName, string prefix)
        {
            Type type = GenTypes.GetTypeInAnyAssembly(typeName);
            if (type == null)
            {
                return;
            }
            MethodInfo method = AccessTools.Method(type, methodName);
            if (method == null)
            {
                Log.Warning($"[Animal Xenogerms] {typeName}.{methodName} not found; an animal with that mod's egg laying gene may lay a human egg when pregnant.");
                return;
            }
            try
            {
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(EggGenePatches), prefix));
            }
            catch (Exception e)
            {
                Log.Warning($"[Animal Xenogerms] Could not patch {typeName}.{methodName}: {e.Message}");
            }
        }

        // The patched methods are themselves Harmony patches with a parameter called __instance, so the pregnancy
        // is taken by position.
        public static bool SkipSauridForAnimals(Hediff_Pregnant __0, ref bool __result)
        {
            if (__0?.pawn != null && !__0.pawn.RaceProps.Humanlike)
            {
                __result = true;   // run vanilla's tick
                return false;
            }
            return true;
        }

        public static bool SkipVefForAnimals(Hediff_Pregnant __0)
        {
            return __0?.pawn == null || __0.pawn.RaceProps.Humanlike;
        }
    }
}
