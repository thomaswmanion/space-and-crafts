**Iteration 3266:** Cooled Doom Orbs now show bobbing, shrinking droplets through the second-shot window. Unity compiled the updated scripts with zero errors and six existing warnings. The staged combat probes and exact-source WebGL build remain unverified while the Editor reloads. Scores unchanged. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3266-OrbCounterplay.md).

**Iteration 3264:** Scissors recover longer after missed cuts. Pencil Poppers show a longer water-interruption opening and held recoil. Initial compile passed; the corrected mixed-patrol probe and exact-source WebGL build remain unverified after an editor import stall. Scores unchanged. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3264-CraftCounterplay.md).

**Iteration 3262:** Splat's cap and limbs now use the stable cloth shading pass. Grounded pivots lead with the body, head and arms. Unity's staged motion probe passed material and bone bounds; WebGL close-ups captured front, side and movement. Human shimmer and controller review remain open. Scores unchanged. [Evidence](docs/evidence/Iteration3262-SplatMotion.md).

**Iteration 3260:** Greenway junctions now have labeled signs and a grounded rest patch. A roadside workbench opens the field crafting table. Unity passed a continuous branch-to-survey round trip, workbench open/close and saved claim. WebGL built and startup smoke passed. Scores unchanged. [Evidence](docs/evidence/Iteration3260-GreenwayWorkbench.md).

**Iteration 3258:** A branching greenway links Ribbon Landing and Spool Meadow. The Wind Survey combines water sampling, a fitted pinwheel and a return report. Unity passed a continuous interstation walk and saved claim with staged endpoints. WebGL built and startup smoke passed. Scores unchanged. [Evidence](docs/evidence/Iteration3258-Greenway.md).

**Iteration 3256:** Paperwind Sailworks now accepts water, bridge crossing and visit in any order. Its animated sail mill reflects station progress, and completed bridges reconstruct. Unity passed staged bridge, visit and aimed water with saved claim. WebGL built and startup smoke passed. Scores unchanged. [Evidence](docs/evidence/Iteration3256-Paperwind.md).

**Iteration 3254:** Spool Meadow has an animated hand loom that restores its thread bands from station progress. Completed pinwheels now return on reload. Two isolated Unity scene reloads passed partial and completed states and the disk claim. WebGL built and startup smoke passed. Scores unchanged. [Evidence](docs/evidence/Iteration3254-SpoolLoom.md).

**Iteration 3252:** Spool Meadow now supports three stations in any order, with woven trails, nearest-station guidance and saved station progress. Unity passed staged pound, visit and pinwheel completion. WebGL built and startup smoke passed. Natural play, legacy saves and visual review remain open. Scores unchanged. [Evidence](docs/evidence/Iteration3252-SpoolChoices.md).

**Iteration 3250:** Creekside now leads from a crossed Spring Span to a saved far-bank material observation. Unity's staged motor route passed collection and disk reward; WebGL built and startup smoke passed. Natural WebGL collection, scene reload and visual review remain open. Scores unchanged. [Evidence](docs/evidence/Iteration3250-CreeksideSample.md).

**Iteration 3248:** Starloom gives recipe and missed-aim guidance. Unity passed production placement confirmation, jet launch and scene reload with staged inputs. WebGL built; browser input gathered Resin and Coil but stalled at mixer aiming. The revised movement-first approach needs a retest. Scores unchanged. [Evidence](docs/evidence/Iteration3248-StarloomPlacement.md).

**Iteration 3244:** Starloom Springs now uses a portable Pressure Jet to awaken its fountain after the three valves flow. The isolated Unity probe passed launch and saved reward; WebGL built and startup smoke passed. Natural placement, scene reload and visual review remain open. Scores unchanged. [Evidence](docs/evidence/Iteration3244-Starloom.md).

**Iteration 3242:** Rattle braces for follow-up slams and Scoutship guidance points to the hub board. WebGL input completed three hits, the King rescue and all nine road selections. Destination travel and human pose review remain open. Scores unchanged. [Evidence](docs/evidence/Iteration3242-CastleFinale.md).

**Iteration 3240:** Splat’s shell uses stable interpolated normals and a lower smoothness cap. Toe weights stay in the boot surface during push-off. Unity compiled and WebGL built; bounded browser input captured front, side and moving views. Human shimmer and controller review remain open. Scores unchanged. [Evidence](docs/evidence/Iteration3240-SplatSurface.md).

**Iteration 3238:** Splat carries landing direction into the body, head and arms. Descending jump buffers get a final chance on the landing frame. A stitched ground ripple scales with impact. WebGL passed standing and moving landings with pose and feedback samples. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3238-LandingMovement.md).

- [ ] Review landing readability, buffered jumps and controller feel in player-led play.

**Iteration 3236:** Iron Sockets let players build reusable magnetic field circuits. Nearby reels guide portable pucks into sockets, and water releases them. Unity passed docking, release, redocking and saved reconstruction. WebGL built successfully; the browser route stalled before placement at mixer interaction focus. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3236-IronSockets.md).

- [ ] Verify Iron Socket selection and Continue in WebGL once the mixer route can reliably acquire assembly focus. Review field circuit readability with a player and controller.

**Iteration 3234:** The Magnet Reel kit includes portable Iron Pucks. Players can place pucks on open land, push them with water and pull them with nearby reels. Puck positions persist. Unity passed staged motion and reconstruction; WebGL passed material assembly, second-page selection, placement and Continue. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3234-PortablePucks.md).

- [ ] Review free placement and multi-reel experiments with a physical controller and first-time players.

**Iteration 3232:** Both scissor rigs recoil from water. A revised browser route interrupted a loaded strike and stomped the Mite. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3232-ScissorFeedback.md).

- [ ] Review the scissor recoil and stomp readability with a physical controller.

**Iteration 3230:** Wall-Kick Garden walls now participate in camera occlusion, with a short per-target release delay to reduce flicker. WebGL reached the ribbon with 34/34 visible and clear samples. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3230-GardenCamera.md).

- [ ] Review wall visibility transitions and camera comfort with a physical controller.

**Iteration 3228:** Water interrupts loaded Scissors Mite attacks and opens a recovery window. Both rigs show recoil. An isolated state check passed; browser interruption and stomp remain unverified. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3228-ScissorCombat.md).

- [x] Verify a player-input scissor interruption and stomp. Resolved in 3232 with a browser route that enters strike range before firing.

**Iteration 3226:** Splat can kick off marked walls. The optional Wall-Kick Garden rewards a rebound into the suspended ribbon. WebGL passed the land approach and reward. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3226-WallKick.md).

- [ ] Review wall-kick pose, input timing and garden sign readability with a physical controller.

**Iteration 3224:** The Prism Survey Dial reveals a grounded cache and spectrum trail. Browser play lit the dial, collected the cache and restored both after reload. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3224-PrismSurvey.md).

- [ ] Review survey trail readability and land accessibility with a first-time player.

**Iteration 3222:** Portable inventions now restore in their owning scene, with clearer assembly and placement guidance. WebGL reload and live sling launch passed. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3222-PortableReload.md).

- [ ] Check scene ownership across multiple playable kingdoms once destination travel is available. Physical-controller feel remains unreviewed.

**Iteration 3220:** Measured material pairs can now assemble portable inventions at the mixer. Unity and WebGL passed assembly, placement and launch. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3220-MeasuredPortable.md).

- [ ] Review physical-controller assembly and full scene reload of measured inventions.

**Iteration 3218:** The Rainbow Material Mixer lets players select gathered materials, spray the bench and save measured prototypes. Unity and WebGL passed. Crafting **90/100**. Overall **579/12 = 48.25 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3218-MaterialMixer.md).

- [ ] Review all material-pair responses and socket readability with a player and physical controller. Explore how measured prototypes can feed portable inventions.

**Iteration 3216:** Splat now counterbalances while strafing with water aim, and camera framing eases in and out. Unity and WebGL movement checks passed. Overall **578/12 = 48.17 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3216-WaterAim.md).

- [ ] Review water-aim arm alignment and camera comfort with a physical controller and during combat. Automated input and screenshots cover a short open-land strafe only.

**Iteration 3214:** Bridge return chevrons are more prominent. A staged gravity drop landed, but the return walk recorded 12/16 supported frames. Browser recovery remains unaccepted. Overall **578/12 = 48.17 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3214-BridgeRecovery.md).

- [ ] Resolve intermittent ground support on the bridge shoulder near (3.14, 1.84, 32.06). Browser tests also encountered the castle arch on the far-bank route and overshot the shoulder on retest. Change the recovery test method or gather contact evidence before reopening.

**Iteration 3212:** Moved the Pressure Lab to a clearer hillside. Unity and WebGL passed the approach and calibration checks. Overall **578/12 = 48.17 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3212-PressureSite.md).

- [ ] Review the lab sign, nearby tree silhouettes and controls in human play. Collider samples cannot establish renderer-only visibility or controller feel.

**Iteration 3210:** The Pressure Routing Lab shows selected water flow, venting and three working outputs. Unity and WebGL input checks passed calibration and recovery. Overall **578/12 = 48.17 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3210-PressureLab.md).

- [x] Improve the Pressure Lab approach sightline. Resolved in 3212 with ground and collider checks and browser captures. Human review remains open.

**Iteration 3208:** A walkable earthen shoulder now connects the Ribbon Bridge to its banks after deployment. Unity’s staged return reached the bank with 27/28 grounded frames. World design **88/100**. Overall **578/12 = 48.17 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3208-BridgeLandReturn.md).

- [ ] Play an actual missed landing and inspect the return cues at normal camera distance. The Unity check stages Splat on the shoulder; it does not prove the fall lands there.

**Iteration 3206:** Ribbon Bridge landings flare toward both banks and stitched marks show the center. Unity checked edge support and staged motor traversal; the continuous WebGL rescue passed. Overall **577/12 = 48.08 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3206-BridgeLandings.md).

- [ ] Review bridge markings in play and verify recovery after an actual missed jump. The staged probe covers edge support and traversal only.

**Iteration 3204:** Splat’s field kit explains cloak activation, repeated presses, recharge and blocked phase. Unity’s gate probe and the continuous WebGL rescue route passed. Movement and abilities **42/100**. Overall **577/12 = 48.08 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3204-FieldAbilities.md).

- [ ] Review field-kit feedback at normal display sizes and with a physical controller. Automated telemetry verifies state and messages, not visual legibility.

**Iteration 3202:** Arrival now blends a separate running-water loop into the meadow wind near the Castle creek and Creekside lookout. Unity gain/mute checks and the continuous browser route passed. Audio **32/100**. Overall **576/12 = 48.00**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3202-CreekAudio.md).

- [ ] Listen to the creek transition on headphones and speakers, including pause ducking and WebGL audio startup. Gain measurements do not establish perceived mix quality.

**Iteration 3200:** Splat’s authored body no longer samples directional shadows, reducing faceted self-shadowing in close-up. The shell still casts shadows. Front and angled Unity comparisons and WebGL motion/orbit checks passed. Splat **44/100**. Overall **575/12 = 47.92 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3200-SplatShell.md).

- [ ] Recheck Splat in the rescue close-up and varied lighting. Disabling shell shadow reception removes cap-to-face shadows as well as self-shadow artifacts.

**Iteration 3198:** Added staggered King celebration ribbons and original reveal, wave and road unlock sound cues. The staged Unity finale and browser rescue passed. Ribbon visibility and audible mix still need visual and listening review. Overall **574/12 = 47.83 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3198-KingCelebration.md).

- [ ] Review the celebration ribbons in the King close-up and listen to the three cues in play. The captured Splat close-up shows facial speckling; resolve the visible surface artifacts.

**Iteration 3196:** The hub board now opens a readable preview of each unfinished kingdom, including its invention. Duplicate travel requests are guarded, and destination pause menus have a saved return to Rainbow. Browser input browsed all nine roads after the rescue and opened and closed a preview. All nine destinations remain unavailable. Overall **574/12 = 47.83 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3196-HubRoads.md).

- [ ] Finish human/controller Rainbow slice acceptance, including visual, audio and performance review. All nine destination assets still have systemsPlayable disabled. After slice acceptance, author and verify the first destination and its outbound/return travel in a campaign build.

**Iteration 3190:** Added a marked land return from the Pinwheel signal, shared trail lookahead, and persistent post guidance. WebGL built with zero errors or warnings. Continuous browser play reached the rescue and hub unlock. Boss **37/100**. Overall **574/12 = 47.83 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3190-SignalReturn.md).

- [ ] Verify the continuous signal-to-creek-to-rescue route and review guidance in play.

**Iteration 3188:** Rattle’s relay now sits at a reachable height above local ground. The camera favors the open relay and the HUD clarifies the stomp action. Isolated Unity play passed three physical hits, rescue and save restoration. Browser play still stopped before the creek. Boss **36/100**. Overall **573/12 = 47.75 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3188-RelayApproach.md).

- [ ] Verify the full continuous browser route after rejoining the creek trail. Review relay framing and HUD with a human player and controller.

**Iteration 3186:** Rattle now requires an armed relay window for each hit and keeps a minimum slam warning. The HUD points to Boing-O-Matic before combat. Creek banks have grounded ramps, and the freed King welcomes nearby visitors. Browser play crafted both inventions, crossed the creek, entered the Castle and landed one hit. Scores unchanged. Overall **572/12 = 47.67 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3186-RainbowFinale.md).

- [ ] Resolve the boss-front waiting behavior after the first hit using a targeted relay approach test. Verify defeat, King rescue and hub unlock in continuous play. Review the freed King’s wave on the rig.

**Iteration 3184:** Water hits show cyan confirmation and blocked craft hits show amber. Interrupting a Tape Roller attack creates a longer opening. WebGL and isolated interruption checks passed. Scores unchanged. Overall **572/12 = 47.67 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3184-WaterCombat.md).

- [ ] Verify accepted and blocked water reticle feedback in a live combat encounter. Review animated Roller rigs during interrupted charges.

**Iteration 3182:** Nearby world signs now share collision-aware screen layout. Quest signs have stronger contrast and backing. The focused waystone remains readable in the Spool Meadow browser capture. Scores unchanged. Overall **572/12 = 47.67 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3182-WorldLabels.md).

- [ ] Review world signs across more camera angles and controller play. Profile label layout in crowded regions. Measure route density and first-playthrough duration.

**Iteration 3180:** Regional trails now shade the terrain as worn soil. Starloom Summit has six woven sail frames with solid posts. WebGL regional walks and a sail-bank approach passed. Visual direction **45/100**. Overall **572/12 = 47.67 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3180-RainbowLand.md).

- [ ] Resolve overlapping nearby world labels seen at Spool Meadow. Profile terrain shading on reference hardware and review the sail banks from a clear frontal view. Measure route density and first-playthrough duration.

**Iteration 3178:** Splat’s landing brace eases into contact, braking suppresses overlapping acceleration pitch, and facial materials use steadier highlights. WebGL motion captures and a limited face orbit passed. Scores unchanged. Overall **571/12 = 47.58 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3178-SplatMotion.md).

- [ ] Review Splat’s face and continuous animation on a physical controller and reference hardware. The orbit capture covers a limited angle.

**Iteration 3176:** Spool Meadow now has a thread loom with three guide switches and a shuttle test. Browser keyboard play completed the route. Isolated checks covered rejection, completion and saved restoration. Scores unchanged. Overall **571/12 = 47.58 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3176-ThreadLoom.md).

- [ ] Review loom labels and switch selection with a physical controller and human player. Measure route density and first-playthrough duration.

**Iteration 3174:** Rest-point signs now stay on screen and blocked placement gives feedback. Browser input set a rest point. The density probe sampled 15 selected activity roots across six regions. Scores unchanged. Overall **571/12 = 47.58 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3174-RestStopsDensity.md).

- [ ] Measure route-based activity density and walk sparse areas. The selected-root sample is not a connected-route measurement. Review physical controller and first-playthrough duration.

**Iteration 3172:** The waystone menu shows departure, current location and distance. Browser keyboard play traveled 200 m between awakened stones. Scores unchanged. Overall **571/12 = 47.58 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3172-WaystoneTravel.md).

- [ ] Verify longer waystone routes and physical controller navigation. Measure activity density and first-playthrough duration.

**Iteration 3170:** Six regional wildlife habitats add water-responsive discoveries and saved atlas records. Browser play recorded one Ribbon Glider and opened the atlas. Isolated checks passed all six habitats and disk claims. World design **87/100**. Overall **571/12 = 47.58 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3170-CraftWildlife.md).

- [ ] Verify natural discovery in the other five habitats and review wildlife animation and readability with a human player. Measure activity density and first-playthrough duration.

**Iteration 3168:** Regional atlas guidance now points to waystones and shows activation status. Travel resets the camera and reports blocked landings. Overall **570/12 = 47.50 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3168-WaystoneTravel.md).

- [ ] Verify long-distance waystone travel in WebGL. Measure activity density across connected land.

**Iteration 3166:** Nearby Material Bend Lab labels now avoid sampled HUD regions. Browser checks passed. Overall **570/12 = 47.50 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3166-ScreenSafeLabels.md).

- [ ] Review other world signs and portrait layouts. Measure activity density across connected land.

**Iteration 3164:** Lab collision and label contrast improved. Browser contact and all three water tests passed. Overall **570/12 = 47.50 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3164-LabCollision.md).

- [ ] Keep world labels clear of HUD overlays at close range. Measure activity density across connected land.

**Iteration 3162:** Browser keyboard and mouse play completed all three Material Bend Lab tests. Crafting **89/100**. Overall **570/12 = 47.50 (48 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3162-LabWalk.md).

- [ ] Give the Material Bend Lab a physical base and improve its label contrast; the browser completion capture shows Splat partly occluded by the bench. Verify ordinary interaction after the change.
- [ ] Measure activity density and walk the connected land in browser play.

**Iteration 3160:** Material Bend Lab and capsule-connected land measurement added. Staged Unity checks passed. Crafting **88/100**. Overall **569/12 = 47.42 (47 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3160-MaterialLand.md).

- [ ] Verify natural discovery and water aiming at Material Bend Lab. Measure activity density and walk the connected land in browser play.

**Iteration 3158:** Objective text, pause rows and the atlas entry are clearer. The WebGL page has a dark space backdrop and accessible fullscreen button. Browser UI and motion checks passed. UI **59/100**. Overall **568/12 = 47.33 (47 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3158-Interface.md).

- [ ] Review portrait and physical-controller focus across pause and atlas.

**Iteration 3156:** The sky has stellar clusters and stronger glints, outer-land flora has softer colors and folded fans, and the Field Kit is larger. WebGL smoke and the opening capture passed. Visual direction **44/100**. Overall **567/12 = 47.25 (47 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3156-SkyLand.md).

- [ ] Review outer-land foliage and long rebound labels in natural play.

**Iteration 3154:** Camera sight checks include shoulders and contact ripples have feathered edges. Isolated geometry and contact checks and clean WebGL smoke passed. Scores unchanged. Overall **566/12 = 47.17 (47 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3154-CameraContact.md).

- [ ] Review camera obstruction and contact ripples in natural play.

**Iteration 3152:** Rattle has distinct mechanical sound cues and cloth ambience pans smoothly. Isolated audio routing and clean WebGL smoke passed. Audio **31/100**. Overall **566/12 = 47.17 (47 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3152-RainbowAudio.md).

- [ ] Listen to the full Rattle encounter and regional ambience on reference hardware.

**Iteration 3150:** Rattle’s relay signals closure and rejects duplicate contacts. Phase pulses fade. Staged three-hit rescue, unlock, save and reload passed. Boss **35/100**. Overall **565/12 = 47.08 (47 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3150-RattleFinale.md).

- [ ] Review natural Rattle approach, combat feel and relay colors in WebGL.

**Iteration 3148:** Craft enemies have animated brass fittings, transparent Mite warnings and a longer recovery. Staged timing and clean WebGL motion checks passed. Enemies **47/100**. Overall **564/12 = 47.00 (47 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3148-CraftEnemy.md).

- [ ] Review craft enemy warnings and contact fairness during natural combat.

**Iteration 3146:** Splat has a warm off-white face, stitched purple cap and grounded braking pose. Camera lead and caption placement improved. Motion probes and WebGL keyboard captures passed. Movement **41/100**, Splat **43/100**, camera **42/100**. Overall **563/12 = 46.92 (47 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3146-SplatPresentation.md).

- [ ] Review continuous Splat animation, controller feel and camera behavior on reference hardware.

**Iteration 3142:** Keyboard play gathered Fiber and Iron, balanced Counterweight Crossing and reached its finish. Deck support and saved reconstruction passed isolated checks. World design **86/100**, crafting **87/100**. Overall **560/12 = 46.67 (47 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3142-CounterweightWalk.md).

- [ ] Review Counterweight Crossing on a physical controller and measure reference-hardware frame time.

**Iteration 3140:** Counterweight Crossing adds reversible Fiber and Iron loading, lever balance and a walkable hinged deck with a finish trigger. Isolated checks and WebGL journal tracking passed. Overall **558/12 = 46.50 (47 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3140-Counterweight.md).

- [ ] Verify physical Counterweight Crossing traversal, trigger and visual readability in WebGL.

**Iteration 3138:** Keyboard play reached the Sail Lab and completed all three wind trials. The cart moves live and close labels are limited. World design **85/100**, crafting **86/100**. Overall **558/12 = 46.50 (47 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3138-SailWalk.md).

- [ ] Review Sail Lab controller feel, saved browser reload and reference-hardware frame time.

**Iteration 3134:** Regional meadow pigments, folded understory and craft landmarks improved. A marked trail leads to the Sail Cart Lab ramp. Isolated checks and WebGL journal smoke passed. Visual direction **43/100**. Overall **556/12 = 46.33 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3134-OpenLandArt.md).

- [ ] Verify natural traversal of the Sail Lab spur and regional WebGL appearance and frame time.

**Iteration 3132:** Sail Cart Lab adds repeatable wind-angle trials, a grounded track and saved results. Isolated trials and WebGL journal tracking passed. Crafting **85/100**. Overall **555/12 = 46.25 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3132-SailLab.md).

- [ ] Walk to the Sail Cart Lab and test its ramp and controls in natural play.

**Iteration 3126:** Splat now has a lavender shell, blue eyes, pink boots, an orange signal tip and a teal star satchel. WebGL motion captures verified the active materials and accessories. Splat and animation **42/100**. Overall **554/12 = 46.17 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3126-SplatIdentity.md).

**Iteration 3122:** Summit guidance now shows distance and interaction. Isolated saved-claim reconstruction, coach checks and WebGL smoke passed. Overall **553/12 = 46.08 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3122-SummitRestore.md).

**Iteration 3120:** Splat's cosmetic acceleration now filters contact jitter; material fallback preserves texture coordinates. WebGL motion and active visual checks passed. Overall **553/12 = 46.08 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3120-SplatPolish.md).

# Current vision and acceptance

**Iteration 3118:** The HUD now shows Summit Survey progress and craft instructions near the vanes, then restores the story objective on exit or completion. Staged HUD and WebGL checks passed. Overall **553/12 = 46.08 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3118-SummitCoach.md).

- [ ] Review summit HUD layout visually during natural play and on a physical controller.

**Iteration 3116:** Browser keyboard play gathered both materials, built Windcloth Lift, reached Starloom Summit and recorded all three vanes using real launches. World design and crafting are now 84/100. Overall **553/12 = 46.08 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3116-SummitCompletion.md).

- [ ] Review summit readability on a physical controller and verify summit save/reload.
- [ ] Continue the next unblocked Rainbow slice gate.

**Iteration 3114:** Summit navigation converged in simulation and browser input reached the first vane. Craft placement now uses a compatible surface, portable crafting keeps the camera with Splat, and feedback shows the recipe name. WebGL and focused craft placement passed. Full summit completion remains unverified. Overall **551/12 = 45.92 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3114-CraftFeedback.md).

- [ ] Verify the corrected summit placement and all three vane readings through player input.

**Iteration 3109:** Fixed direct approaches to off-trail deposits near spur junctions. Three steering simulations passed and WebGL built with zero errors or warnings. Browser play gathered Fiber and Petal and assembled Windcloth Lift, then the runner timed out returning to the hub. The runner now rejoins the nearest onward trail point. Overall **551/12 = 45.92 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3109-OffTrailApproach.md).

- [ ] Verify the corrected onward route and natural summit survey completion.

**Iteration 3106:** Added the optional Starloom Summit Wind Survey. Real lift launches or grounded span crossings power three vanes, with saved results and journal tracking. Overall **551/12 = 45.92 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3106-SummitWindSurvey.md).

- [ ] Verify a natural player-led summit survey route and review instrument readability in play.
- [ ] Continue the next unblocked Rainbow slice acceptance gate.

**Iteration 3104:** Courier deck-edge traversal and save reconstruction improved. Isolated gamepad checks passed; player-led WebGL delivery and Continue restored stage 3. Overall **549/12 = 45.75 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3104-CourierPersistence.md).

- [ ] Review physical controller feel and additional placement orientations on reference hardware.
- [ ] Continue the next unblocked Rainbow slice acceptance gate. Regional landform visual review remains open.


**Iteration 3098:** Socket framing and water diagnostics improved. Fresh WebGL keyboard/mouse play completed the courier repair, craft placement, escort and delivery. Overall **548/12 = 45.67 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3098-CourierDelivery.md).

- [ ] Verify courier delivery after save/reload and controller aiming.
- [ ] Review regional landforms and camera feel on reference hardware. Continue the next unblocked Rainbow slice acceptance gate.


**Iteration 3096:** Regional paper-mineral shelves and courier steering added. Isolated production Update follow and checkpoint checks passed; WebGL built cleanly. Browser water targeting stopped before escort. Overall **546/12 = 45.50 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3096-EscortAndLand.md).

- [ ] Expose water ray hits and camera guide state in opt-in telemetry; resolve the focused interaction before repeating the full courier route and reload.
- [ ] Review regional landform appearance and performance in WebGL and on reference hardware.


**Iteration 3094:** Regional paper flocks and courier framing, repair interaction and checkpoint recovery added. Staged checks passed; browser fitting passed but escort blocked at the start. Overall **546/12 = 45.50 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3094-FieldLife.md).

- [ ] Resolve the Paperwind escort obstruction with collider/ground rejection evidence, then verify natural delivery and reload. Browser reported 185.6 seconds blocked with a leader present.
- [ ] Review flock appearance and motion in WebGL and on reference hardware.

**Iteration 3086:** Physical courier repair, material guidance and animation added. Staged alternatives and delivery passed; the browser reached the nominal regional approach. Overall **546/12 = 45.50 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3086-CourierRepair.md).

- [ ] Verify the complete courier encounter through natural gathering, aiming, placement, escort and reload. Review approach combat and visuals in motion.

**Iteration 3084:** Lost Courier encounter, visuals and tracking added. Staged completion and browser story/journal passed; the physical walk timed out before the courier. Overall **546/12 = 45.50 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3084-LostCourier.md).

- [ ] Verify natural courier discovery, aiming, craft fitting, escort and save/reload with both craft alternatives. Review the courier in motion.

**Iterations 3080–3082:** Bridge traversal and Rattle relay access checked. Browser rescue and hub unlock passed. Overall **546/12 = 45.50 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3082-ReachableRelay.md).

- [ ] Complete Rainbow player-led acceptance and visual review of the extended relay. The staged hub probe cannot verify outbound/return travel until a destination is playable.

**Iteration 3078:** Open-land craft physics, creek return guidance and guard warnings updated. Staged field-pair checks passed; browser story stalled at two boss hits. Overall **546/12 = 45.50 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3078-OpenLandCrafts.md).

- [ ] Investigate the bridge approach and relay targeting with new movement evidence. Review guard rails and rescue framing in player-led play.

**Iteration 3076:** Journal tracking and rescue presentation updated. Browser rescue and journal tracking passed. Overall **546/12 = 45.50 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3076-JournalRescue.md).

- [ ] Review rescue framing, combat caption readability, Spectrum audio mix and journal tracking with a player and physical controller.

**Iteration 3074:** Player and field readability updated. Staged Spectrum and browser motion passed. Overall **546/12 = 45.50 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3074-PlayerReadability.md).

- [ ] Review controller camera feel, continuous Splat motion, pencil impact markers and Spectrum symbols in player-led play.

**Iteration 3072:** Spectrum Terrace, summit waystones and lit-prism relocation added. Staged completion, WebGL and browser atlas smoke passed. Overall **546/12 = 45.50 (46 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3072-SpectrumTerrace.md).

- [ ] Review Spectrum Terrace discovery, physical placement and summit waystones in player-led traversal.

Follow the [world and crafting vision](docs/WORLD_AND_CRAFTING_VISION.md). Rainbow remains the permanent hub. The 95/100 quality and 8–12 hour story targets require playable acceptance.

**Iteration 3070:** Craft management and regional arrival guidance added. Sampled connected land estimated 962,725 m². Browser move and Continue passed. Overall **544/12 = 45.33 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3070-ConnectedLand.md).

- [ ] Verify continuous traversal, activity density, craft removal/pagination and natural region arrival.

**Iteration 3068:** Portable-craft relocation and Starloom feedback added. Browser move and Continue passed. Overall **544/12 = 45.33 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3068-OpenWorldCrafts.md).

- [ ] Review Starloom discovery and craft relocation in natural play.

**Iteration 3066:** Rattle warnings and presentation updated. Browser rescue and hub unlock passed. [Evidence](docs/evidence/Iteration3066-RattleReadability.md).

- [ ] Review warning audio, sign rendering and camera feel. Complete Rainbow acceptance before making destination systems playable and verifying outbound and return travel.

**Iteration 3064:** Atlas zoom and Splat motion capture passed. Mirrored sign text remains visible in the motion sample. Overall **543/12 = 45.25 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3064-AtlasZoom.md).

- [ ] Verify depth-tested sign labels and the relocated waypoint text on the next integrated build.

**Iteration 3060:** Splat’s personality release and renderer handling updated. Isolated continuity, WebGL and browser atlas smoke passed. Overall **542/12 = 45.17 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3060-SplatContinuity.md).

- [ ] Review Splat’s silhouette, run, jump, land and hit transitions in player-led motion. The bounds probe does not establish pixel-level flicker.

**Iteration 3058:** Hub experiment guide and atlas tracking added. Staged targets and landing passed. Overall **541/12 = 45.08 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3058-HubJetAtlas.md).

- [ ] Review sign readability and atlas navigation in player-led play.

**Iteration 3056:** Optional hub Pressure Jet landing experiment added. Staged landing and physical browser crafting/Continue passed. Overall **540/12 = 45.00**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3056-HubJet.md).

- [ ] Review natural discovery and landing feel in player-led play. Browser verification did not spray the Jet.

**Iterations 3052–3054:** Connected the hub to starter materials and added discovery and Jet guidance. Ground sampling and WebGL passed. Physical gathering reached both materials. The runner selected Spring Span before the comparison input was corrected. Overall **539/12 = 44.92 (45 rounded)**, **Game Length 10/100**. [3052](docs/evidence/Iteration3052-HubConnection.md) · [3054](docs/evidence/Iteration3054-FieldDiscovery.md).

- [ ] Retest the corrected Jet selection, placement and full Continue on the next integrated build. Review cue readability in player-led play.

**Iteration 3050:** Field assembly origin persists. Isolated save checks and WebGL passed. Physical browser gathering timed out. Overall **538/12 = 44.83 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3050-FieldPersistence.md).

- [ ] Capture route progress and change navigation before retrying field placement and full Continue.

**Iteration 3048:** Field material assembly and portable table access delivered. Staged assembly and browser keyboard access passed. Overall **538/12 = 44.83 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3048-FieldCrafting.md).

- [ ] Verify collecting field materials, assembling and placing a portable invention through physical input, then restoring it through Continue.

**Iteration 3046:** Two-sided signs, rescued King acknowledgement and Splat rig caching delivered. Isolated checks and WebGL passed. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3046-Presentation.md).

- [ ] Review sign readability and King acknowledgement in play. Change the boss-route test method before retrying the stalled automation.

**Iteration 3044:** Relay direction guidance and camera diagnostics delivered. A browser keyboard route completed the rescue and unlocked the hub in 266 seconds. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3044-StoryRoute.md).

- [ ] Review natural Rattle combat, foreground visibility and rescue presentation. Verify full Continue and first-playthrough duration separately.

**Iteration 3042:** Rattle relay guidance, craft comparison and boss occlusion handling added. Staged checks and WebGL build passed. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3042-StoryRoute.md).

- [ ] Review foreground obstruction and Rattle combat in natural play. Confirm rescue and hub return with corrected browser telemetry.

**Iteration 3040:** Browser keyboard input gathered all three parts and built Boing-O-Matic. Spitter recovery, terrain brushwork and rescue guidance updated. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3040-PlayerRoute.txt).

- [x] Extend keyboard browser verification through the Castle rescue and hub unlock. Regional terrain review remains open.

**Iteration 3038:** The Homecoming Beacon rewards three regional discoveries. Doom Orb pulses respect cover, jet placement shows a launch arc, and manual camera control persists briefly after release. Staged checks and WebGL passed. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3038-HomecomingCombat.txt).

- [ ] Review beacon discovery, natural cover and camera feel in player-led play. Verify the beacon after full Continue.

**Iteration 3036:** Impact-weighted landings, terrain-aware magnetic pucks and named telescope surveys delivered. Integrated checks and WebGL passed. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3036-FeelTerrain.txt).

- [ ] Review natural landing feel, Splat surface finish and telescope readability in player-led play.

**Iteration 3034:** Pulley replay, guard aim locking, jet water motion and reduced trail paint delivered. Staged checks passed and WebGL built cleanly. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3034-FieldExperiment.txt).

- [ ] Review player-led pulley experimentation, guard dodges, jet visuals and trail discoverability.

**Iteration 3032:** Splat bounds, cover-aware Spitter shots, spatial craft audio and post-rescue hub guidance passed staged checks. WebGL built cleanly and booted. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3032-RescueCraft.txt).

- [ ] Review Splat at screen edges, natural Spitter combat, hub return guidance and the audio mix during play.

**Iteration 3030:** District telescopes mark regions on the atlas, Pulley Yard guidance works in both directions, portable placement distance is adjustable, and water taps buffer through cooldown. Isolated checks passed and WebGL built cleanly. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3030-OpenLandControls.txt).

- [ ] Review telescope sightlines, natural trail navigation and controller placement in play.


**Iteration 3028:** Splat now leans into grounded acceleration and braking. Portable tools retain their heading and rotate with Z/X or D-pad. Grounded waymarks connect Paperwind to Pulley Yard. Staged motion and portable checks passed. WebGL built cleanly and moved Splat in Chrome. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3028-CraftMotion.txt).

- [ ] Review natural motion and controller placement, and walk the Pulley Yard trail in the build.


**Iteration 3026:** Added the optional Pulley Yard, animated district wind markers and smoother Magnet Reel attraction. The isolated pulley and staged Magnet Garden checks passed. WebGL built cleanly and reached the atlas and journal. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3026-FieldSystems.txt).

- [ ] Review Pulley Yard aiming, full Continue, and wind markers during natural district traversal.


**Iteration 3024:** Camera stick response, guard tell visibility, rescue bearing, atlas entry and regional journal guidance updated. Isolated Guard acceptance passed and the WebGL atlas and regional journal opened. Natural feel and live tracking remain unreviewed. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3024-RouteReadability.txt).

- [ ] Review natural camera feel, journal tracking and rescue bearing in player-led play.


**Iteration 3022:** The atlas now includes the permanent hub, migrates older survey cells, and shows coverage below 1%. Five outer districts have shallow ridges and swales. Splat's imported body and cap use the intended matte finish. Turbine pads follow local slopes. Water input, a staged crafted landing, map migration and connected clearance passed. WebGL built cleanly and showed the hub atlas. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3022-OpenLand.txt).

- [ ] Review Splat's finish in motion, district terrain, atlas usability and turbine launches from actual portable devices in natural play.
- [ ] Verify full Continue and measure first-time exploration duration.


**Iteration 3020:** Rainbow's atlas now shades unsurveyed terrain and saves explored cells. Six regions have paired approach markers. The optional Turbine Survey accepts water or crafted landings in any order and saves partial progress. Splat retains the last deliberate turn direction through airborne reversals. Isolated map and staged turbine checks passed. WebGL built cleanly and opened the atlas. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3020-Exploration.txt).

- [ ] Review atlas shading, regional markers, airborne reversals and turbine water/launch input in natural play. Show fractional survey coverage below 1% so the starting area does not read as 0%.
- [ ] Verify survey progress through a full Continue and measure exploration time.


**Iteration 3018:** Field combinations now offer a choice of matching inventions, with practical previews and placement status. Portable launches show direction before placement. Water taps buffer briefly, ground guards check ledges, and the rescue shows the relay releasing the gate. The isolated land combat test passed with staged input. WebGL built cleanly and reached Arrival. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3018-CraftLand.txt).

- [ ] Review the multi-recipe table, launch arrows, water taps and rescue release in natural play. Verify the selected recipe and placement in the built game.
- [ ] Continue the open-world STEM goal through reusable inventions and optional land challenges. Keep Rainbow as the permanent hub and measure actual playtime.


**Iteration 3016:** Refined Splat's locomotion blend, camera obstruction recovery, the hub-facing terrain shoulder and the celestial sky. Stars and shaded planets render behind opaque land. The staged traversal and camera check passed. WebGL reached Arrival and showed the sky and softened horizon. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3016-HorizonMotion.txt).

- [ ] Review Splat's motion and camera feel by hand. Review the hub horizon and regional terrain during natural play.

**Iteration 3014:** Added a free-order Field Supply Expedition across three regional depots. Gather Ribbon Fiber and Prism Resin, assemble a kit at the hub, deliver it and report back. A carried parcel shows remaining seals. The atlas targets missing materials, remaining depots or the hub. Staged interaction and saved-claim checks passed. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3014-FieldSupply.txt).

- [ ] Walk the expedition naturally and review depot discovery, parcel fit and atlas guidance in the build.

**Iteration 3012:** Added the optional Pressure Routing Lab in the hub. Select three valves and spray the inlet to route water through the requested sequence. Wrong routes vent and completed progress saves. The isolated live-input check passed. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3012-PressureLab.txt).

- [ ] Review lab discovery, valve readability and water feedback in natural play.

**Iteration 3010:** Added a Ribbon Landing sculpture, central junction signs and an atlas destination at the sculpture. Guided live movement reached it on supported ground. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3010-HubLandmarks.txt).

- [ ] Review sign orientation and sculpture readability during natural play. The landmark walk used guided steering.

**Iteration 3008:** Refined Splat's grounded turn animation, camera lookahead and Scrap Mite strike boundaries. Isolated motion and land combat passed after correcting a stale-lock probe setup. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3008-Readability.txt).

- [ ] Review the active rig, camera and strike cue during natural play in the built game.

**Iteration 3006:** Grounded west-route marks now lead from the hub to Castle. Signal posts show raised craft symbols and readiness flags. The objective coach points to the relevant bench or repaired-craft signal. Both independent craft choices passed isolated gather, craft and repair tests. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3006-CastleChoices.txt).

- [ ] Review the complete route, post symbols and choice guidance in natural play. WebGL smoke reached Arrival only.

**Iteration 3004:** Added a grounded west Castle approach with painted turns and courtyard banners. The objective coach now follows either Castle signal and allows the powered route without Boing-O-Matic. Isolated live-motor steering crossed the gate on the corrected route. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3004-CastleLand.txt).

- [ ] Review Castle trail, signal choices and gate entry with natural player input. The east approach remains unverified.

**Iteration 3002:** Rescue action lock, stable road origins and safe hub-return placement integrated. Isolated editor-loaded return and saved rewards passed. The full travel probe reached the catalog gate with no playable destination enabled. Overall **537/12 = 44.75 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3002-HubReturn.txt).

- [ ] Accept the Rainbow slice before enabling later kingdoms. Full release travel remains unavailable while all nine destination entries are unready and absent from the build.
- [ ] Review rescue framing, hub return and road readability with natural player input.

**Iteration 3000:** Iron Pebbles and portable Magnet Reels unlock the optional Magnet Garden. Staged table assembly, three placements, docking and saved completion passed. Overall **535/12 = 44.58 (45 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration3000-MagnetGarden.txt).

- [ ] Review natural Magnet Garden discovery, socket readability and the water-only solution in the build.

**Iteration 2998:** Active Splat travel lean and material handling improved. Regional terrain pigments and brush variation added. Isolated motion passed and WebGL reached Arrival. Overall **533/12 = 44.42 (44 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2998-SplatTerrain.txt).

- [ ] Review active Splat silhouette in motion and regional ground in the built game. Imported rig is active in Arrival; procedural fallback changes remain unreviewed.

Follow [World and crafting vision](docs/WORLD_AND_CRAFTING_VISION.md). Rainbow Kingdom is the first level and permanent hub. Its rescue opens nine rainbow roads to the remaining kingdoms. Build connected, land-first spaces with optional quests, reusable inventions and meaningful STEM experiments.

- [ ] Accept the Rainbow slice for responsive controls, readable art and enemies, open navigation, crafting choices, rescue and hub return.
- [ ] Measure connected walkable area against the roughly 100-soccer-field target and review activity density through natural play.
- [ ] Measure first-time story and optional play separately. Campaign targets remain 8–12 hours and 12–18 hours respectively across ten kingdoms.
- [ ] Expand material combinations and reusable solutions as new kingdoms become playable. Track actual supported recipes and outcomes.
- [ ] Reach the eventual 95/100 quality target across the full scorecard using demonstrated play and presentation evidence.

**Iteration 2992:** Balance Garden adds a water-weighted lever, Pressure Jet landing, trail and atlas guidance. Staged reversal, landing and saved completion passed. [Evidence](docs/evidence/Iteration2992-BalanceGarden.txt).

- [ ] Review natural Balance Garden discovery, lever readability and landing in the build.

**Iteration 2990:** Pressure Jet combines Resin and Coil, launches Splat with water, and can be placed in the field. Isolated landing, placement, save and removal passed. Connected clearance grid estimated 941,500 m². [Evidence](docs/evidence/Iteration2990-PressureJet.txt).

- [ ] Review natural Pressure Jet placement and landing. Walk representative obstacle-aware routes and measure activity density.

**Iteration 2988:** Six regional rest stops set session checkpoints, and portable craft placement explains valid ground and obstacles. Isolated interaction, preview and synthetic projectile dodge checks passed. [Evidence](docs/evidence/Iteration2988-FieldExploration.txt).

- [ ] Review rest-stop discovery and placement guidance in natural play. Measure obstacle-aware connected land and activity density.

**Iteration 2986:** Graphite Ridge adds a mixed scissors and pencil patrol with directional strikes and a ballistic warning. Isolated combat passed. [Evidence](docs/evidence/Iteration2986-LandCombat.txt).

- [ ] Review natural combat readability, dodge outcomes and patrol discovery in WebGL.

**Iteration 2984:** Splat now lowers his arms at rest. The contact shadow uses its intended radius and softens during jumps. Isolated idle, shadow, motion and camera checks passed; WebGL shows the new pose. Overall **521/12 = 43.42 (43 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2984-SplatGrounding.txt).
- [ ] Review Splat’s full animation set and grounding on varied terrain with a player.

**Iteration 2982:** Splat landing bracing now uses actual impact speed. Camera recovery eases through collision-checked poses. Isolated motion and forced obstruction checks passed; WebGL jump input reached play. Overall **519/12 = 43.25 (43 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2982-SplatTraversal.txt).
- [ ] Review Splat’s idle arm silhouette and animation continuity in natural play; verify camera feel around actual scenery.

**Iteration 2980:** Creekside Field Survey adds three free-order measurements and a restored garden. A new waystone supports return travel. Isolated crossing, survey interactions, disk claim and safe return passed; WebGL reached Arrival. Overall **517/12 = 43.08 (43 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2980-CreekSurvey.txt).
- [ ] Review natural survey discovery, station readability and full-scene Continue.

**Iteration 2978:** Creekside now connects to the regional network through grounded paint marks and atlas lookahead. The isolated motor followed atlas steering 132.4 m to the crossing; 41 ground samples passed. WebGL reached Arrival. Overall **516/12 = 43.00**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2978-CreekTrail.txt).
- [ ] Walk the creek trail naturally and review visual guidance and creek art in WebGL.

**Iteration 2976:** Iteration 2976: Creekside Span Crossing lets players place a portable Spring Span between raised banks and walk across for a persistent discovery. Isolated placement, supported traversal and disk claim passed. WebGL built and reached Arrival. Natural discovery and full-scene Continue remain unreviewed. Overall **515/12 = 42.92 (43 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2976-PortableCrossing.txt).
- [ ] Review natural creek discovery and span placement; verify full-scene Continue.

**Iteration 2974:** Portable craft placement is available from the pause menu and combination table. Safe-ground preview, live launch, saved restoration and removal passed in isolated play. WebGL reached Arrival. Overall **513/12 = 42.75 (43 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2974-PortableCraft.txt).
- [ ] Review portable placement, span clearance and controller UI in natural play; verify full scene Continue.

**Iteration 2972:** Fiber + Coil makes an Elastic Sling; Resin + Petal makes a water-lit Prism Beacon. The table explains matching pairs. Isolated launch, water and saved claim checks passed; WebGL reached Arrival. Overall **511/12 = 42.58 (43 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2972-FieldPairs.txt).
- [ ] Review natural material discovery, table layout and both inventions in the build.

**Iteration 2970:** Fixed procedural head rotation accumulation and softened automatic camera pitch during manual look. Isolated movement, jump, landing and head-step checks passed. WebGL built and reached Arrival. Overall **510/12 = 42.50 (43 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2970-SplatMotion.txt).
- [ ] Review Splat's rendered animation and manual camera feel with a player.

**Iteration 2968:** A grounded optional trail connects the regional network to Breezewick. Atlas instructions now name the next action. 41 ground samples and atlas targeting passed; WebGL reached Arrival. Overall **509/12 = 42.42 (42 rounded)**, **Game Length 10/100**. Walking and visual readability remain unreviewed. [Evidence](docs/evidence/Iteration2968-BreezewickTrail.txt).
- [ ] Walk the Breezewick trail and review its visibility and action labels in the build.

**Iteration 2966:** Breezewick offers two lasting craft solutions. Both passed isolated interaction, physical-use and disk-choice checks. WebGL built and reached Arrival. Natural discovery and scene reconstruction remain unreviewed. Overall **508/12 = 42.33 (42 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2966-Breezewick.txt).
- [ ] Review Breezewick discovery, labels and both repairs in natural play; verify scene reconstruction on Continue.

**Iteration 2964:** Patrol warnings, atlas guidance and Doom Orb water disarming are integrated. Staged combat and reward persistence passed; WebGL reached Arrival. [Evidence](docs/evidence/Iteration2964-CraftEncounters.txt).
- [ ] Review natural patrol discovery, warning readability and combat feel in WebGL.
- [ ] Measure first-time exploration and rescue duration.

**Iteration 2962:** Distributed material deposits, nearest-source atlas tracking and sample tracking are integrated. Staged collection and save checks passed; WebGL reached Arrival. [Evidence](docs/evidence/Iteration2962-FieldDeposits.txt).
- [ ] Review natural gathering, material recognition and Track sample with keyboard/controller.
- [ ] Measure first-time exploration and rescue duration.

**Iteration 2960:** Water Wheel Lab, reusable Spring Span sockets, atlas guidance and scrolling are integrated. Staged input and save checks passed; WebGL reached Arrival. [Evidence](docs/evidence/Iteration2960-FieldSites.txt).
- [ ] Review natural discovery, all span approaches and Continue reconstruction in play.
- [ ] Measure first-time exploration and rescue duration.

**Iteration 2958:** Active-binding regional hints, scaled hint text, controller atlas selection and modal guards are implemented. Virtual input passed; WebGL reached Arrival. [Evidence](docs/evidence/Iteration2958-ControlPrompts.txt).
- [ ] Review regional hint layout at large text scales and physical controller feel.
- [ ] Measure first-time exploration and rescue duration with human players.

**Iteration 2956:** All four regional quests now passed one continuous motor-driven run, including live water, phase, crafting and ground-pound inputs. The phase gate no longer depends on sampling its narrow center band. Nearby stations show action-specific hints. [Evidence](docs/evidence/Iteration2956-ContinuousQuests.txt).

- [ ] Review nearby action hints and phase-gate feel with keyboard and controller.
- [ ] Measure natural first-time exploration and rescue duration with human playtests.
- [ ] Verify the remaining optional activities through continuous play.

**Iteration 2954:** Trail-aware waypoints and junction signs guide travel through the land connector. Six optional waystones unlock return travel after physical activation. A continuous motor-driven route reached all four regional stations and completed Spool Meadow Loom. WebGL built cleanly and reached Arrival. [Evidence](docs/evidence/Iteration2954-TrailWaystones.txt).

- [ ] Review trail guidance, station chevrons and waystone UI in WebGL and with a controller.
- [ ] Measure first-time exploration and rescue duration with human playtests.
- [ ] Walk and complete the remaining regional quests without staged approaches.

**Iteration 2952:** Regional quests require real craft use, water, phase and pound. The atlas adds terrain, trails, action guidance and a screen waypoint. Focused and integrated staged input checks passed. WebGL built cleanly and reached Arrival; the atlas opened in Chrome. [Evidence](docs/evidence/Iteration2952-RegionalQuests.txt).

- [ ] Traverse between the regional quests without staged placement and review guidance in the build.
- [ ] Review map readability, controller navigation, and human first-clear and optional duration.
- [ ] Measure obstacle-aware connected land and reference-hardware frame time.

**Iteration 2950:** Windcloth landing and Spring Span crossing trials now use actual supported surfaces. STEM observations and trial rewards persist. The focused and integrated isolated checks passed with debug steering. WebGL built cleanly and reached Arrival. [Evidence](docs/evidence/Iteration2950-FieldInventionTrials.txt).

- [ ] Review the trials through natural navigation and ordinary inputs, including controller feel.
- [ ] Walk the regional quest routes with normal aiming, phase and pound inputs.
- [ ] Review outer-land density, safe paths and first-time play duration in the build.

**Iteration 2948:** Four material recipes, Starloom Springs, regional restoration visuals and partial quest saves are implemented. Isolated staged crafting and Orchard/Starloom reload and completion passed. WebGL built cleanly and reached Arrival. [Evidence](docs/evidence/Iteration2948-FieldDiscovery.txt).

- [ ] Walk and aim through the regional quests in the actual build, including phase and pound routes.
- [ ] Use the new inventions in the world and review their physical outcomes.
- [ ] Verify natural exploration, obstacle-aware routes and human playtime.

**Iteration 2946:** Added a material-pair table, atlas activity navigation, three optional patrols, paper groves and revised landmark and terrain art. The isolated batch passed staged combination, control restore, patrol spawn/reset and reload. WebGL built cleanly and reached Arrival. [Evidence](docs/evidence/Iteration2946-RainbowFieldCraft.txt).

- [ ] Complete the four regional quests and patrols with normal player inputs, and use the resulting inventions in the world.
- [ ] Expand material properties and useful combinations beyond the two initial recipes. Show clear physical outcomes and safe experiments.
- [ ] Review the full world in WebGL, including map usability, density, obstacle-aware connected area and frame time.
- [ ] Measure first-time exploration and story duration with human playtests.

**Iteration 2944:** Expanded Rainbow terrain, landmarks, atlas, optional activities, field experiments and material recipes are integrated. The isolated batch passed the entrance walk and staged gather/craft/reload checks. Sampled connected ground is 892,500 m², approximately 125 fields. This estimate excludes detailed obstacles. [Evidence](docs/evidence/Iteration2944-RainbowOpenWorld.txt).

Next acceptance work
- [ ] Walk and review all six regions, map controls, safe boundaries and activity density in the actual build.
- [ ] Complete regional quests and STEM experiments through normal inputs, including use of the resulting inventions.
- [ ] Expand material combinations and teach their physical properties through visible results. Current recipes use reusable unique materials.
- [ ] Measure first-time play and reference-hardware performance. Game length remains unmeasured.

# Open-world vision and acceptance gates

Prioritize meaningful free-roaming activities, material combinations and reusable field inventions. Track safe land routes, optional quests and connected activity density alongside story progress.

See [World and crafting vision](docs/WORLD_AND_CRAFTING_VISION.md). Rainbow is an open hub with a story objective and freely chosen exploration and crafting.

- [ ] Verify roughly 714,000 m² of connected, safe, walkable Rainbow land, with landmarks and meaningful activity density. Measure actual traversability and performance.
- [ ] Provide navigation, discoverable side quests, persistent discoveries and a way to return to places.
- [ ] Expand material gathering, combinable inventions and repeatable STEM experiments with clear cause and effect, safe retries and saved discoveries.
- [ ] Verify the 10–20 minute rescue route independently from optional hub play, then measure first-time campaign and optional play times.

**Iteration 2941 update:** Added a three-action Castle Mosaic with persistent reward, distinct ceramic artwork and journal tracking. The isolated land batch completed it and verified reload. WebGL built cleanly and reached Arrival; natural feel and duration remain unreviewed. Overall **462/12 = 38.50 (39 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2941-CastleMosaic.txt).

**Iteration 2940 update:** Rattle now waits for a physical crossing of the powered Castle gate. A continuous keyboard route crossed it and completed the rescue. WebGL built cleanly and reached Arrival; gate appearance and human duration remain unverified. Overall **461/12 = 38.42 (38 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2940-CastleEntry.txt).

**Iteration 2939 update:** Castle now requires a field craft and repaired signal before Rattle. The isolated land batch and continuous keyboard rescue passed. WebGL built cleanly and reached Arrival; gate appearance and human duration remain unverified. Overall **461/12 = 38.42 (38 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2939-CastlePower.txt).

**Iteration 2938 update:** Splat's pose stability, surface finish, camera framing and contact feedback changed. The isolated land route and visual/contact gates passed. WebGL built cleanly and reached Arrival. Natural feel and human duration remain unverified. Overall **460/12 = 38.33 (38 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2938-SplatReadability.txt).

**Iteration 2937 update:** Wind pennants, momentum steering, coordinated land attacks and Rattle phase patterns landed. The isolated land and staged Rattle-to-hub routes passed. WebGL built with 0 errors and warnings. Browser reached Arrival; natural feel and human duration remain unverified. Overall **460/12 = 38.33 (38 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2937-WindCombat.txt).

**Iteration 2936 update:** Castle banner presses and Guard stomp acceptance passed in isolated Editor runs. Water, camera framing and Guard counterplay changed. Release WebGL built with 0 errors and warnings. Browser reached Arrival; natural feel and duration remain unverified. Overall **460/12 = 38.33 (38 rounded)**, **Game Length 10/100**. [Evidence](docs/evidence/Iteration2936-BannerCounterplay.txt).

# Iteration 2935 - Meadow Kite and celestial sky (2026-12-29)

Added a three-step, two-craft Meadow Kite excursion and journal tracking. Splat's run and craft enemy attack poses gained follow-through. The sky now uses a 4,600-star mesh, a shader-driven twinkle and open planetary rings.

The isolated land batch passed the kite, existing crafts, tracking and reload. Release WebGL built cleanly. Browser capture showed the planet and stars, with a URP FSR shader warning. [Evidence](docs/evidence/Iteration2935-KiteSpace.txt).

Next, review live Splat and enemy motion and investigate the WebGL upscaling warning. Human first-clear duration and reference performance remain open. Game Length remains 10/100.

# Iteration 2934 - Land crafts, tracking and response (2026-12-29)

Added a pinwheel-powered Creek Wind Chart and journal discovery tracking with a live bearing. Improved Guard and Pencil recovery feedback and Splat's wall-slide response. The isolated debug-steered land batch passed chart interaction, tracking and reload alongside the existing craft routes. Release WebGL built cleanly; browser smoke reached the splash only.

Next, review live combat interruptions, wall-slide feel and discovery tracking in the browser. Continue toward a human first-clear duration and reference-device performance measurement. [Evidence](docs/evidence/Iteration2934-LandCraft.txt). Game Length remains 10/100.

# Iteration 2933 - Continuous rescue and restored hub (2026-12-29)

The isolated virtual-keyboard route now reaches the rescue, unlocks the ship and restores the survey and nine hub roads after Continue reload. Added a dedicated trail repairs journal page, a resource-included Splat shimmer shader and water nozzle recoil. Release WebGL built with 0 errors and warnings. Browser smoke reached the splash only.

Next, review Splat's ability appearance and journal in the actual browser, then collect a human first-clear time. The automated 31.9-second route does not count toward duration. [Evidence](docs/evidence/Iteration2933-RescueRoute.txt). Game Length remains 10/100.

# Iteration 2932 - Creek survey and continuous route (2026-12-29)

Added a persistent lookout survey, aligned the west trail with the footbridge, improved water-aim boss guidance and synchronized Rattle's ground warning to impact. An isolated virtual-keyboard run collected the parts, crafted Boing, surveyed the creek, earned GulchFar and reached Castle approach without a warp. Release WebGL built with 0 errors and warnings.

Full continuous rescue, survey reload, rendered cues and human duration remain unverified. Extend the production-input route through Rattle and the rescue, then measure a natural first clear. [Evidence](docs/evidence/Iteration2932-CreekSurvey.txt). Game Length remains 10/100.

# Iteration 2931 - Rescue facing and checkpoint guidance (2026-12-29)

King and Splat now face each other during the rescue close-ups. Gulch explains missed approaches and points toward Castle after a valid checkpoint. The staged fight and mutual-facing assertions passed; the debug-steered Gulch route passed with one ungrounded far-edge sample. Release WebGL built with 0 errors and warnings.

Rendered face orientation and natural play remain unreviewed. Continue toward a continuous ordinary-input clear and first-clear timing. [Evidence](docs/evidence/Iteration2931-RescueFacing.txt). Game Length remains 10/100.

# Iteration 2930 - Castle approach and rescue (2026-12-29)

Added Castle approach bearing guidance, smoother Splat idle blending, clearer Rattle phase cues, and a first-clear time and star-road direction after the rescue panorama. The isolated staged fight and hub persistence passed; Release WebGL succeeded with 0 errors and warnings. The King-facing-Splat check remained false. Natural play and the new toast still need visual review. [Evidence](docs/evidence/Iteration2930-CastleArrival.txt).

Next gate: repair the King-facing pose during the rescue shot and verify its actual orientation. Continue toward a continuous ordinary-input clear with measured first-clear time. Game Length remains 10/100.

# Iteration 2929 - Arrival controls, encounters and craft payoff (2026-12-29)

Buffered landing jump taps now retain a short minimum hold. Mites check vertical separation and Floaters target ground for committed dives. Field craft completion gives actionable guidance, and the bridge signals when its last plank settles. The WebGL inspector supports an isolated Arrival route.

The debug-steered Gulch route passed. Final Release WebGL built with 0 errors and warnings, reached Arrival, and reported a supported URP shader on the previously failing signal wheel. Natural control feel, live combat and cue timing remain open. [Evidence](docs/evidence/Iteration2929-Arrival.txt).

Next gate is a continuous ordinary-input Rainbow clear with first-clear timing, including crafting, Castle rescue and hub return. Review movement and combat during the run. Game Length remains 10/100.

# Iteration 2928 - Rainbow land and WebGL surfaces (2026-12-29)

Implemented slope response, creek lookout, terrace-aware Doom Orb damage, trail paint and runtime URP primitive materials. Added opt-in renderer inspection. The isolated debug-steered land route passed before render-only changes; final Release WebGL built successfully. The original browser inspection identified an error shader on the signal wheel. Final Arrival appearance remains unverified because the browser stayed on the title scene. [Evidence](docs/evidence/Iteration2928-RainbowLand.txt).

Next gate: enter Arrival in the final browser build and verify the signal wheel and visible surfaces, then complete a continuous ordinary-input Rainbow clear and record first-clear time. Natural feel, live combat and 60 FPS remain open. Game Length remains 10/100.

# Iteration 2927 - Rainbow land, recovery and finale (2026-12-29)

Implemented the west Gulch footbridge, grounded trail signs/paint, Splat pack response, checkpoint recovery HUD, Rattle patterns, craft enemy attack poses and local first-clear splits. Added a serialized URP runtime surface template and a scoped imported-material fallback.

The isolated debug-steered land route and staged Rattle-to-hub sequence passed before the final presentation changes. The final guarded WebGL build succeeded and reached Arrival. Magenta-looking props remain visible. The source is unconfirmed. First-clear splits, natural feel, full duration and 60 FPS remain unverified. [Evidence](docs/evidence/Iteration2927-RainbowSlice.txt).

Next gate: identify the visible magenta props in the actual WebGL player with renderer/material telemetry, then validate a targeted repair. Follow with a continuous ordinary-input Rainbow clear and measure first-clear time. Game Length remains 10/100.

# Iteration 2926 - Field journal, meadow folds and combat response (2026-12-29)

Added a responsive pause journal, a three-sign Meadow Fold Trail and persistent map reward. Grounded steering and camera lead were adjusted. Guards check terrain and visibility, spitter shots stop at cover, and six enemy warning sounds have distinct synthesized cues.

The isolated debug-steered route passed both crafts, discoveries, ramp, signals, folds, circuit, journal paging and Continue restoration. The circuit initially bound the wrong pinwheel with the same invention ID; explicit Arrival references fixed it. Compile passed with 0 errors and warnings. Live combat, natural controls, sound listening, accessibility and WebGL remain unverified. [Evidence](docs/evidence/Iteration2926-FieldJournal.txt).

Next gate is continuous ordinary-input Rainbow play, including the Castle rescue and hub return. Review combat, camera, journal readability and measured first-clear duration. Game Length remains 10/100.

# Iteration 2925 - Rainbow trail circuit and local playtime (2026-12-29)

The optional timed circuit now links the pinwheel, overlook and ribbon bridge, with a persistent reward. Local per-save active time appears in the pause screen and distinguishes first clears from revisits. Older saves retain unknown first-clear times. Floater dive visibility, Doom Orb support-height checks and ability HUD scaling also changed.

Isolated debug-steered play passed the crafts, discoveries, ramp, signals, circuit and Continue restoration. Compile passed with 0 errors and warnings. The local clock wrote data to the isolated save. Live enemy combat, HUD appearance, clock edge cases, natural play and WebGL remain open. No human playtime measurement was added. [Evidence](docs/evidence/Iteration2925-RainbowCircuit.txt).

Next acceptance gate remains a continuous ordinary-input Rainbow Kingdom playthrough. Measure first-clear duration and optional exploration separately, and verify pause, focus and save behavior. Game Length remains 10/100 until playable duration evidence supports a change.

# Iteration 2924 - Rainbow field kit and land activity (2026-12-29)

Added a persistent three-bloom water garden, Splat's translucent ability echo and field pack, movement presentation and footstep changes, safer camera recovery, and committed Scissors/Pencil attacks. Castle signal lines now use local rings.

The debug-steered craft and signal route passed. Controlled Water Spray, Shimmer, Phase and Pencil charge/shot checks passed, including garden Continue restoration. Compile passed with 0 errors and warnings. Final pack straps and signal rings compile cleanly. Natural feel, final visual fit, live scissors combat, audio mix and WebGL remain open. No measured minutes added. [Evidence](docs/evidence/Iteration2924-RainbowFieldKit.txt).

Next slice gate remains a continuous ordinary-input playthrough of Rainbow Kingdom, including land route, combat, rescue and hub return. Measure duration and review camera, Splat silhouette and audio before accepting the slice.

# Iteration 2923 - Movement and Vesper signals (2026-12-29)

Implemented grounded response, landing steering, smoothed camera lead and framing, and Splat travel/landing overlays. Added the optional three-post Vesper signal route linking both field crafts to Castle. Rerouted ground markings around the solid arch decking.

Isolated Play Mode completed the crafts, discoveries and all signal repairs using debug steering and production interaction. The fresh-session reload assertion was inconclusive for Continue; a separate Continue-mode reload restored all three IDs. Compile passed with 0 errors and warnings. Natural feel, visual review and WebGL remain open. No measured minutes added. Scores remain 457/12 = 38.08, Game Length 10/100. [Evidence](docs/evidence/Iteration2923-MovementSignals.txt).

# Iteration 2922 - Rainbow Castle finale and approach (2026-12-29)

Rattle now alternates single and paired slams in phase two and pairs strikes in phase three with a longer warning pause. The Castle approach has painted land lanes, courtyard banners and a side-route discovery. The encounter HUD shows relay hits, action text and the opening timer. Rescue and ship reveal gain ribbon pulses and audio. The isolated Rattle-to-hub test passed three production hits, HUD states, rescue, persistence and Castle approach restoration on reload. Scores remain 457/12 = 38.08 (38 rounded), Game Length 10/100. No measured minutes added. [Evidence](docs/evidence/Iteration2922-CastleFinale.txt).

# Iteration 2921 - Rainbow land exploration and field crafts (2026-12-29)

The meadow now has a walkable Paperwind Overlook with a broad return ramp and persistent discovery. Two additional windwheels mark optional land routes. Field stations show their result, material sockets and ground arrows toward the contraption. Floaters show a committed dive lane and landing footprint. Splat leans into lateral travel and braces on landing. Isolated Play Mode completed both field crafts, collected the meadow discovery, walked the overlook ramp and claimed its reward. The dive cue was staged. Scores remain 457/12 = 38.08 (38 rounded), Game Length 10/100. No measured minutes added. [Evidence](docs/evidence/Iteration2921-RainbowLandBatch.txt).

# Iteration 2920 - King rescue and rainbow roads (2026-12-28)

The King now waves after standing, restraint release sparks fire once, and the nine roads light outward in sequence. Hub plaques show road and level numbers. The isolated Rattle-to-hub test passed three production relay hits, King wave, road wave, rescue shots, saved ship/world and reload. The final vertex-color shader change compiled and built cleanly; its WebGL appearance remains unverified. Scores remain 457/12 = 38.08 (38 rounded), Game Length 10/100. [Evidence](docs/evidence/Iteration2920-RescueRoads.txt).

# Iteration 2919 - Landing guidance and Doom Orb warning (2026-12-28)

Boing landings now briefly point toward the next objective. Doom Orbs show a fixed blast boundary and advancing terrain-projected fuse. The isolated route collected parts, crafted, launched and earned GulchFar with supported landing. A staged Orb check showed 576 indices and successful hiding. Release WebGL built cleanly and reached the menu. Natural cue timing, live Orb combat and device feel remain unverified. Scores remain 457/12 = 38.08 (38 rounded), including Game Length 10/100. No measured minutes added. [Evidence](docs/evidence/Iteration2919-LandingRoute.txt).

# Iteration 2918 - Boing landing guidance (2026-12-28)

- Boing now projects an estimated landing ellipse onto nearby walkable ground. Crafted flight gently widens the camera and fades back on landing.
- Isolated Play Mode collected the parts, crafted Boing, launched and landed on support after 15.85 m of travel and 3.68 m of rise. Release WebGL built with 0 errors/warnings and reached the menu. [Evidence](docs/evidence/Iteration2918-BoingLanding.txt).
- Open: natural device controls, landing-marker accuracy under air steering, and camera comfort. The ellipse assumes level-ground ballistic flight. Scores remain 457/12 = 38.08 (38 rounded), Game Length 10/100. No measured minutes added.

# Iteration 2917 - Boing workshop assembly (2026-12-28)

- Successful Boing assembly now produces a rising coil and colored paper tabs. The completion message tells players to use the glowing pad to launch.
- An isolated Play Mode route collected all three parts, reached workshop focus, pressed the production interaction path, and verified the Boing unlock and flourish spawn. Release WebGL built with 0 errors/warnings and reached the menu. [Evidence](docs/evidence/Iteration2917-BoingAssembly.txt).
- The route used debug steering and interaction input. Human controls, visual timing and WebGL assembly appearance remain unaccepted. Scores remain 457/12 = 38.08 (38 rounded), Game Length 10/100. No measured minutes added.

# Iteration 2916 - Arrival craft-part trails (2026-12-28)

- Added painted, outlined ground chevrons toward each of the three first craft parts. Each branch disappears when its part is collected. The HUD now gives a nearby collection cue and elevation hints.
- Isolated Play Mode steered the production motor continuously through all three pickups without teleporting. All three trail branches hid after collection. Spawn-to-pickup sampling found continuous support and no capsule blockers.
- Release WebGL built with 0 errors/warnings. The final browser smoke reached story card 2/4; final outline readability and natural device traversal remain unverified. [Evidence](docs/evidence/Iteration2916-ArrivalPartsTrails.txt).
- Scores remain 457/12 = 38.08 (38 rounded), Game Length 10/100. No measured playable minutes added.

# Iteration 2915 - Rattle terrain telegraph (2026-12-28)

- Rattle now shows a persistent full-radius boundary and a smoothly expanding warning edge projected onto nearby walkable ground. The impact ripple follows ground height.
- Staged Play Mode verified the inner edge moved from 0.34 m to 2.44 m without waiting for a physics refresh, with 576 indices and successful hide. Release WebGL built with 0 errors/warnings and reached the menu. [Evidence](docs/evidence/Iteration2915-RattleTerrainTelegraph.txt).
- Natural combat readability on slopes and human dodge feel remain unaccepted. Scores remain 457/12 = 38.08 (38 rounded), Game Length 10/100. No playable minutes added.

# Iteration 2914 - Rattle ground slam (2026-12-28)

- Staged Play Mode confirmed one grounded knockback and zero airborne knockbacks inside the slam radius. The danger ring now matches world radius and an expanding ripple marks impact. Unity compiled cleanly; Release WebGL built with 0 errors/warnings and reached the menu. [Evidence](docs/evidence/Iteration2914-RattleGroundSlam-PlayMode.txt).
- Live attack timing, ripple readability and human dodge feel remain open. Scores remain 457/12 = 38.08 (38 rounded), Game Length 10/100. No playable minutes added.

# Iteration 2913 - Rainbow Ribbon Bridge (2026-12-28)

- The field bridge now previews its full span with non-colliding blueprint rails and ties. Deployed planks have ribbon bindings and wood grain. Field-craft prompts name the material and result.
- Staged Play Mode deployed seven decorated planks with support at 21/21 samples. Release WebGL built with 0 errors/warnings. Natural crafting, unfolding appearance and crossing feel remain open. [Evidence](docs/evidence/Iteration2913-RibbonBridge-PlayMode.txt).
- Scores remain 457/12 = 38.08 (38 rounded); Game Length 10/100. No playable minutes added.

# Iteration 2912 - Boing direction and takeoff (2026-12-28)

- Directional Boing pads now show three ground-projected chevrons near Splat. Vertical pads keep their launch ring. Authored Splat reaches upward briefly during crafted takeoff.
- Unity compiled cleanly. Staged Play Mode showed three supported markers and a 13.4-degree arm change on the Odyssey rig. Release WebGL built with 0 errors/warnings. Natural pad use, camera readability and landing feel remain open. [Evidence](docs/evidence/Iteration2912-BoingDirection-PlayMode.txt).
- Scores remain 457/12 = 38.08 (38 rounded); Game Length 10/100. No playable minutes added.

# Iteration 2911 - hub road preview and relay guidance (2026-12-28)

- The Star Roads board now highlights the selected rainbow in space and restores all roads when focus leaves. The Arrival field HUD shows the exposed relay bearing, distance and landing instruction after the Gulch.
- Unity compile passed with 0 warnings/errors. Controlled Play Mode verified 9 roads / 63 rails, selected width and spacing 1.0725, other width 0.468, reset 0.65. A staged Play Mode check showed the relay cue and restored optional copy after closure. The relay lookup now includes inactive objects and displays only when active and exposed. Release WebGL 2911c built with 0 errors/warnings; fresh browser reached the menu. Natural board focus and relay play remain unaccepted.
- Scores unchanged at 457/12 = 38.08 (38 rounded); Game Length 10/100. No playable minutes added. Preview closed.

# Iteration 2910 — authored Splat in Arrival (2026-12-28)

- Installed the existing Odyssey rig in Arrival and the Splat prefab. Scene validation and Release WebGL build passed. Fresh browser startup showed the clean silhouette. [Capture](docs/evidence/Iteration2910-AuthoredSplat-WebGL-Arrival.png).
- Movement and full animation feel remain unaccepted. Scores unchanged at 457/12 = 38.08; Game Length 10/100. No playable minutes added. Preview stopped.

# Iteration 2907 — movement hints follow rebound keys (2026-12-28)

- Arrival’s craft-part waypoint now reads the movement composite bindings through `SplatInputReader`, including diagonal directions. It falls back to WASD when bindings are unavailable.
- The WebGL build succeeded with 0 errors and 0 warnings in 237 s. A fresh browser reached Arrival and displayed `Spring ahead W 11.9m`. [Capture](docs/evidence/Iteration2907-ReboundWaypoint-WebGL-Arrival.png). Actual rebinding was not exercised in the browser, so that acceptance remains open.
- Scores remain 457/12 = 38.08 (38 rounded), with Game Length 10/100. No playable minutes added. Preview stopped and port 49435 cleared.

# Wave 10 — Breadth (Worlds 11 & 12) + Developer Experience (2026-12-28)

- **Delivered & compiled cleanly (0 errors, 0 release warnings after `PerformanceBudgetGate.cs` `#if UNITY_EDITOR || DEVELOPMENT_BUILD` fix):**
  - `World11_PaperSkiesObservatory.unity` (`World11OpenLandBuilder.cs`, `World11_OpenPaperLandscape.fbx`, `World11_PaperTerrainSplat.mat`, `World11_PaperSkies_VolumeProfile.asset`) + Blender-sculpted **Origami Astrolabe Owl** boss (`CraftPaperObservatoryBoss.fbx`, 7.7k tris, `World11CraftEnemiesInstaller.cs`).
  - `World12_RibbonRidgeCanyon.unity` (`World12OpenLandBuilder.cs`, `World12_OpenCanyonLandscape.fbx`, `World12_CanyonTerrainSplat.mat`, `World12_RibbonRidge_VolumeProfile.asset`) + Blender-sculpted **Spool-Weaver Titan** boss (`CraftRibbonCanyonBoss.fbx`, 11.3k tris, `World12CraftEnemiesInstaller.cs`).
  - `InstallSplatHeroOdyssey.cs` updated to cover Worlds 02–12 (`InstallCampaignWorldsOnly` passed, `RainbowWorld_Arrival` Splat untouched).
  - `Assets/SpaceAndCrafts/Scripts/Editor/SpaceAndCraftsControlCenterWindow.cs` (`Space & Crafts/Dev Control Center` tabbed EditorWindow: Scenes, Validate & Smoke, Saves, Builds) + bonus `WorldDefinition` assets in `Assets/SpaceAndCrafts/ScriptableObjects/Worlds/BonusRealms/` (kept outside `WorldCatalog.asset` so 10-world invariants stay intact).
  - `Assets/SpaceAndCrafts/Scripts/Debug/SpaceAndCraftsDevConsole.cs` (auto-bootstrapped `#if UNITY_EDITOR || DEVELOPMENT_BUILD`, `F1`/`` ` `` toggle, telemetry, Actions, Time Scale, Checkpoints, World Switcher) + `PerformanceBudgetGate.cs` `CS0414` warning cleanup.
  - `Assets/SpaceAndCrafts/Scripts/Editor/Wave10CaptureCli.cs` (PlayMode visual capture runner for W11, W12, and Dev Console).
- **Verified on live Unity Editor (port 7800, 2026-12-28):**
  - `unity recompile` passed with 0 errors and 0 warnings (`Wave10CaptureCli.cs` fixed to use `SplatMotor` and `UnityEditor.Editor`).
  - All 7 live-Editor steps exited 0: `World11OpenLandBuilder.ApplyToSavedWorld11`, `World11CraftEnemiesInstaller.InstallAll`, `World12OpenLandBuilder.ApplyToSavedWorld12`, `World12CraftEnemiesInstaller.InstallAll`, `InstallSplatHeroOdyssey.InstallCampaignWorldsOnly`, `TenWorldsReadinessValidator.ValidateMenu`, `ArrivalSceneValidator.ValidateOrThrow`.
  - Captured and inspected 5 PlayMode screenshots (`Wave10CaptureCli.RunCaptureSuite`, exit 0).
- **Wave 11 visual polish verified (2026-12-28):**
  - `unity recompile` passed with **0 errors / 0 warnings** (including `SpaceAndCraftsDevConsole.cs:490` `CS0618` removal).
  - Re-ran `World11OpenLandBuilder`, `World11CraftEnemiesInstaller`, `World12OpenLandBuilder`, `World12CraftEnemiesInstaller`, `InstallSplatHeroOdyssey.InstallCampaignWorldsOnly` (all exited 0).
  - Re-captured & inspected 5 full-res PlayMode screenshots (`wave11_*`):
    - **World 11 (`wave11_w11_paper_skies_boss.png`):** *Origami Astrolabe Owl* is now 100% unobstructed (overlapping W09 cloud puff removed) and both side bridges now show timber/gold rails and woodgrain textures.
    - **World 12 (`wave11_w12_ribbon_ridge_boss.png`):** *Spool-Weaver Titan* is now 100% unobstructed (blocking W10 golden arch removed) and both coral/teal side bridges show textured wood/gold rails.
    - **Dev Console (`wave11_arrival_dev_console.png`):** Full-res 1600×900 panel renders with zero horizontal scrollbar or clipping, clear active highlights (`1x`, `RainbowWorld_Arrival`), all 6 checkpoints, and 17 world-switcher entries (plus responsive narrow-viewport wrapping verified in code).
- **Remaining follow-up:** W11/W12 gameplay PlayMode smokes, fresh Windows/WebGL builds, and human play. Overall scorecard remains **457/12 = 38.08 (38/100 rounded)**; **Game Length 10/100**.

# Process update — efficiency retro (2026-12-13)

- Tightened the working goal in [AGENTS.md](AGENTS.md): each block targets one measurable, player-facing Rainbow Kingdom improvement; one inconclusive test gets at most one setup correction and one retest before switching gates. Parallel work is capped at three bounded implementation tasks, with one coordinator for Unity, integration, build/smoke, and shared documentation. Keep one Editor service and clean up the isolated preview at block end.
- Retro finding: repeated inconclusive synthetic-input and idle-pose checks consumed several blocks without acceptance. Future work should switch test surface or deliver a different reachable feature sooner. This is process-only; product scores/evidence cutoff remain unchanged at **457/12=38.08 (38/100 rounded)**, **Game Length 10/100**, cutoff **Iteration 2905**. No content minutes added. Do not add a feature-history entry.

# Iteration 2905 — idle timing/return change; crouched pose still reproduced (2026-12-13)

- Changed Splat's first grounded idle gesture delay to 38 s and repeats to 45–60 s; held Animator `MoveSpeed` at zero during grounded Personality one-shots; changed `Big_Wave_Hello` return to Locomotion to exit at 80% with a 0.22 s blend. Files: `SplatMeshyIdlePersonalityDriver.cs`, `SplatMeshyAnimatorDriver.cs`, `Splat_Iter1858_Playable.controller`, `Splat_TEMP.prefab`, and saved Arrival scene.
- Unity reloaded the saved scene and script recompile status completed with no errors. Active Editor Release WebGL build `Builds/Iteration2905-SplatIdle-WebGL` succeeded: 141,532,923 bytes, 180.7 s, 0 errors, and 3 existing `PerformanceBudgetGate.cs` warnings.
- Fresh isolated browser entered Level 1 through all four story cards and reached Arrival at 0/3 with `Spring ahead W 11.9m`. With no movement input after Arrival, Splat changed from a forward-facing pose to a side-leaning/crouched pose after ~52 s. The rendered samples do not expose exact Animator state or gesture timing; the target silhouette remains unaccepted. [Start capture](docs/evidence/Iteration2905-WebGL-Arrival-Idle-Start.png) · [wait capture](docs/evidence/Iteration2905-WebGL-Arrival-Idle-Wait.png).
- Scores unchanged: **457/12 = 38.08 (38/100 rounded)**; **Game Length 10/100**. No playable minutes were added. Play Mode stopped, run-in-background/auto-tick off, task browser/server quit, port 49435 clear; only the project Editor service on 7800 remains listening.
- **Next player-facing gate:** make Splat hold a readable neutral grounded pose in Arrival. Isolate the Personality one-shot from the locomotion idle before another full build; accept only after the exact Release WebGL route shows a stable silhouette and a clean return.

# Iteration 2904 — calmer idle timing; post-idle pose still rough (2026-12-13)

- Changed Splat's first idle gesture delay to 12 s and later gestures to 18–26 s; updated `SplatMeshyIdlePersonalityDriver.cs`, the `Splat_TEMP` prefab, and saved Arrival scene values. Unity reloaded the saved scene, completed compilation, and reported no compile errors.
- Release WebGL build `Builds/Iteration2904-CalmerSplatIdle-WebGL` succeeded at 141,533,449 bytes in 183.7 s (0 errors, 3 existing `PerformanceBudgetGate` warnings). Fresh Chrome profile entered Level 1 through all four story cards. Arrival showed 0/3 and the Spring waypoint; after ~31 s with no movement input, Splat's pose changed from mostly front-facing to side-facing/crouched. This is a rendered idle sample, not exact 12 s timing or clip telemetry, and the later pose still looks awkward. Captures: [Arrival start](docs/evidence/Iteration2904-Arrival-WebGL-Start.png) · [after idle wait](docs/evidence/Iteration2904-Arrival-WebGL-IdleWait.png). Full limits: [evidence note](docs/evidence/Iteration2904-CalmerSplatIdle.txt).
- Scores unchanged: **457/12 = 38.08 (38/100 rounded)**; **Game Length 10/100**. This adds no playable minutes; ordinary route movement and the intended idle silhouette remain unaccepted. See [scorecard](docs/ODYSSEY_SCORECARD.md) and [feature history](docs/FEATURE_HISTORY.md).
- Test Play Mode stopped, run-in-background/auto-tick restored off, WebGL harness quit, and port 49435 cleared. Main Unity service remains on port 7800.
- **Next player-visible gate:** make Splat's normal standing idle readable and stable in the production Arrival camera; keep the broad greeting as an occasional gesture only if its pose reads clearly. Verify the exact idle/gesture transition in a fresh build without repeating unmeasured browser movement checks.

# Iteration 2903 — Development WebGL telemetry; route input remains unmeasured (2026-12-13)

- Enabled the existing read-only wayfinder overlay for Editor and `DEVELOPMENT_BUILD` only. Unity recompile passed; the exact Development WebGL build succeeded at 141,532,105 bytes (197.3 s, 0 errors, 3 existing warnings). Fresh isolated browser reached Arrival through all four story cards.
- F9 did not show telemetry. A focused 1.0 s W hold left the HUD at `0/3` and `Spring ahead W 11.9m`; no position/support measurement appeared, so route movement is still unknown. Stop repeating this input path until the measurement surface changes. [Evidence](docs/evidence/Iteration2903-Arrival-Wayfinder-Limit.txt) · [capture](docs/evidence/Iteration2903-Arrival-PostW.png).
- No player-facing feature or content minutes added. Scores unchanged at **457/12 = 38.08 (38 rounded)**; **Game Length 10/100**. No feature-history row for diagnostic-only tooling.
- Browser/server stopped, ports 49435/8080 clear, temporary dev profile removed, release profile active; Play Mode stopped and run-in-background off.
- **Next player-facing deliverable:** improve Splat's grounded idle silhouette in the ordinary Arrival camera using existing character/animation assets, then verify the resting pose. Reopen route traversal only after the input path exposes movement or pickup state.
# Iteration 2902 — production Doom Orb water hit accepted (2026-12-13)

- Fixed the isolated probe's stale aim check by checking the production camera-center target after the live-fuse wait and immediately before firing. Unity recompile passed; the probe then passed in isolated Editor Play Mode.
- One real `WaterGun` mouse InputAction hit `Craft_DoomOrbMesh` at 2.50 m; `ScrapDoomOrb.ReceiveWaterShot` accepted it. Fuse reached 0, ground tell cleared, flame turned cyan, seven sparks appeared, the fuse-cooled toast appeared once, and a follow-up direct hit was rejected. See [evidence](docs/evidence/Iteration2902-DoomOrbWaterAim.txt).
- Enemies and combat rises 41→42. Total **457/12 = 38.08/100** (38 rounded); **Game Length remains 10/100**. This adds no content minutes and does not accept human aim feel, WebGL combat, full route, or campaign duration. Water-hit audio invoked in code but not heard/recorded; audio score unchanged.
- Play Mode stopped; auto-tick/run-in-background restored off; ports 49435/8080 clear. This was diagnostic harness work; no player-facing feature-history entry.
- **Next player-visible gate:** use one fresh WebGL run to accept a real water hit on an ordinary reachable craft and confirm hit feedback, then close a measurable supported-ground route segment toward the first recipe pickup. If browser input reception is not measurable after one focus correction, switch immediately to a player-visible Editor-verified gate instead of repeating held-key trials.
# Iteration 2901 — measured Arrival movement; production water aim mismatch open (2026-12-13)

- The isolated full Arrival smoke passed. Fresh-save checks restored the freed King/unlocked scoutship and preserved all nine route identities; unbuilt destinations stayed unavailable. Its production W InputAction moved Splat 6.07 m in 0.77 s (Move.y 1.00) with camera focus visible for 45 samples. This is Editor automation, not human feel or full-route acceptance.
- The isolated Doom Orb probe failed the real WaterGun hit gate: pre-shot center selection saw `Craft_DoomOrbMesh`, but the production shot hit `World1_OpenLandscape` at 7.773 m and produced no reactive target/hit. A direct follow-up `ReceiveWaterShot` was accepted, so the Orb reaction works in isolation; this does not verify the production shot or its audio. Resolve the aim/camera timing or selection discrepancy before another acceptance run. [Evidence](docs/evidence/Iteration2901-ArrivalSmoke-WaterAim.txt).
- Raised Movement and abilities 39→40 from measured production InputAction displacement and camera visibility. Other scores unchanged: **456/12 = 38.00/100**; **Game Length 10/100**. No playable minutes were added; full Level 1 and campaign duration remain unmeasured.
- Play Mode stopped; auto-tick/run-in-background restored off; ports 49435 and 8080 clear. Diagnostic-only iteration: no feature-history entry.
# Iteration 2900 — bounded input evidence; route and pose acceptance remain open (2026-12-13)

- Replaced the earlier unbounded Editor key hold with isolated browser `hold` inputs capped at 1.5 s. On the exact Iteration 2899 WebGL build, Splat/camera transitioned from the opening front view into rear-follow framing; the route stayed at 0/3 and the on-screen waypoint remained `Spring ahead W 11.9m`. This did not expose player position or grounded support, so movement and pickup traversal are still unaccepted. [Probe notes](docs/evidence/Iteration2900-Arrival-BoundedInput.txt) · [capture](docs/evidence/Iteration2900-Arrival-BoundedInput.png).
- The earlier Editor sample ended 62 m from spawn after a 46 s gap between W-down and W-up commands; classify that sample as harness timing, not a gameplay defect. The animation and camera agents found no safe, source-backed pose or camera patch: the active grounded Idle needs comparison against an intended upright pose reference before editing.
- Added F9 to `tools/webgl-held-input.mjs` so a future run can attempt to toggle the Arrival wayfinder telemetry. `node --check` and scoped `git diff --check` passed. F9 did not show the overlay in the Editor Game view; a subsequent WebGL restart stayed on the black Unity splash for over 30 s, so the overlay remains unverified. The task-owned browser and preview on port 49435 were stopped. The project Editor service on 7800 remains connected; Play Mode, auto-tick, and run-in-background overrides were returned to off/stopped.
- No player-facing feature or playable minutes were added. The 12 category scores remain **455/12 = 37.92 (38/100 rounded)**; **Game Length 10/100**. The full Level 1 route, 10–20 minute slice, and 10-kingdom campaign duration remain unmeasured. See [scorecard](docs/ODYSSEY_SCORECARD.md) and [feature history](docs/FEATURE_HISTORY.md).
- Next gate: use a game-timed Unity Editor probe or a working in-game telemetry surface to read Splat position, support, input, and waypoint distance during one bounded move; make a gameplay fix only if that evidence identifies a route defect. If movement passes, switch to verifying a real water-gun hit.

# Iteration 2899 — clearer craft combat feedback; target hit and route gates remain open (2026-12-13)

- Improved the water-gun interaction feedback: acquired crafts now use a larger backed `CRAFT TARGET` badge, Pencil Popper charge uses a stronger warm mouth glow, and an accepted water stagger plays a quiet splash-plus-tick confirmation. Files: `SplatAbilityHud.cs`, `ScrapSpitter.cs`, `TempSfxPlayer.cs`, `SplatAbilityController.cs`.
- Unity script status reported `up_to_date`, with no compiler errors. Exact WebGL profile rebuild `Builds/Iteration2899-CraftCombat-Feedback-Compiled-WebGL` succeeded at 141,531,275 bytes, 0 errors, 0 warnings. A fresh isolated browser profile reached Arrival through all four story cards and displayed Level 1, 0/3, `Spring ahead W 11.9m`, the cyan water stream, and the spray caption ([smoke](docs/evidence/Iteration2899-CraftCombat-WebGL-Smoke.txt), [capture](docs/evidence/Iteration2899-Arrival-WaterSpray.png)). This did not acquire a craft target, trigger a hit, verify the new badge/emission in action, or record audio; those combat behaviors remain implemented but runtime-unverified.
- The isolated CDP driver sent a focused 1.5 s W hold after one canvas-click correction; the visible waypoint remained 11.9 m and the counter 0/3. Player displacement was not exposed, so no movement defect or success is inferred. Route acceptance remains open; do not repeat this input path until a measurable movement signal is available.
- No content minutes added. Scores unchanged at **455/12 = 37.92 (38/100 rounded)**; **Game Length 10/100**. The full Level 1 route, 10–20 minute slice, and 10-kingdom campaign duration remain unmeasured. Updated [scorecard](docs/ODYSSEY_SCORECARD.md) and [feature history](docs/FEATURE_HISTORY.md).
- Harness quit cleanly; preview ports 49435 and 8080 are clear. Unity Editor service on port 7800 remains connected.

# Iteration 2898 — post-Spring waypoint verified; route remains open (2026-12-13)

- Current compiled Unity Editor runtime confirmed the recipe waypoint advances after collecting Spring: inventory gained `component_spring`, and `ArrivalObjectiveCoach` changed its SideTrails text from `Spring ahead W 11.9m` to `Metal dish back S 50.9m`. The on-screen counter showed 1/3 and the Spring acquisition toast. [Probe details](docs/evidence/Iteration2898-PostSpring-MetalDish-Route-PlayMode.txt) · [capture](docs/evidence/Iteration2898-PostSpring-MetalDish-Route-PlayMode.png).
- Enlarged the landscape objective card so its third-line craft-part waypoint is visible. In Unity Play Mode, the fresh 0/3 HUD showed `Spring ahead W 11.9m`; after invoking the production Spring pickup interaction, the 1/3 HUD showed `Metal dish ahead W 12.1m`. [Post-pickup capture](docs/evidence/Iteration2898-MetalDish-Hud-Visible.png). Unity recompile passed with no diagnostics. Current-source WebGL profile build succeeded to `Builds/Iteration2898-WaypointHud-WebGL` (141,532,005 bytes, 0 errors, 3 existing `PerformanceBudgetGate` CS0414 warnings). A fresh incognito browser profile started a new save, advanced all four story cards, entered Arrival, and displayed the Spring waypoint in the objective card. [WebGL smoke log](docs/evidence/Iteration2898-WaypointHud-WebGL-Smoke.txt). This verifies UI visibility at the tested landscape size; controller, mobile/portrait layout, ordinary movement and pickup traversal remain untested.
- **Route acceptance remains open.** An unbounded `DebugSetMove` probe ended at `(4.13, -2.29, 61.33)`, ungrounded. A follow-up 1.4 s orchestration pulse moved from spawn to `(5.28, 0.30, 11.34)` and remained grounded/walkable, but missed Spring; a short `A` correction overshot to `(-8.15, 0.45, 18.46)`. Editor command latency and in-game hold duration were not instrumented, so these are not ordinary-input or route-feel proof. See [probe details](docs/evidence/Iteration2898-PostSpring-MetalDish-Route-PlayMode.txt) and [bounded approach capture](docs/evidence/Iteration2898-Bounded-Spring-Approach.png). Do not repeat this same input harness until duration and per-step support are measured in-game.
- Efficiency retro in `AGENTS.md` remains active: switch method or gate after an inconclusive check, and parallelize only merge-ready implementation tasks on exclusive files. The next block should deliver a different player-facing vertical-slice feature; revisit route traversal only with a game-timed input driver. The visible waypoint card is implemented and recorded in the feature history.
- No content minutes added. UI/accessibility rises 45→46; overall **455/12 = 37.92 (38/100 rounded)**. **Game Length remains 10/100**. Full Level 1 and campaign duration remain unmeasured.
- Isolated Play Mode stopped; WebGL preview server stopped and port 8080 verified clear. Unity Editor is in Edit Mode with run-in-background false; only the project Editor service on port 7800 remains connected.

# Iteration 2897 — ordered craft-part wayfinder (2026-12-13)

- Updated `ArrivalObjectiveCoach` to direct Splat through the Boing recipe order: Spring → Metal Dish → Power Crystal. The saved pickups already sit on supported meadow ground; Unity landscape raycasts confirmed each at 0.55 m above ground (Spring `(1.08, 0.80, 10.80)`, Dish `(-2.34, 1.12, 10.80)`, Crystal `(2.30, 0.81, 15.30)`). Removed an unnecessary Dish relocation attempt; scene placement remains as authored. [Raycast evidence](docs/evidence/Iteration2897-RouteSupportProbe.txt).
- Forced Unity script import/recompile, then built current source to `Builds/Iteration2897-OrderedSafeCraftRoute-Verified-WebGL` (141,532,076 bytes; build succeeded). Fresh-profile WebGL reached the Level 1/10 menu, advanced through all four story cards, and loaded Arrival with `0/3` and `Spring ahead W 11.9m`. See [Arrival capture](docs/evidence/Iteration2897-OrderedRoute-Arrival.png).
- **Route acceptance remains open.** A pre-reimport synthetic Editor sample collected Spring on grounded terrain, but its HUD still showed Power Crystal even though the recipe helper returned Metal Dish. The source was then force-imported/recompiled and rebuilt, but no post-Spring runtime check verified the new waypoint. The fresh WebGL input attempt produced no measurable position, pickup, or hint change after focus/recenter, so it does not prove movement failure or route success. See [probe note](docs/evidence/Iteration2897-OrderedWaypoint-EditorProbe.txt) and [unmeasured WebGL input sample](docs/evidence/Iteration2897-OrderedRoute-NoInputProof.png).
- Scores unchanged: **454/12 = 37.83 (38/100 rounded)**; **Game Length 10/100**. This changed no playable minutes; only part of Level 1 is playable and neither full-level nor campaign playtime is measured. The target remains 10 kingdoms, 8–12 h main story, and 12–18 h with optional exploration.
- Task preview stopped and port 49435 is clear; the Unity Editor service remains on port 7800. Next gate: verify the exact compiled build advances the visible waypoint from Spring to Metal Dish after the real Spring pickup, using input evidence that provides a measurable pass condition.

# Iteration 2896 — safe first craft-parts approach (2026-12-13)

- Implemented a clearer, flatter approach to the Power Crystal by moving its saved Arrival placement to `(2.30, 0.81, 15.30)`; added higher-clearance orbit fallback candidates to the camera obstruction recovery. Files: `ArrivalOdysseyBootstrap.cs`, saved `RainbowWorld_Arrival.unity`, `CameraCollision.cs`.
- Unity recompile completed with 0 diagnostics. The saved scene repair command relocated the Crystal to `(2.30, 0.81, 15.30)` on the authored ground. Exact-source WebGL build `Builds/Iteration2896-SafeCraftRoute-WebGL` succeeded: 0 errors, 3 warnings, 141,531,557 bytes, 189.3 s.
- Fresh-profile WebGL smoke reached Level 1/10 and the four story cards. At Arrival, the first ordinary-input route did **not** pass: counter remained 0/3 after repeated W; Splat displayed a tumbling pose, while the pickup hint stayed at 11.9 m. The run did not establish whether keyboard input, movement, animation, or waypoint tracking caused the result. The earlier iteration's two pickups were on a different build and do not accept this change. Camera fallback behavior was not specifically exercised. See [start](docs/evidence/Iteration2896-Arrival-WebGL-Start.png) and [failed route sample](docs/evidence/Iteration2896-Arrival-WebGL-Splat-Tumble.png).
- **Retro/process adjustment:** browser movement checks now require a one-input focus preflight plus measurable movement or objective state; after one setup correction, switch tasks if the harness cannot provide it. This reduces repeated low-information retries; Unity build/integration remains one coordinated pass. See [AGENTS.md](AGENTS.md).
- No score change: **454/12 = 37.83 (38/100 rounded)**; **Game Length 10/100**, still only partially playable Level 1 and no measured full-level/campaign duration. Next block: diagnose one ordinary-input Spring pickup in the canonical fresh-profile WebGL run; use a position/hint pass condition and switch gates if the harness cannot establish input reception after one setup correction.
- Harness exited and its preview port 49435 is clear; the Unity Editor service remains on 7800.

# Iteration 2895 — animate existing Arrival meadow dressing (2026-12-13)

- Added phased, low-amplitude wind sway to the existing grouped flower patches and layered breeze flutter to the existing optional-course pennant. Updated the saved Arrival flower instances to the new 9°/1.15 settings; no geometry, collisions, route, materials, or gameplay were changed. This is one contained player-facing polish delivery.
- Unity recompile succeeded with zero errors; Edit Mode → Play Mode was run with the production `RainbowWorld_Arrival` scene. Runtime query confirmed 29 active flower patches and 2 pennant animators. Before/after spawn-camera captures, taken five seconds apart, show the dressing in context; these stills demonstrate scene presence but cannot independently establish temporal motion. Code changes implement continuous runtime animation. No WebGL build was run for this decorative-only change.
- Overall unchanged at **454/12 = 37.83 (38/100 rounded)**; **Game Length 10/100**, unchanged. This adds no route/content minutes; campaign targets remain 10 kingdoms / 8–12 h main / 12–18 h with optional play, unmeasured. See [scorecard](docs/ODYSSEY_SCORECARD.md) and [feature history](docs/FEATURE_HISTORY.md).
- Evidence: [before](docs/evidence/Iteration2895-Arrival-Wind-Before.png) · [after](docs/evidence/Iteration2895-Arrival-Wind-After.png).
- Unity Play Mode stopped; Editor is ready in Edit Mode. The long-running Unity service remains on port 7800; no task preview server was opened.
- **Next player-visible gate:** close one ordinary-input, supported-ground Level 1 route segment in WebGL with measurable player displacement and an explicit landmark/pickup pass condition; stop after one controlled attempt if displacement telemetry is unavailable and select a reachable Editor acceptance gate.

# Iteration 2939 - Castle craft power (2026-12-29)

- [x] Connect either field-craft signal to the Castle gate and Rattle start. Land and continuous keyboard checks passed.
- [ ] Review gate appearance in WebGL and verify the bridge-first alternative independently.
- [ ] Measure a natural first-clear duration and review combat, camera and controls.

[Evidence](docs/evidence/Iteration2939-CastlePower.txt). Game Length remains 10/100.

# Iteration 2940 - Castle entry (2026-12-29)

- [x] Require a powered doorway crossing before Rattle and guide the player through it. Continuous route passed.
- [ ] Review the gate opening and guidance in WebGL during a natural playthrough.

[Evidence](docs/evidence/Iteration2940-CastleEntry.txt). Game Length remains 10/100.

# Iteration 2941 - Castle Mosaic (2026-12-29)

- [x] Add optional courtyard restoration with water, field power and ground pound. Debug-steered land and reload checks passed.
- [ ] Review the mosaic and journal in a natural WebGL playthrough.
- [ ] Measure first-clear duration and optional exploration separately.

[Evidence](docs/evidence/Iteration2941-CastleMosaic.txt). Game Length remains 10/100.

# Iteration 2994 - Signal Meadow (2026-12-30)

- [x] Add two crafted solutions to Signal Meadow with persistent outcomes, atlas guidance and a grounded trail. Both staged live-input branches passed.
- [ ] Review natural discovery, trail traversal, physical controller feel and the restored signal in play.

[Evidence](docs/evidence/Iteration2994-SignalMeadow.txt). Game Length remains 10/100.

# Iteration 2996 - Placed Prism Beacons (2026-12-30)

- [x] Place and light independent Prism Beacons at Signal Meadow and Prism Survey Dial. Both saved records and claims passed staged input checks; the jet alternative passed.
- [ ] Review natural discovery and placement guidance, controller feel, and full-scene Continue restoration of lit beacons.

[Evidence](docs/evidence/Iteration2996-PlacedPrism.txt). Game Length remains 10/100.
