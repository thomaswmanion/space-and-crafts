# Isolated WebGL held-input harness

Use this to drive a local Unity WebGL build with bounded Chromium DevTools input instead of synthetic DOM events.

```powershell
node tools/webgl-held-input.mjs
```

The default build is `Builds/Iteration2836-HudNestedPanel-WebGL`. Override it with `--build PATH`. The harness serves only on `127.0.0.1:49435`; if that port is occupied, it exits without stopping the listener. It launches Chrome (or Edge if Chrome is unavailable) with a dedicated profile at `Temp/WebGLHeldInputHarness/ChromeProfile`, never the user's normal browser profile. The profile and its local save persist between runs so a test checkpoint can be resumed. To start with an empty profile, supply a new, unused path with `--profile PATH`; the tool never deletes a profile.

Wait for Unity to finish loading, click the game canvas once if needed, then use the terminal prompt:

```text
hold W 1000
tap Space
down W
down A
up A
up W
screenshot
status
release
quit
```

`F9` is available for the in-build Arrival wayfinder telemetry overlay when present.

`hold` is bounded to 1–5000 ms and always sends a key-up after the interval. `down` allows combined controls; `up` or `release` clears them. `quit` releases held keys, closes only the Chrome process launched by this script, and stops its loopback server. Ctrl+C runs the same cleanup. Captures are written under `Temp/WebGLHeldInputHarness/captures`. Node 22 or newer is required for its built-in WebSocket client.

The browser receives CDP `Input.dispatchKeyEvent` messages in an isolated profile. This exercises the browser's keyboard-input route rather than page-authored `KeyboardEvent` objects, but remains automated input. It can establish whether sustained keys move the game and reach checkpoints; it cannot establish human control feel or replace player-led acceptance. Do not select an occupied save slot.

Use `console` to show the latest browser errors, warnings, network failures and Unity messages. The harness retains up to 100 diagnostic entries per session.
