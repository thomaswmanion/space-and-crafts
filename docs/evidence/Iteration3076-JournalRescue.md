# Iteration 3076 — Journal and rescue

Project-local date 2026-12-31. Overall 546/12 = 45.50 (46 rounded). Game length 10/100.

## Implemented

- Field Journal discovery pages offer individual selection and tracking. The HUD points toward the selected discovery, including the next fold sign or banner press.
- Spectrum collectors play distinct procedural sounds and captions. Urgent combat captions take priority over routine movement cues and use reading time and responsive sizing.
- Junction sign text depth-tests against the scene. The rescue camera presents staged captions for the King, restored colors and the roads.
- Added a browser journal smoke runner and optional rescue frame capture to the story runner.

## Evidence

- Isolated Spectrum acceptance passed water, three collectors, relocation and saved completion after reload.
- Release WebGL build succeeded with zero errors and warnings.
- Browser keyboard story route reached three boss hits, rescue and hub unlock in 221 seconds, with no reported errors. This automated time is not a first-playthrough duration. [Route data](Iteration3076-StoryRoute.json)
- Browser journal selection and tracking were visually confirmed from captures. [Selection](Iteration3076-Journal.png) · [Tracked HUD](Iteration3076-Tracked.png)
- A rescue frame showed the King caption. [Rescue frame](Iteration3076-Rescue.png)

## Limits

Audio mix, physical controller response, continuous animation, sign readability at distance, and natural discovery still need player review. The screenshot-based journal runner does not automatically assert rendered text. The rescue frame does not establish all camera shots. No additional kingdom or measured campaign duration was accepted.
