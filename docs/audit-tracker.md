# Audit: Pawn_GeneTracker on animals (RimWorld 1.7)

Source root: `scratchpad/src` (decompiled). XML: `RimWorld/Data/{Core,Biotech,Odyssey}/Defs`.
Every finding below is **VERIFIED** (I read the code/XML) unless it says **UNSURE**.

---

## 0. Executive summary

* With a gene whitelist enforced at `AddGene`, an animal tracker is **safe**. Tracker construction, ExposeData/PostLoad, ticks, gizmos, SpecialDisplayStats, Notify_PawnDied and XenotypeLabel never dereference `story`/`skills`/`style` unconditionally.
* All crash paths are **gene-property dependent**, mostly in `Notify_GenesChanged` (cosmetic properties → `pawn.story.*`) and in `AddGene`/`RemoveGene` (`passionMod` → `pawn.skills.*`).
* `statOffsets`, `statFactors`, `conditionalStatAffecters`, `capMods`, `damageFactors`, `painOffset/painFactor`, `makeImmuneTo`, `hediffGiversCannotGive`, `preventPermanentWounds`, `sterilize`, `disablesNeeds`, `waterCellCost`, `immuneToVacuumBurns` and **metabolism (`biostatMet`) → food fall rate** all apply to any pawn with `pawn.genes != null`. None of them has a Humanlike check.
* Gene properties that are silently ignored on animals because of a Humanlike gate or a missing tracker: `biologicalAgeTickFactorFromAgeCurve` (Ageless), `immuneToToxGasExposure`, `forcedTraits`, `suppressedTraits`, `abilities`, `disabledWorkTags`, `aptitudes`, Fertility stat, mood/social properties and gene render nodes.
* Vanilla `GenerateGenes` (melanin/hair endogenes) runs only in the Humanlike branch of PawnGenerator, so animals start with an empty tracker. **Do not** add melanin or hair-color endogenes: they NRE because their branches in Notify_GenesChanged are not even Biotech-gated.
* The tracker does not survive old saves on its own. `BackCompatibilityConverter_1_3` creates it only for Humanlike, so the mod needs a load-time creation path.

---

## 1. Pawn_GeneTracker.cs (RimWorld/Pawn_GeneTracker.cs)

### 1a. Paths reached for ANY gene / always (all safe on animals)

| Location | What | Animal-safe? |
|---|---|---|
| ctor L470-477 | stores pawn only | yes |
| `Xenotype` L64 | `xenotype ?? Baseliner` | yes |
| `XenotypeLabel`/`LabelCap` L68-80 | Xenotype.label / xenotypeName | yes (shows "baseliner") |
| `CustomXenotype` L82-105 | iterates `customXenotypeDatabase`, `GeneUtility.PawnIsCustomXenotype` | no crash. **Edge case:** if an animal's xenogenes or endogenes exactly match a player custom xenotype, `IsBaseliner()` becomes false. `Pawn.DescriptionFlavor` (Pawn.cs:1030-1052) and `DescriptionHyperlinks` (L1063) then show a xenotype for the animal. |
| `ExposeData` L1317-1345 | deep-saves lists, PostLoadInit sets `xenotype = Baseliner`, `RecacheNeeds()` | yes |
| `AddGene(GeneDef,bool)` L670-681 → `GeneMaker.MakeGene` (GeneMaker.cs:8-16) | `Find.UniqueIDsManager`, `PostMake()` | yes (needs a running Game) |
| `AddGene(Gene,bool)` L683-742 | always: `CheckForOverrides()` L700, `Notify_GenesChanged` L736, `gene.PostAdd()` L739 | see 1b |
| `CheckForOverrides` L778-811 | `pawn.skills?.DirtyAptitudes()` L809, `pawn.Notify_DisabledWorkTypesChanged()` L810. The latter uses `workSettings?` and `skills?` (Pawn.cs:4544-4551). | yes |
| `Notify_GenesChanged` tail L1028-1044 | `RecacheNeeds`, `pawn.needs?.AddOrRemoveNeedsAsAppropriate()`, `pawn.health.hediffSet.DirtyCache()`, cache clears, `skills?`, `Notify_DisabledWorkTypesChanged` | yes |
| `Notify_GenesChanged` L1046-1049 | `pawn.Drawer.renderer.SetAllGraphicsDirty()` only if a cosmetic branch set `flag` | yes (Drawer is lazy) |
| `GeneTrackerTick` L821-841 / `GeneTrackerTickInterval` L843-867 | ticks active genes. L863 calls `LessonAutoActivator` only if Xenotype ≠ Baseliner. Called from Pawn.cs:1600/1700 with no race gate. | yes (keep the xenotype Baseliner) |
| `GetGizmos` L893-911 | per-gene; base Gene returns null | yes |
| `SpecialDisplayStats` L1293-1315 | per-gene; only Gene_Deathrest yields | yes |
| `Notify_PawnDied` L1134-1141 | per-gene | yes |
| `FactorForDamage` L1185, `AddictionChanceFactor` L1216, `HediffGiversCanGive` L1239, `GetSoundOverrideFromGenes` L1256, `PainOffset/PainFactor/BiologicalAgeTickFactor/...` L161-468 | pure gene-def reads (`BiologicalAgeTickFactor` reads `pawn.ageTracker`) | yes |
| `RemoveGene` L744-776 | `CheckForOverrides`, `abilities` guarded, `story?` guarded | yes except `passionMod` (below) |

### 1b. Property-gated null dereferences (crash on animals)

| Line(s) | Gene property that triggers it | Deref | Biotech-gated? |
|---|---|---|---|
| AddGene L717-722 | `passionMod` (Aptitude*_Terrible/_Remarkable, PassionDrop_*) | `pawn.skills.GetSkill` **NRE** | yes |
| RemoveGene L765-769 | `passionMod` | `pawn.skills.GetSkill` **NRE** | yes |
| Notify_GenesChanged L918-931 | `skinIsHairColor` | `pawn.story.skinColorOverride`/`HairColor` **NRE** | yes |
| L932-943 | `hairColorOverride` (Hair_* endogenes) | `pawn.story.HairColor` **NRE**, then EnsureCorrectSkinColorOverride | **NO** (runs even without Biotech) |
| L944-949 | `skinColorBase` (Skin_Melanin1-9) | `pawn.story.SkinColorBase` **NRE** | **NO** |
| L952-970 | `skinColorOverride` (Skin_* cosmetic) | `pawn.story.skinColorOverride` **NRE** | yes |
| L929/941/968 → `EnsureCorrectSkinColorOverride` L1076-1108 | any of the three above | L1102/L1106 `pawn.story.*` **NRE** | yes |
| L971-983 | `bodyType` (Body_Fat/Hulk/Standard/Thin) and non-juvenile | `pawn.story.bodyType`, `PawnGenerator.GetBodyTypeFor` **NRE** | yes |
| L984-999 | `forcedHeadTypes` (Furskin, Head_Gaunt, Jaw_Heavy) | `pawn.story.TryGetRandomHeadFromSet` **NRE** | yes |
| L1000-1004 | `forcedHair` or `hairTagFilter` (Hair_BaldOnly/LongOnly/ShortOnly) | `pawn.story.hairDef` in the condition **NRE** | yes |
| L1005-1009 | `beardTagFilter` | guarded by `pawn.style != null`, so safe (no effect) | yes |
| L1010-1022 | `fur` (Furskin) | `pawn.story.furDef` **NRE** | yes |
| L1029-1032 | `soundCall` (VoicePig/VoiceRoar) | `PawnComponentsUtility.AddAndRemoveDynamicComponents`, safe | yes |
| AddGene L701-707 | `abilities` | guarded `pawn.abilities != null`. Animals have no ability tracker (RaceProperties.cs:281-289 `ShouldHaveAbilityTracker` = Humanlike or mech; `AddComponentsForSpawn` only Humanlike/mech, PawnComponentsUtility.cs:187-190), so this is silently a no-op. | yes |
| AddGene L708-716 | `forcedTraits` | guarded `pawn.story != null`, so a no-op | yes |
| AddGene L724-734 | `disabledWorkTags & Violent` | `pawn.equipment?.Primary`, safe | yes |
| RemoveGene L761-764 | `forcedTraits`/`suppressedTraits` | `pawn.story?.`, safe | yes |

### 1c. Other humanlike-only members (not reached for animals in vanilla)

* `StyleItemAllowed` L1155: `pawn.style.CanWantBeard` NRE. Its only caller is PawnStyleItemChooser.cs:80 (style choice, humanlike).
* `InitializeGenesFromOldSave` L1285: `pawn.story` NRE. This is back-compat for humanlike only.
* `Debug_AddAllGenes` L1383-1409 bypasses AddGene, calls `Notify_GenesChanged` for every def including Furskin/Body_*/Skin_*, so it would NRE on an animal (dev only).
* `SetXenotype` L479-494 is safe, but leave animals Baseliner (see 1a and Pawn.cs:3717 "Race (xenotype)" stat entry).

---

## 2. Gene base class (Verse/Gene.cs)

| Member | Lines | Notes |
|---|---|---|
| `Active` | 24-42 | `pawn.ageTracker.AgeBiologicalYears < def.minAgeActive` → inactive. Animals are often <3 years old, so genes with `minAgeActive` (Hemogenic/HemogenDrain/Deathrest/Bloodfeeder/Coagulate = 3, KillThirst/ChemicalDependency = 13) would be inactive. None are on the whitelist. Also checks `mutant.Def.disablesGenes`. |
| `PostAdd`/`PostRemove` | 67-81 | `if (def.HasDefinedGraphicProperties) pawn.Drawer.renderer.SetAllGraphicsDirty()`. Safe. |
| `Tick` | 83 | empty |
| `TickInterval` | 87-93 | runs only if `def.mentalBreakMtbDays > 0 && mentalBreakDef != null` (FireTerror only). Calls MentalBreakWorker on the animal, so blacklist. |
| `Notify_PawnDied` | 138-144 | `deathHistoryEvent` (Bloodfeeder only) records a history event, so blacklist. |
| `NewPassionForOnRemoval` | 103 | takes SkillRecord; only from RemoveGene passionMod path |
| `ExposeData` | 165-172 | safe |
| Others | | `GetGizmos`/`SpecialDisplayStats` return null; `Reset`/`Notify_NewColony`/`Notify_IngestedThing` empty |

Gene render nodes are **never added to animals**: `DynamicPawnRenderNodeSetup_Genes.HumanlikeOnly => true` (DynamicPawnRenderNodeSetup_Genes.cs:8) and `PawnRenderTree.SetupDynamicNodes` skips such setups for non-humanlike (PawnRenderTree.cs:378).

---

## 3. Gene subclasses

| Class | File | Verdict |
|---|---|---|
| `Gene_Clotting` | Verse/Gene_Clotting.cs | **SAFE.** Every 360 ticks it tends bleeding hediffs; only `pawn.health`. |
| `Gene_Healing` | Verse/Gene_Healing.cs | **SAFE.** `HediffComp_HealPermanentWounds.TryHealRandomPermanentWound` (HediffComp_HealPermanentWounds.cs:33-43) uses only health and a message. |
| `Gene_PollutionRush` | Verse/Gene_PollutionRush.cs | **SAFE.** PostRemove removes the hediff. Trigger: PollutionUtility.cs:83-114 (`StimulatedByPollution`, no race gate). |
| `Gene_Deathless` | Verse/Gene_Deathless.cs | Code-safe (`health.CheckForStateChange`). The behavior lives in Sanguophage machinery (Pawn_HealthTracker.cs:529, SanguophageUtility, ExecutionUtility, Hediff.cs:506). **UNSURE** on animals (risk of a perpetually downed animal), so blacklist. |
| `Gene_ChemicalDependency` | Verse/Gene_ChemicalDependency.cs | Code-safe (health only), but minAgeActive 13 and drug-seeking AI is humanlike. **Blacklist.** |
| `Gene_Bloodfeeder` | Verse/Gene_Bloodfeeder.cs | PostAdd uses `pawn.guest`, guarded. Ability-based. **Blacklist.** |
| `Gene_PsychicBonding` | Verse/Gene_PsychicBonding.cs | Needs, thoughts, mental breaks, humanlike partner. **Blacklist.** |
| `Gene_Resource` / `Gene_Hemogen` / `Gene_HemogenDrain` | RimWorld/Gene_Resource.cs, Gene_Hemogen.cs, Gene_HemogenDrain.cs | Resource gizmos plus hemogen ecosystem (jobs, alerts, caravan needs). **Blacklist.** |
| `Gene_Deathrest` | RimWorld/Gene_Deathrest.cs | Needs `Need_Deathrest`, which animals never get (NeedDef `Deathrest` minIntelligence ToolUser, Biotech Needs.xml:12). Beds/buildings. **Blacklist.** |

---

## 4. How gene effects are applied (consumer side)

### 4a. Stats: no humanlike checks (VERIFIED)

* `StatWorker.GetValueUnfinalized` handles offsets at **StatWorker.cs:185-206** (`statOffsets` + `conditionalStatAffecters`) and factors at **L273-294** (`statFactors` + conditionals). Both are gated only on `ModsConfig.BiotechActive && pawn.genes != null`. The explanation text is at L620+.
* There are no `immutable` stats in Core; stat caching is per-call (`cacheStaleAfterTicks`), so gene changes are picked up.
* `ConditionalStatAffecter_Unclothed.Applies` (Verse/ConditionalStatAffecter_Unclothed.cs) returns **true** when `pawn.apparel == null`, so animals always count as unclothed. NakedSpeed then gives a permanent +0.1 MoveSpeed at met +2 (exploit).
* `ConditionalStatAffecter_InSunlight` works by position (fine for animals).
* `StatPart_Genes` (Core Stats_Basics_General.xml:72) applies only to Genepack market value.

### 4b. Metabolism → hunger (VERIFIED, applies to animals)

* **RimWorld/Need_Food.cs:119-157 `FoodFallPerTickAssumingCategory`**, block at L135-145: `if (ModsConfig.BiotechActive && pawn.genes != null)`, sum `def.biostatMet` over genes with `!Overridden`, then `num *= GeneTuning.MetabolismToFoodConsumptionFactorCurve.Evaluate(sum)`.
  * The curve (GeneTuning.cs:17-22) maps -5→2.25, 0→1, +5→0.5 and clamps outside that range.
  * The sum is not gated on `Active`, so genes made inactive by `minAgeActive` still count.
  * Need_Food is used by animals, so this works for any pawn with a tracker.
* Display: RaceProperties.cs:764-779 (hunger explanation, `p.genes != null`).
* `StatPart_MetabolismTotal`/`StatPart_BiostatTotal` (gated `pawn.genes != null`) exist but are **not referenced by any vanilla Def** (grep of Data/*/Defs).

### 4c. Other consumers

| Property | Consumer | Animal? |
|---|---|---|
| `painOffset/painFactor` | HediffSet.cs:1328-1360 `CalculatePain` (gated `RaceProps.IsFlesh` only) | YES |
| `capMods` | PawnCapacityUtility.cs:125-145 | YES |
| `damageFactors` | Pawn.cs:1919-1925 `PreApplyDamage` → `genes.FactorForDamage` | YES |
| `makeImmuneTo` | ImmunityHandler.cs:175-197 (used L57, L92), HediffComp_GiveHediffLungRot.cs:18 | YES |
| `hediffGiversCannotGive` | HediffGiver.cs:66. Animals use the `OrganicStandard` giver set, which includes HeartAttack and birthday Carcinoma/BadBack etc. (Races_Animal_Base.xml:65-67). | YES (partly) |
| `preventPermanentWounds` | HediffComp_GetsPermanent.cs:59 | YES |
| `sterilize` | `Pawn.Sterile()` Pawn.cs:3836-3862 → `SterileGenes()` L3857, used by JobGiver_Mate and CompEggLayer | YES |
| `Fertility` stat (Fertile/Inbred) | Pawn.cs:3842-3851 checks only inside `if (RaceProps.Humanlike)`; PregnancyUtility is humanlike | **NO** |
| `disablesNeeds`/`enablesNeeds` | Pawn_NeedsTracker.cs:224/249 (no race gate; but NeedDef minIntelligence still applies) | YES (Neversleep removes Rest; animal AI without Rest need **UNSURE**) |
| `waterCellCost` | Pawn.cs:494-505 | YES |
| `immuneToVacuumBurns` | VacuumUtility.cs:36-60 | YES |
| `immuneToToxGasExposure` | GasUtility.cs:201-226 (`IsAffectedByExposure` returns false for non-humanlike anyway) | no-op |
| `biologicalAgeTickFactorFromAgeCurve` (Ageless) | Pawn_AgeTracker.cs:236-266. **L240 `if (!pawn.RaceProps.Humanlike) return 1f`** | **NO** |
| `LifespanFactor` stat | Pawn_AgeTracker.cs:595 BirthdayBiological (no race gate) | YES |
| `CancerRate` stat | HediffGiver.cs:34, AgeInjuryUtility.cs:25, HediffComp_GrowthMode.cs:58 | YES |
| `foodPoisoningChanceFactor` | FoodUtility.cs:1352-1378. Rotten food (CompRottable.cs:153) and CompFoodPoisonable apply to any ingester; the "dangerous food type" roll is Humanlike-only (Thing.cs:2138). | partly |
| `RawNutritionFactor` | FoodUtility.cs:1644-1648, only for `IsRawHumanFood` (human-edible RawBad/RawTasty) | partly |
| `dislikesSunlight` | RCellFinder.cs:264 wander avoidance (any pawn); thoughts are no-op | YES |
| `ignoreDarkness` | StatPart_Glow `humanlikeOnly` on the relevant stats (Stats_Pawns_General.xml:20-22, WorkGeneral 13/658) | ~no-op |
| `soundCall/Death/Wounded` | LifeStageUtility.cs:10-31. Note: if `pawn.genes != null`, pitch and volume are reset to `CurLifeStage.vox*` even without an override gene, a tiny difference only when the sound comes from another lifestage with voxPitch≠1. | YES (cosmetic) |
| `lovinMTBFactor`, `social/aggro/prisonBreak` factors, mood genes (ThoughtDefs `requiredGenes`), `missingGeneRomanceChanceFactor` | humanlike systems | no-op |
| `forcedTraits`, `abilities`, `aptitudes`, `disabledWorkTags` | `CombinedDisabledWorkTags` uses `story?.DisabledWorkTagsBackstoryTraitsAndGenes` (Pawn.cs:1178) | no-op |

Other `pawn.genes != null` call sites I swept (PawnGenerator redress check L515-527, ChildRelationUtility, Pawn_RelationsTracker:801, Xenogerm, Building_GeneExtractor, GameComponent_PawnDuplicator, CompStatue, UI) are either Humanlike-gated upstream or harmless.
* `PawnGenerator.IsValidCandidateToRedress` L517 may reject a world animal whose faction xenotypeSet lacks Baseliner. The only effect is that a new pawn is generated (harmless).
* Building_GeneExtractor rejects non-humanlike at L189.
* Xenogerm targets require `IsColonistPlayerControlled`, which is Humanlike (Pawn.cs:518-528).

---

## 5. Candidate whitelist (vanilla GeneDefs)

**A. Safe and effective on animals**

| Group | Genes | Effect | Consumer |
|---|---|---|---|
| Move speed | MoveSpeed_Slow, MoveSpeed_Quick, MoveSpeed_VeryQuick | statOffsets MoveSpeed | |
| Temperature | MinTemp_SmallIncrease, MinTemp_SmallDecrease, MinTemp_LargeDecrease, MaxTemp_SmallDecrease, MaxTemp_SmallIncrease, MaxTemp_LargeIncrease | ComfyTemperatureMin/Max | GenTemperature.cs:61-66 (hypothermia/heatstroke) |
| Immunity | Immunity_Weak, Immunity_Strong, Immunity_SuperStrong | ImmunityGainSpeed | ImmunityRecord.cs:37 |
| Wound healing | WoundHealing_Slow, WoundHealing_Fast, WoundHealing_SuperFast | InjuryHealingFactor | Pawn_HealthTracker.cs:1175/1187 |
| Tox resistance | ToxResist_Partial, ToxResist_Total | ToxicResistance | |
| Toxic environment | ToxicEnvironmentResistance_Partial, ToxicEnvironmentResistance_Total | also changes wander pollution avoidance | RCellFinder.cs:266 |
| Fire | FireResistant, FireWeakness | Flammability, Flame damageFactor | |
| Damage taken | Robust | IncomingDamageFactor | DamageWorker_AddInjury.cs:166 |
| Stagger | Unstoppable | StaggerDurationFactor | StaggerHandler.cs:37 |
| Melee | MeleeDamage_Weak, MeleeDamage_Strong | MeleeDamageFactor | VerbProperties.cs:615 (any attacker) |
| Sleep | LowSleep, Sleepy, VerySleepy | RestFallRateFactor | Need_Rest.cs:115 |
| Pain | Pain_Reduced | painFactor | |
| Instability | Instability_Mild, Instability_Major | Lifespan/Cancer/Immunity | |
| Disease | DiseaseFree, PerfectImmunity | hediff giver block / makeImmuneTo | |
| Healing classes | Superclotting (Gene_Clotting), TotalHealing (Gene_Healing + preventPermanentWounds) | | |
| Pollution | PollutionRush (Gene_PollutionRush) | | |
| Food | StrongStomach, RobustDigestion | partial, see 4c | |
| Fertility | Sterile | works through `sterilize` | |
| Metabolism | ArchiteMetabolism | pure biostatMet +6 → food ×0.5 after the clamp | |
| UV | UVSensitivity_Mild, UVSensitivity_Intense | MoveSpeed ×0.9/… in sunlight, wander avoidance | |
| Webbed | WebbedPhalanges | waterCellCost 1, Manipulation -0.05 | |
| Psychic | PsychicAbility_Enhanced, PsychicAbility_Extreme | PsychicSensitivity applies; other stats irrelevant; marginal | |
| Odyssey | VacuumResistance_Partial, VacuumResistance_Total, MoveSpeed_Space | | |
| Generated | `AddictionResistant_*`, `AddictionImmune_*` | addiction/overdose/tolerance factors; CompDrug.cs:27/58, AddictionUtility.cs:89; marginal | |

**A-caveat**
* Neversleep (disablesNeeds Rest): works, but the AI without a Rest need is **UNSURE**.
* NakedSpeed: animals are always unclothed, so it is a permanent +0.1 speed for met +2. Rebalance or exclude.
* Inbred: stat part works, its forcedTrait is dropped, and it has `removeOnRedress`.
* Tail_Furry, Tail_Smooth, ElongatedFingers, Hands_Pig: code-safe (render nodes are skipped for animals; randomChosen endogene categories) but are cosmetic/hand genes.

**B. Harmless but no effect on animals (exclude to avoid confusion)**

| Genes | Why no effect |
|---|---|
| Fertile | Fertility stat is humanlike-only |
| Beauty_* | |
| Learning_* | |
| Nearsighted | |
| DarkVision | |
| CaveDweller | Outdoors need |
| Libido_* | |
| Mood_* | |
| Aggression_* | |
| Ageless | Pawn_AgeTracker.cs:240 Humanlike gate |
| Beard_* | style null |
| Hair_Grayless | |
| Brow_Heavy, Eyes_*, FacialRidges, Ears_*, Headbone_*, Nose_* | render nodes HumanlikeOnly |
| KindInstinct, Delicate, Pain_Extra, PsychicAbility_Deaf, PsychicAbility_Dull | forcedTraits dropped |
| ViolenceDisabled | work tags go through story |
| Ability genes: AcidSpray, FireSpew, FoamSpray, LongjumpLegs, PiercingSpine, AnimalWarcall, Coagulate | no ability tracker |
| KillThirst | NeedDef minIntelligence ToolUser |

**C. Blacklist: crash (NRE) on animals**

| Genes | Crashing property |
|---|---|
| Skin_Melanin1-9 | skinColorBase, L944 (not Biotech-gated) |
| Hair_* color endogenes | hairColorOverride, L932 (not Biotech-gated) |
| Skin_* cosmetic | skinColorOverride, L952 |
| Body_Fat, Body_Hulk, Body_Standard, Body_Thin | bodyType, L971 |
| Furskin | forcedHeadTypes + fur, L984/L1010 |
| Head_Gaunt, Jaw_Heavy | forcedHeadTypes |
| Hair_BaldOnly, Hair_LongOnly, Hair_ShortOnly | hairTagFilter, L1000 |
| `AptitudeTerrible_*`, `AptitudeRemarkable_*`, `PassionDrop_*` | passionMod, AddGene L719 and RemoveGene L767 |
| AptitudePoor/Strong | no crash (aptitudes only), but blacklist as skill genes |

**D. Blacklist: works badly or risky**

| Genes | Problem |
|---|---|
| Hemogenic, HemogenDrain, Bloodfeeder, Deathrest, Deathless, XenogermReimplanter | sanguophage machinery |
| `ChemicalDependency_*`, `AddictionSensitivity_*` (if present) | drug systems |
| PsychicBonding | humanlike bonding and breaks |
| FireTerror | mental break on animal + suppressedTraits |
| VoicePig, VoiceRoar | replaces animal sounds |

**Recommended rule-based validator** (for modded genes), on top of the explicit list. Reject if any of these is set:
* `skinColorBase`, `skinColorOverride`, `hairColorOverride`, `skinIsHairColor`, `bodyType`, `forcedHeadTypes`, `forcedHair`, `hairTagFilter`, `beardTagFilter`, `fur`
* `passionMod`, `aptitudes`, `forcedTraits`, `suppressedTraits`, `abilities`
* `disabledWorkTags != None`, `enablesNeeds`
* `mentalBreakDef`, `deathHistoryEvent`, `resourceLabel`/`Gene_Resource`
* `soundCall`/`soundDeath`/`soundWounded`, `renderNodeProperties`
* `minAgeActive > 0`
* `endogeneCategory ∈ {Melanin, HairColor, BodyType, Jaw, Headbone, Ears, Nose, Voice}`
* `geneClass` not in {Gene, Gene_Clotting, Gene_Healing, Gene_PollutionRush}

---

## 6. Harmony patch points

1. **Create the tracker.** Postfix `RimWorld.PawnComponentsUtility.CreateInitialComponents(Pawn)` (PawnComponentsUtility.cs:8-147). Guard: `ModsConfig.BiotechActive && pawn.RaceProps.Animal && pawn.genes == null`, then `pawn.genes = new Pawn_GeneTracker(pawn)`. It also runs from ResurrectionUtility.cs:64.
2. **Old saves / load.** Postfix `Verse.Pawn.ExposeData`. On `Scribe.mode == LoadSaveMode.PostLoadInit` with the same guard as (1), create the tracker. Vanilla `Scribe_Deep.Look(ref genes,...)` (Pawn.cs:4668) is unconditional, so saved animal trackers already load. BackCompatibilityConverter_1_3.cs:39-41 covers Humanlike only.
3. **Whitelist gate.** Prefix `Pawn_GeneTracker.AddGene(GeneDef geneDef, bool xenogene)` (L670). Guard: `!__instance.pawn.RaceProps.Humanlike && !IsAnimalSafe(geneDef)`, then `__result = null; return false;`. This single gate blocks every crash in 1b.
   * Optionally also prefix the private `AddGene(Gene, bool)` (L683) for genes built elsewhere.
   * Prefix `Debug_AddAllGenes` (L1383) → skip for non-humanlike.
4. **Custom-xenotype false positive.** Prefix the `Pawn_GeneTracker.CustomXenotype` getter (L82): `if (!pawn.RaceProps.Humanlike) { __result = null; return false; }`. This keeps `IsBaseliner()` true and stops Pawn.DescriptionFlavor/hyperlinks from showing a xenotype.
5. **Keep the xenotype Baseliner.** Never call `SetXenotype` for animals; use AddGene directly. Otherwise you get Pawn.cs:3717 "Race (X)" stat, Pawn.cs:1043-1051 description, and Pawn_GeneTracker L863 learning-helper spam.
6. **UI.**
   * `ITab_Genes` is already in animal `inspectorTabs` (Core Races_Animal_Base.xml:34) but `Hidden => true` (ITab_Genes.cs:22). The vanilla openers are CharacterCardUtility.cs:766 (humanlike card), Dialog_InfoCard (genepacks) and GrowthVat. Add a gizmo or button that calls `InspectPaneUtility.OpenTab(typeof(ITab_Genes))`.
   * Optionally prefix `GeneUIUtility.TryDrawXenotype` (GeneUIUtility.cs:232) to skip non-humanlike, which otherwise shows "Baseliner" on a muffalo.
7. **Optional: aging genes on animals.** Postfix `Pawn_AgeTracker.BiologicalTicksPerTick` getter (Pawn_AgeTracker.cs:236). If non-humanlike and `genes != null`, `__result *= pawn.genes.BiologicalAgeTickFactor`. Vanilla returns 1 at L240.
8. **Inheritance (not vanilla).** Animal births do not copy genes:
   * `Hediff_Pregnant.DoBirthSpawn` (Verse/Hediff_Pregnant.cs:157-200) generates a fresh pawn; the gene path is Humanlike-only (L249, L285).
   * CompEggLayer.cs and CompHatcher.cs contain no gene references (grep VERIFIED); CompHatcher spawns via `PawnUtility.TrySpawnHatchedOrBornPawn` (CompHatcher.cs:93).
   * Implement it in a postfix (e.g. on `PawnUtility.TrySpawnHatchedOrBornPawn`, or on DoBirthSpawn and CompHatcher.Hatch).
9. No patch is needed for stats, metabolism, pain, capacities, damage factors, immunity or needs; they already apply (section 4).
