# Iteration 3078 — Open land and crafts

Project-local date 2026-12-31. Overall 546/12 = 45.50 (46 rounded). Game length 10/100.

## Implemented

- Elastic Sling uses a lower, faster forward launch than Windcloth. Fixed pinwheels retain their existing behavior.
- Creekside guidance follows the marked bank on return and permits direct movement to nearby targets on the spur.
- Button-Bolt Guards display ground-following shove rails and a chevron during their tell. Ground samples are limited to roughly 13 Hz.
- Rescue duo camera scoring penalizes overlapping projected character bounds.
- The field-pair probe checks launch velocity and creek directions. The browser story runner preserves obstruction recovery across boss target changes.

## Verification

- Isolated Play Mode assembled both recipes, triggered the sling at 12.00 horizontal / 8.50 vertical, checked creek direction math, lit the prism and verified its saved claim and restoration. Approaches and gathering were staged.
- Release WebGL built with zero errors and warnings.
- Two keyboard browser story attempts reached the boss and landed two hits, then timed out. Neither reached rescue or hub unlock. No JS errors were reported. [First run](Iteration3078-StoryRoute.json) · [Retry](Iteration3078-StoryRetry.json) · [Stall frame](Iteration3078-Stalled.png)
- The second attempt followed one runner recovery change. The stall may involve the bridge approach or relay targeting. The evidence does not establish a gameplay defect or a harness-only cause.

## Remaining

Review the guard warning in motion, the sling's travel feel, return navigation on foot and the rescue composition. Capture continuous movement and collision evidence at the bridge seam before another story retry. No campaign duration or additional playable kingdoms were established.

Workflow references used include Unity Pipeline scripts and build-and-compilation, and Craft Game Floors playable-loop and game-feel.
