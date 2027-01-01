# Iteration 3212 — Pressure Lab approach

Moved the lab to a hillside site with more space between the apparatus and nearby foreground props.

Unity passed 13 walkable ground samples, swept approach clearance, a camera-to-inlet collider sightline, wrong-route venting, selection recovery, three calibrations and saved reward. The probe stages player positions.

WebGL built with zero errors or warnings. Browser keyboard and mouse input recorded 3/3 clear collider samples for both Splat and the inlet, vented the wrong route and completed all three outputs. The first browser run stopped on the runner's narrow aim tolerance after one output. An adjusted aiming tolerance passed the retest without changing gameplay. The isolated preview closed.

[Approach capture](Iteration3212-PressureApproach.png) shows the scene. Collider checks cannot detect renderer-only occlusion. Human visual and physical-controller review remain open.

Scores remain 578/12 = 48.17. Game Length remains 10/100.
