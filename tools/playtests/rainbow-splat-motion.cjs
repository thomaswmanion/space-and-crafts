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
      n.endsWith('.js') ? 'application/javascript' : n.endsWith('.html') ? 'text/html' :
      n.endsWith('.css') ? 'text/css' : n.endsWith('.png') ? 'image/png' : 'application/octet-stream');
    if (file.endsWith('.gz')) res.setHeader('Content-Encoding', 'gzip');
    res.setHeader('Cross-Origin-Opener-Policy', 'same-origin');
    res.setHeader('Cross-Origin-Embedder-Policy', 'require-corp');
    fs.createReadStream(file).pipe(res);
  });
  await new Promise(r => server.listen(0, '127.0.0.1', r));
  const url = 'http://127.0.0.1:' + server.address().port + '/?playtest=1';
  chrome = cp.spawn(chromePath, [
    '--headless=new', '--disable-background-networking', '--no-first-run', '--no-default-browser-check',
    ...(process.env.SAC_SOFTWARE_RENDER === '1' ? ['--use-angle=swiftshader', '--enable-unsafe-swiftshader']
      : ['--enable-gpu', '--ignore-gpu-blocklist']), '--remote-debugging-port=0',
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
  const canvasClick = async (x, y) => {
    const r = await evaljs("(()=>{let r=document.querySelector('#unity-canvas').getBoundingClientRect();return {x:r.x,y:r.y,w:r.width,h:r.height}})()");
    await click(Math.round(r.x + x*r.w), Math.round(r.y + y*r.h));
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
  await sleep(3000);
  if (process.env.SAC_UI_REVIEW === '1') await shot('HomeBoot');
  await canvasClick(.5, .885); await sleep(4000);
  if (process.env.SAC_UI_REVIEW === '1') await shot('HomeClicked');
  for (let i = 0; i < 4; i++) { await canvasClick(.79, .77); await sleep(1800); }
  let state;
  for (let i = 0; i < 45; i++) {
    state = await evaljs('window.spaceAndCraftsPlaytest');
    if (state?.scene === 'RainbowWorld_Arrival' && state.hasPlayer) break;
    await sleep(2000);
  }
  if (state?.scene !== 'RainbowWorld_Arrival' || !state.hasPlayer) throw Error('No Arrival telemetry: ' + JSON.stringify(state));
  const press = async k => { await key(k, true); await sleep(350); await key(k, false); };
  const snapshot = async () => evaljs('window.spaceAndCraftsPlaytest');
  await sleep(2500);
  const samples = [];
  const motionWindows = [];
  const sampleWindow = async (phase, duration) => {
    const end=Date.now()+duration, frames=[];
    while(Date.now()<end){
      const s=await snapshot(), v=s?.cameraView?.playerViewport, c=s?.cameraView?.cameraPosition, p=s?.position;
      if(!v || !c || !p || ![v.x,v.y,v.z,c.x,c.y,c.z,p.x,p.y,p.z].every(Number.isFinite)
          || v.z<=0 || v.x<0 || v.x>1 || v.y<0 || v.y>1) throw Error('Framing lost during '+phase);
      frames.push({time:Date.now(),position:p,viewport:v,offset:{x:c.x-p.x,y:c.y-p.y,z:c.z-p.z}});
      await sleep(280);
    }
    motionWindows.push({phase,frames});
  };
  const capture = async (name, state) => {
    const s = state || await snapshot();
    if (!s?.hasPlayer || !s.position || !['x','y','z'].every(k => Number.isFinite(s.position[k])))
      throw Error('Invalid player telemetry at ' + name);
    const view = s.cameraView?.playerViewport;
    if (!view || !['x','y','z'].every(k => Number.isFinite(view[k]))
        || view.z <= 0 || view.x < 0 || view.x > 1 || view.y < 0 || view.y > 1)
      throw Error('Player outside camera viewport at ' + name + ': ' + JSON.stringify(view));
    if (s.splatVisualName !== 'ART_MeshySplatVisual' || !(s.splatSkinnedCount > 0)
        || !s.splatSurfaces?.length || s.splatSurfaces.some(m => !m.shaderSupported))
      throw Error('Invalid Splat visual at ' + name + ': ' + JSON.stringify({
        visual:s.splatVisualName, skinned:s.splatSkinnedCount, surfaces:s.splatSurfaces}));
    const body = s.splatSurfaces.find(m => m.material === 'Mat_Splat_Body'
      || m.material === 'Mat_Splat_Body_StableShell');
    const eye = s.splatSurfaces.find(m => m.material === 'Mat_Splat_Eye');
    const tealPack = s.splatSurfaces.some(m => m.material === 'Mat_Splat_FieldPack'
      && m.color.g > m.color.r * 2 && m.color.b > m.color.r * 2);
    const boots = s.splatSurfaces.find(m => m.material === 'Mat_Splat_Boots');
    const antenna = s.splatSurfaces.some(m => m.renderer === 'SignalTip');
    if (!body || !(body.color.r > body.color.g && body.color.g > body.color.b && body.color.b > .45)
        || !eye || !(eye.color.b > eye.color.g && eye.color.g > eye.color.r) || !tealPack
        || !boots || !(boots.color.r > boots.color.b && boots.color.b > boots.color.g) || !antenna)
      throw Error('Splat identity incomplete at ' + name + ': ' + JSON.stringify({body, eye, tealPack, boots, antenna}));
    // Collider samples cannot establish renderer visibility; retain them for review.
    samples.push({name, position:s.position, grounded:s.grounded, verticalVelocity:s.verticalVelocity,
      splatVisual:s.splatVisualName, skinned:s.splatSkinnedCount,
      ...(name === 'Idle' ? {surfaces:s.splatSurfaces} : {}),
      cameraYaw:s.cameraYaw, playerViewport:view, clearSamples:s.cameraView.clearSamples,
      finalBlocker:s.cameraView.finalBlocker});
    await shot(name);
  };
  const waitFor = async (name, predicate, timeout = 20000) => {
    const end = Date.now() + timeout;
    while (Date.now() < end) {
      const s = await snapshot();
      if (s && predicate(s)) return s;
      await sleep(75);
    }
    throw Error('Timed out waiting for ' + name);
  };
  try {
    await capture('Idle');
    if(process.env.SAC_ORBIT_REVIEW==='1'){
      const rect=await evaljs("(()=>{let r=document.querySelector('#unity-canvas').getBoundingClientRect();return {x:r.x,y:r.y,w:r.width,h:r.height}})()");
      let x=Math.round(rect.x+rect.w*.25), y=Math.round(rect.y+rect.h*.5);
      const initialYaw=(await snapshot()).cameraYaw;
      for(let i=0;i<18;i++){
        x+=100;
        await send('Input.dispatchMouseEvent',{type:'mouseMoved',x,y});
        await sleep(90);
        if(i===8 || i===16 || i===17)await capture('Orbit'+i);
      }
      console.log('Orbit yaw',initialYaw,(await snapshot()).cameraYaw,'pointer lock',await evaljs('!!document.pointerLockElement'));
    }

    for (let i=1;i<=4;i++) { await sleep(300); await capture('Idle'+i); }
    if (process.env.SAC_UI_REVIEW === '1') {
      await press('Escape'); await sleep(900); await shot('PauseMenu');
      await press('Escape'); await sleep(900);
      await press('m'); await sleep(900); await shot('Atlas');
      await press('m'); await sleep(900);
    }
    const origin = (await snapshot()).position;
    await steer(['w']);
    await capture('Run', await waitFor('run', s => Math.hypot(s.position.x-origin.x,s.position.z-origin.z) > .5));
    await key(' ',true); await sleep(250); await key(' ',false);
    await capture('Jump', await waitFor('airborne', s => !s.grounded && s.verticalVelocity > 0 && s.position.y > origin.y + .2));
    await capture('Land', await waitFor('landing', s => s.grounded));
    for (let i=1;i<=3;i++) { await sleep(120); await capture('LandingRecovery'+i); }
    const turnStart = (await snapshot()).position;
    await steer(['a']);
    await capture('Turn', await waitFor('turn', s => Math.hypot(s.position.x-turnStart.x,s.position.z-turnStart.z) > .5));
    await steer([]); await sleep(600); await capture('Rest');
    await steer(['w']); await sampleWindow('run',1400);
    await steer([]); await capture('BrakeStart');
    for (let i=1;i<=4;i++) { await sleep(120); await capture('Brake'+i); }
    await sampleWindow('brake',1000);
    await steer(['a']); await capture('TurnStart');
    for (let i=1;i<=4;i++) { await sleep(120); await capture('Turn'+i); }
    await sampleWindow('turn',1000);
    await steer([]); await sampleWindow('settle',800);
    // Reverse on the same camera axis to expose the face during the turn.
    await steer(['w']); await sleep(700); await steer(['s']);
    for (let i=0;i<6;i++) { await capture('Reverse'+i); await sleep(90); }
    await steer([]); await sleep(700);
    fs.writeFileSync(path.join(output,'motion-result.json'),JSON.stringify({samples,motionWindows,errors},null,2));
  } finally { try { await key(' ',false); await steer([]); } catch(e) { console.error(String(e)); } }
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
