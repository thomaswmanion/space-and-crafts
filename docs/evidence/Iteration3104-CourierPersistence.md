# Iteration 3104 — Courier persistence and deck traversal

Project-local date 2026-12-31. Overall 549/12 = 45.75 (46 rounded). Game length 10/100.

## Delivered

Courier ground selection favors a reachable upper surface. Its sweep checks low deck steps and compares penetration at the current and next poses when starting overlapped. Sweep distance now matches the actual movement step. This lets the courier leave nearby plank edges while retaining obstacle and ground checks.

The isolated probe exercises four Spring Span orientations with the production Update, follows a staged leader through the route, and reconstructs checkpoint and completion states from disk. A virtual gamepad probe checks WaterGun press, hold and release plus right-stick input and centering. The browser runner verifies Continue after reloading the same origin and profile, and adjusts placement distance with normal scroll input when needed.

## Verification

- Unity isolated Play Mode passed the deck cases, full staged escort, disk reconstruction, delivery and virtual gamepad checks. Physical controller feel remains unverified.
- Release WebGL built with zero errors and warnings.
- Fresh WebGL keyboard/mouse play gathered materials, placed a Spring Span, repaired and escorted the courier, delivered it, reloaded the page and selected Continue. Restored stage 3 was confirmed. The successful run took 687 seconds. [Trace](Iteration3104-CourierWalk.json) · [Delivery](Iteration3104-CourierDelivered.png) · [Restored](Iteration3104-CourierRestored.png).
- Earlier builds reproduced a stationary courier at a plank edge. The first run of this build stopped before placement because the runner's initial preview was outside repair range; a scroll adjustment and retest passed. One successful run does not establish reliability across all placements or hardware.
- The task-owned preview and browser closed. Unity remains on port 7800 with Play Mode stopped.
