# Iteration 3042 — Rainbow story route and craft choices

Project-local date 2026-12-30. The acceptance action is to craft the signal pinwheel, enter the Castle, hit Rattle’s relay three times, rescue the King and unlock the hub.

## Implemented

- `ScrapStormSentinel.cs` shows relay exposure time and stomp progress.
- `RainbowCombinationTable.cs` separates comparing results from tracking missing samples and exposes result navigation.
- `CameraCollision.cs`, `CameraOcclusionFadeTarget.cs` and `CameraFramingZone.cs` hide the marked boss visual when its bounds cover Splat, restoring it after the sightline clears.
- `WebGLPlaytestTelemetry.cs` exposes opt-in read-only story targets and state. `Temp/Iteration3042dRoute.cjs` drives the browser with keyboard input and cleans up its isolated preview and browser profile.
- Added isolated probes for relay captions, craft choice callbacks and visual bounds intersections, wired into `ArrivalLandBatchProbe.cs`.

## Evidence and limits

Unity isolated Play Mode passed all three probes. These cover formatting, staged UI callbacks and bounds geometry. They do not establish physical controller input or visual quality.

WebGL build 3042d succeeded with zero errors and four warnings from the Unity WebGL toolchain, including WebGPU browser compatibility and the deprecated stack trace symbol. Build size 124,790,722 bytes. No reference-device frame-rate measurement was made.

The [earlier browser run](Iteration3042-RouteBeforeTelemetryFix.json) reached rescue and hub unlock through keyboard input. Its boss state became unavailable after the defeated object was disabled, so the runner missed completion. Telemetry was corrected afterward. The next run reached [two hits](Iteration3042-TwoHits.json), and the final build reached [one hit](Iteration3042-FinalRoute.json) before the no-progress timeout. Both reported no JavaScript errors. The [final screenshot](Iteration3042-FinalStall.png) shows foreground obstruction near the Castle. It does not establish which object blocked the player or that the new boss-specific handling resolves it.

The corrected runner has not yet recorded an end-to-end rescue pass. Natural camera, combat, crafting and full Continue remain unreviewed. No first-playthrough timing or additional kingdom acceptance was measured. Scores remain unchanged.
