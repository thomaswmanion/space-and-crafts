> Current direction — [World and crafting vision](WORLD_AND_CRAFTING_VISION.md). Kingdoms support free exploration, optional quests and material-based STEM inventions. Rainbow’s rescue is a story route within the permanent open hub.

# Ten Worlds Plan — Space & Crafts

Production map for the first **10 planned worlds**, each with a **unique adventure invention**, and a **non-primitive visual bar**.

North star: `GOAL.md`. Living tasks: `TODO.md`.

## Visual bar (hard)

“Ready” for a world requires:

1. **No stacked Unity primitives** (cube/sphere/capsule/cylinder) as hero, invention, enemy, or landmark finals.
2. **Organic / subdivided / sculpted meshes** (smooth normals, readable silhouettes, material language).
3. Models that read as **game-realistic props/characters** at play distance — not graybox toys.
4. Explicit `TEMP ART` only while a mesh still fails the bar; remove TEMP banners when replaced.

Pipeline order per asset:

1. `OrganicMeshFactory` / authored mesh bake (in-engine high-poly stand-in)
2. Commissioned or imported final FBX/glTF when available (`docs/MISSING_ASSETS.md`)
3. Prefab swap + validator proof

## Shared loop (every world)

Explore freely, gather materials, discover problems and build reusable inventions. Optional secrets and experiments reward curiosity. Each kingdom introduces a signature invention and a finale, with multiple routes where practical. See [World and crafting vision](WORLD_AND_CRAFTING_VISION.md).

## The ten worlds

| # | World | Fantasy | Unique invention | Boss exam idea | Current status |
|---|---|---|---|---|---|
| 1 | **Rainbow Kingdom - The Arrival** | Cosmic handmade shelf | **Boing-O-Matic** (spring+dish+crystal) | Launch into Scrap-Storm weak point | Level 1 and central hub; vertical slice in progress, acceptance incomplete. |
| 2 | **Beeping Caves Kingdom - Chime Hollows** | Indigo caverns with resonant mineral arches and two-note crystal signals | **Pingline Spooler** (winding spool+tuning-fork hook+ping crystal) | Read a visible two-pulse tell, ping a safe anchor, and open the folded-paper Warden's sealed passage | Scene and graybox retheme exist; catalog-locked and omitted from current build; runtime loop and boss unverified. |
| 3 | **Leaf Lands - Magnet Marsh** | Leafy foil wetlands where magnetic tides gather craft scraps | **Junk Magnet Gauntlet** | Pull storm core into a grounded mud catch | Scene scaffold exists; catalog-locked and omitted from current build; runtime loop and boss unverified. |
| 4 | **Bubble Bazaar** | Floating market islands | **Paint Bubble Raft** | Ride bubble through paintstorm vents | Scene scaffold exists; catalog-locked and omitted from current build; runtime loop and boss unverified. |
| 5 | **Clockwork Crater** | Broken toy astronomy | **Wind-Up Bridge Bug** | Deploy bug bridges over gears | Scene scaffold exists; catalog-locked and omitted from current build; runtime loop and boss unverified. |
| 6 | **Mountain Lands - Frosted Filament** | Icy craft threads | **Heat-Tape Torch** | Melt freeze locks on titan spool | Scene scaffold exists; catalog-locked and omitted from current build; runtime loop and boss unverified. |
| 7 | **Echo Atelier** | Sound-sculpt studio | **Boom Dish Redirector** | Bounce blasts into resonator weak points | Scene scaffold exists; catalog-locked and omitted from current build; runtime loop and boss unverified. |
| 8 | **Tide Tinker Yard** | Ship-breaking shallows | **Vacuum Skimmer** | Suck debris, spit to jam sluice boss | Scene scaffold exists; catalog-locked and omitted from current build; runtime loop and boss unverified. |
| 9 | **Nebula Nursery** | Soft star-garden | **Star Seed Planter** | Grow platforms under collapsing bridges | Scene scaffold exists; catalog-locked and omitted from current build; runtime loop and boss unverified. |
| 10 | **Scrap Cathedral** | Stained-glass junk temple | **Glass Sail Shield** | Parry light beams into crystal heart | Scene scaffold exists; catalog-locked and omitted from current build; runtime loop and boss unverified. |

**Setting note:** Rainbow Kingdom is Level 1 and the central hub/first level. After its finale, its dormant rainbows should open routes through space to the other nine kingdoms, with the player staying in Rainbow Kingdom to choose a destination. Current catalog data marks only Level 1 playable; Levels 2-10 remain locked and are absent from the current build. Keep the existing World 02 scene path, serialized world ID `corkscrew_canopy`, invention ID `vine_spooler`, and scene object hooks as stable compatibility identifiers unless a deliberate save migration is later required. These are internal identifiers only; player-facing copy and art direction use the cave theme.

The Beeping Caves use a short, recognizable two-note motif. Important route information must also appear as visible expanding rings and clear anchor glows, so no required puzzle or traversal cue depends on hearing. Keep a broad connected floor and safe recovery route; an unsuccessful Pingline latch must not send Splat into a void.

## Invention contract (code)

Each world invention must:

- Appear via adventure craft (visible snap/assemble), not a menu
- Change traversal **and** solve the boss
- Own a `WorldDefinition` + `InventionDefinition` ScriptableObject
- Own a high-poly mesh prefab (no primitive finals)

## Readiness checklist (per world)

- [x] WorldCatalog contains scene paths and definitions for all ten planned levels.
- [x] Scenes for Worlds 01-10 exist in the project. This is content scaffolding, not proof that each world is playable.
- [x] Targeted Arrival smoke evidence exists for Rainbow Kingdom (Level 1); full vertical-slice acceptance remains incomplete under `TODO.md`.
- [ ] Complete all Level 1 vertical-slice acceptance gates in `TODO.md`, including human keyboard/controller review and fresh-save progression.
- [ ] For each of Worlds 02-10, include the scene in the build only after its runtime loop, unique invention, boss exam, save/return path, camera/input, and recovery have been verified.
- [ ] Run a Play Mode smoke and a player-facing progression pass for each later world.
- [ ] Review authored hero, invention, enemy, and landmark assets against the visual bar at play distance; replace remaining temporary assets as needed.
- [ ] Commission/import final FBX/glTF assets where needed and remove remaining TEMP banners.

**Current gate truth (2026-12-09):** `systemsPlayable` is true only for World 01; Worlds 02-10 are false. The WebGL Build Profile dry-run validates HomeMenu, RainbowWorld_Arrival, and WorkshopHub. The latest verified exact WebGL build (Iteration 2742) loaded the menu and Arrival and completed the gather/craft route to Rattle's checkpoint, but only part of Level 1 is playable and its full slice is not accepted. Worlds 02-10 remain prototypes, locked, and absent from the build. `RainbowHubRouteBoard` also requires the Rainbow Kingdom completion flag, a playable catalog entry, and a scene present in the build before travel succeeds.

**Validator limit:** `TenWorldsReadinessValidator` opens each scene and checks for a `Splat_TEMP` object, any `Organic_` mesh or `ART_` MeshFilter, and an invention/build-site marker. It checks for a boss only in World 01. A pass therefore establishes structural presence, not a complete collect-craft-traverse-secret-boss loop or production readiness for Worlds 02-10.

Historical evidence dated 2026-10-05 records scene-asset work, an Arrival smoke, and a `TenWorldsReadinessValidator` PASS claim. The referenced `Logs/ten-worlds-ready1.log` is absent in the current workspace. The validator source checks structural presence rather than complete runtime loops; the historical PASS claim does not certify Worlds 02-10 as playable. Current route flags and build settings remain authoritative. Keep the nine later kingdoms on the roadmap while World 1 remains the active vertical slice.

## Production staging

The complete vision is ten levels. Once Rainbow Kingdom (Level 1) passes its vertical-slice gate, Worlds 2–5 are the next active production tranche; Worlds 6–10 remain planned and should follow as capacity allows. This stages the work without shrinking the ten-level campaign vision.

## Immediate build order

1. Finish and verify the Rainbow Kingdom Level 1 vertical slice against `TODO.md`: Splat movement/camera/combat/abilities, open-land route and craft loop, enemy families, Rainbow Castle boss, visible King rescue, and space-route unlock. Obtain human keyboard/controller feedback; keep the overall score honest until the slice gates pass.
2. After Level 1 acceptance, make World 02 the first future route to enter the build. Complete the Beeping Caves retheme, accessible Pingline Spooler loop, safe connected traversal, and Warden exam before marking its catalog entry playable.
3. Build Worlds 03-10 sequentially from their concepts and inventions. For each one, finish a complete explore -> gather -> craft -> traverse -> secret -> boss -> gateway loop and verify it in Play Mode before setting its catalog flag or adding it to the release build.
4. Review world-specific visuals and replace in-engine stand-ins with commissioned or imported final assets where they fail the play-distance visual bar.
