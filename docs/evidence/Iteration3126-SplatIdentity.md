# Iteration 3126 — Splat's mapmaker appearance

2026-12-31. The active Splat shell now uses lavender, with blue eyes and an orange-tipped signal antenna attached to the animated cap. The existing backwards cap remains. The field pack has teal straps and flap, a raised brass star and curved stitching. Foot-weighted triangles receive a pink boot material while arms retain their purple material.

## Verification

Unity recompiled and the WebGL build passed with zero errors or warnings. The browser motion run checked the active body, eyes, boot material, antenna, teal pack and supported shaders through idle, run, rising jump, landing, turn and rest. No browser errors were reported. The captured front and rear views show the integrated appearance.

[Front](Iteration3126-Splat-Idle.png) · [Rear in motion](Iteration3126-Splat-Run.png) · [Jump](Iteration3126-Splat-Jump.png)

The boot split uses a private readable mesh and falls back to the original limb material if bone mapping or geometry is unavailable. This run confirmed the boot material was active. The screenshots do not establish continuous animation quality, physical controller feel or the added mesh's frame-time cost. The eyes retain the existing geometry and the boots use the existing foot shape.
