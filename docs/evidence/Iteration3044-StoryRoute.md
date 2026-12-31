# Iteration 3044 — Rattle guidance and complete story route

Project-local date 2026-12-30. The acceptance action is to craft the pinwheel, enter the Castle, stomp the relay three times, rescue the King and unlock the hub.

## Delivered

- `RattleRelayDirectionMarker.cs` shows a screen-edge direction while the exposed relay is outside the safe viewport. It respects text scale and pause state.
- `WebGLPlaytestTelemetry.cs` adds opt-in camera position, player viewport and bounded physical sightline samples. Renderer-only obstructions can escape these samples.
- `tools/playtests/rainbow-story-route.cjs` provides a configurable, isolated keyboard route runner. It uses normal browser input and read-only telemetry, and removes its temporary browser profile and server on exit.

## Evidence and limits

The isolated Unity pass covered relay caption formatting, staged craft UI callbacks, visual bounds intersection and marker direction math. WebGL build 3044 succeeded with zero errors and warnings. The browser route gathered the three components, built Boing-O-Matic and the pinwheel, powered the Castle, crossed the gate, landed three relay hits, completed rescue and unlocked the hub in 266 seconds. No JavaScript exceptions were recorded. [Route result](Iteration3044-Route.json) · [Rescue capture](Iteration3044-Rescue.png).

This is one automated route using read-only steering data. It does not establish natural navigation, visual quality, controller feel, full Continue, reference-device performance or first-playthrough duration. The earlier foreground obstruction remains unclassified. No score increase is assigned from this single run.

Run `node tools/playtests/rainbow-story-route.cjs --help` for the route runner options.
