# Animal Xenogerms

RimWorld 1.7 mod (requires Biotech and Harmony). Animals get the vanilla gene tracker and can receive
xenogerms through the normal ImplantXenogerm surgery. There are no animal-only genes: the same genes
work on people and on animals, but only the genes that work on an animal body are allowed.

## Gene compatibility

`AnimalGeneCompat` decides, per GeneDef, with this order:

1. `AnimalXenogerms.AnimalGeneExtension` on the gene (`allowed` true/false) overrides everything.
   See `Patches/VanillaGeneOverrides.xml`.
2. Rejected if the gene has a property that assumes a humanlike: appearance (skin, hair, body, head,
   render nodes), voice, skills/passions, traits, abilities, work tags, needs, mental breaks, resources
   (hemogen), or a gene class outside `allowedGeneClasses`. A gene that forces traits is
   rejected only when one of those traits does more than change stats (see below).
3. Otherwise allowed if at least one effect acts on animals: stats shown on animals (plus
   `animalEffectiveStats`, minus `humanlikeOnlyStats`), capacities, damage factors, pain, immunity,
   hediff givers, sterility, aging curves and similar.

### Wool color

Wool sheared from an animal with a hair color gene carries the gene's color (`Patches/WoolColorPatches.cs`), the way
vanilla's colored cloth from traders does (`CompColorable`). Wool types of genetic animals and buildings made from
fabric get `CompColorable` at startup. Vanilla already passes the dominant ingredient's color to colorable products
(all apparel). Finished frames pass the dominant wool color to the building. Wool of different colors doesn't stack.
No Ideology needed.

### Other mods' gene extensions

Some mods keep gene behaviour in their own DefModExtension. `foreignExtensions` in `Defs/AnimalGeneRules.xml` lists,
per extension class, the fields that act on animals and the harmless ones; a gene that sets any other field
(compared with a fresh instance) is rejected as "uses another mod's mechanics". Big and Small's `PawnExtension` is
covered: size-by-age curves, body and part hediffs, butcher products and the number of offspring pass; race swaps, morphs, face, gender,
pregnancy, diet, soul and apparel settings don't. Its `ProductionGene` (chocolate, jelly) and `TrulyAgeless` classes are
allowed; pilot genes are allowed in `Patches/BigAndSmallGeneOverrides.xml` (see Pilot genes below).

Vanilla Expanded Framework's `GeneExtension` (Vanilla Races Expanded, Alpha Genes, Outland and others) is covered too:
flesh and leather, blood, vomit, disease progression, pregnancy speed, size by age and terrain speed pass; gender
swaps, forced body types and fur or body graphics don't. VEF only swaps human meat and leather, so
`Patches/ButcherPatches.cs` swaps the race's own meat and leather for animals. Settings that only change the
carrier's thoughts (what counts as cannibalism, skill loss) are harmless but don't count as an effect, so a gene with
nothing else, like Fungal flesh, stays off animals. Hediffs VEF adds with a gene are not judged yet.

### Forced traits

Animals never get traits (no story tracker). A gene that forces a trait whose only effect is stats, such as
Large from Big and Small, Tough or Delicate, applies that trait's stat offsets and factors to the animal
directly (`AnimalGeneTraits`, `Patches/TraitPatches.cs`). The stat explanation lists them under
"Traits from genes". Size traits then resize the animal through Big and Small's own size code, which also runs for
animals while its "scale animals" setting is on (the default). Traits with mental, thought, skill, need,
ability, graphics, pain, hunger or disease effects keep the gene off animals. Suppressed traits are ignored
because animals have none.

### Coat color

A gene whose only visual effect is a hair color (vanilla Hair_* genes) is allowed and sets the animal's coat
color (`Patches/CoatColorPatches.cs`). By default the body texture is repainted in that color (`CoatRecolor.cs`):
each pixel's brightness relative to the texture's average is kept, so outlines and shading survive and a dark animal
can turn pale. Many species have a gray texture that vanilla tints with the species' color (bears, cats, dogs, deer);
the coat color takes the place of that tint, so a white coat on a grizzly is white. A color that comes from
something else, a hediff or rot, stays. Repainted textures are made once per source texture and color (quantized) and cached. With the
"Repaint animal coats" setting off, or if repainting fails, the color is multiplied over the texture instead, the way
vanilla tints animals for hediffs and Animal Variety Coats tints its variants; that can only darken. Vanilla's
store of the hair color into `pawn.story` is skipped for animals by a transpiler.

### Psycasts (Vanilla Psycasts Expanded)

`Source/AnimalXenogerms.VPE` builds `1.7/Mods/VPE/Assemblies/AnimalXenogerms.VPE.dll`, loaded only when VPE is
active (`LoadFolders.xml`). It gives flesh animals VEF's ability comp and VPE's psycast tab, allows
`AG_InnatePsylink` (Alpha Genes) on animals, and makes psylinked animals regain psyfocus on their own (faster
asleep; rates in the mod settings), which also gives psylink XP. Player animals see psycast gizmos when drafted and
follow the autocast toggle; the AI casts through VEF's attack-verb hook when the animal fights. Psycasts that break
with an animal caster are listed in `1.7/Mods/VPE/Defs/AnimalPsycastRules.xml` and are disabled for animals. Audit:
`docs/audit-vpe.md`.

### Pilot genes (Big and Small)

Pilotable, Second-skin pilotable, Operator required and Operator assistable work on animals
(`Patches/PilotPatches.cs`). A colonist climbs in from the right-click menu when they fit (the animal's body size times
the gene's capacity, e.g. 0.51 for operators). The parts of Big and Small's pilot code that need a person (skills,
traits, ideology, relations, the eject ability) are skipped for animals; only the faction passes over. Consciousness
works as on people: Pilotable and Operator required leave the animal unconscious without a pilot, operators add +40%.
With Vanilla Expanded Framework a player animal with a pilot inside can be drafted (`Patches/AnimalDraft.cs`), and it has an eject button.

### Gene abilities

Genes with abilities (fire spew, foam spray, acid spray, piercing spine, longjump legs, breaths, leaps...) work on
animals when every ability's verb and comps are classes listed in `animalAbilityVerbs` / `animalAbilityComps` in
`Defs/AnimalGeneRules.xml`, each checked to work with an animal caster (`AnimalAbilities.cs`). Animals with such a gene
get a vanilla ability tracker: vanilla 1.7 already shows ability buttons for colony animals while drafted, and
animals that fight on their own (defending their master, manhunting) already use offensive abilities through
`JobGiver_AIFightEnemy`. A gene ability does not make an animal draftable; aiming it by hand needs drafting from
somewhere else (a pilot inside, Vanilla Genetics Expanded's controller implant...). Hemogen costs are paid from the food bar by animals without a
hemogen gene (`Patches/AbilityCostPatches.cs`); the AI keeps a 25% reserve.

### Gene inheritance (people and animals)

One rule for both (`GeneInheritance.cs`): a gene both parents carry, as endogene or xenogene in any mix, always passes
on; an endogene of one parent passes on half the time, as in vanilla; a xenogene of one parent doesn't pass on. The
child gets every inherited gene as an endogene. As in vanilla, archite and melanin genes aren't inherited, genes missing
their prerequisite are dropped and the draw is repeated until metabolism is within -5..+5.

- People (`Patches/InheritancePatches.cs`): replaces vanilla's draw in `PregnancyUtility.GetInheritedGenes`; skin
  color, the hair color fallback and Inbred are added as in vanilla. Xenotype naming is vanilla's. Better Gene
  Inheritance replaces the same draw, so the two shouldn't run together (a warning is logged).
- Animal live birth: the genes are drawn at mating and kept on the pregnancy; the first young gets them, littermates
  draw their own. No Inbred for animals.
- Eggs: a fertilized egg remembers both parents' genes when laid (`CompEggGenes`), each hatchling draws from them, and
  eggs with different parent genes don't stack.

### Natural genes

Every animal is born with the genes that describe its species, as endogenes (`NaturalGenes.cs`, rules in
`Defs/NaturalGenes.xml`). A rule gives a gene to the animals that match its conditions: explicit species, the
species' own base stats (comfortable temperatures, speed, toxic resistances, vacuum resistance, armor, flammability),
flesh type, laying eggs, a water movement cost, eating corpses, being a pack animal, body size, having a comp, or
already yielding the meat, leather and blood a flesh, leather or blood gene would give. Vanilla genes are always used; genes of other mods carry `MayRequire` and
appear when that mod is active (egg laying from VRE Saurid or Alpha Genes, pork flesh and pigskin on pigs, insect
flesh and bug blood on insectoids, pack mule, frostbite resistance, feline genes, hibernation, cheek pouches).

- The genes are active, like any other gene. So that an animal is exactly as strong as its species is without this
  mod, the base of every animal is corrected by what its natural genes give (`NaturalBaseline.cs`): a hidden hediff
  whose stage is the exact opposite of the stat offsets and factors, capacity modifiers, pain and damage factors of
  the natural genes the animal carries. Vanilla adds a hediff's and a gene's modifiers in the same sums and products,
  so they cancel exactly. Stat explanations show both lines: the gene, and "base correction for natural genes".
- The races' own base stats are not edited: the game also reads them without a pawn (which animals fit a biome's
  season, for one).
- The correction follows the genes the animal carries, active or not. If a xenogerm overrides a natural gene, the
  animal loses what that gene gave: cold weakness on a muffalo replaces its cold tolerance.
- A gene whose numbers can't be undone is never natural: a factor of zero (Unstoppable), a capacity cap, a forced
  trait. What a gene does besides numbers stays: hibernation, cheek pouches, pollution stimulus, moving through water,
  never getting food poisoning. Conditional stat bonuses aren't corrected.
- On the species it is natural to, a gene costs no metabolism: hunger, its explanation in the info card and the total
  under the Genes tab skip it (`Patches/NaturalGenePatches.cs`). Without this every animal would eat far more.
- A gene that is natural to another species works without a correction: a crossbred young can inherit the other
  parent's natural gene, and there it adds to the stats.
- Every gene a rule gives to animals counts as animal-compatible, so it can be implanted in any animal, also where
  the compatibility rules see no effect in it (dark vision, infrared sensors, hibernation, egg laying). On a species
  it isn't natural to, it acts without a correction, like any implanted gene.
- The egg laying genes (`eggLayingGenes` in `Defs/AnimalGeneRules.xml`) work on animals that bear live young
  (`AnimalEggs.cs`): the mother carries for a fifth of the gestation, then lays as many eggs as the litter would have
  been, and they hatch into her own species after the rest of the gestation time. There is one egg def for every
  species, `AXG_AnimalEgg`; each egg carries its species and incubation time and hatches through vanilla's
  `CompHatcher`, so it needs 0 to 50 °C, stacks with eggs of the same species and parent genes, and remembers both
  parents and their genes like any fertilized egg. The mods' own code, which turns a pregnancy into a human egg, is
  skipped for animals (`Patches/EggGenePatches.cs`).
- Genes are given when an animal is generated and when it spawns, so animals from older saves get theirs. Young get
  the species' genes at generation and inherit the rest by the inheritance rule.
- Archite genes are never natural (they aren't inherited). Anomaly entities get none.
- The mod setting stops giving the genes; animals that have them keep them.

Other mods' genes were checked before they went into the rules. Left out on
purpose: VRE Saurid's Cold-blooded (its own, much harsher hypothermia), Goji's Cud chew (changes how much whole herds
eat, and its hediff reads the joy need) and Parroting (answers taming and training interactions).

Insectoids (insectoid flesh, including Vanilla Genetics Expanded's insectoid hybrids) have their own rules, which pick
before the general ones and take their `slots` (a species gets one gene per subject: toxins, armor, eyesight,
stomach, vacuum, healing). With Vanilla Races Expanded - Insector they get its insect genes: detoxifier tubules,
hardened chitin for the armored, cuticle shell, infrared sensors, robust midgut, pyro-resistant chitin for those that
can't burn, antimicrobial peptides for those that regenerate, acid glands for the acidspitter (it already has that
very ability), plus insect flesh, insect blood and chitin leather from the product rule and Vanilla Gravship
Expanded's sealed exoskeleton. Without those mods they get the nearest vanilla gene (Robust, Dark vision, Fire
resistant, the tox genes). Insect genes that would change behaviour are left out: hypothermic slowdown (its cold
damage would add to the insectoid's own), heatshock, insect pheromones, jelly, chemfuel and acid sacks, colossal and
microsized.

Dev mode → Debug actions → Outputs → Animal Xenogerms → NaturalGenesBySpecies lists every species with its genes and
the rule behind each. Starting the game with `-axgnaturalgenes` writes the same list to the log.

### Natural coats

Animals carry a coat gene, an ordinary hair color gene, and their young inherit it (`Coats.cs`, palettes in
`Defs/CoatPalettes.xml`, new colors in `Defs/CoatGenes.xml`). With several coat genes one is active, as with people's
hair color. A palette lists a species' coats; each is one of:

- the species' own texture, unchanged (`original`): the color the species has in vanilla;
- one of the looks vanilla already draws for the species (`variant`, an index into the kind's alternate graphics).
  Vanilla picks such a look by the animal's id; for an animal with a color gene the gene picks
  (`PawnGraphicUtils.TryGetAlternate`), so the look is inherited. A new animal gets the gene of the look vanilla shows
  for it, so vanilla's mix of looks and every existing animal's look stay as they are;
- a repainted coat: the texture in the gene's color, the way any hair color gene works on an animal. New animals draw
  one of the palette's coats by weight; animals from older saves get the original.

Shipped palettes: horse (vanilla's seven looks), guinea pig (six looks), muffalo (its own slate blue plus a darker
storm blue and a lighter mist blue). Seven hair color genes are new, for colors no existing gene matched; people
are never generated with them. A coat of the species' own palette leaves the wool plain; a color from outside the
palette (a xenogerm) repaints the base texture and colors the wool as before. A young that drew no coat gene takes
the germline coat of one parent. `docs/screenshots/coats.jpg` shows all of them in game.

### Mind genes: training, taming, pens, revenge

Genes about learning, memory and temper act on animals through what animals have instead of skills
(`AnimalMind.cs`, one `AnimalMindGeneDef` per gene in `Defs/AnimalMindGenes.xml`, patches in
`Patches/AnimalMindPatches.cs`): the chance of each training attempt, of each taming attempt, how fast training and
tameness fade, the trainability level (none, intermediate, advanced; vanilla's own per-pawn hook, which Odyssey's
sentience catalyst also uses), not roaming and so needing no pen (vanilla's per-pawn roaming, which an Odyssey
prosthetic also switches off), and the chance to turn on whoever hurts it. Shipped: quick and slow study, high and low
grey matter (trainability +1 and -1), genius, solid grey matter, no study and incapable of learning (learn nothing
new, forget nothing), eidetic memory (forgets nothing), very simple mind (trainability -2), dead calm, serene and
dormant (no pen, never takes revenge), kind instinct, coward, the aggressive genes (harder to train and tame, more
revenge) and route memory (no pen). A gene with such a def is animal-compatible even if it forces a trait, disables
work or needs or causes mental breaks, which do nothing on an animal; Big and Small's simple mind is left out because
its skill clamp reads skills without checking that the pawn has any.

### Litter genes (Big and Small)

Multiple offspring and litter offspring work on animals (`LitterGenes.cs`). On people the gene's `babyBirthCount` list
is the number of babies, drawn at random; on an animal the number drawn multiplies the mother's own litter: a live
birth (vanilla's birth runs that many times, each with a litter of its own), the eggs of a live-bearing animal with
an egg laying gene, and an egg layer's clutch of fertilized eggs. Eggs laid for eating are not multiplied. Only the
mother's gene counts. Litter offspring is x4.7 on average, multiple offspring x2.2.

### Gene ages on animals

Gene ages are in human years. For animals with genes every such age is read in proportion to the race's life
expectancy (a 15-year muffalo at 7.5 counts as an 80-year human at 40): `minAgeActive`,
`biologicalAgeTickFactorFromAgeCurve` (Ageless and similar), and the size-by-age curves of Big and Small and VEF
(Endless Growth). `Patches/AgingPatches.cs` transpiles the age reads in those places.

The lists live in `Defs/AnimalGeneRules.xml`. Dev mode → Debug actions → Outputs → Animal Xenogerms
shows the verdict for every loaded gene.

## Where it shows

- A paw in the corner of every compatible gene (can be turned off in the mod settings) and a line in
  every gene tooltip and info card.
- Gene assembler: a row under the xenotype name says whether the xenogerm is animal-compatible; the
  tooltip lists incompatible genes and why.
- Xenogerm and genepack inspect text.
- On an animal, the surgery appears only when an animal-compatible xenogerm is on the map, and the
  selection dialog lists only those.
- Animals that carry genes show the Genes tab.

## Code map

| File | What |
|---|---|
| `Patches/GeneTrackerPatches.cs` | tracker for animals (new pawns and old saves), `AddGene` whitelist gate, dev-tool guard, custom-xenotype and absorb fixes |
| `Patches/ImplantPatches.cs` | surgery availability, xenogerm dialog filter, target guard |
| `Patches/UIPatches.cs` | Genes tab, tooltips, paw badge, assembler row, inspect text |
| `Patches/CoatColorPatches.cs`, `CoatRecolor.cs` | hair color genes set the animal's coat color |
| `Patches/WoolColorPatches.cs` | the same color on sheared wool, apparel and fabric furniture made from it |
| `Patches/ButcherPatches.cs` | flesh and leather genes (VEF) swap an animal's meat and leather |
| `AnimalAbilities.cs` | which gene abilities work on animals, ability tracker for animals |
| `Patches/AnimalDraft.cs` | VEF drafting for animals with a pilot inside |
| `Patches/AbilityCostPatches.cs` | hemogen ability costs paid with food by animals |
| `NaturalGenes.cs`, `Defs/NaturalGenes.xml` | natural genes: the rule def, which species gets which genes, giving them |
| `NaturalBaseline.cs`, `Defs/NaturalBaseline.xml` | the hidden correction that keeps an animal with natural genes at its species' vanilla stats |
| `AnimalEggs.cs`, `Defs/AnimalEgg.xml` | an animal that bears live young lays eggs of its own species with an egg laying gene |
| `AnimalMind.cs`, `Defs/AnimalMindGenes.xml`, `Patches/AnimalMindPatches.cs` | mind genes: training, taming, forgetting, trainability, pens, revenge |
| `LitterGenes.cs` | Big and Small's litter genes multiply an animal's litter, mammal eggs and fertilized clutches |
| `Patches/EggGenePatches.cs` | other mods' egg laying genes don't turn an animal's pregnancy into a human egg |
| `Patches/NaturalGenePatches.cs` | natural genes at pawn generation, no metabolism cost on their species, correction kept in step, tooltip |
| `Coats.cs`, `Defs/CoatPalettes.xml`, `Defs/CoatGenes.xml` | natural coats: palettes per species, the gene picks vanilla's look, coat inheritance |
| `SelfTest.cs` | in-game check of natural genes, base correction, coats and births; runs only with `-axg_selftest` |
| `GeneInheritance.cs` | the inheritance rule shared by people and animals |
| `Patches/InheritancePatches.cs` | people's gene draw, animal pregnancy, birth, egg laying and hatching |
| `Patches/PilotPatches.cs` | Big and Small pilot genes on animals: humanlike-only steps skipped, draft and eject while piloted |
| `Patches/TraitPatches.cs` | stats of traits forced by genes, on animals |
| `Patches/AgingPatches.cs` | gene ages on animals in proportion to life expectancy |
| `AnimalXenogermsMod.cs` | settings, Harmony, adds the surgery to every flesh animal race |

`docs/` holds the code audits of RimWorld 1.7 this design is based on.

## Self-test

`RimWorld -quicktest -axg_selftest` starts a colony, spawns animals and checks natural genes, the base correction
(stats with genes equal stats without), coats and births, then lines up the coats for a screenshot and quits. Results
are in the log with the prefix `[AXG selftest]`. It also logs the average color of every animal texture, which is what
the coat colors were chosen from.

Adding `-axg_scene_coats`, `-axg_scene_recolor` or `-axg_scene_genes` skips the checks and sets up one clean scene for
a screenshot instead (cleared ground, noon, paused; the first two without the interface). The pictures in
`docs/screenshots` were taken this way.

## Performance

Measured on 2026-11-24 with `tools/bench` (RimWorld 1.7.5014, all DLC, i9-13900K): one save with a herd of 660 farm and
wild animals, loaded without the mod and with it, three runs each.

| | without the mod | with the mod |
|---|---|---|
| One tick, 660 animals | 0.61 ms | 0.67 ms |
| One tick, 150 animals | 0.19 ms | 0.20 ms (difference within the spread of single runs) |
| One tick, no animals | 0.07 ms | 0.07 ms |
| Memory per animal | 8.5 KB | 9.3 KB |
| Generating one animal | 36 µs | 39 µs |
| Game startup | | +175 ms |

- The cost is about 0.09 µs per animal per tick and nothing when there are no animals. At speed 3 the game needs a
  tick to fit in 2.8 ms, so 660 animals take about 2% of that and a colony with 100 animals about 0.3%.
- It comes from what every animal now carries: the game ticks its gene tracker and its hidden base-correction hediff
  every tick, and each stat calculation walks its genes. With 660 animals one tick has about 680 gene tracker ticks,
  740 gene activity checks, 600 roaming checks and 66 stat calculations on animals. No memory is allocated per tick.
- People pay for one thing: `Gene.Active` is patched (gene ages on animals) and takes 1.6 ns instead of 1.3 ns.
- With Vanilla Expanded Framework, Big and Small, Alpha Genes and VRE Saurid loaded on both sides the animals carry
  1.5 natural genes on average instead of 0.9, and the tick difference stays inside the noise (+0.03 ms median at 660
  animals). Generating an animal there takes 158 µs instead of 78 µs, because those mods recalculate on every gene
  added.
- Not measured: drawing on a real graphics card (the benchmark runs on a software renderer). Preparing an animal for
  drawing takes about 8% more CPU time. A repainted coat is generated the first time a species is seen in a shade;
  the species' texture is read back from the graphics card once and kept, later shades only repaint it.

### Dubs Performance Analyzer

Checked on 2026-11-26 with Dubs Performance Analyzer 1.7.21 in a normal game on the graphics card (RTX 3090), the same
kind of save with 660 animals running at speed 3, without and with the mod, 45 seconds per view:

| Analyzer view | without the mod | with the mod |
|---|---|---|
| Game tick (Tick → Single Tick) | 0.75 ms per tick | 0.80 ms per tick |
| Speed | 360 of 360 TPS, 60 FPS | 360 of 360 TPS, 60 FPS |
| Harmony Patches (all of the mod's 11 patches) | | 0.18 ms per frame (1.1% of a frame), 0.01-0.05 µs per call |
| Pawn Tick, Statistics | | within the run-to-run spread |

That is 0.08 µs per animal per tick, in line with the benchmark above. The screenshots of these views and the
Analyzer's rows are made by `BENCH_DUBS=1 BENCH_REAL_DISPLAY=:1 tools/bench/run.sh` (see below).

In the game, Dev mode → Debug actions → Outputs → Animal Xenogerms → Performance logs this session's numbers: startup
time, animals with genes on the maps, coats generated and how long that took. The startup time is also in the log
(`[Animal Xenogerms] Startup took ...`).

### Benchmark

`tools/bench/run.sh [rounds]` needs `xvfb-run` and the lavapipe Vulkan driver, and the game must be closed. It builds
the mod and a small test mod (`tools/bench/Source`), makes a save with the herd once, then loads that save without and
with Animal Xenogerms in turn and prints the comparison (`compare.py`): milliseconds per tick for three herd sizes,
nanoseconds per call for the game functions the mod patches, time and memory per generated animal. While it runs it
points the game's `Mods/AnimalXenogerms` link at this repository and restores it afterwards, together with the
player's log files. Useful settings (environment variables, all listed at the top of the script):

- `BENCH_OUT=folder` keeps the save and results; with the same folder a later build is measured on the same save.
- `BENCH_CPUS=0-15` pins the game to the fast cores of a hybrid CPU.
- `BENCH_MODS="package.id ..."` adds mods to both sides.
- `BENCH_ARGS="-axg_bench_count=2000"` counts calls per tick of the patched functions instead of timing.
- `BENCH_PROFILE=40` records a CPU profile of each side with `dotnet-trace` (`profile.py` summarizes it). The samples
  land on the runtime's safe points, so use it for the rough picture, not for small differences.
- `BENCH_DUBS=1` lets the save run at speed 3 with Dubs Performance Analyzer (Workshop 2038874626) open and captures
  its views on each side: a screenshot and the Analyzer's rows per view in `results/dubs`, summarized by `dubs.py`.
  `BENCH_DUBS_ENTRIES` picks the views by their Analyzer translation keys, `BENCH_DUBS_SECONDS` the time per view.
  The storyteller is off and hover effects are hidden during the run; these helper patches use the Analyzer's own
  Harmony id, so they do not show up in its Harmony Patches view.
- `BENCH_REAL_DISPLAY=:1` (with `BENCH_DUBS`) runs on the real screen and graphics card instead of off-screen, where the
  software renderer makes FPS and TPS meaningless. Steam starts the game (`steam -applaunch`), because the NVIDIA
  driver crashes in Vulkan init when it is started any other way; the test profiles get full screen on the monitor at
  `BENCH_WINDOW_POS` (default `0,0`), no sound, no edge scrolling and "run in background".

## Build

`dotnet build -c Release` in `Source/AnimalXenogerms` writes `1.7/Assemblies/AnimalXenogerms.dll`;
in `Source/AnimalXenogerms.VPE` it also writes `1.7/Mods/VPE/Assemblies/AnimalXenogerms.VPE.dll` (needs VPE and VEF
from the Steam workshop folder).

## Release

The game uploads the whole mod folder to the Workshop, so releases go out from a clean copy. `tools/release.sh build`
compiles and copies only what the game needs into `../animal-xenogerms-release`; `use-release` and `use-dev` switch
the game's `Mods/AnimalXenogerms` link between that copy and this repository; `save-id` copies
`About/PublishedFileId.txt`, written by the first upload, back here (`build` also does that before it replaces the
copy, so the Workshop id can't be lost). The Workshop page text is in
`docs/workshop-description.txt`.

## Planned

- Fertility genes on animals (Fertile, fertility stat with a human-equivalent age).
- Gene extractor accepting animals.
