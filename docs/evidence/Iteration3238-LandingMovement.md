# Iteration 3238 · Landing movement

Date 2027-01-01

## Implementation
Splat snapshots planar velocity at impact for directional body, head and arm follow-through. A descending jump buffer gets a final grounded-frame opportunity. A short stitched ripple follows the landing surface and scales with impact strength.

## Verification
Unity script reload completed. WebGL built with zero errors and two warnings. Browser keyboard input completed a standing jump and a moving jump. Both reported a landing sequence, pose weight and ripple intensity. The moving jump traveled 6.15 m. Recorded impact speeds were 16.75 and 16.77 m/s.

[Standing landing](Iteration3238-StandingLanding.png) · [Moving landing](Iteration3238-MovingLanding.png) · [Samples](Iteration3238-LandingSamples.json)

The captures can lag the short ripple. Telemetry confirms its enabled intensity, not perceived visual quality. The browser route did not specifically test a buffered jump or physical-controller feel. Scores unchanged at 579/12 = 48.25, with Game Length 10/100.
