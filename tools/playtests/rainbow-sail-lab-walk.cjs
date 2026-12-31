const http = require('node:http'), fs = require('node:fs'), path = require('node:path');
const os = require('node:os'), cp = require('node:child_process');
// Usage: node tools/playtests/rainbow-sail-lab-walk.cjs --build <WebGL directory> --output <evidence directory>
// Set CHROME_PATH to override Chrome discovery. Requires Node 22+.
const args = process.argv.slice(2);
if (args.includes('--help')) {
  console.log('Usage: node tools/playtests/rainbow-sail-lab-walk.cjs --build <WebGL directory> --output <evidence directory>');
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
  const codes = { w: 87, a: 65, s: 83, d: 68, e: 69, b: 66, Escape: 27, ' ': 32 };
  const key = async (k, down) => {
    const code = k === ' ' ? 'Space' : k === 'Escape' ? 'Escape' : 'Key' + k.toUpperCase();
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
  if (!state?.hasPlayer) throw Error('Arrival player unavailable');

  const snapshot=()=>evaljs('window.spaceAndCraftsPlaytest');
  const press=async k=>{await key(k,true);await sleep(350);await key(k,false);};
  const canvas=()=>evaljs("(()=>{let r=document.querySelector('#unity-canvas').getBoundingClientRect();return {x:r.x,y:r.y,w:r.width,h:r.height}})()");
  const canvasClick=async(x,y)=>{const r=await canvas();await click(Math.round(r.x+x*r.w),Math.round(r.y+y*r.h));};
  const trail=[], started=Date.now();
  const mark=(stage,details={})=>{
    const event={stage,seconds:Math.round((Date.now()-started)/1000),...details};
    trail.push(event);console.log(JSON.stringify(event));
  };
  const walk=async(target,radius=3,timeout=240000,steering=null,options={})=>{
    const end=Math.min(Date.now()+timeout,started+9*60*1000); let last=null, check=Date.now(), detour=0, side=1, coast=false;
    try {
      while(Date.now()<end){
        const s=await snapshot(), p=s.position, goal=typeof target==='function'?target(s):target;
        if(!goal)throw Error('Missing navigation target');
        const dist=Math.hypot(goal.x-p.x,goal.z-p.z);
        if(options.until?.(s)){await steer([]);return s;}
        if(dist<radius && !options.until){coast=!!options.coast;return s;}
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
        await steer(keys);await sleep(350);
      }
      const final=await snapshot();
      throw Error('Navigation timeout: '+JSON.stringify({goal:typeof target==='function'?target(final):target,
        position:final.position,recentUse:final.summitRecentUse,waitingForUse:!!options.until}));
    } finally {if(!coast)await steer([]);}
  };

  let result={complete:false};
  try{
    state=await snapshot();
    if(!state.sailLabTarget) throw Error('Sail Lab telemetry unavailable');
    const hubs=[[-65,31],[-210,160],[-620,230]];
    const waypoints=[[-16,31],[-55,31]];
    for(const [a,b,id] of [[0,1,0],[1,2,3]]){
      const u=hubs[a],v=hubs[b],dx=v[0]-u[0],dz=v[1]-u[1],len=Math.hypot(dx,dz);
      const bend=id%2===0?22:-22;
      const c=[(u[0]+v[0])/2-dz/len*bend,(u[1]+v[1])/2+dx/len*bend];
      const steps=Math.ceil(len/18);
      for(let i=1;i<=steps;i++){
        const t=i/steps,w=1-t;
        waypoints.push([w*w*u[0]+2*w*t*c[0]+t*t*v[0],w*w*u[1]+2*w*t*c[1]+t*t*v[1]]);
      }
    }
    const end=state.sailLabTarget, u=hubs[2], dx=end.x-u[0],dz=end.z-u[1],len=Math.hypot(dx,dz);
    const steps=Math.max(2,Math.ceil(len/12));
    for(let i=1;i<=steps;i++){
      const t=i/steps;
      waypoints.push([u[0]+dx*t-dz/len*8*t*(1-t),u[1]+dz*t+dx/len*8*t*(1-t)]);
    }
    let join=0,nearest=Infinity;
    for(let i=0;i<waypoints.length;i++){
      const [x,z]=waypoints[i],d=Math.hypot(x-state.position.x,z-state.position.z);
      if(d<nearest){nearest=d;join=i;}
    }
    mark('trail-rejoin',{join,nearest});
    for(let i=join;i<waypoints.length;i++){
      const [x,z]=waypoints[i];
      await walk({x,z},i===waypoints.length-1?1.1:8,360000,null,{coast:i<waypoints.length-1});
    }
    mark('lab-approach');
    const interact=async (target,condition,label)=>{
      const s=await snapshot(), control=target(s), entry=s.sailLabTarget;
      // Rejoin the ramp from the side before crossing the raised deck.
      if(Math.abs(s.position.x-entry.x)>2.6 && s.position.z>entry.z+1){
        const side=s.position.x>=entry.x?1:-1;
        await walk({x:entry.x+side*8,z:s.position.z},1.5,45000);
        await walk({x:entry.x+side*8,z:entry.z-3},1.5,60000);
      }
      const at=await snapshot();
      if(Math.abs(at.position.x-entry.x)>2.6 || at.position.z<entry.z+1){
        await walk(entry,1.1,60000);
      }
      await walk({x:entry.x,z:control.z-1.5},.9,45000);
      await walk(target,.9,45000);
      await sleep(600);
      for(let i=0;i<5;i++){
        await press('e');await sleep(700);const s=await snapshot();
        if(condition(s))return s;
      }
      throw Error(label+' interaction failed');
    };
    if(state.sailLabAngle!==90)
      state=await interact(s=>s.sailLabAngleControl,s=>s.sailLabAngle===90,'Angle 90');
    for(const wanted of [90,0,45]){
      if(state.sailLabAngle!==wanted)
        state=await interact(s=>s.sailLabAngleControl,s=>s.sailLabAngle===wanted,'Angle '+wanted);
      const initial=state.sailLabTrials;
      state=await interact(s=>s.sailLabLaunchControl,s=>s.sailLabRunning||s.sailLabTrials!==initial,'Launch');
      const deadline=Date.now()+30000;
      while(state.sailLabRunning && Date.now()<deadline){await sleep(800);state=await snapshot();}
      if(state.sailLabRunning || state.sailLabTrials===initial)throw Error('Trial did not finish: '+wanted);
      mark('trial-recorded',{angle:wanted,trials:state.sailLabTrials,distance:state.sailLabDistance});
    }
    result={complete:!!state.sailLabComplete,trials:state.sailLabTrials};
    await shot('SailLabComplete');
  }catch(e){result={complete:false,error:String(e),state:await snapshot()};errors.push(String(e));await shot('SailLabFailure');}
  finally{await steer([]);}
  fs.writeFileSync(path.join(output,'rainbow-sail-lab-walk.json'),JSON.stringify({result,trail,errors,elapsedSeconds:Math.round((Date.now()-started)/1000)},null,2));
  console.log(JSON.stringify({result:result.complete,error:result.error,errors}));
  if(!result.complete || errors.length)process.exitCode=2;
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
