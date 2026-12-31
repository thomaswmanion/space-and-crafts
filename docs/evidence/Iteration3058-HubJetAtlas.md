# Iteration 3058 — Hub experiment discovery

The optional Pressure Jet experiment has an in-world guide near Resin and an entry in the atlas Quests list. The waypoint points to Resin until a suitable portable Jet is placed, then follows the landing circle. Completed experiments clear their waypoint. Firing a second eligible Jet switches the active marker to that Jet.

## Verification

The isolated Unity run passed water launch, landing, save and atlas tracking both before placement and with the landing target. The landing offset was 0.76 m. The atlas check exercises its API, and the player and Jet are staged with debug input.

WebGL built with zero errors or warnings. In-world sign readability and natural map navigation remain unreviewed. The subsequent browser smoke checks atlas interaction on the integrated build.

The integrated 3060 browser smoke selected Hub Pressure Experiment in Quests and set its waypoint. [Atlas](Iteration3060-HubJetAtlas.png) · [Waypoint](Iteration3060-HubJetWaypoint.png). The sign was not reviewed in this smoke.
