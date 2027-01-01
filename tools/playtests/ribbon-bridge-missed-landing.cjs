const http = require('node:http'), fs = require('node:fs'), path = require('node:path');
const os = require('node:os'), cp = require('node:child_process');
// Usage: node tools/playtests/ribbon-bridge-missed-landing.cjs --build <WebGL directory> --output <evidence directory>
// Set CHROME_PATH to override Chrome discovery. Requires Node 22+.
const args = process.argv.slice(2);
if (args.includes('--help')) {
  console.log('Usage: node tools/playtests/ribbon-bridge-missed-landing.cjs --build <WebGL directory> --output <evidence directory>');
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
    '--enable-gpu', '--ignore-gpu-blocklist', '--remote-debugging-port=0',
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
  const codes = { w: 87, a: 65, s: 83, d: 68, e: 69, b: 66, m: 77, PageDown: 34, ArrowDown: 40, Enter: 13, Escape: 27, ' ': 32 };
  const key = async (k, down) => {
    const code = k === ' ' ? 'Space' : ['Escape','PageDown','ArrowDown','Enter'].includes(k) ? k : 'Key' + k.toUpperCase();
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
  const canvas=()=>evaljs("(()=>{let r=document.querySelector('#unity-canvas').getBoundingClientRect();return {x:r.x,y:r.y,w:r.width,h:r.height}})()");
  const canvasClick=async(x,y)=>{const r=await canvas();await click(Math.round(r.x+x*r.w),Math.round(r.y+y*r.h));};
  await sleep(3000); await canvasClick(.5,.885); await sleep(4000);
  for (let i = 0; i < 4; i++) { await canvasClick(.79,.77); await sleep(1800); }

  let state;
  for (let i = 0; i < 45; i++) {
    state = await evaljs('window.spaceAndCraftsPlaytest');
    if (state?.scene === 'RainbowWorld_Arrival' && state.hasPlayer) break;
    await sleep(2000);
  }
  if (state?.scene !== 'RainbowWorld_Arrival' || !state.hasPlayer) throw Error('Arrival player unavailable: '+JSON.stringify(state));

  const snapshot=()=>evaljs('window.spaceAndCraftsPlaytest');
  const press=async k=>{await key(k,true);await sleep(350);await key(k,false);};
  const trail=[], started=Date.now();
  const mark=(stage,details={})=>{
    const event={stage,seconds:Math.round((Date.now()-started)/1000),...details};
    trail.push(event);console.log(JSON.stringify(event));
  };
  const walk=async(target,radius=3,timeout=240000,steering=null,options={})=>{
    const end=Math.min(Date.now()+timeout,started+1800*1000); let last=null, check=Date.now(), detour=0, side=1, coast=false;
    try {
      while(Date.now()<end){
        const s=await snapshot(), p=s.position, goal=typeof target==='function'?target(s):target;
        if(!goal)throw Error('Missing navigation target');
        const dist=Math.hypot(goal.x-p.x,goal.z-p.z);
        if(options.until?.(s)){await steer([]);return s;}
        if(dist<radius && !options.until){
          await steer([]); await sleep(650);
          const settled=await snapshot();
          const settledGoal=typeof target==='function'?target(settled):target;
          if(Math.hypot(settledGoal.x-settled.position.x,settledGoal.z-settled.position.z)<radius)return settled;
          continue;
        }
        const q=steering ? steering(s) || goal : goal;
        const dx=q.x-p.x,dz=q.z-p.z;
        if(Date.now()-check>4000){
          if(last && Math.hypot(p.x-last.x,p.z-last.z)<1.1){detour=Date.now()+1800;side*=-1;}
          last=p;check=Date.now();trail.push({position:p,dist});
        }
        const yaw=s.cameraYaw*Math.PI/180;
        let f=dx*Math.sin(yaw)+dz*Math.cos(yaw),r=dx*Math.cos(yaw)-dz*Math.sin(yaw);
        if(Date.now()<detour){const old=f;f=-r*side;r=old*side;}
        const t=Math.hypot(f,r)*.414214,keys=[];
        if(f>t)keys.push('w');else if(f < -t)keys.push('s');
        if(r>t)keys.push('d');else if(r < -t)keys.push('a');
        await steer(keys);
        if(dist<6){await sleep(90);await steer([]);await sleep(550);}
        else await sleep(350);
      }
      const final=await snapshot();
      throw Error('Navigation timeout: '+JSON.stringify({goal:typeof target==='function'?target(final):target,
        position:final.position,recentUse:final.summitRecentUse,waitingForUse:!!options.until}));
    } finally {if(!coast)await steer([]);}
  };


  const toward=async (goal,ms)=>{
    const s=await snapshot(), p=s.position, yaw=s.cameraYaw*Math.PI/180;
    const dx=goal.x-p.x,dz=goal.z-p.z;
    const f=dx*Math.sin(yaw)+dz*Math.cos(yaw),r=dx*Math.cos(yaw)-dz*Math.sin(yaw);
    const t=Math.hypot(f,r)*.414214,keys=[];
    if(f>t)keys.push('w');else if(f< -t)keys.push('s');
    if(r>t)keys.push('d');else if(r< -t)keys.push('a');
    await steer(keys);await sleep(ms);
  };
  let result={passed:false};
  try {
    let state=await snapshot();
    const initial=state.position;
    await steer(['w']);await sleep(900);await steer([]);await sleep(650);
    state=await snapshot();
    if(Math.hypot(state.position.x-initial.x,state.position.z-initial.z)<.4)
      throw Error('Keyboard movement did not reach game');
    mark('keyboard-movement');
    if(!(state.crafted||[]).includes('craft_ribbon_bridge')){
      const spring=state.parts?.find(t=>t.id==='component_spring');
      if(!spring)throw Error('Spring pickup unavailable');
      await walk(spring.position,1.0,180000);
      for(let i=0;i<6 && !(await snapshot()).crafted?.includes('craft_ribbon_bridge');i++){
        const s=await snapshot();
        if((s.parts||[]).some(t=>t.id==='component_spring')){
          await press('e');await sleep(500);
        }
        if((s.parts||[]).some(t=>t.id==='component_spring'))break;
        // Station is on the east creek bank.
        await walk({x:4.8,z:29.6},1.2,180000);
        await press('e');await sleep(2500);
      }
    }
    let s=await snapshot();
    if(!(s.crafted||[]).includes('craft_ribbon_bridge'))throw Error('Bridge assembly did not complete');
    mark('bridge-crafted');
    if(!s.bridgeReturnActive || !s.bridgeReturnCenterline?.length)
      throw Error('Active bridge return telemetry unavailable');
    const line=s.bridgeReturnCenterline, start=s.bridgeDeckStart,end=s.bridgeDeckEnd;
    const mid={x:(start.x+end.x)/2,z:(start.z+end.z)/2};
    const shoulder=line[Math.floor(line.length/2)],bank=line[1];
    await walk(mid, .7, 90000);
    s=await snapshot();
    if(!s.grounded)throw Error('Deck approach was not grounded');
    await shot('BridgeBeforeMiss');
    let airborne=false,falling=false,landed=false,grounded=0;
    // Jump diagonally off the deck toward the shoulder. Require a falling
    // frame followed by grounding to distinguish a real landing from a walk.
    await toward(shoulder,50);
    await key(' ',true);await sleep(100);await key(' ',false);
    for(let i=0;i<45;i++){
      await toward(shoulder,100);s=await snapshot();
      if(!s.grounded){airborne=true;if(s.verticalVelocity<-.2)falling=true;}
      if(falling && s.grounded){landed=true;break;}
    }
    await steer([]);
    if(!landed)throw Error('No falling-to-ground transition observed on shoulder');
    mark('miss-landed',{position:s.position});
    await shot('BridgeMissLanded');
    const distanceTo=(p,q)=>Math.hypot(p.x-q.x,p.z-q.z);
    let nearest=0;
    for(let i=1;i<line.length;i++)if(distanceTo(s.position,line[i])<distanceTo(s.position,line[nearest]))nearest=i;
    if(distanceTo(s.position,line[nearest])>1.4)throw Error('Jump landed away from return shoulder');
    // Follow the shoulder toward the near bank instead of cutting through the arch.
    let waypoint=nearest;
    for(let i=0;i<160;i++){
      s=await snapshot();
      if(s.grounded)grounded++;
      while(waypoint>1 && distanceTo(s.position,line[waypoint])<.8)waypoint--;
      if(distanceTo(s.position,bank)<.8 && s.grounded){
        result={passed:grounded>=3,airborne,falling,landed,grounded,position:s.position};
        break;
      }
      await toward(line[waypoint],120);
    }
    await shot('BridgeBank');
    if(!result.passed)throw Error('Grounded bank recovery not reached');
  } catch(e){result={...result,error:String(e),state:await snapshot()};errors.push(String(e));}
  finally{await steer([]);}
  fs.writeFileSync(path.join(output,'ribbon-bridge-missed-landing.json'),JSON.stringify({result,trail,errors},null,2));
  console.log(JSON.stringify({passed:result.passed,error:result.error}));
  if(!result.passed)process.exitCode=2;
}
main().catch(e=>{console.error(String(e));process.exitCode=1;}).finally(async()=>{
  if(ws)ws.close();
  if(chrome?.pid){
    if(process.platform==='win32')cp.spawnSync('taskkill',['/PID',String(chrome.pid),'/T','/F'],{windowsHide:true,stdio:'ignore'});
    else{try{process.kill(-chrome.pid,'SIGTERM');}catch{}}
  }
  if(server)server.close();
  await sleep(1000);
  if(path.dirname(profile)===os.tmpdir() && path.basename(profile).startsWith('spacecrafts-smoke-'))
    fs.rmSync(profile,{recursive:true,force:true,maxRetries:5,retryDelay:500});
});
