using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AnimalXenogerms.Patches
{
    /// <summary>
    /// Big and Small's pilot genes (Pilotable, Second-skin pilotable, Operator required, Operator assistable) on
    /// animals. Their "Piloted" hediff assumes a humanlike body: it reads story, skills, ideology and the ability
    /// tracker. Those parts are skipped for animals; the pilot still sits inside and changes consciousness. While a
    /// player pilot is inside, the animal can be drafted (AnimalDraft.cs), and
    /// it gets an eject button (the hediff's eject ability needs an ability tracker animals don't have).
    /// Applied by reflection, only when Big and Small is loaded.
    /// </summary>
    public static class PilotPatches
    {
        private static Type pilotedType;
        private static Func<Hediff, float> baseCapacity;
        private static Action<Hediff, bool> removePilots;

        private static readonly Dictionary<GeneDef, bool> pilotGenes = new Dictionary<GeneDef, bool>();

        public static bool Active => pilotedType != null;

        /// <summary>A gene whose Big and Small extension adds a Piloted hediff.</summary>
        public static bool IsPilotGene(GeneDef gene)
        {
            if (pilotedType == null || gene.modExtensions == null)
            {
                return false;
            }
            if (!pilotGenes.TryGetValue(gene, out bool result))
            {
                foreach (DefModExtension ext in gene.modExtensions)
                {
                    if (ext.GetType().FullName != "BigAndSmall.PawnExtension"
                        || Traverse.Create(ext).Field("applyBodyHediff").GetValue() is not System.Collections.IEnumerable list)
                    {
                        continue;
                    }
                    foreach (object entry in list)
                    {
                        if (Traverse.Create(entry).Field("hediff").GetValue() is HediffDef h && h.hediffClass != null && pilotedType.IsAssignableFrom(h.hediffClass))
                        {
                            result = true;
                        }
                    }
                }
                pilotGenes[gene] = result;
            }
            return result;
        }

        public static void Apply(Harmony harmony)
        {
            pilotedType = GenTypes.GetTypeInAnyAssembly("BigAndSmall.Piloted");
            if (pilotedType == null)
            {
                return;
            }
            var baseCapacityGetter = AccessTools.PropertyGetter(pilotedType, "BaseCapacity");
            var removePilotsMethod = AccessTools.Method(pilotedType, "RemovePilots", new[] { typeof(bool) });
            baseCapacity = h => (float)baseCapacityGetter.Invoke(h, null);
            removePilots = (h, mayRemove) => removePilotsMethod.Invoke(h, new object[] { mayRemove });

            Prefix(harmony, AccessTools.PropertyGetter(pilotedType, "MaxCapacity"), nameof(MaxCapacityPrefix));
            Prefix(harmony, AccessTools.Method(pilotedType, "InheritPilotSkills"), nameof(SkillsPrefix));
            Prefix(harmony, AccessTools.Method(pilotedType, "InheritPilotTraits"), nameof(TraitsPrefix));
            Prefix(harmony, AccessTools.Method(pilotedType, "InheritTargetTraits"), nameof(TraitsPrefix));
            Prefix(harmony, AccessTools.Method(pilotedType, "InheritRelationships"), nameof(RelationshipsPrefix));
            Postfix(harmony, AccessTools.Method(pilotedType, "AddPilot"), nameof(SyncPostfix));
            Postfix(harmony, removePilotsMethod, nameof(SyncPostfix));

            // The eject ability: animals have no ability tracker, so the comp would throw while the hediff is made.
            Type giveAbilities = GenTypes.GetTypeInAnyAssembly("BigAndSmall.GiveAbilitiesComp");
            if (giveAbilities != null)
            {
                Prefix(harmony, AccessTools.Method(giveAbilities, "ApplyAbilities"), nameof(AbilitiesPrefix));
                Prefix(harmony, AccessTools.Method(giveAbilities, "RemoveAbilities"), nameof(AbilitiesPrefix));
            }
        }

        private static void Prefix(Harmony harmony, System.Reflection.MethodBase method, string patch)
        {
            if (method == null)
            {
                Log.Warning($"[Animal Xenogerms] Big and Small pilot code changed ({patch}); pilot genes on animals may misbehave.");
                return;
            }
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(PilotPatches), patch));
        }

        private static void Postfix(Harmony harmony, System.Reflection.MethodBase method, string patch)
        {
            if (method == null)
            {
                Log.Warning($"[Animal Xenogerms] Big and Small pilot code changed ({patch}); pilot genes on animals may misbehave.");
                return;
            }
            harmony.Patch(method, postfix: new HarmonyMethod(typeof(PilotPatches), patch));
        }

        // Vanilla's version reads pawn.story for a warcasket trait.
        public static bool MaxCapacityPrefix(Hediff __instance, ref float __result)
        {
            Pawn pawn = __instance.pawn;
            if (pawn == null || pawn.story != null)
            {
                return true;
            }
            __result = baseCapacity(__instance) * pawn.BodySize;
            return false;
        }

        public static bool SkillsPrefix(Pawn source, Pawn target) => source?.skills != null && target?.skills != null;

        public static bool TraitsPrefix(Hediff __instance, Pawn pilot) => __instance.pawn?.story != null && pilot?.story != null;

        /// <summary>Between a person and an animal only the faction passes over, no ideology, relations or memories.</summary>
        public static bool RelationshipsPrefix(Pawn pilot, Pawn target)
        {
            if (pilot == null || target == null || (pilot.RaceProps.Humanlike && target.RaceProps.Humanlike))
            {
                return true;
            }
            if (pilot.Faction != null && pilot.Faction != target.Faction && !target.Dead)
            {
                target.SetFaction(pilot.Faction);
            }
            return false;
        }

        // Animals get our eject button instead; an animal with gene abilities has a tracker, but the ability would
        // show up twice.
        public static bool AbilitiesPrefix(HediffComp __instance)
        {
            Pawn pawn = __instance.parent?.pawn;
            return pawn?.abilities != null && !AnimalGenes.IsAnimalWithGenes(pawn);
        }

        public static void SyncPostfix(Hediff __instance) => AnimalDraft.Sync(__instance.pawn);

        public static bool HasPilotInside(Pawn pawn)
        {
            Hediff piloted = PilotedHediff(pawn);
            return piloted != null && HasPilot(piloted);
        }

        public static Hediff PilotedHediff(Pawn pawn)
        {
            if (pilotedType == null || pawn?.health?.hediffSet == null)
            {
                return null;
            }
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (pilotedType.IsInstanceOfType(hediffs[i]))
                {
                    return hediffs[i];
                }
            }
            return null;
        }

        public static bool HasPilot(Hediff piloted)
        {
            ThingOwner inside = (piloted as IThingHolder)?.GetDirectlyHeldThings();
            if (inside == null)
            {
                return false;
            }
            for (int i = 0; i < inside.Count; i++)
            {
                if (inside[i] is Pawn)
                {
                    return true;
                }
            }
            return false;
        }

        public static void Eject(Pawn pawn)
        {
            Hediff piloted = PilotedHediff(pawn);
            if (piloted == null)
            {
                return;
            }
            removePilots(piloted, true);
            if (!pawn.Dead)
            {
                pawn.stances?.stunner?.StunFor(Rand.Range(80, 240), pawn);
            }
        }
    }

    /// <summary>Eject button for a player animal with a pilot inside.</summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Pawn_GetGizmos_Pilot
    {
        private static AbilityDef ejectDef;
        private static bool looked;

        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            foreach (Gizmo gizmo in __result)
            {
                yield return gizmo;
            }
            if (!PilotPatches.Active || __instance.Faction == null || !__instance.Faction.IsPlayer || !AnimalGenes.IsAnimalWithGenes(__instance))
            {
                yield break;
            }
            Hediff piloted = PilotPatches.PilotedHediff(__instance);
            if (piloted == null || !PilotPatches.HasPilot(piloted))
            {
                yield break;
            }
            if (!looked)
            {
                ejectDef = DefDatabase<AbilityDef>.GetNamedSilentFail("BS_EjectPilot");
                looked = true;
            }
            Pawn pawn = __instance;
            yield return new Command_Action
            {
                defaultLabel = ejectDef != null ? ejectDef.LabelCap.ToString() : "AXG_EjectPilot".Translate().ToString(),
                defaultDesc = ejectDef != null ? ejectDef.description : "AXG_EjectPilot_Desc".Translate().ToString(),
                icon = ejectDef?.uiIcon ?? BaseContent.BadTex,
                action = () => PilotPatches.Eject(pawn),
            };
        }
    }
}
