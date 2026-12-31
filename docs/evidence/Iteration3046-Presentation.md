# Iteration 3046 — Rainbow presentation

Project-local date 2026-12-30. The acceptance action is to read the Castle trail sign from either side and have the rescued King turn toward nearby Splat.

## Delivered

- `RainbowKingdomLandTrail.cs` places matching outward-facing labels on both sides of trail signs.
- `RainbowKingdomEndingDirector.cs` turns the rescued King toward Splat within 7 m, including after a saved hub return. The captive and live rescue staging remain unchanged.
- `SplatVisualRepair.cs` caches the active Meshy rig instead of resolving its skinned children every frame. It resolves again after destruction, reparenting or deactivation.
- `tools/playtests/rainbow-story-route.cjs` captures the exposed relay and rescued idle state and uses a wider approach stopping distance.

## Evidence and limits

Isolated Unity Play Mode passed the Castle sign face geometry and near/far visitor direction checks. These establish geometry and direction math only. WebGL build 3046 succeeded with zero errors and warnings. No frame-time profiling was performed for the Splat cache.

The [relay capture](Iteration3046-RelayRetest.png) shows the directional marker in play. Two browser attempts reached the Castle and landed two and one hits respectively. Neither completed rescue. The [retest result](Iteration3046-Retest.json) reported clear physical sightlines at the stall, with no JavaScript exceptions. The runner remains unreliable around the moving boss. King response and both sign faces still need visual acceptance in the actual build. The prior 3044 route completed rescue once.

The next verification of the boss route needs a changed approach or new evidence. No new first-playthrough duration or kingdom acceptance was measured.
