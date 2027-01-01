const http = require('node:http'), fs = require('node:fs'), path = require('node:path');
const os = require('node:os'), cp = require('node:child_process');
// Usage: node tools/playtests/rainbow-pressure-lab-walk.cjs --build <WebGL directory> --output <evidence directory>
// Set CHROME_PATH to override Chrome discovery. Requires Node 22+.
const args = process.argv.slice(2);
if (args.includes('--help')) {
  console.log('Usage: node tools/playtests/rainbow-pressure-lab-walk.cjs --build <WebGL directory> --output <evidence directory>');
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

  const aimAtInlet=async()=>{
    const r=await canvas();
    let x=Math.round(r.x+r.w*.5),y=Math.round(r.y+r.h*.5);
    const move=()=>send('Input.dispatchMouseEvent',{type:'mouseMoved',x,y,button:'none'});
    await move();
    for(let i=0;i<45;i++){
      const s=await snapshot(),v=s.pressureLabViewport;
      if(v.z>0 && Math.hypot((v.x-.5)*1.6,v.y-.5)<.052)return {x,y};
      let dx=(v.x-.5)*r.w*.8,dy=(.5-v.y)*r.h*.8;
      if(v.z<=0){
        const q=s.pressureLabInlet;
        const bearing=Math.atan2(q.x-s.position.x,q.z-s.position.z)*180/Math.PI;
        dx=Math.sign(((bearing-s.cameraYaw+540)%360)-180 || 1)*60;dy=0;
      }
      const limit=n=>Math.max(-60,Math.min(60,n));
      if(x<r.x+65 || x>r.x+r.w-65 || y<r.y+65 || y>r.y+r.h-65){
        x=Math.round(r.x+r.w*.5);y=Math.round(r.y+r.h*.5);
      }else{
        x=Math.round(Math.max(r.x+2,Math.min(r.x+r.w-2,x+limit(dx))));
        y=Math.round(Math.max(r.y+2,Math.min(r.y+r.h-2,y+limit(dy))));
      }
      await move();await sleep(500);
    }
    throw Error('Pressure inlet aim failed');
  };
  const select=async route=>{
    await walk(s=>s.pressureLabValves[route],.25,45000,s=>s.pressureLabSteering[route],
      {until:s=>s.pressureLabFocus===route});
    for(let i=0;i<5;i++){
      let s=await snapshot();
      if(s.pressureLabFocus===route && s.pressureLabRoute===route)return;
      if(s.pressureLabFocus===route){await press('e');await sleep(750);}
      else await sleep(400);
    }
    const s=await snapshot();
    throw Error('Valve selection failed: '+JSON.stringify({route,focus:s.pressureLabFocus,selected:s.pressureLabRoute,position:s.position}));
  };
  const sprayUntil=async predicate=>{
    for(let attempt=0;attempt<12;attempt++){
      const {x,y}=await aimAtInlet();
      await send('Input.dispatchMouseEvent',{type:'mousePressed',x,y,button:'left',clickCount:1});
      try{
        for(let i=0;i<8;i++){
          await sleep(250);
          const s=await snapshot();
          if(predicate(s))return s;
        }
      }finally{await send('Input.dispatchMouseEvent',{type:'mouseReleased',x,y,button:'left',clickCount:1});}
    }
    throw Error('Inlet response timed out after re-aiming');
  };
  let result={complete:false};
  try{
    state=await snapshot();
    if(state.pressureLabStage!==0 || state.pressureLabValves?.length!==3)throw Error('Fresh pressure lab unavailable');
    const wrong=(state.pressureLabRequired+1)%3;
    await select(wrong);
    await aimAtInlet();
    await sleep(500);
    state=await snapshot();
    const sight={inlet:state.pressureLabSightClear,player:state.cameraView?.clearSamples,
      blocker:state.pressureLabSightBlocker||''};
    mark('approach-sightline',sight);
    await shot('PressureApproach');
    if(sight.inlet<2 || sight.player<2)throw Error('Approach sightline blocked: '+JSON.stringify(sight));
    state=await sprayUntil(s=>s.pressureLabVenting && s.pressureLabStage===0);
    mark('wrong-route-vented',{route:state.pressureLabRoute,pressure:state.pressureLabPressure});
    await shot('PressureVent');
    for(let stage=0;stage<3;stage++){
      state=await snapshot();
      const route=state.pressureLabRequired;
      if(route<0 || route>2)throw Error('Invalid required route');
      await select(route);
      state=await sprayUntil(s=>s.pressureLabStage>stage);
      mark('calibrated',{stage:state.pressureLabStage,mask:state.pressureLabMask});
    }
    state=await snapshot();
    if(!state.pressureLabComplete || state.pressureLabMask!==7)throw Error('Lab did not calibrate all routes');
    await shot('PressureComplete');
    result={complete:true,mask:state.pressureLabMask};
  }catch(e){result={complete:false,error:String(e),state:await snapshot()};errors.push(String(e));await shot('PressureFailure');}
  finally{await steer([]);}
  fs.writeFileSync(path.join(output,'rainbow-pressure-lab-walk.json'),JSON.stringify({result,trail,errors,elapsedSeconds:Math.round((Date.now()-started)/1000)},null,2));
  console.log(JSON.stringify({result:result.complete,error:result.error,errors}));
  if(!result.complete || errors.length)process.exitCode=2;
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
