# Vanilla Psycasts Expanded with an animal caster (VPE 1.7, VEF, RimWorld 1.7)

Audit of every VPE psycast for code that assumes the caster is humanlike. Paths: `VPE` =
`294100/2842502659/1.7/Source/VanillaPsycastsExpanded/`, `VEF` = decompiled `VEF.Abilities`.

## Shared code

- `VPE/AbilityExtension_Psycast.cs:65` → `PsycasterPathDef.cs:54` reads `pawn.story.GetBackstory` for paths with
  `requiredBackstoriesAny` (only Archotechist). Runs on gizmo creation, `Valid()`, casting and autocast, so every
  Archotechist psycast throws. Fixed: `PawnHasCorrectBackstory` returns false without a story (path locked).
- `VEF/Ability.cs:168-175` `ShowGizmoOnPawn` needs `IsColonistPlayerControlled` (humanlike). Fixed: player animals
  see gizmos when drafted, or always for `showUndrafted` abilities.
- `VEF/Ability.cs:74-88` `AutoCast`: non-colonists autocast every eligible ability and ignore the toggle. Fixed:
  player animals follow the toggle.
- AI casting: only `VEF/VanillaExpandedFramework_Pawn_TryGetAttackVerb_Patch.cs` (postfix on
  `Pawn.TryGetAttackVerb`). Reaches animals through `JobGiver_AIDefendMaster`, manhunter, berserk, lord fight
  duties and the drafted auto-attack. No think-tree node casts non-combat abilities.
- VEF adds `CompAbilities` and VPE adds the psycast tab only to humanlike races. Added for flesh animals.
- `VPE/UI/ITab_Pawn_Psycasts.cs:117` `pawn.Name.ToStringFull` throws for unnamed animals. Fixed by a transpiler.
- Psylink: `Hediff_Psylink_Patches.cs` adds `VPE_PsycastAbilityImplant` and skips vanilla
  `TryGiveAbilityOfLevel` (which would throw on `pawn.abilities` for animals). Safe.
- XP comes from psyfocus gain (`Pawn_EntropyTracker_Patches.cs`: meditation, `OffsetPsyfocusDirectly` > 0,
  `RechargePsyfocus`). Animals never meditate; this mod's passive psyfocus gain uses `OffsetPsyfocusDirectly`, so
  it also gives XP.
- Edge case not handled: `GameComponent_PsycastsManager.cs:68` (adding VPE to an existing save that already has a
  psylinked animal) touches `pawn.abilities`.

## Denied for animals (Defs in `1.7/Mods/VPE/Defs/AnimalPsycastRules.xml`)

| Psycast | Why |
|---|---|
| VPE_Corpsetalk | `Ability_Corpsetalk.cs:28` `pawn.skills.GetSkill` |
| VPE_CraftPsyRing | `Ability_Psyring.cs:197` `pawn.apparel.WornApparel` |
| VPE_Killskip | `Ability_Killskip.cs:55-58` sets a static flag; `VerbProperties_AdjustedMeleeDamageAmount_Patch.cs:16` then reads `attacker.skills` for every melee hit and the flag is never reset |
| VPE_WordofAnimals | `Ability_Animal.cs:25` → vanilla recruit/bond → `RelationsUtility.cs:84` `story.traits` |
| VPE_MindWipe | `AbilityExtension_MindWipe.cs:36-38` sets the target's ideoligion to the caster's null one |

## Work, with oddities

- Caster ages: PlantTimeskip, CraftTimeskip, SeasonTimeskip (+1 year), TimeskipMeditation, TimeReversal (+5 years,
  heart attack risk past 1.1× life expectancy), Age (−2 years, unclamped).
- Farskip, Nightstep: on the home map animals stay behind (`Ability_WorldTeleport.cs:33-34`).
- Darkvision, Obscure: can't target animals, so they don't affect the caster.
- FiringFocus, GuidedShot: need a ranged verb.
- Resurrect: needs fingers; gizmo disabled.
- EnergyDump: needs a rest need (normal animals have one).
- Target-side VPE issues, independent of this mod: Deathshield on a non-humanlike target, SkillRoll on an animal
  target.

All other psycasts (about 120) have no caster-side humanlike use.
