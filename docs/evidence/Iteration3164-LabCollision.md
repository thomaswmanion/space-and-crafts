# Iteration 3164 — Lab collision and labels

The Material Bend Lab has a convex collider matching the visible base. Its billboard uses larger text on a dark backing. The browser runner now approaches the base with keyboard input before completing the water tests.

Unity staged checks passed. The final WebGL build succeeded with zero errors and warnings in 182.3 seconds. Browser keyboard and mouse play gathered four materials, sampled a minimum 1.28 m horizontal distance from the bench center during the approach, and completed all three tests in 170 seconds after boot. No browser errors were reported.

The contact check samples horizontal distance and does not establish exact collision shape. Captures show improved contrast, with some label overlap against the upper HUD at close range. Physical controller feel and browser save reload remain unverified.

Scores remain unchanged at 570/12 = 47.50. Game Length remains 10/100.
