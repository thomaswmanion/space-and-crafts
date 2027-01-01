# Iteration 3200 — Splat shell

Splat’s Odyssey body uses the URP shadow-reception-off variant. The authored material includes the keyword for WebGL, and runtime preparation stabilizes matching body materials. The rig, color and shadow casting remain intact. This removes cap-to-body shadow reception too.

The isolated Unity capture compared the same posed shell at 0° and ±35° with reception on and off. The stable view has less faceted self-shadowing. [Shadow on](Iteration3200-SplatShadowOn.png) · [Stable shell](Iteration3200-SplatStable.png). The comparison is offscreen URP rendering, not a capture of the original rescue lighting.

WebGL built with zero errors or warnings in 213.5 seconds. The motion/orbit smoke passed 32 samples and four motion windows with zero JavaScript errors after the harness accepted the new material name. The preview was closed. [Gameplay orbit](Iteration3200-SplatOrbit.png). WebGL distance captures do not establish close-up pixel quality or physical controller feel.

Scores are 575/12 = 47.92; Game Length remains 10/100.
