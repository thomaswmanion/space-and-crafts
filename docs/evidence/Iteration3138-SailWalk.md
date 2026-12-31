# Iteration 3138 — Sail Lab on-foot completion

2026-12-31. Splat can reach the Sail Cart Lab from the hub on foot, turn the sail and launch three trials. The carriage now moves during the launch, the wind pennant animates, and the readout shows live distance and trial status. Close-range labels shrink or hide to reduce camera obstruction. The browser runner rejoins the ramp before approaching the controls.

## Verification

Unity recompiled and the isolated probe passed live carriage movement, track clearance, reset, completion and save reconstruction. WebGL built with zero errors or warnings. An ordinary keyboard-driven WebGL route reached the lab and completed 90°, 0° and 45° trials at 9.95, 0.00 and 7.04 m. The browser reported no errors. The successful route took 503 seconds after boot. The first attempt stalled beside the raised deck; the runner was corrected to enter via the ramp and the retest passed.

[Completion view](Iteration3138-SailLabComplete.png) · [Route telemetry](Iteration3138-SailWalk.json)

The browser run used automated keyboard input. Human controller feel, reference-hardware frame time and a browser reload of the saved lab remain unverified.
