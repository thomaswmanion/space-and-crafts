# Iteration 3064 — Atlas zoom and motion capture

The atlas supports zooming around a selected site, centering on the player and resetting the map. Map texture, survey overlay and selectable markers share the same clipped coordinates. Active waypoint guidance moved above the play area, away from the field kit. Trail sign labels were resized to fit their boards.

The new physical-input Splat capture runner records idle, run, jump, land, turn and rest. Its first run mislabeled jump and landing because screenshot timing lagged input. The corrected run waits for grounded and airborne telemetry before capturing. [Motion samples](Iteration3062-SplatMotion.json) · [Run](Iteration3062-SplatRun.png) · [Jump](Iteration3062-SplatJump.png) · [Land](Iteration3062-SplatLand.png) · [Turn](Iteration3062-SplatTurn.png)

## Verification

The isolated zoom geometry probe passed reset, selected centering, edge clamping and coordinate round trip. WebGL built with zero errors or warnings. Browser input selected Hub Pressure Experiment, clicked zoom twice and reset the map. [Zoom](Iteration3064-HubJetZoom.png) · [Reset](Iteration3064-HubJetReset.png) · [Waypoint](Iteration3064-HubJetWaypoint.png)

The motion capture showed some mirrored text at the edge of the hub sign even after label resizing. A depth-tested text shader was added for the next integrated build. Natural Splat feel and continuous visual flicker remain unreviewed.
