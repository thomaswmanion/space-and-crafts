# Iteration 3084 — Lost Courier

Project-local date 2026-12-31. Overall 546/12 = 45.50 (46 rounded). Game length 10/100.

## Delivered

Added an optional Lost Courier encounter in the Paperwind region. Wash the jammed courier, fit a built field craft, lead it to its depot and claim the saved reward. The courier steers around obstacles and checks ground support. Its articulated parcel body, vane, flag and directional cues are original procedural visuals. The field journal and expanse atlas expose its stages and tracking.

## Verification

- Unity compilation passed. The isolated staged probe passed follow, premature-delivery rejection, delivery, completion and saved reward. It calls water, interaction and follow handlers directly and stages travel and aiming.
- Release WebGL built with zero errors or warnings. The keyboard story route reached three boss hits, rescue and hub unlock in 240 seconds. This is automated timing. [Route](Iteration3084-StoryRoute.json).
- Browser journal selection and tracking rendered the courier waypoint. [Selection](Iteration3084-JournalSelection.png) · [Tracking](Iteration3084-JournalTracked.png).
- The physical courier walk timed out at waypoint 18 after 362 seconds, still moving toward the regional target. It did not reach the courier. [Walk trace](Iteration3084-CourierWalk.json). Natural aiming, craft fitting, escort and visual quality remain unverified.
- The old log-tail waiter missed the staged PASS after log rollover and timed out. The actual Unity log contained the PASS. Added a byte-offset waiter in `tools/playtests/wait-unity-acceptance.ps1`; its syntax was checked, but a fresh end-to-end invocation remains unverified.

## Remaining

Verify the entire courier encounter through normal player input, both supported craft alternatives and save/reload. Review the courier visuals and escort behavior in motion. Keep game-length and quality scores unchanged pending stronger acceptance evidence.
