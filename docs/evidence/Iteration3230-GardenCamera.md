# Iteration 3230 · Garden camera

Date 2027-01-01

## Implementation
Garden walls and their trim participate in camera occlusion. Marked targets remain hidden for 0.18 seconds after the last sightline hit to reduce grazing flicker. Collision remains active. Telemetry reports rendered sight samples alongside physical sight samples.

## Verification
Unity script reload completed. WebGL build succeeded with zero errors and three warnings. The keyboard/mouse browser route reached the Wall-Kick Garden, registered two wall kicks and collected the ribbon. All 34 sampled frames passed viewport and rendered sight checks. Minimum camera distance was 5.05 m. The run took 115 seconds including travel.

[Garden](Iteration3230-GardenInside.png) · [Wall kick](Iteration3230-WallKickPose.png) · [Reward](Iteration3230-WallKickReward.png)

The sampled route does not establish continuous visibility or human camera comfort. Physical-controller review remains open. Scores unchanged at 579/12 = 48.25, with Game Length 10/100.
