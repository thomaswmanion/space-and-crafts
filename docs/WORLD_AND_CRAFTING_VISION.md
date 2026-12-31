# World and crafting vision

## Direction and acceptance

Space & Crafts is an expandable open-world mascot adventure. The family’s vision combines the freedom of a living online-RPG world with responsive, playful 3D platforming and hands-on STEM invention. Players choose their destinations, discover optional quests and experiments, and tackle challenges primarily on connected land. Story objectives provide direction without forcing a single path or repeated fatal jumps.

Rainbow Kingdom is Level 1 and the permanent hub. Rescuing the Rainbow King opens nine visible rainbow roads through space to Levels 2–10. A revealed road and a playable destination are separate milestones. Mark unfinished kingdoms honestly until their gameplay and return travel pass acceptance. The initial Rainbow story targets 10–20 minutes within roughly 100 soccer fields of meaningful connected land. Measure accessible area and activity density in play.

Players gather materials, compare inventions made from the same pair, assemble and place them in the field, observe physical results, and reuse designs in new regions. Expand the vocabulary of materials, recipes, quests and craft-themed enemies through data-driven systems. Preserve Splat’s child-created design and original handmade art. The campaign targets 8–12 hours of first-playthrough story and 12–18 hours with optional exploration. These are targets until measured.

Prioritize a playable Rainbow vertical slice before producing the remaining kingdoms. Track accepted player-facing changes in the dated feature history, current gates in TODO, and all quality categories including game length in the scorecard. The eventual quality target is 95/100 across categories.

## Player experience

World of Warcraft’s freedom of exploration informs the family’s direction. Each kingdom should offer multiple approaches, optional stories and safe land-based challenges. Players can carry and reuse inventions while choosing their own route. The rescue is one story objective within the larger hub.

See [campaign pacing](CAMPAIGN_PACING.md), [the backlog](../TODO.md) and [the scorecard](ODYSSEY_SCORECARD.md).

## Crafting and STEM

Find materials in the world, inspect their properties, combine them into useful inventions, and test what those inventions do. Let players experiment with cause and effect through mechanisms such as leverage, force, motion, light, structures and material properties. Give clear, age-appropriate feedback, allow safe retries, and make discoveries useful in multiple places. Craft-themed enemies and playful handmade objects belong in the same world.

Favor discoverable recipes and optional challenges that reward curiosity. Teach through visible results and short explanations. Avoid requiring a fixed route for every experiment. Track which materials, recipes, experiments and outcomes are actually playable and saved.

## Field crafting acceptance

A player should be able to discover two materials, see every supported invention made from that pair, compare their uses, and choose which to assemble. Show whether a craft can be carried into the field. Placement should explain terrain constraints and launch direction before commitment. Different inventions may share materials when they teach different physical effects.

Keep recipes and regional experiments extensible. Reward exploring and testing inventions across the land, including optional routes and discoveries that remain available when revisiting the hub. Craft-themed enemies should provide readable warnings and recover safely on uneven ground.

## Connected land measurement

Iteration 3070 sampled 962,725 m² of connected support, 134.8% of the 714,000 m² target. The 5 m grid checks slope, capsule clearance and four-neighbor height differences. It does not establish continuous traversal or meaningful activity density. Review both in player-led play. [Measurement and limits](evidence/Iteration3070-ConnectedLand.md).

## Exploration records

The atlas should distinguish surveyed land from areas still to explore while keeping major landmarks and trails legible. Survey progress should survive Continue. Regional approach markers should help players recognize places from the ground. Optional field experiments should accept different physical solutions and preserve partial progress.

## Production and acceptance

- Keep the ten kingdoms and the 8–12 hour main story / 12–18 hour with optional content targets. These are unmeasured targets until first-time playtests establish them.
- Treat Rainbow's 10–20 minute rescue as one possible story route within the larger hub. Optional exploration adds time independently.
- Verify connected ground and safe routes, navigation, varied meaningful activities, persistence and accessibility in the actual build. A terrain bounding box or planned quest count alone does not establish quality.
- Preserve the child's original concepts and use legally distinct art, sound and mechanics. Compare control feel, clarity and polish with leading platformers while keeping the world original.

## Iteration 2948 field learning

Windcloth Lift and Spring Span extend the material pair experiments. Starloom Springs lets players restore three water channels in any order, while regional route completions visibly restore local structures. Partial progress survives Continue. Staged handlers passed; natural use and playtime remain unmeasured. [Evidence](evidence/Iteration2948-FieldDiscovery.txt).

## Iteration 2950 field use

Windcloth Lift and Spring Span now have safe land trials with physical landing and deck support checks. Observations explain air lift and load distribution, and both discoveries persist. Debug-steered traversal and reload passed. Natural play remains unverified. [Evidence](evidence/Iteration2950-FieldInventionTrials.txt).

## Iteration 2952 regional actions

Regional stations now use fitted crafts, a phase gate, water and ground pounds. The atlas shows terrain and trails with optional directional guidance. Four routes passed staged motor and ability checks. The atlas opened in WebGL and its contrast was improved. Continuous travel and human play remain unverified. [Evidence](evidence/Iteration2952-RegionalQuests.txt).

## Iteration 2954 connected travel

Trail lookahead and junction arrows guide optional travel through the hub connector. Awakened waystones allow return to previously visited regions. A continuous motor run reached all four quest regions and completed the Spool quest. Human navigation and duration remain unmeasured. [Evidence](evidence/Iteration2954-TrailWaystones.txt).

## Iteration 2956 continuous quests

All four regional quests passed a continuous isolated motor run using live crafting, water, phase and pound inputs. A phased gate crossing no longer depends on a center-frame sample. Nearby action hints explain station interactions. Human feel and duration remain unmeasured. [Evidence](evidence/Iteration2956-ContinuousQuests.txt).

## Iteration 2958 guidance

Regional instructions follow the active input device, and nearby hint text respects the accessibility scale. Atlas controller navigation passed a virtual-device check. Physical controller and enlarged hint layout review remain open. [Evidence](evidence/Iteration2958-ControlPrompts.txt).

## Iteration 2960 field sites

Players can calibrate a water-driven wheel and deploy a crafted Spring Span at regional sockets. The atlas lists both activities. Staged input and persistence checks passed; natural discovery and all routes remain unreviewed. [Evidence](evidence/Iteration2960-FieldSites.txt).

## Iteration 2962 regional materials

Five regional deposits offer alternate sources for the four reusable materials. The atlas and combination table can track a nearby source. Staged collection and persistence passed; natural discovery and physical UI navigation remain unreviewed. [Evidence](evidence/Iteration2962-FieldDeposits.txt).

## Iteration 2964 craft encounters

Regional patrols show warning perimeters and atlas instructions. Players can stomp scissors or cool a lit Doom Orb and spray again to disarm it. Staged combat and reward persistence passed; natural encounter feel remains unreviewed. [Evidence](evidence/Iteration2964-CraftEncounters.txt).

## Iteration 2966 choice and consequence

Breezewick lets players help a keeper with either a wind lift or a spring span. Physical use restores the mill with fittings specific to the chosen craft. Both staged branches and saved choices passed. Natural discovery and scene reconstruction remain unverified. [Evidence](evidence/Iteration2966-Breezewick.txt).

## Iteration 2968 regional discovery

A ground-conforming optional trail branches from the regional network toward Breezewick. Atlas instructions identify the next action. Ground samples and atlas targeting passed; walking and readability remain unreviewed. [Evidence](evidence/Iteration2968-BreezewickTrail.txt).

## Iteration 2972 material experiments

All six distinct pairs of the four field materials now have registered inventions. Elastic Sling demonstrates stored spring energy; Prism Beacon responds to water with a rotating spectrum. The table names matching inventions and explains material properties. Staged use and saved beacon claim passed. [Evidence](evidence/Iteration2972-FieldPairs.txt).

## Iteration 2974 portable inventions

Assembled Windcloth Lifts, Spring Spans and Elastic Slings can be placed on suitable ground from the pause menu or table. Players can remove the last placement. Isolated placement, launch, fresh-kit reconstruction and saved removal passed. Full scene Continue and natural use remain unreviewed. [Evidence](evidence/Iteration2974-PortableCraft.txt).

## Iteration 2976 field construction

The creek crossing gives portable spans a practical use on open land. Players can place a span across raised banks and walk over it to record a discovery. Staged traversal and the saved claim passed; natural discovery remains unreviewed. [Evidence](evidence/Iteration2976-PortableCrossing.txt).

## Iteration 2978 connected exploration

Creekside has a grounded optional trail from the regional network. Atlas-guided motor travel reached the crossing in isolation. Natural readability remains unreviewed. [Evidence](evidence/Iteration2978-CreekTrail.txt).

## Iteration 2980 field survey

Creekside supports three optional measurements in any order after the span crossing. Measurements explain erosion, flow and plant stability, and restore a field garden. An awakened waystone enables return travel. Staged interactions and return passed; natural discovery remains unreviewed. [Evidence](evidence/Iteration2980-CreekSurvey.txt).

## Iteration 2994 field choices

Signal Meadow lets players restore a signal using a crafted Prism Beacon or a Pressure Jet launch. The chosen result persists. Both staged branches passed; natural discovery remains unreviewed. [Evidence](evidence/Iteration2994-SignalMeadow.txt).

## Iteration 2996 reusable field devices

A placed Prism Beacon can power different receivers. Signal Meadow and Prism Survey Dial accept independently lit beacons, and placement records retain their lit state. Both sites passed staged input checks. Natural discovery remains unreviewed. [Evidence](evidence/Iteration2996-PlacedPrism.txt).

## Iteration 3004 castle access

The Castle supports two craft choices for restoring power. Once either signal is restored, players can follow the grounded west approach and enter without building Boing-O-Matic. Painted turns guide the walk around the arch. Live motor steering crossed the gate with a staged signal; natural navigation remains unreviewed. [Evidence](evidence/Iteration3004-CastleLand.txt).

## Iteration 3006 castle choices

The hub now has grounded west-route paint toward Castle. Raised symbols and ready flags distinguish signal posts, while the coach points to a craft bench or the matching post. Independent isolated runs gathered, built and repaired each choice and opened the gate without the other signal. Natural navigation remains unreviewed. [Evidence](evidence/Iteration3006-CastleChoices.txt).

## Iteration 3010 hub landmarks

Ribbon Landing has a folded-ribbon sculpture. Central junction boards point along the west connector and Castle footbridge, and the atlas targets the sculpture. A guided live-motor walk reached it on supported ground. Natural visibility remains unreviewed. [Evidence](evidence/Iteration3010-HubLandmarks.txt).

## Iteration 3012 pressure routing

The optional hub lab lets players select valves and test water flow. Wrong routes vent, while successful stages persist. This supports the vision of learning through physical experiments. Staged live-input checks passed; natural discovery and readability remain open. [Evidence](evidence/Iteration3012-PressureLab.txt).

## Iteration 3014 regional supply expedition

Players assemble a kit from Ribbon Fiber and Prism Resin, carry it to three regional depots in any order, and report at the hub. A visible parcel tracks its seals. The atlas points to missing materials or the next depot. Staged interactions and saving passed. Natural traversal and visual fit remain unreviewed. [Evidence](evidence/Iteration3014-FieldSupply.txt).

## Iteration 3016 horizon and movement

The hub-facing shoulder now rises gradually into the outer lands. Visual foothills and a depth-tested star field connect the terrain to a sky with shaded planets. Splat's locomotion blend filters small contact motions, and camera recovery revalidates its last safe orbit. WebGL showed the revised sky. Natural movement and regional exploration remain unreviewed. [Evidence](evidence/Iteration3016-HorizonMotion.txt).

## Iteration 3026

Pulley Yard adds a free-order land discovery about force and rope travel. Players select a 2:1 ratio and spray the wheel to lift a parcel. District wind markers provide moving landmarks, and Magnet Reel pulses show the direction of attraction. Staged checks passed for the pulley and magnet interactions. Natural discovery and distant landmark appearance remain unreviewed. [Evidence](evidence/Iteration3026-FieldSystems.txt).

## Iteration 3028

Grounded waymarks connect Paperwind to Pulley Yard. Portable inventions retain their heading and can be rotated before placement. Staged placement and movement passed. Natural traversal and controller feel remain unreviewed. [Evidence](evidence/Iteration3028-CraftMotion.txt).

## Iteration 3030

District telescopes survey landmarks and set atlas waypoints. Pulley Yard guidance follows its marked spur in either direction. Portable inventions allow placement-distance adjustment, and water taps buffer briefly through cooldown. Isolated checks passed. Natural navigation and controller feel remain unreviewed. [Evidence](evidence/Iteration3030-OpenLandControls.txt).
