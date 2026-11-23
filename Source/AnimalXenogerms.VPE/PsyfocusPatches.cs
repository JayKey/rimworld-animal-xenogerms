using HarmonyLib;
using RimWorld;
using Verse;

namespace AnimalXenogerms.VPE
{
    /// <summary>
    /// Animals can't meditate, so a psylinked animal regains psyfocus on its own: slowly all the time and faster
    /// while asleep. Both are fractions of its meditation rate (MeditationFocusGain, which psychic genes raise),
    /// set in the mod settings. Vanilla's psyfocus fall still applies, so the level settles where the two meet.
    /// </summary>
    [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.PsychicEntropyTrackerTickInterval))]
    public static class Pawn_PsychicEntropyTracker_TickInterval
    {
        private const int Interval = 150;

        public static void Postfix(Pawn_PsychicEntropyTracker __instance, int delta)
        {
            Pawn pawn = __instance.Pawn;
            if (pawn.RaceProps.Humanlike || !pawn.IsHashIntervalTick(Interval, delta) || !__instance.NeedsPsyfocus)
            {
                return;
            }
            AnimalXenogermsSettings settings = AnimalXenogermsMod.Settings;
            float factor = pawn.Awake() ? settings.psyfocusAwakeFactor : settings.psyfocusAsleepFactor;
            if (factor > 0f)
            {
                __instance.OffsetPsyfocusDirectly(MeditationUtility.PsyfocusGainPerTick(pawn) * factor * Interval);
            }
        }
    }
}
