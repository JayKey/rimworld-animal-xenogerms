using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using VanillaPsycastsExpanded;
using VanillaPsycastsExpanded.UI;
using VEF.Abilities;
using Ability = VEF.Abilities.Ability;
using AbilityDef = VEF.Abilities.AbilityDef;
using Verse;

namespace AnimalXenogerms.VPE
{
    /// <summary>Psycasts animals must not use: they throw or misbehave with an animal caster (docs/audit-vpe.md).</summary>
    public class AnimalPsycastRulesDef : Def
    {
        public List<string> deniedForAnimals = new List<string>();

        private HashSet<string> denied;

        public static AnimalPsycastRulesDef Rules => DefDatabase<AnimalPsycastRulesDef>.GetNamed("AnimalXenogerms_PsycastRules");

        public bool Denies(AbilityDef def) => (denied ??= new HashSet<string>(deniedForAnimals)).Contains(def.defName);
    }

    public static class AnimalCasters
    {
        public static bool IsAnimal(Pawn pawn) => pawn != null && !pawn.RaceProps.Humanlike;

        public static bool IsPlayerAnimal(Pawn pawn) => IsAnimal(pawn) && pawn.Faction == Faction.OfPlayer;
    }

    /// <summary>
    /// VEF shows ability gizmos only to IsColonistPlayerControlled, which needs a humanlike. Show them on a player's
    /// animal the way colonists get them: when drafted, or always for abilities marked showUndrafted.
    /// </summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.ShowGizmoOnPawn))]
    public static class Ability_ShowGizmoOnPawn
    {
        public static void Postfix(Ability __instance, ref bool __result)
        {
            Pawn pawn = __instance.pawn;
            if (__result || !AnimalCasters.IsPlayerAnimal(pawn) || pawn.Downed || !(pawn.Drafted || __instance.def.showUndrafted))
            {
                return;
            }
            __result = __instance.AbilityModExtensions.TrueForAll(x => x.ShowGizmoOnPawn(pawn));
        }
    }

    /// <summary>
    /// For non-colonists VEF autocasts every eligible ability and ignores the player's toggle. A player's animal
    /// follows the toggle like a colonist; the AI then casts through VEF's attack-verb hook when the animal fights.
    /// </summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.AutoCast), MethodType.Getter)]
    public static class Ability_AutoCast
    {
        public static void Postfix(Ability __instance, ref bool __result)
        {
            Pawn pawn = __instance.pawn;
            if (!AnimalCasters.IsAnimal(pawn))
            {
                return;
            }
            if (AnimalPsycastRulesDef.Rules.Denies(__instance.def))
            {
                __result = false;
            }
            else if (pawn.Faction == Faction.OfPlayer)
            {
                __result = __instance.autoCast && pawn.Spawned;
            }
        }
    }

    /// <summary>Denied psycasts stay visible on an animal but disabled, with the reason.</summary>
    [HarmonyPatch(typeof(Ability), nameof(Ability.IsEnabledForPawn))]
    public static class Ability_IsEnabledForPawn
    {
        public static void Postfix(Ability __instance, ref bool __result, ref string reason)
        {
            if (__result && AnimalCasters.IsAnimal(__instance.pawn) && AnimalPsycastRulesDef.Rules.Denies(__instance.def))
            {
                __result = false;
                reason = "AXG_PsycastNotForAnimals".Translate();
            }
        }
    }

    /// <summary>
    /// Archotechist requires a backstory and reads pawn.story unguarded on every psycast check. An animal has no
    /// backstory, so it simply doesn't qualify for that path.
    /// </summary>
    [HarmonyPatch(typeof(PsycasterPathDef), "PawnHasCorrectBackstory")]
    public static class PsycasterPathDef_PawnHasCorrectBackstory
    {
        public static bool Prefix(PsycasterPathDef __instance, Pawn pawn, ref bool __result)
        {
            if (pawn.story != null || __instance.requiredBackstoriesAny.NullOrEmpty())
            {
                return true;
            }
            __result = false;
            return false;
        }
    }

    /// <summary>The psycasts tab prints pawn.Name, which unnamed animals don't have.</summary>
    [HarmonyPatch(typeof(ITab_Pawn_Psycasts), "FillTab")]
    public static class ITab_Pawn_Psycasts_FillTab
    {
        private static readonly MethodInfo getName = AccessTools.PropertyGetter(typeof(Pawn), nameof(Pawn.Name));

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(getName))
                {
                    yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call,
                        AccessTools.Method(typeof(ITab_Pawn_Psycasts_FillTab), nameof(NameOrLabel))).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
                    continue;
                }
                yield return instruction;
            }
        }

        public static Name NameOrLabel(Pawn pawn) => pawn.Name ?? new NameSingle(pawn.LabelShortCap);
    }
}
