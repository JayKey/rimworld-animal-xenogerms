using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using VEF.Abilities;
using VEF.Apparels;
using VanillaPsycastsExpanded.UI;
using Verse;

namespace AnimalXenogerms.VPE
{
    /// <summary>
    /// Psycasts for animals with Vanilla Psycasts Expanded. VPE and VEF give the psycast tab and the ability comp
    /// only to humanlike races; this gives them to every flesh animal race as well. Both stay inert until the animal
    /// has a psylink (the tab hides itself, the comp holds no abilities).
    /// </summary>
    [StaticConstructorOnStartup]
    public static class VPEIntegration
    {
        static VPEIntegration()
        {
            if (!ModsConfig.BiotechActive)
            {
                return;
            }
            new Harmony("jk.animalxenogerms.vpe").PatchAll(typeof(VPEIntegration).Assembly);
            int races = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.race == null || !AnimalGenes.IsGeneticAnimalRace(def.race))
                {
                    continue;
                }
                AddAbilityComp(def);
                AddPsycastTab(def);
                races++;
            }
            Log.Message($"[Animal Xenogerms] Vanilla Psycasts Expanded: psycasts enabled for {races} animal races.");
        }

        /// <summary>Same comp VEF adds to humanlikes (VEF.Abilities.InitializeAbilityComp).</summary>
        private static void AddAbilityComp(ThingDef def)
        {
            def.comps ??= new List<CompProperties>();
            if (def.comps.Any(cp => typeof(CompAbilities).IsAssignableFrom(cp.compClass)))
            {
                return;
            }
            CompProperties_ShieldBubble props = new CompProperties_ShieldBubble
            {
                compClass = typeof(CompAbilities),
                blockRangedAttack = true,
                blockMeleeAttack = false,
                showWhenDrafted = true,
                showOnHostiles = true,
                showOnNeutralInCombat = true,
                shieldTexPath = "Other/ShieldBubble",
                minShieldSize = 1f,
                maxShieldSize = 1.5f,
                shieldColor = new Color(1f, 1f, 1f, 1f),
                EnergyLossPerDamage = 1f,
            };
            def.comps.Add(props);
            props.ResolveReferences(def);
            props.PostLoadSpecial(def);
        }

        private static void AddPsycastTab(ThingDef def)
        {
            Type tab = typeof(ITab_Pawn_Psycasts);
            def.inspectorTabs ??= new List<Type>();
            if (def.inspectorTabs.Contains(tab))
            {
                return;
            }
            def.inspectorTabs.Add(tab);
            def.inspectorTabsResolved ??= new List<InspectTabBase>();
            def.inspectorTabsResolved.Add(InspectTabManager.GetSharedInstance(tab));
        }
    }
}
