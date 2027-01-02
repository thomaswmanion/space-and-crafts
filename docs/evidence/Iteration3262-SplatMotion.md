# Iteration 3262 · Splat surface and motion

Date 2027-01-02

## Delivered

Splat's cap and limbs share the body's stable cloth shading, with shadow reception and high-frequency normal sampling disabled and smoothness capped. Authored colors, shadow casting and glossy eyes remain. Grounded pivots can lead with the body, head and arms even at low travel speed.

## Verification

Unity compiled. The isolated motor probe passed stable material identities, cloth settings, bounded renderer and bone rotation steps, and 10.49 m of displacement. The probe used staged movement.

Release WebGL succeeded with zero errors and five warnings, 124,990,447 bytes. Browser input captured front, side and moving views and passed the 82.72-degree camera sweep. The captures were inspected for visible surface artifacts. They do not establish temporal shimmer reduction or physical controller feel.

[Front](Iteration3262-SplatMotion/Front.png) · [Side](Iteration3262-SplatMotion/Side.png) · [Moving](Iteration3262-SplatMotion/Moving3.png) · [Telemetry](Iteration3262-SplatMotion/closeup-orbit-result.json)

Scores unchanged. Overall 579/12 = 48.25 (48 rounded). Game Length 10/100.
