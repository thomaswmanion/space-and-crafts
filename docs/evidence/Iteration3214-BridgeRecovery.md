# Iteration 3214 — Ribbon Bridge recovery

Return chevrons now sit higher, with wider strokes and a short stem. Added read-only bridge span and shoulder telemetry and a browser test using keyboard input.

Unity built WebGL with zero errors and two reported warnings. The build log includes deprecated object-finding API warnings and a WebGPU JavaScript compiler warning. The staged motor drop landed on the shoulder and reached the bank, but only 12/16 walking frames had grounded and walkable support. The 90% gate failed. The staged test does not initiate a jump.

Browser input assembled the bridge and jumped. The first attempt landed near the shoulder, then failed to reach the far bank with the castle arch reported as an obstruction. The retest followed the near-bank centerline but landed outside the shoulder tolerance. These attempts do not establish successful recovery. Both isolated previews closed.

The next useful evidence is a contact trace along the shoulder and a controlled jump trajectory. Human visual and controller review remain open.

Scores remain 578/12 = 48.17. Game Length remains 10/100.
