# Iteration 3074 — Player and field readability

Spectrum Terrace now uses circle, triangle and diamond collector markers alongside color. Its atlas entry shows progress and points to the next unlit collector. On-site instructions name the Resin + Petal recipe.

Camera stick smoothing uses the bounded orbit timestep and clears negligible residual drift. Splat's visual sole correction holds changes below 6 mm while grounded and resets in air. Pencil attacks show a diamond at the committed impact point during windup.

Files include `RainbowSpectrumTerrace.cs`, `RainbowExpanseAtlas.cs`, `SpectrumTerraceAcceptance.cs`, `PlatformingCameraRig.cs`, `SplatMeshyAnimatorDriver.cs` and `PencilAimCue.cs`.

The isolated Spectrum probe passed progress, next-waypoint and saved completion checks. Release WebGL built with zero errors or warnings. Browser keyboard input captured grounded run, airborne jump, landing and turn with no reported errors. [Motion data](Iteration3074-Motion.json) · [Jump](Iteration3074-SplatJump.png) · [Land](Iteration3074-SplatLand.png).

The samples do not establish continuous sole stability, controller response, pencil cue readability or visual quality at the distant terrace. Those remain player-led review gates.
