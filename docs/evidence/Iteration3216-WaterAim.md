# Iteration 3216 — Moving water aim

Splat’s tool-bearing arm moves forward during water aim and his body counterbalances lateral movement. The authored locomotion continues beneath the pose. The camera eases a small distance and field-of-view adjustment during spray and release.

Unity’s isolated debug-input probe recorded 9.20 m lateral displacement, 36 moving-aim frames, four shots, 0.1° hold yaw and 0.2° release drift. The first compile failed on the probe namespace; the corrected compile and probe passed.

WebGL built with zero errors and two reported toolchain warnings. Browser keyboard and mouse input strafed 9.43 m right and 6.26 m left, fired ten shots, and returned the pose blend from 1 to 0. Maximum hold yaw change was 6.72°. The isolated preview closed.

[Strafing](Iteration3216-WaterStrafe.png) and [release](Iteration3216-WaterRelease.png) captures show the rendered scene. These checks cover a short open-land movement sequence. Combat framing, visual quality across angles and physical-controller comfort remain open.

Scores remain 578/12 = 48.17. Game Length remains 10/100.
