const http = require('node:http'), fs = require('node:fs'), path = require('node:path');
const os = require('node:os'), cp = require('node:child_process');
// Usage: node tools/playtests/rainbow-story-route.cjs --build <WebGL directory> --output <evidence directory>
// Set CHROME_PATH to override Chrome discovery. Requires Node 22+.
const args = process.argv.slice(2);
if (args.includes('--help')) {
  console.log('Usage: node tools/playtests/rainbow-story-route.cjs --build <WebGL directory> --output <evidence directory>');
  process.exit(0);
}
const options = {};
for (let i = 0; i < args.length; i += 2) {
  if (!['--build', '--output'].includes(args[i]) || !args[i + 1] || args[i + 1].startsWith('--'))
    throw Error('Expected --build <directory> and --output <directory>. Use --help for usage.');
  options[args[i]] = args[i + 1];
}
if (!options['--build'] || !options['--output'])
  throw Error('Both --build and --output are required. Use --help for usage.');
const root = path.resolve(options['--build']);
const output = path.resolve(options['--output']);
if (!fs.existsSync(path.join(root, 'index.html'))) throw Error('Build directory must contain index.html: ' + root);
const chromePath = [
  process.env.CHROME_PATH,
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe',
  '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
  '/usr/bin/google-chrome', '/usr/bin/chromium'
].find(p => p && fs.existsSync(p));
if (!chromePath) throw Error('Chrome not found. Set CHROME_PATH to its executable.');
fs.mkdirSync(output, { recursive: true });
const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'spacecrafts-smoke-'));
const sleep = ms => new Promise(r => setTimeout(r, ms));
let chrome, ws, server, seq = 0;
const pending = new Map(), errors = [];
async function main() {
  server = http.createServer((req, res) => {
    const url = new URL(req.url, 'http://localhost');
    const file = path.resolve(root, '.' + (url.pathname === '/' ? '/index.html' : url.pathname));
    if (!file.startsWith(root + path.sep) || !fs.existsSync(file) || !fs.statSync(file).isFile())
      return res.writeHead(404).end();
    const n = file.replace(/\.gz$/, '');
    res.setHeader('Content-Type', n.endsWith('.wasm') ? 'application/wasm' :
      n.endsWith('.js') ? 'application/javascript' : n.endsWith('.html') ? 'text/html' : 'application/octet-stream');
    if (file.endsWith('.gz')) res.setHeader('Content-Encoding', 'gzip');
    res.setHeader('Cross-Origin-Opener-Policy', 'same-origin');
    res.setHeader('Cross-Origin-Embedder-Policy', 'require-corp');
    fs.createReadStream(file).pipe(res);
  });
  await new Promise(r => server.listen(0, '127.0.0.1', r));
  const url = 'http://127.0.0.1:' + server.address().port + '/?playtest=1';
  chrome = cp.spawn(chromePath, [
    '--headless=new', '--disable-background-networking', '--no-first-run', '--no-default-browser-check',
    '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--remote-debugging-port=0',
    '--user-data-dir=' + profile, '--window-size=1100,720', 'about:blank'
  ], { windowsHide: true, stdio: 'ignore', detached: process.platform !== 'win32' });
  chrome.on('error', e => console.error('Chrome launch failed:', e.message));
  for (let i = 0; i < 100 && !fs.existsSync(path.join(profile, 'DevToolsActivePort')); i++) await sleep(200);
  const port = fs.readFileSync(path.join(profile, 'DevToolsActivePort'), 'utf8').split('\n')[0];
  const pages = await (await fetch('http://127.0.0.1:' + port + '/json/list')).json();
  ws = new WebSocket(pages.find(p => p.type === 'page').webSocketDebuggerUrl);
  await new Promise((r, j) => { ws.onopen = r; ws.onerror = j; });
  ws.onmessage = e => {
    const m = JSON.parse(e.data);
    if (m.id) {
      const p = pending.get(m.id);
      if (p) { pending.delete(m.id); m.error ? p[1](m.error) : p[0](m.result); }
    } else if (m.method === 'Runtime.exceptionThrown') errors.push(m.params.exceptionDetails.text);
  };
  const send = (method, params = {}) => new Promise((r, j) => {
    const id = ++seq; pending.set(id, [r, j]); ws.send(JSON.stringify({ id, method, params }));
  });
  const evaljs = async expression => (await send('Runtime.evaluate', { expression, returnByValue: true })).result.value;
  const click = async (x, y) => {
    await send('Input.dispatchMouseEvent', { type: 'mousePressed', x, y, button: 'left', clickCount: 1 });
    await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x, y, button: 'left', clickCount: 1 });
  };
  const codes = { w: 87, a: 65, s: 83, d: 68, e: 69, b: 66, x: 88, f: 70, Shift: 16, Escape: 27, ' ': 32 };
  const key = async (k, down) => {
    const code = k === ' ' ? 'Space' : k === 'Shift' ? 'ShiftLeft' : k === 'Escape' ? 'Escape' : 'Key' + k.toUpperCase();
    await send('Input.dispatchKeyEvent', { type: down ? 'keyDown' : 'keyUp', key: k, code,
      windowsVirtualKeyCode: codes[k], nativeVirtualKeyCode: codes[k] });
  };
  const held = new Set();
  const steer = async keys => {
    for (const k of [...held]) if (!keys.includes(k)) { await key(k, false); held.delete(k); }
    for (const k of keys) if (!held.has(k)) { await key(k, true); held.add(k); }
  };
  const shot = async name => {
    const data = await send('Page.captureScreenshot', { format: 'png' });
    fs.writeFileSync(path.join(output, 'rainbow-' + name + '.png'), Buffer.from(data.data, 'base64'));
  };
  await send('Runtime.enable'); await send('Page.enable'); await send('Page.navigate', { url });
  let ready = false;
  for (let i = 0; i < 150; i++) {
    await sleep(2000);
    if (await evaljs("document.querySelector('#unity-loading-bar')?.style.display === 'none'")) { ready = true; break; }
  }
  if (!ready) throw Error('Unity boot timed out');
  const canvasClick = async (x, y) => {
    const r = await evaljs("(()=>{let r=document.querySelector('#unity-canvas').getBoundingClientRect();return {x:r.x,y:r.y,w:r.width,h:r.height}})()");
    await click(Math.round(r.x+x*r.w), Math.round(r.y+y*r.h));
  };
  await sleep(3000); await canvasClick(.5, .885); await sleep(4000);
  for (let i = 0; i < 4; i++) { await canvasClick(.79, .77); await sleep(1800); }
  let state;
  for (let i = 0; i < 45; i++) {
    state = await evaljs('window.spaceAndCraftsPlaytest');
    if (state?.scene === 'RainbowWorld_Arrival' && state.hasPlayer) break;
    await sleep(2000);
  }
  if (state?.scene !== 'RainbowWorld_Arrival' || !state.hasPlayer) throw Error('No Arrival telemetry: ' + JSON.stringify(state));
  await sleep(2500);
  await shot('FieldBefore');
  await key('b', true); await sleep(500); await key('b', false);
  await sleep(1200);
  state = await evaljs('window.spaceAndCraftsPlaytest');
  const fieldTableOpened = state?.fieldTableOpen === true;
  if (fieldTableOpened) {
    await shot('FieldTable');
    await key('Escape', true); await sleep(350); await key('Escape', false);
    for (let i = 0; i < 12; i++) {
      await sleep(500);
      if (!(await evaljs('window.spaceAndCraftsPlaytest'))?.fieldTableOpen) break;
      if (i === 5) { await key('b', true); await sleep(350); await key('b', false); }
    }
  }
  state = await evaljs('window.spaceAndCraftsPlaytest');
  const fieldTableClosed = state?.fieldTableOpen === false;
  if (!fieldTableOpened || !fieldTableClosed) {
    await shot('FieldFailure');
    throw Error('Field table keyboard open/close failed: ' + JSON.stringify({ fieldTableOpened, fieldTableClosed, state }));
  }
  await shot('Start');
  const start = Date.now(), trail = [];
  let lastPos = state.position, lastMove = Date.now(), targetId = '', detourUntil = 0, detourSign = 1;
  let workshopReached = false, interacted = false, lastAction = 0, lastJump = 0;
  let lastProgress = Date.now(), progressKey = '', rescue = false, stopReason = 'timeout', poundUntil = 0;
  let relayCapture = false, relayPosition = null, rescueSequenceCaptured = false;
  let meadowAudio = null, creekAudio = null, abilityReview = null;
  if (process.env.ABILITY_REVIEW === '1') {
    const snapshot = () => evaljs('window.spaceAndCraftsPlaytest');
    const observe = async predicate => {
      let sample = await snapshot();
      const deadline = Date.now() + 6000;
      while (!predicate(sample) && Date.now() < deadline) {
        await sleep(250); sample = await snapshot();
      }
      return sample;
    };
    const press = async k => {
      await key(k, true); await sleep(700); await key(k, false); await sleep(250);
    };
    await press('Shift');
    const activated = await observe(s => s?.abilityInvisible && s.abilityCooldown > 0);
    await press('Shift');
    const repeated = await observe(s => /already active/i.test(s?.abilityFeedback || ''));
    await press('f');
    const blocked = await observe(s => /paper gate|slip is unavailable/i.test(s?.abilityFeedback || ''));
    await observe(s => s?.abilityInvisible === false);
    await press('Shift');
    const recharge = await observe(s => /recharge|ready|cooldown/i.test(s?.abilityFeedback || ''));
    abilityReview = {
      activated: activated?.abilityInvisible === true && activated.abilityCooldown > 0,
      repeated: repeated?.abilityInvisible === true && /active/i.test(repeated.abilityFeedback || ''),
      blocked: blocked?.abilityPhaseActive === false && /paper|gate|barrier/i.test(blocked.abilityFeedback || ''),
      recharge: recharge?.abilityInvisible === false && /recharge|ready|cooldown/i.test(recharge.abilityFeedback || ''),
      feedback: [repeated?.abilityFeedback, blocked?.abilityFeedback, recharge?.abilityFeedback]
    };
    abilityReview.passed = abilityReview.activated && abilityReview.repeated && abilityReview.blocked && abilityReview.recharge;
  }
  const bossMovement = [];
  let lastMovementSample = -1;
  const creekWaypoints = [{x: 10, z: 25.5}, {x: 5, z: 27}, {x: 0, z: 27.5}, {x: 0, z: 30.5}, {x: 0, z: 34}, {x: 0, z: 37.8}];
  let creekStage = 0;
  const milestoneNames = new Set();
  const milestone = (name, details = {}) => {
    if (milestoneNames.has(name)) return;
    milestoneNames.add(name);
    trail.push({ event: 'milestone', name, seconds: Math.round((Date.now() - start) / 1000), ...details });
    console.log(JSON.stringify(trail[trail.length - 1]));
  };
  try {
    while (Date.now() - start < 420000) {
      state = await evaljs('window.spaceAndCraftsPlaytest');
      if (!state?.hasPlayer || state.scene !== 'RainbowWorld_Arrival') {
        stopReason = 'scene or player unavailable'; await sleep(700); continue;
      }
      if (process.env.CREEK_AUDIO === '1' && state.hasArrivalAmbience) {
        const sample = { position: state.position, wind: state.arrivalWindGain,
          creek: state.arrivalCreekGain, blend: state.arrivalCreekBlend };
        if (!meadowAudio && state.position.z < 8 && sample.wind > .001) meadowAudio = sample;
        if (!creekAudio || sample.blend > creekAudio.blend) creekAudio = sample;
      }
      if ((state.crafted || []).includes('boing_o_matic')) milestone('boing-crafted');
      if ((state.crafted || []).includes('craft_pinwheel_boost')) milestone('pinwheel-crafted');
      if (state.castlePowered) milestone('castle-powered');
      if (state.gatePassed) milestone('castle-entered');
      if (state.weakPointExposed) milestone('relay-exposed');
      if (state.bossHits > 0) milestone('boss-hit', { hits: state.bossHits });
      if (state.bossDefeated) milestone('boss-defeated');
      if (process.env.RESCUE_CAPTURE === '1' && state.bossDefeated && !rescueSequenceCaptured) {
        rescueSequenceCaptured = true;
        await steer([]);
        // Sample the automatic release and celebration while the camera is
        // still in the sequence, before the reward-complete event.
        for (let i = 0; i < 14; i++) {
          await shot('KingSequence' + String(i + 1).padStart(2, '0'));
          await sleep(400);
        }
      }
      if (state.rescueCompleted) milestone('king-rescued');
      if (state.hubUnlocked) milestone('hub-unlocked');
      if (state.rescueCompleted && state.hubUnlocked) {
        await steer([]); rescue = true; stopReason = 'rescue complete';
        await shot('Rescue');
        if (process.env.RESCUE_CAPTURE === '1') {
          // Sample the real-time close-ups and road reveal after the reward event.
          for (let i = 0; i < 10; i++) {
            await sleep(850);
            await shot('RescueBeat' + String(i + 1).padStart(2, '0'));
          }
        }
        await sleep(3000);
        await shot('RescuedIdle'); break;
      }
      const viewport = state.cameraView?.playerViewport;
      if (!relayCapture && state.weakPointExposed && viewport?.z > 0 &&
          viewport.x > .15 && viewport.x < .85 && viewport.y > .15 && viewport.y < .85 &&
          state.cameraView.clearSamples > 0) {
        await shot('Relay'); relayCapture = true;
      }
      const p = state.position;
      if (state.gatePassed && !state.bossDefeated && Date.now() - lastMovementSample > 300) {
        lastMovementSample = Date.now();
        bossMovement.push({ seconds: Math.round((Date.now() - start) / 100) / 10,
          position: p, grounded: state.grounded, verticalVelocity: state.verticalVelocity,
          requestedMove: state.requestedMove, appliedMove: state.appliedMove,
          obstruction: state.obstruction, obstructionNormal: state.obstructionNormal,
          obstructionAge: state.obstructionAge, keys: [...held],
          bossHits: state.bossHits, weakPointExposed: state.weakPointExposed });
        if (bossMovement.length > 400) bossMovement.shift();
      }
      const dist = q => Math.hypot(q.x - p.x, q.z - p.z);
      const story = state.storyTargets || [];
      const find = id => story.find(t => t.id === id);
      const nearest = list => [...list].sort((a, b) => dist(a.position) - dist(b.position))[0];
      const crafted = state.crafted || [];
      let selected, id, target, steerPoint;
      if (!crafted.includes('boing_o_matic')) {
        selected = nearest(state.parts || []);
        id = selected?.id || 'workshop';
        target = selected?.position || (state.hasWorkshop ? state.workshop : null);
      } else if (!state.castlePowered) {
        selected = crafted.includes('craft_pinwheel_boost') ? find('arrival_signal_pinwheel') :
          nearest(story.filter(t => t.id.startsWith('pinwheel_material:'))) || find('pinwheel_station');
        id = selected?.id; target = selected?.position;
      } else if (!state.gatePassed) {
        // Return around the workshop's east side before crossing to the
        // bridge centerline. These bank waypoints keep the route on land.
        const creekPoint = creekWaypoints[creekStage];
        if (creekPoint) {
          if (dist(creekPoint) < .85) {
            milestone('creek-waypoint-' + creekStage);
            creekStage++;
          }
          target = creekWaypoints[creekStage];
          id = 'creek_waypoint_' + creekStage;
        }
        if (!target) {
          selected = find('Checkpoint_GulchFar') || find('castle_gate');
          id = selected?.id; target = selected?.position;
        }
      } else if (!state.bossDefeated) {
        if (state.weakPointExposed && find('boss_relay')) relayPosition = find('boss_relay').position;
        selected = state.weakPointExposed ? find('boss_relay') : find('boss_front') || find('castle_boss');
        id = selected?.id; target = selected?.position;
        // Return to the last observed strike location between windows. The
        // chassis center is solid, so wait on its approach side.
        if (!state.weakPointExposed && relayPosition && target) {
          const boss = find('castle_boss')?.position;
          if (boss) {
            const dx = relayPosition.x - boss.x, dz = relayPosition.z - boss.z;
            const length = Math.hypot(dx, dz) || 1;
            target = {x: relayPosition.x + dx / length * 1.5, z: relayPosition.z + dz / length * 1.5};
            id = 'boss_front';
          }
        }
      } else {
        await steer([]);
        await sleep(700); continue;
      }
      if (!target) { stopReason = 'no available story target'; await steer([]); await sleep(500); continue; }
      if (id !== targetId) {
        const bossTargets = ['boss_relay', 'boss_front', 'castle_boss'];
        // The relay opens and closes repeatedly. Preserve obstruction recovery
        // across those target changes so the approach can get around the sign.
        if (!bossTargets.includes(id) || !bossTargets.includes(targetId)) {
          lastPos = p; lastMove = Date.now(); detourUntil = 0;
        }
        targetId = id;
        if (!['boss_relay', 'boss_front', 'castle_boss'].includes(id)) {
          lastProgress = Date.now();
          trail.push({ event: 'target', id, position: p, distance: dist(target) });
          console.log(JSON.stringify(trail[trail.length - 1]));
        }
      }
      const progress = (['boss_relay', 'boss_front', 'castle_boss'].includes(id) ? 'boss' : id)
        + ':' + state.bossHits + ':' + crafted.join(',');
      if (progress !== progressKey) { progressKey = progress; lastProgress = Date.now(); }
      if (id === 'workshop' && dist(target) < .85 ||
          id === 'pinwheel_station' && (state.focusType === 'FieldCraftStation' || dist(target) < .85) ||
          id === 'arrival_signal_pinwheel' && (state.focusType === 'RainbowSignalPost' || dist(target) < .85)) {
        await steer([]);
        if (id === 'workshop') workshopReached = true;
        if (Date.now() - lastAction > 3500) {
          await key('e', true); await sleep(250); await key('e', false);
          lastAction = Date.now(); interacted = true;
        }
        await sleep(500); continue;
      }
      // Watchdog also applies while waiting at the boss approach point.
      if (Date.now() - lastProgress > 90000) {
        trail.push({ event: 'no-story-progress', id, position: p, focus: state.focusType,
          cameraView: state.cameraView, grounded: state.grounded, verticalVelocity: state.verticalVelocity,
          target, targetDistance: dist(target), weakPointExposed: state.weakPointExposed });
        stopReason = 'no story progress'; await shot('Stalled'); break;
      }
      if (id === 'boss_front' && dist(target) < (relayPosition ? 0.9 : 3.2) || id === 'castle_boss' && dist(target) < 4.5) {
        await steer([]); await sleep(150); continue;
      }
      if (Date.now() < poundUntil) { await steer([]); await sleep(250); continue; }
      if (id === 'boss_relay') {
        if (state.grounded && dist(target) < 4.5 && Date.now() - lastJump > 700) {
          await key(' ', true); await sleep(100); await key(' ', false); lastJump = Date.now();
        } else if (!state.grounded && state.verticalVelocity < -0.1 && dist(target) < 1.5 && Date.now() - lastJump > 250) {
          // The production ground pound uses a fresh jump edge while holding
          // camera-relative backward in the air.
          await steer(['s']); await sleep(100);
          await key(' ', true); await sleep(100); await key(' ', false);
          poundUntil = Date.now() + 650; continue;
        }
      }
      if (Date.now() - lastMove > 2300) {
        if (Math.hypot(p.x - lastPos.x, p.z - lastPos.z) < .45) {
          detourUntil = Date.now() + 1800; detourSign *= -1;
        }
        lastPos = p; lastMove = Date.now();
      }
      // Walk through the doorway, and use the trail's lookahead for longer
      // approaches. Interaction and relay targets use their actual position.
      if (id === 'castle_gate' && dist(target) < 5)
        steerPoint = { x: target.x, z: target.z + 3 };
      else if (id.startsWith('boss_') && find('castle_boss') && find('boss_front')) {
        // The chassis blocks a direct approach from behind. Use its forward
        // vector to go around the nearer flank before aiming at the relay.
        const b = find('castle_boss').position, front = find('boss_front').position;
        const vx = front.x - b.x, vz = front.z - b.z, len = Math.hypot(vx, vz) || 1;
        const fx = vx / len, fz = vz / len;
        const forward = (p.x-b.x)*fx + (p.z-b.z)*fz;
        const lateral = (p.x-b.x)*fz - (p.z-b.z)*fx;
        if (forward < 2 && Math.abs(lateral) < 4.5) {
          const side = lateral < 0 ? -1 : 1;
          steerPoint = { x: b.x + fz*side*5.2 + fx*2, z: b.z - fx*side*5.2 + fz*2 };
        } else if (forward < 2) steerPoint = front;
        else steerPoint = target;
      }
      else if (selected?.steeringPosition && dist(target) > 10) steerPoint = selected.steeringPosition;
      else steerPoint = target;
      let dx = steerPoint.x - p.x, dz = steerPoint.z - p.z;
      const yaw = state.cameraYaw * Math.PI / 180;
      let f = dx * Math.sin(yaw) + dz * Math.cos(yaw);
      let r = dx * Math.cos(yaw) - dz * Math.sin(yaw);
      if (Date.now() < detourUntil) {
        const normal = state.obstructionNormal;
        if (normal && Math.hypot(normal.x, normal.z) > .3) {
          const sideX = -normal.z * detourSign, sideZ = normal.x * detourSign;
          f = sideX * Math.sin(yaw) + sideZ * Math.cos(yaw);
          r = sideX * Math.cos(yaw) - sideZ * Math.sin(yaw);
        } else {
          const old = f; f = -r * detourSign; r = old * detourSign;
        }
      }
      const threshold = Math.hypot(f, r) * .38, keys = [];
      if (f > threshold) keys.push('w'); else if (f < -threshold) keys.push('s');
      if (r > threshold) keys.push('d'); else if (r < -threshold) keys.push('a');
      await steer(keys); await sleep(id.startsWith('boss_') ? 120 : 450);
    }
  } finally { await steer([]); }
  const rescueState = state;
  // Optional continuation exercises the production board after the real rescue.
  let hubTravel = null;
  if (process.env.HUB_TRAVEL === '1' && rescue) {
    const departure = state.position;
    let last = departure, lastMoved = Date.now(), detourUntil = 0, side = 1;
    const roads = [];
    try {
      const deadline = Date.now() + 150000;
      while (Date.now() < deadline) {
        state = await evaljs('window.spaceAndCraftsPlaytest');
        if (!state) { await sleep(500); continue; }
        if (state.scene !== 'RainbowWorld_Arrival') break;
        const board = state.storyTargets?.find(t => t.id === 'hub_board');
        if (!board) throw Error('Hub board telemetry missing');
        if (state.focusType === 'RainbowHubRouteBoard') {
          await steer([]);
          const visited = new Set();
          let previewChecked = false;
          for (let n = 0; n < 9; n++) {
            state = await evaljs('window.spaceAndCraftsPlaytest');
            const index = state.hubBoardSelectedWorldIndex;
            if (!Number.isInteger(index) || index < 2 || index > 10 || visited.has(index))
              throw Error('Invalid or repeated road selection: ' + index);
            visited.add(index);
            roads.push({ index, canTravel: state.hubBoardCanTravel, reason: state.hubBoardTravelReason });
            if (typeof state.hubBoardCanTravel !== 'boolean') throw Error('Road availability missing: ' + index);
            if (!state.hubBoardCanTravel && !previewChecked) {
              await key('e', true); await sleep(250); await key('e', false); await sleep(900);
              const after = await evaljs('window.spaceAndCraftsPlaytest');
              if (after?.scene !== 'RainbowWorld_Arrival') throw Error('Unavailable road changed scene');
              if (after.hubBoardPreviewOpen !== true) throw Error('Road preview did not open');
              await shot('HubRoadPreview');
              await key('e', true); await sleep(250); await key('e', false); await sleep(700);
              if ((await evaljs('window.spaceAndCraftsPlaytest'))?.hubBoardPreviewOpen !== false)
                throw Error('Road preview did not close');
              previewChecked = true;
            }
            await key('x', true); await sleep(180); await key('x', false); await sleep(550);
          }
          hubTravel = { passed: visited.size === 9, roads, previewChecked, scene: state.scene, departure };
          await shot('HubRoads'); break;
        }
        const p = state.position, q = board.steeringPosition || board.position;
        const yaw = state.cameraYaw * Math.PI / 180;
        let dx = q.x - p.x, dz = q.z - p.z;
        if (Date.now() - lastMoved > 2500) {
          if (Math.hypot(p.x-last.x,p.z-last.z) < .45) { detourUntil = Date.now()+1600; side *= -1; }
          last = p; lastMoved = Date.now();
        }
        if (Date.now() < detourUntil) { const old = dx; dx = -dz * side; dz = old * side; }
        const f = dx*Math.sin(yaw)+dz*Math.cos(yaw), r = dx*Math.cos(yaw)-dz*Math.sin(yaw);
        const threshold = Math.hypot(f,r)*.38, keys = [];
        if (f > threshold) keys.push('w'); else if (f < -threshold) keys.push('s');
        if (r > threshold) keys.push('d'); else if (r < -threshold) keys.push('a');
        await steer(keys); await sleep(400);
      }
      if (!hubTravel) hubTravel = { passed: false, error: 'Hub board approach timed out or scene changed', scene: state?.scene };
    } catch (e) { hubTravel = { passed: false, error: String(e) }; }
    finally { await steer([]); }
  }
  state = rescueState;
  const creekAudioCheck = process.env.CREEK_AUDIO === '1' ? {
    meadow: meadowAudio, creek: creekAudio,
    passed: !!meadowAudio && !!creekAudio && meadowAudio.blend < .2
      && creekAudio.blend > .65 && creekAudio.creek > meadowAudio.creek + .005
  } : null;
  const result = { abilityReview, creekAudioCheck, hubTravel, fieldTableOpened, fieldTableClosed, collected: state.collected, crafted: state.crafted, workshopReached, interacted,
    castlePowered: state.castlePowered, gatePassed: state.gatePassed, bossHits: state.bossHits,
    bossDefeated: state.bossDefeated, rescueCompleted: state.rescueCompleted, hubUnlocked: state.hubUnlocked,
    rescue, stopReason: rescue ? 'rescue complete' : stopReason,
    elapsedSeconds: Math.round((Date.now() - start) / 1000), trail, errors };
  const required = ['boing-crafted', 'pinwheel-crafted', 'castle-powered', 'castle-entered',
    'relay-exposed', 'boss-hit', 'boss-defeated', 'king-rescued', 'hub-unlocked'];
  result.milestones = [...milestoneNames];
  result.missingMilestones = required.filter(name => !milestoneNames.has(name));
  result.passed = rescue && result.missingMilestones.length === 0
    && (process.env.ABILITY_REVIEW !== '1' || abilityReview?.passed === true)
    && (process.env.CREEK_AUDIO !== '1' || creekAudioCheck?.passed === true)
    && (process.env.HUB_TRAVEL !== '1' || hubTravel?.passed === true);
  if (!result.passed) process.exitCode = 2;
  fs.writeFileSync(path.join(output, 'rainbow-route-result.json'), JSON.stringify(result, null, 2));
  fs.writeFileSync(path.join(output, 'rainbow-boss-movement.json'), JSON.stringify(bossMovement, null, 2));
  console.log(JSON.stringify(result));
}
main().catch(e => { console.error(String(e)); process.exitCode = 1; }).finally(async () => {
  if (ws) ws.close();
  if (chrome?.pid) {
    if (process.platform === 'win32') cp.spawnSync('taskkill', ['/PID', String(chrome.pid), '/T', '/F'], { windowsHide: true, stdio: 'ignore' });
    else { try { process.kill(-chrome.pid, 'SIGTERM'); } catch {} }
  }
  if (server) server.close();
  await sleep(1000);
  if (path.dirname(profile) === os.tmpdir() && path.basename(profile).startsWith('spacecrafts-smoke-'))
    fs.rmSync(profile, { recursive: true, force: true, maxRetries: 5, retryDelay: 500 });
});






