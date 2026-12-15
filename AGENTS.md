# Space & Crafts Agent Guide

## Project goal

Build **Space & Crafts** into an original, highly polished 3D mascot platformer. The long-term quality target is the responsiveness, readability, charm, density, and finish associated with top-tier 3D platformers, while keeping the characters, mechanics, worlds, music, and presentation legally and creatively distinct.

The authoritative production backlog is [TODO.md](TODO.md). Read it before making substantial changes and update it whenever work completes, scope changes, or new requirements are discovered. Maintain [docs/FEATURE_HISTORY.md](docs/FEATURE_HISTORY.md) as the dated, append-only implementation history for features across the project.

## Current priority

Do not spread effort evenly across the entire imagined game. First produce a final-quality 10–20 minute **Rainbow Kingdom vertical slice** containing:

1. Splat's production-quality movement, camera, animation, combat, invisibility, phasing, and water gun.
2. A polished outdoor route with exploration, platforming, enemies, secrets, collectibles, and strong visual guidance.
3. Several production-quality enemy families, including robots, Doom Orbs, scissors, and pencils.
4. Rainbow Castle, a memorable robot boss battle, the visible Rainbow King hostage rescue, and the spaceship unlock.
5. Final-quality UI, audio, VFX, accessibility basics, saving, performance, and WebGL stability for this slice.

The campaign contains ten levels total. Rainbow Kingdom is Level 1 and the permanent hub; after its finale, the player can travel through the revealed rainbows to the other nine kingdoms (Levels 2–10). Produce and accept the Rainbow Kingdom vertical slice first. Only scale production into Levels 2–10 after the Level 1 slice meets its acceptance criteria in `TODO.md`.

## Efficiency goal

Optimize for **accepted player-facing progress per work block**. The immediate target is one small, demonstrable improvement to Rainbow Kingdom in each block; don't count probes, agent activity, or code volume as progress. Before work, state one player action and a measurable pass condition. Prefer fixing a known issue immediately and verifying only the changed behavior plus its critical path.

Keep each block focused on one acceptance gate. Use one canonical route and make sure the test input reaches the game before attributing a failure to gameplay. For an inconclusive check, allow one setup correction and one retest (maximum 10 active minutes); then document the blocker and move to a different deliverable. Reopen that check only when the test method or evidence changes. Avoid consecutive diagnostic-only blocks.

Parallelize implementation when it shortens the critical path: up to three agents at once, each with a bounded, merge-ready task and exclusive files. Every task states the deliverable and required handoff evidence. The coordinator owns Unity/editor work, integration, the single build/smoke pass, and shared logs. Skip audit-only delegation and broad one-agent-per-system swarms.

Bundle implementation, one integrated verification pass, and documentation in the same block. Timebox to 30 active minutes excluding imports/builds; reuse passing evidence unless the change could invalidate it. Classify failures as product, harness, or environment before retrying. Keep one Unity Editor service on port 7800 and one isolated WebGL preview; clean up the preview at block end.

Keep user chat to the action, meaningful result, blocker, or completion; put detailed evidence and score changes in project docs. Keep 95/100 as the eventual acceptance bar, not a reason to polish unrelated systems before the current slice gate is playable. A block without a shipped change must close with a named blocker and a different next deliverable.

## Working rules

- Treat `TODO.md` as a living plan. Mark tasks complete only when implemented and verified.
- Maintain `docs/FEATURE_HISTORY.md` across all project areas. Whenever a feature is implemented, materially changed, or removed, append a dated entry in the same iteration. Include the local ISO date, iteration/build or commit when available, what changed, the relevant files or scenes, and the verification evidence and its limits. Log completed implementation separately from planned work; never describe a feature as verified when only code, generated scenes, or a compile exists without the appropriate runtime evidence. Record feature regressions/removals too, and link to the detailed TODO or scorecard record instead of duplicating long reports. For diagnostic-only iterations, do not invent a feature entry.
- Before finishing each iteration, check that every implemented feature from that iteration appears in `docs/FEATURE_HISTORY.md`, update `TODO.md` and the complete scorecard as required, and confirm the history date matches the project-local date.
- Delegation does not move this responsibility: every subagent must report the features it implemented or materially changed, the affected files/scenes, and the verification performed and its limits to the coordinating agent. The coordinating agent owns the integrated history, TODO, and scorecard updates; avoid parallel edits to those shared logs. If the iteration is diagnostic-only, record findings in `TODO.md`/the scorecard and add no feature-history row.
- Maintain `docs/ODYSSEY_SCORECARD.md` as the current scorecard and update its complete category table after every iteration, including game length even when its score is unchanged. Recalculate the overall mean, cite the current evidence/build cutoff, and keep observed results distinct from targets and estimates.
- The long-game acceptance target is 10 playable kingdoms, 8–12 hours for a first-playthrough main story, and 12–18 hours including optional exploration and secrets; see `TODO.md` and `docs/CAMPAIGN_PACING.md`. Keep Rainbow Kingdom as Level 1/permanent hub and its first-slice route at 10–20 minutes. Do not award campaign-length progress based on planned hours alone.
- Prefer completing the highest-priority unblocked vertical-slice task over adding unrelated breadth.
- Preserve the original child-created character concepts and their playful handmade personality.
- Never copy protected characters, levels, music, dialogue, branding, or distinctive assets from other games.
- Replace prototype primitives with authored assets incrementally; do not break playable functionality while upgrading presentation.
- Keep gameplay systems data-driven, testable, and separated from editor scene-generation code.
- Prefer reusable prefabs and ScriptableObject data over permanently expanding procedural scene-builder methods.
- Maintain keyboard, mouse, and controller support.
- Keep WebGL playable, but document features that require a higher-fidelity desktop/console target.
- Target stable 60 FPS on the agreed reference hardware and test changes proportionally to their risk.
- For gameplay changes, verify compilation, regenerate affected scenes when required, build WebGL, and smoke-test the browser build.
- Do not claim top-tier production quality based only on more primitives or effects. Judge quality by control feel, authored art, animation, level design, audio, usability, and polish together.
- Record newly discovered bugs and production tasks in `TODO.md` instead of leaving them implicit.

## Definition of done

A task is complete only when its implementation exists, works in its intended context, has no known blocking regressions, and has been tested at the appropriate level. A generated scene or successful compile alone is not sufficient for player-facing features.
