# Iteration 3048 — Field crafting

Project-local date 2026-12-30. The acceptance action is to open the material table while exploring, combine owned samples into a portable invention and enter placement without returning to a bench.

## Delivered

- `RainbowFieldTableAccess.cs` opens field crafting with B or the gamepad north button. A scaled hint appears after collecting a field sample.
- `RainbowCombinationTable.cs` reuses the comparison UI in the field. Supported recipes assemble from owned samples and enter portable placement. Fixed inventions still require their bench.
- `RainbowMaterialWorkshop.cs` validates ownership and duplicate builds, then raises the existing build event without deploying a distant bench object.
- `ArrivalTrailCraftsDirector.cs` installs the field access. `RainbowPortableAssemblyProbe.cs` checks missing materials, assembly, duplicate rejection, progression and one build event.
- The browser runner checks keyboard opening and closing of the field table.

## Evidence and limits

Isolated Unity Play Mode passed staged portable assembly and the existing presentation checks. WebGL built with zero errors and warnings. The browser opened and closed the table with B and Escape. [Field table capture](Iteration3048-FieldTable.png) · [Route result](Iteration3048-Route.json).

The first browser attempt pressed B during startup and missed the open. A delayed input retest passed. The subsequent story route stopped near the crossing, before the Castle gate. No JavaScript exceptions were recorded. The staged check covers assembly and progression in the isolated session. Physical placement after field assembly, controller input and a full save reload remain unverified. Existing save restoration still recreates bench demonstrations for unlocked designs.

Crafting and progression rises from 77 to 78 for portable assembly and verified keyboard access. Game length remains 10/100. No first-playthrough duration was measured.
