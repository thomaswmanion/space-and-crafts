# Space & Crafts Agent Guide

## Project goal

Build **Space & Crafts** into an original, highly polished open-world 3D mascot adventure with playful platforming and hands-on STEM crafting. See [the world and crafting vision](docs/WORLD_AND_CRAFTING_VISION.md). The long-term quality target is the responsiveness, readability, charm, density, and finish associated with top-tier 3D platformers, while keeping the characters, mechanics, worlds, music, and presentation legally and creatively distinct.

The authoritative production backlog is [TODO.md](TODO.md). Read it before making substantial changes and update it whenever work completes, scope changes, or new requirements are discovered. Maintain [docs/FEATURE_HISTORY.md](docs/FEATURE_HISTORY.md) as the dated, append-only implementation history for features across the project.

## Current priority

Follow [the world and crafting vision](docs/WORLD_AND_CRAFTING_VISION.md). Favor freely chosen exploration, land-based challenges and reusable STEM inventions. Keep the ten kingdoms expandable and Rainbow the permanent hub.

Build Rainbow Kingdom first as a connected, explorable world and permanent hub. The rescue is a story objective players can pursue, alongside independent discoveries, quests and experiments. Preserve the responsive movement and charm of a great mascot platformer while giving players the freedom to choose where to go and what to make.

Rainbow's long-term scale target is roughly 100 regulation soccer fields (about 714,000 m²) of connected, meaningfully walkable land. Measure accessible area and activity density separately. The 10–20 minute initial rescue route remains a pacing target for the story, with additional optional hub exploration available before and after it.

When recipes share a material pair, expose each supported result in the field table. Verify the selected result, placement guidance and physical use. Keep new regions connected through readable land routes and independent activities.

Prioritize Splat's movement, camera, animation, combat and tools, varied land-first regions, discoverable craft materials and combinations, distinct craft enemies, the Castle and Rainbow King rescue, and polished UI, audio, VFX, saving and WebGL stability. Build the ten-kingdom campaign outward from this hub as the shared systems and Rainbow acceptance mature. See [TODO.md](TODO.md) for the current gates.

## Efficiency goal

Ship large, coherent player-facing feature batches. Group related work into a playable milestone, with several connected improvements and enough time to implement them. Prefer a substantial route, encounter, or presentation pass over a succession of tiny patches. Set a short milestone outcome and acceptance criteria before starting.

Parallelize independent implementation with up to three agents using exclusive files. The coordinator owns integration, Unity/editor operations, and shared documentation. Give agents meaningful feature deliverables and require concise handoffs with files and verification limits.

Use fast checks while developing, including compilation when integrating and focused tests for risky changes. Run one integrated Play Mode pass for the batch. Build and smoke-test WebGL at meaningful milestone or release boundaries, or earlier when a change affects WebGL-specific behavior. Reuse passing evidence when unaffected. Investigate failures proportionally and defer nonblocking polish to the next batch with a TODO. Longer batches may span multiple hours when useful. Avoid repeated diagnostic-only cycles and unnecessary rebuilds.

Keep one Unity Editor service on port 7800 and one isolated WebGL preview when needed. Close task-owned previews at the end. Update the feature history, TODO and full scorecard once per integrated batch. Keep chat concise and put detailed evidence in the project docs. Keep 95/100 as the eventual quality target.

## Working rules

- Treat `TODO.md` as a living plan. Mark tasks complete only when implemented and verified.
- Maintain `docs/FEATURE_HISTORY.md` across all project areas. Whenever a feature is implemented, materially changed, or removed, append a dated entry in the same iteration. Include the local ISO date, iteration/build or commit when available, what changed, the relevant files or scenes, and the verification evidence and its limits. Log completed implementation separately from planned work; never describe a feature as verified when only code, generated scenes, or a compile exists without the appropriate runtime evidence. Record feature regressions/removals too, and link to the detailed TODO or scorecard record instead of duplicating long reports. For diagnostic-only iterations, do not invent a feature entry.
- Before finishing each iteration, check that every implemented feature from that iteration appears in `docs/FEATURE_HISTORY.md`, update `TODO.md` and the complete scorecard as required, and confirm the history date matches the project-local date.
- Delegation does not move this responsibility: every subagent must report the features it implemented or materially changed, the affected files/scenes, and the verification performed and its limits to the coordinating agent. The coordinating agent owns the integrated history, TODO, and scorecard updates; avoid parallel edits to those shared logs. If the iteration is diagnostic-only, record findings in `TODO.md`/the scorecard and add no feature-history row.
- Maintain `docs/ODYSSEY_SCORECARD.md` as the current scorecard and update its complete category table after every iteration, including game length even when its score is unchanged. Recalculate the overall mean, cite the current evidence/build cutoff, and keep observed results distinct from targets and estimates.
- The long-game acceptance target is 10 playable kingdoms, 8–12 hours for a first-playthrough main story, and 12–18 hours including optional exploration and secrets; see `TODO.md` and `docs/CAMPAIGN_PACING.md`. Keep Rainbow Kingdom as Level 1/permanent hub and its first-slice route at 10–20 minutes. Do not award campaign-length progress based on planned hours alone.
- Prefer the highest-priority unblocked open-world hub and crafting acceptance work over unrelated breadth.
- Preserve the original child-created character concepts and their playful handmade personality.
- Never copy protected characters, levels, music, dialogue, branding, or distinctive assets from other games.
- Replace prototype primitives with authored assets incrementally; do not break playable functionality while upgrading presentation.
- Keep gameplay systems data-driven, testable, and separated from editor scene-generation code.
- Prefer reusable prefabs and ScriptableObject data over permanently expanding procedural scene-builder methods.
- Maintain keyboard, mouse, and controller support.
- Keep WebGL playable, but document features that require a higher-fidelity desktop/console target.
- Target stable 60 FPS on the agreed reference hardware and test changes proportionally to their risk.
- For gameplay batches, verify compilation and the affected playable route. Regenerate affected scenes when required. Build and smoke-test WebGL at milestone boundaries or when WebGL-specific risk warrants it.
- Do not claim top-tier production quality based only on more primitives or effects. Judge quality by control feel, authored art, animation, level design, audio, usability, and polish together.
- Record newly discovered bugs and production tasks in `TODO.md` instead of leaving them implicit.

## Definition of done

A task is complete only when its implementation exists, works in its intended context, has no known blocking regressions, and has been tested at the appropriate level. A generated scene or successful compile alone is not sufficient for player-facing features.
