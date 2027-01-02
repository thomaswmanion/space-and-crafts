# Iteration 3240 — Splat surface

The runtime shell material now uses interpolated skinned normals in place of the tiled plush normal map and limits smoothness. This reduces a potential source of sparkle while retaining authored color and shadow casting. Toe-bone weights now remain in the boot surface partition, including when Unity instantiates the limb material.

Unity recompiled. WebGL built with zero errors and two warnings. The close-up browser test used real mouse and movement input, measured an 82.72-degree camera sweep, captured front and side views and eight moving samples, and reported no runtime exceptions. The first test used unbounded mouse coordinates and failed its sweep threshold; the bounded-input retest passed.

[Front](Iteration3240-SplatSurface/Front.png) · [Side](Iteration3240-SplatSurface/Side.png) · [Moving](Iteration3240-SplatSurface/Moving3.png) · [Telemetry](Iteration3240-SplatSurface/closeup-orbit-result.json)

The captures show the rendered character at gameplay distance with crops enlarged for inspection. They do not establish a frame-by-frame shimmer reduction or physical-controller feel. Those reviews remain open.
