# Animal genes: vanilla flow audit (RimWorld 1.7 decompile)

Paths are relative to `scratchpad/src/` (C#) and `Data/<pkg>/Defs` (XML). "Verified" means I read the code. **[uncertain]** means I did not verify it.
Gene-tracker/Gene null-safety internals are out of scope here because another agent covers them.

---

## 1. Xenogerm implantation surgery

### Code path (health tab to gene change)
1. `ITab_Pawn_Health.ShouldAllowOperations` (RimWorld/ITab_Pawn_Health.cs:46-77). Player-faction pawns, which includes tamed animals, are always allowed (l.61). Line 73 `!pawn.RaceProps.Humanlike && pawn.Downed`: downed wild or neutral animals are also allowed. Hostile flesh pawns are blocked (l.69). **Animals do support surgery bills** (vanilla `Sterilize`, `Euthanize`, `TerminatePregnancy` and others are on `AnimalThingBase`).
2. `HealthCardUtility.DrawMedOperationsTab` (RimWorld/HealthCardUtility.cs:271ff) iterates `thingForMedBills.def.AllRecipes`, then `AvailableNow`, `Worker.AvailableReport(pawn)`, and for `targetsBodyPart=false` the check `!HasHediff(recipe.addsHediff)` (l.~340). Generic, with no humanlike gate.
3. `GenerateSurgeryOption` action (HealthCardUtility.cs:345-397): `addsHediff==null` leads to `recipe.Worker is Recipe_ImplantXenogerm` (l.378), which leads to `new Dialog_SelectXenogerm(pawn, pawn.Map, null, x => x.SetTargetPawn(pawn))`.
4. `Dialog_SelectXenogerm` ctor (RimWorld/Dialog_SelectXenogerm.cs:37-54) lists **every** non-fogged Xenogerm on the map into the private `xenogerms` list, with no filtering. `Accept()` (l.168-189) checks `GeneUtility.MetabolismAfterImplanting` (uses `pawn.genes.Endogenes`) and `Xenogerm.PawnIdeoDisallowsImplanting`. The ideo check returns "willing" for `Ideo==null` (IdeoUtility.cs:72-80), so it is fine for animals.
5. `Xenogerm.SetTargetPawn` (RimWorld/Xenogerm.cs:69-91) shows a confirmation (uses `newTarget.genes.Xenogenes` and `XenotypeLabelCap`), then `HealthCardUtility.CreateSurgeryBill(newTarget, RecipeDefOf.ImplantXenogerm, null).xenogerm = this` (l.87) and a letter (l.93-107, which checks for a medical bed; animal beds have `bed_canBeMedical=true` by default, BuildingProperties.cs:188).
6. Job: `WorkGiver_DoBill` adds `bill.xenogerm` to `targetQueueB` (RimWorld/WorkGiver_DoBill.cs:344-348). For animals the bill runs under WorkGiverDef `DoBillsMedicalAnimalOperation` (`billGiversAllAnimals`, Core WorkGivers.xml:175-181). Generic.
7. `Recipe_ImplantXenogerm.AvailableOnNow` (RimWorld/Recipe_ImplantXenogerm.cs:8-34) runs `base` (`Recipe_Surgery.AvailableOnNow`, RimWorld/Recipe_Surgery.cs:26-66, whose only humanlike gate is `recipe.humanlikeOnly` at l.52, unset for this recipe), then Biotech, spawned, and any unforbidden unfogged Xenogerm on the map.
8. `Recipe_ImplantXenogerm.ApplyOnPawn` (l.36-53) calls `GeneUtility.ImplantXenogermItem(pawn, bill.xenogerm)` (RimWorld/GeneUtility.cs:208-226). That calls `UpdateXenogermReplication` (adds the "genes regrowing" hediff `XenogermReplicating`, l.228-239), then `genes.SetXenotype(Baseliner)` (which clears xenogenes, Pawn_GeneTracker.cs:479-494), sets `xenotypeName`/`iconDef`, and runs `AddGene(..., xenogene:true)` for every gene. There is no gate apart from `pawn.genes == null`.
9. Outcome: SurgeryOutcomeEffectDef `ImplantXenogerm` (Biotech/Defs/RecipeDefs/SurgeryOutcomeEffectDefs.xml) applies the `XenogerminationComa` hediff with a duration. Comps: SurgeonSuccessChance, BedAndRoomQuality, Inspired, MedicineQuality, `SurgeryOutcomeComp_XenogermComplexity` (reads `bill.xenogerm.GeneSet.ComplexityTotal`, generic) and `SurgeryOutcomeComp_PatientAge` (biological years with curve (20,1) to (60,0.5), so it is effectively 1.0 for animals). The only humanlike gate is `SurgeryOutcome_Failure.cs:34` (mood thought), which is harmless.

### Humanlike-only gates found
- **Only the XML**: RecipeDef `ImplantXenogerm` (Biotech/Defs/RecipeDefs/Recipes_Surgery_Misc.xml:22-47) has no `recipeUsers`. It reaches humans only via `Races_Humanlike.xml:202` `<recipes>`. `AnimalThingBase` `<recipes>` (Core/Defs/ThingDefs_Races/Races_Animal_Base.xml:72-84) does not include it.
- `Xenogerm` item gizmo "Implant xenogerm..." (Xenogerm.cs:194) filters `IsColonistPlayerControlled || IsPrisonerOfColony || IsSlaveOfColony || ghoul`. Animals are excluded. This is a secondary entry point; the health tab is enough.
- `Xenogerm.ValidateTarget` (Xenogerm.cs:244-267, IsColonist gate) has **no callers**, so it can be ignored.

### Adding the recipe to animals
- `ThingDef.AllRecipes` (Verse/ThingDef.cs:545-570) = `recipes` plus every RecipeDef whose `recipeUsers` contains the def. It is lazily cached in private `allRecipesCached` (l.440).
- Option A (XML): PatchOperationAdd `Defs/ThingDef[@Name="AnimalThingBase"]/recipes` with `<li MayRequire="Ludeon.RimWorld.Biotech">ImplantXenogerm</li>`. This is the same style vanilla uses for `TerminatePregnancy`. It misses modded animals that don't inherit `AnimalThingBase` or that use `<recipes Inherit="False">`.
- Option B (C#, more robust): at startup, for each `ThingDef` with `race?.Animal == true` (and your eligibility extension), add to `def.recipes` (or to `ImplantXenogerm.recipeUsers`) and null `allRecipesCached` via `AccessTools.FieldRefAccess<ThingDef, List<RecipeDef>>("allRecipesCached")`. Mods that add bionics to animals typically use either `recipeUsers` lists or an XPath on `AnimalThingBase` **[uncertain which specific mods use which]**.

### Patch points
| Where | Type | Purpose |
|---|---|---|
| `Recipe_ImplantXenogerm.AvailableOnNow` (Recipe_ImplantXenogerm.cs:8) | postfix | For animals: require `genes != null`, the species to be eligible, and at least one *animal-compatible* xenogerm on the map. |
| `RecipeWorker.AvailableReport` (Verse/RecipeWorker.cs:16; not overridden by Recipe_ImplantXenogerm) | postfix, `__instance is Recipe_ImplantXenogerm` | Optional greyed-out reason such as "no compatible xenogerm". |
| `Dialog_SelectXenogerm..ctor(Pawn, Map, Xenogerm, Action<Xenogerm>)` (Dialog_SelectXenogerm.cs:37) | postfix | If `pawn` is an animal, `xenogerms.RemoveAll(x => !AllAnimalAllowed(x.GeneSet))` (private field `xenogerms`). This is the main filter point. |
| `Xenogerm.SetTargetPawn` (Xenogerm.cs:69) | prefix (guard) | Reject with a message if the target is an animal and the geneset is not fully allowed. Optionally swap the "person" wording. |
| `GeneUtility.ImplantXenogermItem` (GeneUtility.cs:208) | prefix (last-line guard) | For animals, skip or strip disallowed genes. A central `Pawn_GeneTracker.AddGene` prefix that rejects non-whitelisted defs for animals also covers this, plus dev tools (GeneUIUtility.cs:305-325) and inheritance. |
| `FloatMenuOptionProvider_Xenogerm.TargetPawnValid` (base FloatMenuOptionProvider.cs:62) | postfix: `false` if `!pawn.RaceProps.Humanlike` | See section 6: without it a reimplanter human could absorb an animal's xenogenes (`GiveReimplantJob` leads to `GeneUtility.ReimplantXenogerm(caster=animal, recipient=human)`, GeneUtility.cs:165-188). The ReimplantXenogerm *ability* already has `canTargetAnimals=false` (Biotech AbilityDefs/Abilities.xml:108). |

### "Genes regrowing" and related hediffs
`XenogermReplicating` (Biotech HediffDefs/Hediffs_Various.xml:216ff). Severity 1 is cosmetic. A second application merges to severity 2, which is lifeThreatening with Consciousness setMax 0. That is how `GeneUtility.ExtractXenogerm` (GeneUtility.cs:190-206) kills when extracting during regrowth. `XenogermLossShock` and `XenogerminationComa` are plain HediffWithComps. All are race-agnostic, so they work on animals unchanged (descriptions say "person", which is cosmetic).

---

## 2. Gene extractor (`Building_GeneExtractor`, RimWorld/Building_GeneExtractor.cs)

- `CanAcceptPawn` (l.179-214), gates:
  - l.181 `!IsColonist && !IsSlaveOfColony && !IsPrisonerOfColony && !(IsColonySubhuman && IsGhoul)` returns false. `Pawn.IsColonist` itself requires `RaceProps.Humanlike` (Verse/Pawn.cs:518-528).
  - l.189 `!pawn.RaceProps.Humanlike || IsQuestLodger()` returns false.
  - l.201 `genes == null || !Any(passOnDirectly)` returns "PawnHasNoGenes".
  - l.205 must have a non-archite gene; l.209 not in XenogerminationComa.
- `Finish()` (l.225-289) samples from `containedPawn.genes.GenesListForReading`, which is **endo plus xeno, not only xenogenes**. Weight 0 applies if already picked, archite, Melanin, or the met sum is out of range. Weight 3 applies if cpx>0, otherwise 1. Then `GeneUtility.ExtractXenogerm` (adds LossShock and Replicating; if already Replicating, sets Baseliner and the pawn dies). The prisoner thought (l.253-256) uses `?.` and is safe.
- Gizmo "Insert person..." (l.407-459) iterates `Map.mapPawns.AllPawnsSpawned` where `genes != null` and calls `CanAcceptPawn`. Rejections with an empty reason (the l.181/189 gates) are silently hidden. **Once accepted, animals appear automatically**, labelled `LabelShortCap + ", " + genes.XenotypeLabelCap` (l.427, which shows "Baseliner" for animals).
- Entry: `SelectPawn` leads to `Building_Enterable.SelectPawn` (RimWorld/Building_Enterable.cs:77-84). If not prisoner and not downed, it calls `pawn.jobs.TryTakeOrderedJob(EnterBuilding)` (no humanlike gate in Pawn_JobTracker.cs:889ff). Downed or immobile pawns are carried by `WorkGiver_CarryToGeneExtractor` (Hauling) via `WorkGiver_CarryToBuilding.HasJobOnThing` (RimWorld/WorkGiver_CarryToBuilding.cs:10-33). **[uncertain]** Whether an awake animal reliably completes a player-forced `EnterBuilding` job without its think tree interrupting needs an in-game test. A fallback is to require the animal downed or anesthetized (carry path), or to patch `WorkGiver_CarryToBuilding.HasJobOnThing` to treat animals as "must carry".
- Patch points:
  - `Building_GeneExtractor.CanAcceptPawn` **prefix** (return own result for animals): player faction (or downed), not quest lodger, `selectedPawn` match, PowerOn, `innerContainer.Count==0`, has an allowed gene, not in coma. This mirrors l.185-213. Use a prefix because the vanilla early `return false` at l.181/189 cannot be told apart from later failures in a postfix.
  - `Finish` needs no patch if animals carry real endogenes. For species-defined genes without real genes on the pawn, you would need a `Finish` transpiler or prefix plus a `CanAcceptPawn` change (l.201 rejects gene-less pawns). **Recommendation:** give animals real species endogenes at generation (section 4) plus a load-time backfill, then the extractor works natively.
  - Optional: postfix the gizmo label (string built inline in a lambda, so it needs a transpiler) or override `XenotypeLabel` for animals. This is cosmetic.

---

## 3. Inheritance on birth (animals)

### Animal live birth
- Conception: `PawnUtility.Mated(male, female)` (RimWorld/PawnUtility.cs:360-376). For egg layers it calls `CompEggLayer.Fertilize(male)`. Otherwise, with a 50% chance, it adds `Hediff_Pregnant` (`HediffDefOf.Pregnant`) with `SetParents(null, male, null)`, so **geneSet is null and mother is null**. The mother is the hediff's `pawn`.
- `Hediff_Pregnant` (Verse/Hediff_Pregnant.cs, class `: HediffWithParents`). `TickInterval` l.120-138: at progress >= 1, `!Humanlike` leads to `DoBirthSpawn(pawn, Father)` (l.132), and **then** `RemoveHediff(this)` (l.138). Humans go to `StartLabor` instead.
- `Hediff_Pregnant.DoBirthSpawn(mother, father)` (static, l.157-204) builds one `PawnGenerationRequest(mother.kindDef, mother.Faction, ..., Newborn)` per litter. For each pup it calls `PawnGenerator.GeneratePawn`, then `PawnUtility.TrySpawnHatchedOrBornPawn(pawn, mother)` (l.173), then Parent relations. It does not pass the father's genes or any geneSet.
- `HediffWithParents.geneSet` is public (Verse/HediffWithParents.cs:12). `ITab_GenesPregnancy` reads it (RimWorld/ITab_GenesPregnancy.cs:10-24). The "Inspect baby genes" gizmo (HediffWithParents.cs:63-82) is not shown for animals, because `Pawn.GetGizmos` yields health gizmos only for colonist, colony mech or prisoner (Verse/Pawn.cs:3507-3520).
- Other callers: `DebugToolsPawns.cs:332` `DoBirthSpawn(p, null)`.

### Egg hatching
- `CompEggLayer.ProduceEgg` (RimWorld/CompEggLayer.cs:114-151) sets `CompHatcher.hatcheeFaction`, `hatcheeParent = layer` and `otherParent = fertilizedBy`.
- `CompHatcher` (RimWorld/CompHatcher.cs) keeps `hatcheeParent`/`otherParent` (saved with `Scribe_References`, l.37-38. **[uncertain]** whether they survive the parent being destroyed and discarded; no `saveDestroyedThings`). `Hatch()` (l.81-128) does `GeneratePawn(request)` per stack item, then `TrySpawnHatchedOrBornPawn(pawn, parent /*egg*/)` (l.93), then Parent relations (otherParent only if the gender differs, l.108).
- Stacking: `AllowStackWith` checks only `TemperatureDamaged` (l.130-138). `PreAbsorbStack` lerps progress only, so **eggs from different parents merge and keep the absorbing stack's parent refs**. `PostSplitOff` copies refs (l.147-154).

### Humanlike inheritance (reference)
- `PregnancyUtility.GetInheritedGenes(father, mother, out success)` (RimWorld/PregnancyUtility.cs:482-576) takes endogenes only, non-melanin and `biostatArc<=0`. Chance is 0.5 per parent and 1.0 if both have the gene. It removes genes with unmet `prerequisite`, then retries up to 50x for the met range. **It then always adds** a melanin gene from `PawnSkinColors.SkinColorsFromParents` (l.543), a **HairColor gene** (random if neither parent has one, l.547-567) and possibly **Inbred** (l.569-572). It returns the shared static `tmpGenes` list.
- `GetInheritedGeneSet` (l.462-480) wraps that into a GeneSet plus xenotype name.
- Human birth: `ApplyBirthOutcome` (l.225ff) passes genes as `ForcedEndogenes` with `ForcedXenotype=Baseliner` into the request (l.246-247). After generation it does `SetXenotypeDirect` via the private `TryGetInheritedXenotype` (l.606-627) or hybrid (l.629-655).
- **Do not call `GetInheritedGenes` raw for animals.** Hair, melanin and Inbred would be injected, and the list is shared. Write an animal version that copies the endogene/chance/prerequisite/met logic and filters to animal-allowed genes.

### Proposed hook (single point for both births and hatches)
**Prefix `PawnUtility.TrySpawnHatchedOrBornPawn(Pawn pawn, Thing motherOrEgg, IntVec3? positionOverride)`** (RimWorld/PawnUtility.cs:396). It is called by `DoBirthSpawn` (Hediff_Pregnant.cs:173), `CompHatcher.Hatch` (CompHatcher.cs:93) and human `ApplyBirthOutcome` (PregnancyUtility.cs:338).
- Guard: `pawn.RaceProps.Animal && pawn.genes != null` (skip humanlike).
- Parents: `motherOrEgg is Pawn mom` gives mother = mom and father = `mom.health.hediffSet.GetFirstHediff<Hediff_Pregnant>()?.Father`. The hediff is still present because it is removed after DoBirthSpawn returns. Otherwise `motherOrEgg.TryGetComp<CompHatcher>()` gives `hatcheeParent` and `otherParent`.
- Prefer `Hediff_Pregnant.geneSet` if you set it at conception (below); otherwise roll per offspring. Add the genes as endogenes **before spawn**, so caches and needs initialize correctly.

Optional, more faithful to human behaviour:
- Postfix `PawnUtility.Mated` (PawnUtility.cs:360): if the female received a `Hediff_Pregnant` with `geneSet == null`, set `geneSet` = the animal inherited set. ITab_GenesPregnancy then shows it if opened (you would need a gizmo, see section 5).
- Postfix `CompEggLayer.ProduceEgg` (CompEggLayer.cs:114): snapshot the genes onto your own ThingComp on fertilized eggs. This makes it robust to parent death. Patch `CompHatcher.AllowStackWith` to refuse stacking different gene snapshots.
- Your generation hook (section 4) must **not** randomize genes for newborns that will inherit. Detect `request.AllowedDevelopmentalStages` Newborn, or apply species-fixed genes in generation and only the variable inherited ones in the spawn prefix.

---

## 4. Pawn generation

- Whole humanlike block: `TryGenerateNewPawnInternal` (Verse/PawnGenerator.cs:726ff), `if (pawn.RaceProps.Humanlike)` at l.781-830. It contains `GetXenotypeForGeneratedPawn(request)` (l.809), `AdjustXenotypeForFactionlessPawn` (l.810-813) and **`GenerateGenes(pawn, xenotype, request)` (l.828)**.
- `GenerateGenes` (private, l.1625-1701) **is unsafe for animals**. It does SetXenotype, ForcedCustomXenotype/ForcedXenogenes/ForcedEndogenes, then **always adds Melanin and HairColor genes** (l.1672-1692) and writes `pawn.story.HairColor` (l.1689, 1695, 1699, which throws a NullReferenceException because animals have no `story`). Do not route animals through it.
- `GetXenotypeForGeneratedPawn` (public, l.1703-1733) uses `ForcedXenotype`, `ForcedCustomXenotype`, `ForceBaselinerChance`, `AllowedXenotypes`, then `XenotypesAvailableFor` (l.1752-1804). That includes **faction `xenotypeSet` when `kind.useFactionXenotypes` (default `true`, Verse/PawnKindDef.cs:46)**, faction ideo meme `xenotypeSet` (not gated by the flag) and `kind.xenotypeSet` (PawnKindDef.cs:44). Called raw for faction-owned animals, it would roll **human xenotypes**. Use your own selection instead.
- Request fields (Verse/PawnGenerationRequest.cs:115-125): `ForcedXenogenes`, `ForcedEndogenes`, `ForcedXenotype`, `AllowedXenotypes`, `ForceBaselinerChance`, `ForcedCustomXenotype`. Vanilla applies them **only** inside `GenerateGenes`, so they are ignored for animals. Your hook should honor them.
- Redress validation `IsValidCandidateToRedress` (l.368ff). Gene checks at l.481-529 now apply to animals once `genes != null`: Forced* must match, faction/kind `xenotypeSet` must `Contains` the pawn xenotype (XenotypeSet.cs:34-48 treats Baseliner as contained only if `BaselinerChance>0`). The worst case is that fewer world animals are redressed, which is benign. `RedressPawn` (l.259) removes `removeOnRedress` genes (l.292-302) and calls `genes?.Reset()` (l.336).
- **Recommended hook:** prefix `PawnGenerator.GenerateInitialHediffs(Pawn, PawnGenerationRequest)` (private static, call at l.929, def l.1183). It runs exactly once per newly generated pawn (all races), after components, age and needs, and before ForceDead and hediff generation. Guard with `pawn.RaceProps.Animal && pawn.genes != null`, then apply:
  1. species endogenes (ThingDef or PawnKindDef DefModExtension),
  2. an optional random "strain" for wild or trader animals (`request.Faction`, `request.Context`, `kindDef`),
  3. `request.ForcedEndogenes`/`ForcedXenogenes` filtered to allowed genes,
  4. skip or limit for Newborn (section 3).
  Wild spawns (`WildAnimalSpawner`) and trader stock both go through `GeneratePawn`, so this covers them **[trader stock path not traced line-by-line]**.
- Animal "xenotype" representation:
  - Using real `XenotypeDef`s leaks into human systems. `factionlessGenerationWeight` defaults to 1 (RimWorld/XenotypeDef.cs:24), so `AdjustXenotypeForFactionlessPawn` (PawnGenerator.cs:1735-1750) would give factionless *humans* animal xenotypes. They would also be listed in the starting-pawn xenotype picker (CharacterCardUtility.cs:554, 566), the ideo preferred xenotypes list (IdeoUIUtility.cs:1775), Dialog_CreateXenotype templates (l.466) and ScenPart_ConfigPage_ConfigureStartingPawns_Xenotypes.cs:40. If you use them anyway, set `factionlessGenerationWeight=0` and filter those UIs.
  - Simpler: keep `Xenotype=Baseliner` and set `genes.xenotypeName` (+ `iconDef`) from your own def. `UniqueXenotype => !xenotypeName.NullOrEmpty()` and `XenotypeLabel` returns `xenotypeName` (Pawn_GeneTracker.cs:66-78). This is exactly what an implanted xenogerm does.

---

## 5. UI

- **ITab_Genes already exists on animals.** `BasePawn` inspectorTabs include `ITab_Genes` and `ITab_GenesPregnancy` (Core/Defs/ThingDefs_Races/Races_Animal_Base.xml:34-35). `ITab_Genes.Hidden => true` (RimWorld/ITab_Genes.cs:22). `IsVisible` is true when the selected pawn or corpse has `genes != null` (l.82-111). It has no humanlike gate, and `GeneUIUtility.DrawGenesInfo`/`RecacheGenes` (RimWorld/GeneUIUtility.cs:51-160) has none either.
- Human entry point: the xenotype element in the Character tab, `CharacterCardUtility.cs:762-771`, opens `InspectPaneUtility.OpenTab(typeof(ITab_Genes))`, or `Dialog_ViewGenes` (RimWorld/Dialog_ViewGenes.cs, works with any pawn that has genes) when an info card or growth dialog is open. `ITab_Pawn_Character.IsVisible => story != null` (ITab_Pawn_Character.cs:30), so it is hidden for animals.
- Patch options (pick one):
  - Postfix the `ITab_Genes.Hidden` getter: return `false` when `Find.Selector.SingleSelectedThing` is an animal with genes, so a native "Genes" tab button appears. This is the most native option.
  - Postfix `Pawn.GetGizmos` (Verse/Pawn.cs:3354): add a `Command_Action` (icon `GeneSetHolderBase.GeneticInfoTex`) that runs `InspectPaneUtility.OpenTab(typeof(ITab_Genes))`. For pregnant animals, also add one for `ITab_GenesPregnancy`.
- Info card:
  - `Pawn.SpecialDisplayStats` l.3717-3721: the "Race" entry `def.LabelCap + " (" + XenotypeLabel + ")"` appears only if `Xenotype != Baseliner`. With the xenotypeName-only approach it does not appear. Add your own StatDrawEntry for animals. A `Dialog_InfoCard.Hyperlink(pawn, -1, thingIsGeneOwner: true)` (Verse/Dialog_InfoCard.cs:45-55, 271-279; usage example GeneSetHolderBase.cs:58) gives an "Inspect genes" link that selects the pawn and opens ITab_Genes.
  - l.3788-3794 `genes.SpecialDisplayStats()` already lists per-gene stat entries.
- `Pawn.DescriptionFlavor` (Verse/Pawn.cs:1030-1053): if `!IsBaseliner()` it returns `"StatsReport_NonBaselinerDescription"` ("A person of the {0} xenotype.\n\nAbout {0}s:", Biotech Keyed/Dialog_StatsReports.xml:40) plus the xenotype description, **replacing the animal's description**. `IsBaseliner` (GeneUtility.cs:484-495) is false if `Xenotype != Baseliner` or a `CustomXenotype` matches. Postfix for animals: keep `def.description` and append your strain text. `DescriptionHyperlinks` (l.1055-1068) similarly links `genes.Xenotype`.
- `Dialog_CreateXenogerm` and `Building_GeneAssembler` contain **no Pawn references** (grep verified). Xenogerms are target-agnostic, so filtering on implant (section 1) is correct.
- The Xenotype pawn-table column (`PawnColumnWorker_Xenotype`) is only in the Work, Assign and Restrict tables (Core/Defs/Misc/PawnTableDefs/PawnTables.xml:12, 24, 47), not in Animals or Wildlife. It could optionally be added to the Animals table.

---

## 6. Places where non-null `pawn.genes` changes behaviour for animals

Grep covered `genes != null|genes?.|genes == null|.genes.` across 133 files. Human-only systems are excluded (story, skills, ideo, romance, hemogen, deathrest, relations generation (PawnGenerator.cs:2055 humanlike gate), CompStatue (needs story), etc.).

**Need action:**
| File:line | Issue |
|---|---|
| Verse/Pawn.cs:1043-1051 | DescriptionFlavor: "A person of the X xenotype" replaces the animal description when non-baseliner. Postfix it. |
| Verse/Pawn.cs:3717-3720 | Race (xenotype) entry uses DescriptionFlavor. It is fine after that fix. |
| RimWorld/FloatMenuOptionProvider_Xenogerm.cs:27-66 + GeneUtility.cs:165-188 | An animal can be the *source* of a xenogerm absorb (no humanlike target check, unlike the ability with `canTargetAnimals=false`). Block it in `TargetPawnValid`. |
| Verse/PawnGenerator.cs:1625-1701 / 1703-1804 | Never call GenerateGenes or raw GetXenotypeForGeneratedPawn for animals (story NullReferenceException, hair/melanin genes, faction human xenotypes). |
| RimWorld/PregnancyUtility.cs:543-572 | GetInheritedGenes injects melanin, HairColor and Inbred. Don't reuse it raw. |
| RimWorld/Building_GeneExtractor.cs:427 | Gizmo label shows "Baseliner" for animals (cosmetic). |

**Behaviour now active for animals.** This is intended, but the whitelist must account for it:
- Stats: `StatWorker.cs:185-200` (statOffsets and conditional affecters), `273-290` (statFactors), `620` (explanation). These sit at pawn level, not inside the `story` block, so **stat genes work on animals natively**.
- Hunger: `Need_Food.cs:135-146`. The sum of non-overridden `biostatMet` scales food fall via `GeneTuning.MetabolismToFoodConsumptionFactorCurve`. Same in `RaceProperties.cs:766-781` (nutrition explanation) and `Xenogerm.cs:77-78` (warning).
- Needs: `Pawn_NeedsTracker.cs:224` (`genes.DisablesNeed`) and `:249` (`onlyIfCausedByGene` needs enabled). Whitelist must exclude genes with `disablesNeeds`/`enablesNeeds` (e.g. hemogen and other resource genes). Tooltip: Need.cs:146.
- Health: HediffSet.cs:1339/1355 (pain offset/factor); PawnCapacityUtility.cs:125-131 (capacity genes); Pawn.cs:1922 (`FactorForDamage`); HediffComp_GetsPermanent.cs:59; ImmunityHandler.cs:177-183; HediffGiver.cs:66 (`HediffGiversCanGive`); Pawn_HealthTracker.cs:529, Hediff.cs:507, HealthCardUtility.cs:204, ExecutionUtility.cs:38/54, SurgeryOutcome_Death.cs:9 (Deathless).
- Aging: Pawn_AgeTracker.cs:263 (`BiologicalAgeTickFactor`) changes animal lifespan and growth speed.
- Environment: VacuumUtility.cs:50, GasUtility.cs:214, StatPart_Glow.cs:65, CompSightstealer.cs:119 (`AffectedByDarkness`), RCellFinder.cs:264 (wander avoids sun if `!EnjoysSunlight`), Toils_LayDown.cs:187 (comfy temperature for sleep thoughts, gated behind `needs.mood` usage earlier, so humans only in practice), Pawn.cs:502 (`WaterCellCost`).
- Ingestion: Thing.cs:2147 (`Notify_IngestedThing`), CompDrug.cs:25/52/66, AddictionUtility.cs:83, FoodUtility.cs:1370; FoodUtility.cs:404/617 (raw food preference; human food only).
- AI: MentalBreakWorker.cs:18/31 (aggro break factor, `requiredGene`), Pawn.cs:4095, Pawn.cs:4362 (gene-disabled work types), LifeStageUtility.cs:13 (sound overrides from genes).
- Gizmos: Pawn.cs:3624 (`genes.GetGizmos()` is **not** gated on colonist, so any gene gizmo shows on animals) and Caravan.cs:818-830 (`showGizmoOnWorldView`). Whitelist should exclude genes with gizmos (Gene_Resource etc.).
- Ticking: Pawn.cs:1600/1700 (`GeneTrackerTick`/`TickInterval`), Pawn.cs:2277 (`Notify_PawnDied`).
- Components: PawnComponentsUtility.cs:183 (`ShouldHaveCallTracker`; animals already get callers, l.183 `intelligence<=1`).

**Benign or already gated:**
- Rendering: `DynamicPawnRenderNodeSetup_Genes.HumanlikeOnly => true` (l.8), skipped for non-humanlike at PawnRenderTree.cs:378. PawnRenderTree.cs:320 (TattoosVisible) is harmless.
- Shamblers: MutantUtility.cs:96 (non-baseliner leads to Fresh rot stage).
- Redress xenotype checks (above).
- Grammar: GrammarResolverSimple.cs:561 (`[PAWN_xenotype]`; null-unsafe before, now resolves).
- NameUseChecker.cs:54 (animal `xenotypeName` counted as a used name, minor).
- Unreachable for animals: QuestPartUtility.cs:122 (humanlike gate), TransferableOneWayWidget.cs:439 (`drawXenotype` never passed true), PawnColumnWorker_Xenotype (human tables only), PawnWeaponGenerator.cs:123, PrisonBreakUtility, Pawn_InteractionsTracker, JoyGiver.cs:58, Caravan_NeedsTracker.cs:95 (hemogen).
- I found no gene references in taming, training, trading price or market value code.

**Save compatibility:** genes are saved via `Scribe_Deep.Look(ref genes, "genes", this)` (Pawn.cs:4668). Existing animals load with `genes == null`, and `CreateInitialComponents` (PawnComponentsUtility.cs:115-118, humanlike branch) runs only at generation. A PostLoadInit backfill is needed (other agent's area).
