# Iteration 3120 — Splat motion and surface handling

Date 2026-12-31. WebGL build Iteration3120-SplatPolish-WebGL.

- Filtered planar velocity before deriving the cosmetic acceleration overlay, with a small dead zone to reduce contact jitter. Lean and balance now use the configured run speed.
- Preserved base texture, UV scale and offset when converting unsupported materials to the fallback shader, including legacy MainTex sources.
- Added opt-in WebGL surface telemetry and camera viewport checks to the Splat motion capture. The capture checks the active skinned visual and supported shaders.

## Evidence

Unity recompile passed. WebGL built with zero errors or warnings. Browser keyboard input captured idle, run, rising jump, grounded landing, turn and rest. All six samples retained the player in the viewport and reported supported shaders. The active visual had one skinned renderer. Browser error list was empty.

[Idle](Iteration3120-Splat-Idle.png) · [Run](Iteration3120-Splat-Run.png) · [Jump](Iteration3120-Splat-Jump.png) · [Land](Iteration3120-Splat-Land.png)

These stills and telemetry establish active rendering and sampled movement states. They do not establish a visible fallback-material change on the supported active shaders, continuous animation quality, tactile feel or physical controller acceptance. The original purple character design is retained. Scores remain unchanged pending visual and feel review.
