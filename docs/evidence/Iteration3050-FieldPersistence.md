# Iteration 3050 — Field assembly persistence

Project-local date 2026-12-30. The acceptance action is to gather Resin and Coil, assemble and place a Pressure Jet in the field, then Continue with the materials and placement intact.

## Delivered

- `PlayerProgressSave.cs` records which inventions were assembled in the field. Older saves retain their existing bench behavior.
- `RainbowMaterialWorkshop.cs` restores field-assembled inventions without spawning a distant bench demonstration. The origin is recorded before the build event saves the unlock.
- `WebGLPlaytestTelemetry.cs` exposes opt-in read-only field nodes, ownership and placement state.
- `tools/playtests/rainbow-field-crafting.cjs` drives material gathering, table selection, placement and a same-origin Continue through real browser inputs.
- `RainbowPortableAssemblyProbe.cs` checks the saved origin and compares it with a normal build event.

## Evidence and limits

Isolated Unity Play Mode passed missing-material rejection, assembly, duplicate rejection, progression, one build event, saved origin and an unmarked comparison recipe. The comparison simulates the bench event. It does not reload the scene.

WebGL build 3050 succeeded with zero errors and warnings. The physical browser route timed out after 600 seconds while gathering materials. The runner did not capture its last position, so the cause is unclassified. Placement and Continue remain unverified. The next test needs progress snapshots and a changed navigation method before retrying.

Scores remain unchanged. No first-playthrough duration was measured.
