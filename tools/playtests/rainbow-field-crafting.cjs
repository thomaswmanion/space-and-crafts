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
      if (p) { pending.delete(m.id); clearTimeout(p[2]); m.error ? p[1](m.error) : p[0](m.result); }
    } else if (m.method === 'Runtime.exceptionThrown') errors.push(m.params.exceptionDetails.text);
  };
  ws.onclose = () => {
    for (const [, p] of pending) { clearTimeout(p[2]); p[1](Error('DevTools connection closed')); }
    pending.clear();
  };
  const send = (method, params = {}) => new Promise((r, j) => {
    const id = ++seq;
    const timer = setTimeout(() => { pending.delete(id); j(Error('DevTools timed out: ' + method)); }, 30000);
    pending.set(id, [r, j, timer]);
    try { ws.send(JSON.stringify({ id, method, params })); }
    catch (e) { clearTimeout(timer); pending.delete(id); j(e); }
  });
  const evaljs = async expression => (await send('Runtime.evaluate', { expression, returnByValue: true })).result.value;
  const click = async (x, y) => {
    await send('Input.dispatchMouseEvent', { type: 'mousePressed', x, y, button: 'left', clickCount: 1 });
    await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x, y, button: 'left', clickCount: 1 });
  };
  const codes = { w: 87, a: 65, s: 83, d: 68, e: 69, b: 66, m: 77, Escape: 27, ' ': 32,
    PageDown: 34, ArrowUp: 38, Enter: 13 };
  const key = async (k, down) => {
    const code = k === ' ' ? 'Space' : k.length > 1 ? k : 'Key' + k.toUpperCase();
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
  await sleep(3000); await click(470, 522); await sleep(4000);
  for (let i = 0; i < 4; i++) { await click(740, 455); await sleep(1800); }
  let state;
  for (let i = 0; i < 45; i++) {
    state = await evaljs('window.spaceAndCraftsPlaytest');
    if (state?.scene === 'RainbowWorld_Arrival' && state.hasPlayer) break;
    await sleep(2000);
  }
  if (state?.scene !== 'RainbowWorld_Arrival' || !state.hasPlayer) throw Error('No Arrival telemetry: ' + JSON.stringify(state));
  const press = async k => { await key(k, true); await sleep(350); await key(k, false); };
  const snapshot = async () => evaljs('window.spaceAndCraftsPlaytest');
  const canvasClick = async (x, y) => {
    const r = await evaljs("(()=>{let r=document.querySelector('#unity-canvas').getBoundingClientRect();return {x:r.x,y:r.y,w:r.width,h:r.height}})()");
    await click(Math.round(r.x + x*r.w), Math.round(r.y + y*r.h));
  };
  await sleep(2500);
  if (process.env.ATLAS_SMOKE === '1') {
    await press('m'); await sleep(1200);
    await press('PageDown'); await sleep(800);
    await press('ArrowUp'); await sleep(800);
    await shot('HubJetAtlas');
    if (process.env.ATLAS_ZOOM_SMOKE === '1') {
      const r = await evaljs("(()=>{let r=document.querySelector('#unity-canvas').getBoundingClientRect();return {w:r.width,h:r.height}})()");
      const scale = Math.min(r.w/900, r.h/560), w=r.w/scale, h=r.h/scale;
      const mapX=(w-860)/2+20, mapY=(h-520)/2+92;
      const mapButton = async (x,y) => canvasClick(x/w,y/h);
      await mapButton(mapX+225,mapY+365); await sleep(800);
      await mapButton(mapX+225,mapY+365); await sleep(800);
      await shot('HubJetZoom');
      await mapButton(mapX+406,mapY+365); await sleep(800);
      await shot('HubJetReset');
    }
    await press('Enter'); await sleep(1200);
    await shot('HubJetWaypoint');
    fs.writeFileSync(path.join(output, 'atlas-smoke.json'), JSON.stringify({ scene: state.scene, errors }, null, 2));
    return;
  }
  const wanted = ['material_rainbow_field_resin', 'material_rainbow_field_coil'];
  const start = Date.now();
  let lastInteract = 0;
  const timeoutMs = Number(process.env.FIELD_TIMEOUT_MS || 180000);
  let progressAt = Date.now(), bestDistance = Infinity, targetId = '', directUntil = 0, fallbackUsed = false;
  let lastRecord = Date.now();
  const progress = [];
  const record = (event, node, distance) => {
    progress.push({ event, elapsedSeconds: Math.round((Date.now()-start)/1000),
      position: state.position, target: node?.id, targetPosition: node?.position, distance,
      owned: state.ownedFieldIds });
    if (progress.length > 30) progress.shift();
    fs.writeFileSync(path.join(output,'field-progress.json'), JSON.stringify(progress,null,2));
  };
  try {
    while (Date.now() - start < timeoutMs) {
      state = await snapshot();
      const owned = state.ownedFieldIds || [];
      if (wanted.every(id => owned.includes(id))) break;
      const p = state.position, dist = q => Math.hypot(q.x-p.x, q.z-p.z);
      const candidates = (state.fieldNodes || []).filter(n => wanted.includes(n.id) && !owned.includes(n.id));
      candidates.sort((a,b) => dist(a.position)-dist(b.position));
      const node = candidates[0];
      if (!node) throw Error('Required field nodes unavailable');
      const distance = dist(node.position);
      if (Date.now() - lastRecord > 15000) { record('progress', node, distance); lastRecord = Date.now(); }
      if (targetId !== node.id) {
        targetId = node.id; bestDistance = Infinity; progressAt = Date.now();
        fallbackUsed = false; directUntil = 0; record('target', node, distance);
      }
      if (distance < bestDistance - 1) { bestDistance = distance; progressAt = Date.now(); }
      if (Date.now() - progressAt > 12000) {
        if (!fallbackUsed) {
          fallbackUsed = true; directUntil = Date.now() + 15000; progressAt = Date.now();
          record('direct-fallback', node, distance);
        } else {
          record('stalled', node, distance); await shot('FieldStalled');
          throw Error('Field navigation stalled: ' + JSON.stringify(progress.at(-1)));
        }
      }
      if (dist(node.position) < 1.1 || state.focusType === 'RainbowMaterialNode') {
        await steer([]);
        if (Date.now() - lastInteract > 1800) { await press('e'); lastInteract = Date.now(); }
        await sleep(400); continue;
      }
      const q = Date.now() >= directUntil && !fallbackUsed && distance > 10 && node.steeringPosition
        ? node.steeringPosition : node.position;
      const dx=q.x-p.x, dz=q.z-p.z, yaw=state.cameraYaw*Math.PI/180;
      const f=dx*Math.sin(yaw)+dz*Math.cos(yaw), r=dx*Math.cos(yaw)-dz*Math.sin(yaw);
      const threshold=Math.hypot(f,r)*.38, keys=[];
      if(f>threshold)keys.push('w'); else if(f < -threshold)keys.push('s');
      if(r>threshold)keys.push('d'); else if(r < -threshold)keys.push('a');
      await steer(keys); await sleep(350);
    }
    await steer([]);
    state = await snapshot();
    if (!wanted.every(id => (state.ownedFieldIds || []).includes(id))) {
      record('timeout', null, null); await shot('FieldTimeout');
      throw Error('Material collection timed out: ' + JSON.stringify(progress.at(-1)));
    }
    await press('b'); await sleep(1200);
    if (!(await snapshot()).fieldTableOpen) throw Error('Field table did not open');
    await canvasClick(.13+.74*(.05+.305+.1425), 1-(.10+.80*(.57+.07))); await sleep(400);
    await canvasClick(.13+.74*(.05+.61+.1425), 1-(.10+.80*(.57+.07))); await sleep(400);
    // Resin + Coil first shows Spring Span. Compare the next result, Pressure Jet.
    await canvasClick(.13+.74*.32, 1-(.10+.80*.125)); await sleep(400);
    await canvasClick(.13+.74*.125, 1-(.10+.80*.125)); await sleep(1500);
    state = await snapshot();
    if (!state.isPlacing || state.selectedId !== 'rainbow_pressure_jet')
      throw Error('Expected pressure jet placement: ' + JSON.stringify(state));
    if (!state.previewValid) throw Error('Placement preview invalid on collected ground');
    await shot('FieldPreview');
    const before = state.placementCount;
    await press('e'); await sleep(1500); state = await snapshot();
    if (state.isPlacing || state.placementCount !== before+1) throw Error('Placement not confirmed');
    await shot('FieldPlaced');
    const placedCount = state.placementCount;
    if (process.env.MOVE_SMOKE === '1' || process.env.MANAGE_SMOKE === '1') {
      const openMove = async () => {
        await press('Escape'); await sleep(900);
        await canvasClick(.5, 1 - (.18 + .66 * .49)); await sleep(700);
        if (process.env.MANAGE_SMOKE === '1') {
          await canvasClick(.18 + .64 * .185, 1 - (.10 + .80 * .085)); await sleep(700);
          // Select the first placement, then its Move action.
          await canvasClick(.5, 1 - (.10 + .80 * .636)); await sleep(700);
          await canvasClick(.5, 1 - (.10 + .80 * .636)); await sleep(900);
        } else {
          await canvasClick(.18 + .64 * .495, 1 - (.10 + .80 * .085)); await sleep(900);
        }
        const s = await snapshot();
        if (!s.isPlacing || s.selectedId !== 'rainbow_pressure_jet')
          throw Error('Craft move did not start: ' + JSON.stringify(s));
      };
      await openMove();
      await press('Escape'); await sleep(900); state = await snapshot();
      if (state.isPlacing || state.placementCount !== placedCount) throw Error('Move cancellation changed placements');
      await openMove();
      await press('x'); await sleep(400); state = await snapshot();
      if (!state.previewValid) throw Error('Move preview invalid');
      await shot('MovePreview');
      await press('e'); await sleep(1000); state = await snapshot();
      if (state.isPlacing || state.placementCount !== placedCount) throw Error('Move confirmation changed placement count');
      await shot('Moved');
    }
    // Allow Unity's browser filesystem persistence to settle before reloading the
    // same origin in the same Chrome profile. Continue through the title UI.
    await sleep(10000);
    await send('Page.reload', {ignoreCache:false});
    let ready = false;
    for (let i=0; i<150; i++) {
      await sleep(2000);
      if (await evaljs("document.querySelector('#unity-loading-bar')?.style.display === 'none'")) {
        const s = await snapshot();
        if (s && s.scene !== 'RainbowWorld_Arrival') { ready=true; break; }
      }
    }
    if (!ready) throw Error('Reload title did not become ready');
    await sleep(3000);
    await click(470,522);
    let restored = false;
    for (let i=0; i<90; i++) {
      await sleep(2000); state=await snapshot();
      if (state?.scene === 'RainbowWorld_Arrival' && state.hasPlayer &&
          wanted.every(id => (state.ownedFieldIds||[]).includes(id)) &&
          (state.crafted||[]).includes('rainbow_pressure_jet') && state.placementCount === placedCount) {
        restored=true; break;
      }
    }
    await shot(restored ? 'FieldContinued' : 'FieldContinueFailed');
    fs.writeFileSync(path.join(output,'field-result.json'), JSON.stringify({passed:restored, owned:state?.ownedFieldIds,
      crafted:state?.crafted, placementCount:state?.placementCount, placedCount, restored,
      elapsedSeconds:Math.round((Date.now()-start)/1000),errors},null,2));
    if (!restored) throw Error('Continue did not restore field materials, invention and placement');
  } finally { try { await steer([]); } catch (e) { console.error('Input release:', String(e)); } }
}
main().catch(e => { console.error(String(e)); process.exitCode = 1; }).finally(async () => {
  if (ws) ws.close();
  if (chrome?.pid) {
    if (process.platform === 'win32') cp.spawnSync('taskkill',['/PID',String(chrome.pid),'/T','/F'],{windowsHide:true,stdio:'ignore'});
    else { try { process.kill(-chrome.pid,'SIGTERM'); } catch {} }
  }
  if (server) server.close();
  await sleep(1000);
  if (path.dirname(profile) === os.tmpdir() && path.basename(profile).startsWith('spacecrafts-smoke-'))
    fs.rmSync(profile,{recursive:true,force:true,maxRetries:5,retryDelay:500});
});
