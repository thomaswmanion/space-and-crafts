# Iteration 3052 — Hub land connection

The western hub approach had a walkable-looking seam that dropped Splat before he could reach starter materials. A broad, collidable meadow shoulder now joins the hub to the western land. Its height envelope limits grade across the approach. Resin and Coil moved onto the nearby connected ground; material IDs and recipes remain unchanged.

## Evidence

- The isolated Unity ground probe passed all 315 samples across five lanes. This checks ground continuity and slope at the sampled points, not player movement.
- The WebGL build completed with zero errors or warnings. A physical keyboard route crossed the seam and collected Resin at approximately x=-83 after 96 seconds. The recorded route reached within 23 m of Coil at 122 seconds. The recording ends there, so placement and Continue remain unverified in this run.
- [Earlier failed route](Iteration3052-BeforeConnection.json) and [capture](Iteration3052-BeforeConnection.png) show the previous approach. [Recorded improved route](Iteration3052-RecordedRoute.json) contains the physical input positions.
- The shoulder samples the landscape once at creation. Reference-hardware frame time and visual review across the whole boundary remain open.
