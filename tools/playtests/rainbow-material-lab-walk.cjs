const http = require('node:http'), fs = require('node:fs'), path = require('node:path');
const os = require('node:os'), cp = require('node:child_process');
// Usage: node tools/playtests/rainbow-material-lab-walk.cjs --build <WebGL directory> --output <evidence directory>
// Set CHROME_PATH to override Chrome discovery. Requires Node 22+.
const args = process.argv.slice(2);
if (args.includes('--help')) {
  console.log('Usage: node tools/playtests/rainbow-material-lab-walk.cjs --build <WebGL directory> --output <evidence directory>');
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

  // Water fires through the camera center. Orbit with ordinary mouse movement
  // until the lab is under the reticle, then hold the fire button.
  const aimAtLab=async()=>{
    const r=await canvas();
    let x=Math.round(r.x+r.w*.5),y=Math.round(r.y+r.h*.5);
    const move=()=>send('Input.dispatchMouseEvent',{type:'mouseMoved',x,y,button:'none'});
    await move();
    const trace=[];
    for(let i=0;i<40;i++){
      const s=await snapshot(),v=s.materialLabViewport;
      if(!v)throw Error('Missing lab projection');
      trace.push({x:v.x,y:v.y,z:v.z,yaw:s.cameraYaw,pitch:s.cameraPitch});
      if(v.z>0 && Math.abs(v.x-.5)<.045 && Math.abs(v.y-.5)<.045)return {x,y};
      let dx=(v.x-.5)*r.w*.8,dy=(.5-v.y)*r.h*.8;
      if(v.z<=0){
        const q=s.materialLabTarget;
        const bearing=Math.atan2(q.x-s.position.x,q.z-s.position.z)*180/Math.PI;
        dx=Math.sign(((bearing-s.cameraYaw+540)%360)-180 || 1)*60;dy=0;
      }
      if(x<r.x+65 || x>r.x+r.w-65 || y<r.y+65 || y>r.y+r.h-65){
        x=Math.round(r.x+r.w*.5);y=Math.round(r.y+r.h*.5);
      }else{
        const limit=n=>Math.max(-60,Math.min(60,n));
        x=Math.round(Math.max(r.x+2,Math.min(r.x+r.w-2,x+limit(dx))));
        y=Math.round(Math.max(r.y+2,Math.min(r.y+r.h-2,y+limit(dy))));
      }
      await move();await sleep(500);
    }
    throw Error('Lab aim did not converge: '+JSON.stringify(trace.slice(-6)));
  };

  const checkLabLabel=async phase=>{
    const samples=[];
    const hudRects=[[.02,.79,.36,.98],[.78,.81,.99,.99],
      [.02,.01,.30,.22],[.67,.19,.96,.29],[.31,.08,.69,.20]];
    for(let i=0;i<4;i++){
      const s=await snapshot(),b=s.materialLabLabelBounds;
      if(s.materialLabLabelVisible && b && [b.x,b.y,b.z,b.w].every(Number.isFinite)){
        if(b.z<=0 || b.x>=1 || b.w<=0 || b.y>=1){
          if(i<3)await sleep(250);
          continue;
        }
        const tolerance=.015;
        if(b.x < -tolerance || b.y < -tolerance || b.z > 1+tolerance || b.w > 1+tolerance)
          throw Error('Lab billboard outside viewport: '+JSON.stringify(b));
        for(const [l,d,r,u] of hudRects){
          const overlapX=Math.min(b.z,r)-Math.max(b.x,l);
          const overlapY=Math.min(b.w,u)-Math.max(b.y,d);
          if(overlapX>tolerance && overlapY>tolerance)
            throw Error('Lab billboard overlaps HUD: '+JSON.stringify({bounds:b,hud:[l,d,r,u]}));
        }
        samples.push(b);
      }
      if(i<3)await sleep(250);
    }
    if(!samples.length)throw Error('No visible lab billboard near bench: '+phase);
    mark('label-bounds',{phase,samples});
  };
  let result={complete:false};
  try{
    state=await snapshot();
    if(!state.materialLabTarget) throw Error('Material lab telemetry unavailable');
    for(const id of ['material_rainbow_field_fiber','material_rainbow_field_coil','material_rainbow_field_resin','material_rainbow_field_iron']){
      state=await snapshot();
      if((state.ownedFieldIds||[]).includes(id))continue;
      const candidates=(state.fieldNodes||[]).filter(n=>n.id===id);
      candidates.sort((a,b)=>Math.hypot(a.position.x-state.position.x,a.position.z-state.position.z)
        -Math.hypot(b.position.x-state.position.x,b.position.z-state.position.z));
      const selected=candidates[0]?.position;
      if(!selected)throw Error('Missing material '+id);
      const node=s=>(s.fieldNodes||[]).find(n=>n.id===id && Math.hypot(n.position.x-selected.x,n.position.z-selected.z)<1);
      await walk(s=>node(s)?.position,1.1,480000,s=>node(s)?.steeringPosition);
      for(let i=0;i<5;i++){await press('e');await sleep(650);state=await snapshot();if((state.ownedFieldIds||[]).includes(id))break;}
      if(!(state.ownedFieldIds||[]).includes(id))throw Error('Gather failed '+id);
      mark('gathered',{id});
    }
    state=await snapshot();
    const end=state.materialLabTarget;
    // Follow the same connected regional trail network used by the counterweight route.
    const hubs=[[-65,31],[-210,160],[-420,-180],[-620,230],[-820,-160],[-1020,160]];
    const links=[[0,1],[0,2],[1,2],[1,3],[2,4],[3,4],[3,5],[4,5]];
    const points=[],edges=[],keysByPosition=new Map();
    const add=p=>{const k=p.x.toFixed(3)+','+p.z.toFixed(3);if(keysByPosition.has(k))return keysByPosition.get(k);
      const i=points.length;points.push(p);edges.push([]);keysByPosition.set(k,i);return i;};
    const d=(a,b)=>Math.hypot(a.x-b.x,a.z-b.z);
    for(let id=0;id<links.length;id++){
      const [a,b]=links[id],u=hubs[a],v=hubs[b],dx=v[0]-u[0],dz=v[1]-u[1],len=Math.hypot(dx,dz);
      const bend=id%2===0?22:-22,c=[(u[0]+v[0])/2-dz/len*bend,(u[1]+v[1])/2+dx/len*bend];
      const steps=Math.ceil(len/18);let prev=-1;
      for(let i=0;i<=steps;i++){const t=i/steps,w=1-t,n=add({x:w*w*u[0]+2*w*t*c[0]+t*t*v[0],z:w*w*u[1]+2*w*t*c[1]+t*t*v[1]});
        if(prev>=0){const cost=d(points[n],points[prev]);edges[n].push([prev,cost]);edges[prev].push([n,cost]);}prev=n;}
    }
    const nearest=p=>points.reduce((best,q)=>d(p,q)<d(p,best)?q:best,points[0]);
    if(d(state.position,end)>180){
      const from=nearest(state.position),to=nearest(end);
      await walk(from,8,120000,null,{coast:true});
      const start=points.indexOf(from),goal=points.indexOf(to),dist=points.map(()=>Infinity),prev=points.map(()=>-1),used=new Set();
      dist[start]=0;
      while(used.size<points.length){let u=-1;for(let i=0;i<points.length;i++)if(!used.has(i)&&(u<0||dist[i]<dist[u]))u=i;
        if(u<0||!Number.isFinite(dist[u])||u===goal)break;used.add(u);
        for(const [v,cost] of edges[u])if(dist[u]+cost<dist[v]){dist[v]=dist[u]+cost;prev[v]=u;}}
      if(!Number.isFinite(dist[goal]))throw Error('No connected regional trail');
      const route=[];for(let i=goal;i!==start&&i>=0;i=prev[i])route.push(points[i]);
      for(const p of route.reverse())await walk(p,8,120000,null,{coast:true});
    }
    await walk(end,2.3,120000);
    await checkLabLabel('approach');
    // Push toward the physical bench using the same movement keys as a player.
    // This checks horizontal exclusion only. It cannot judge label legibility.
    {
      const before=await snapshot(), target=before.materialLabTarget;
      const distance=s=>Math.hypot(s.position.x-target.x,s.position.z-target.z);
      const samples=[distance(before)];
      try {
        for(let i=0;i<8;i++){
          const s=await snapshot(), yaw=s.cameraYaw*Math.PI/180;
          const dx=target.x-s.position.x,dz=target.z-s.position.z;
          const f=dx*Math.sin(yaw)+dz*Math.cos(yaw),r=dx*Math.cos(yaw)-dz*Math.sin(yaw);
          const t=Math.hypot(f,r)*.414214,keys=[];
          if(f>t)keys.push('w');else if(f < -t)keys.push('s');
          if(r>t)keys.push('d');else if(r < -t)keys.push('a');
          await steer(keys);await sleep(250);samples.push(distance(await snapshot()));
        }
      } finally { await steer([]); }
      const minimum=Math.min(...samples);
      mark('bench-contact',{samples,minimum});
      await shot('MaterialLabBench');
      if(minimum<.55)throw Error('Bench center penetrated: '+minimum);
      if(Math.min(...samples.slice(1))>samples[0]-.15)throw Error('Bench approach inconclusive');
    }
    for(let n=0;n<3;n++){
      state=await snapshot();
      for(let i=0;i<4 && state.materialLabSelected!==n;i++){
        await press('e');await sleep(700);state=await snapshot();
      }
      if(state.materialLabSelected!==n)throw Error('Sample selection failed '+n);
      const baseline=state.materialLabMeasured;
      for(let attempt=0;attempt<5;attempt++){
        state=await snapshot();
        if(state.materialLabMeasured>baseline)break;
        const {x,y}=await aimAtLab();
        await send('Input.dispatchMouseEvent',{type:'mousePressed',x,y,button:'left',clickCount:1});
        await sleep(900);
        await send('Input.dispatchMouseEvent',{type:'mouseReleased',x,y,button:'left',clickCount:1});
        await sleep(2800);
      }
      state=await snapshot();
      if(state.materialLabMeasured<=baseline)throw Error('Water test failed '+n);
      mark('measured',{n,count:state.materialLabMeasured});
    }
    state=await snapshot();
    if(!state.materialLabComplete)throw Error('Lab completion failed');
    await checkLabLabel('complete');
    result={complete:true}; await shot('MaterialLabComplete');

  }catch(e){result={complete:false,error:String(e),state:await snapshot()};errors.push(String(e));await shot('MaterialLabFailure');}
  finally{await steer([]);}
  fs.writeFileSync(path.join(output,'rainbow-material-lab-walk.json'),JSON.stringify({result,trail,errors,elapsedSeconds:Math.round((Date.now()-started)/1000)},null,2));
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
