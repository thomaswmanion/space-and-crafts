const http = require('node:http'), fs = require('node:fs'), path = require('node:path');
const os = require('node:os'), cp = require('node:child_process');
// Usage: node tools/playtests/rainbow-courier-walk.cjs --build <WebGL directory> --output <evidence directory>
// Set CHROME_PATH to override Chrome discovery. Requires Node 22+.
const args = process.argv.slice(2);
if (args.includes('--help')) {
  console.log('Usage: node tools/playtests/rainbow-courier-walk.cjs --build <WebGL directory> --output <evidence directory>');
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
  // Follow the published west connector and the 0-to-2 regional trail.
  const hubs = [[-65,31],[-420,-180]], a=hubs[0], b=hubs[1];
  const dx=b[0]-a[0], dz=b[1]-a[1], len=Math.hypot(dx,dz);
  const control=[(a[0]+b[0])/2+dz/len*22,(a[1]+b[1])/2-dx/len*22];
  const points=[[-10,31],[-16,31],[-55,31]];
  for(let i=1;i<=21;i++){
    const t=i/24,u=1-t;
    points.push([u*u*a[0]+2*u*t*control[0]+t*t*b[0],u*u*a[1]+2*u*t*control[1]+t*t*b[1]]);
  }
  points.push([-389,-156]);
  let index=0, lastPos=state.position, checkAt=Date.now(), detourUntil=0, side=1, reached=false;
  const trail=[], started=Date.now();
  try {
    while(Date.now()-started < 360000){
      state=await evaljs('window.spaceAndCraftsPlaytest');
      if(!state?.hasPlayer) { await steer([]); await sleep(700); continue; }
      const p=state.position, dist=q=>Math.hypot(q[0]-p.x,q[1]-p.z);
      // Advance past a point after crossing its perpendicular plane. This avoids
      // circling a waypoint when frame times are long.
      while(index<points.length-1) {
        const q=points[index], next=points[index+1];
        const crossed=(p.x-q[0])*(next[0]-q[0])+(p.z-q[1])*(next[1]-q[1]) >= 0;
        if(dist(q)<12 || (crossed && dist(q)<28)) index++;
        else break;
      }
      const q=points[index], distance=dist(q);
      if(index===points.length-1 && distance<9){reached=true;await steer([]);await sleep(1200);await shot('CourierApproach');break;}
      if(Date.now()-checkAt>3500){
        if(Math.hypot(p.x-lastPos.x,p.z-lastPos.z)<1.2){detourUntil=Date.now()+1800;side*=-1;}
        lastPos=p;checkAt=Date.now();
        trail.push({index,position:p,distance});
      }
      const yaw=state.cameraYaw*Math.PI/180;
      let f=(q[0]-p.x)*Math.sin(yaw)+(q[1]-p.z)*Math.cos(yaw);
      let r=(q[0]-p.x)*Math.cos(yaw)-(q[1]-p.z)*Math.sin(yaw);
      if(Date.now()<detourUntil){const old=f;f=-r*side;r=old*side;}
      const threshold=Math.hypot(f,r)*.414214, keys=[];
      if(f>threshold)keys.push('w');else if(f < -threshold)keys.push('s');
      if(r>threshold)keys.push('d');else if(r < -threshold)keys.push('a');
      await steer(keys);await sleep(350);
    }
  } finally { await steer([]); }
  await shot('CourierFinal');
  let questResult = null;
  if (reached && process.env.COURIER_COMPLETE === '1') {
    // All actions below are ordinary browser input. Telemetry is read-only.
    const snapshot = () => evaljs('window.spaceAndCraftsPlaytest');
    const press = async k => { await key(k,true); await sleep(350); await key(k,false); };
    const canvas = () => evaljs("(()=>{let r=document.querySelector('#unity-canvas').getBoundingClientRect();return {x:r.x,y:r.y,w:r.width,h:r.height}})()");
    const canvasClick = async (x,y) => { const r=await canvas(); await click(Math.round(r.x+x*r.w),Math.round(r.y+y*r.h)); };
    const walkTo = async (target, radius, timeout=120000, steering=null) => {
      const until=Date.now()+timeout;
      while(Date.now()<until) {
        const s=await snapshot(), goal=target(s), p=s.position;
        if(!goal) throw Error('Missing navigation target');
        if(Math.hypot(goal.x-p.x,goal.z-p.z)<radius){await steer([]);return s;}
        const q=steering ? steering(s) || goal : goal;
        const dx=q.x-p.x,dz=q.z-p.z;
        const yaw=s.cameraYaw*Math.PI/180, f=dx*Math.sin(yaw)+dz*Math.cos(yaw), r=dx*Math.cos(yaw)-dz*Math.sin(yaw);
        const t=Math.hypot(f,r)*.414214, keys=[];
        if(f>t)keys.push('w');else if(f < -t)keys.push('s');
        if(r>t)keys.push('d');else if(r < -t)keys.push('a');
        await steer(keys); await sleep(350);
      }
      await steer([]); throw Error('Courier navigation timed out');
    };
    const focusCourier = async () => {
      // Short movement pulses allow the motor to brake before interacting.
      for(let i=0;i<24;i++) {
        const s=await snapshot();
        if(s.courierFocus) { await steer([]); return; }
        const q=s.courierPosition,p=s.position,yaw=s.cameraYaw*Math.PI/180;
        const dx=q.x-p.x,dz=q.z-p.z;
        const f=dx*Math.sin(yaw)+dz*Math.cos(yaw),r=dx*Math.cos(yaw)-dz*Math.sin(yaw);
        const t=Math.hypot(f,r)*.414214,keys=[];
        if(f>t)keys.push('w');else if(f < -t)keys.push('s');
        if(r>t)keys.push('d');else if(r < -t)keys.push('a');
        await steer(keys);await sleep(110);await steer([]);await sleep(550);
      }
      throw Error('Courier interaction focus unavailable');
    };
    try {
      state=await snapshot();
      if(state.courierStage == null || state.courierStage < 0) throw Error('Courier telemetry unavailable');
      await walkTo(s=>s.courierPosition, 3);
      await focusCourier();
      await press('e'); await sleep(3000);
      // Water uses the camera-center ray. Adjust the orbit with mouse deltas.
      const aimTrace=[];
      const aim = async field => {
        const initial=(await snapshot())[field];
        // Interaction framing can already put the socket under the reticle.
        if(initial?.z>0 && Math.abs(initial.x-.5)<.025 && Math.abs(initial.y-.5)<.025) { const r=await canvas(); return {x:Math.round(r.x+r.w*.5),y:Math.round(r.y+r.h*.5)}; }
        const r=await canvas();
        let x=Math.round(r.x+r.w*.5), y=Math.round(r.y+r.h*.5);
        await send('Input.dispatchMouseEvent',{type:'mouseMoved',x,y,button:'none'});
        for(let i=0;i<40;i++) {
          const s=await snapshot(), v=s[field];
          if(!v) throw Error('Missing courier projection');
          aimTrace.push({x:v.x,y:v.y,z:v.z,yaw:s.cameraYaw,
            guide:s.cameraGuideActive,pitch:s.cameraPitch,shots:s.waterShots,
            collider:s.waterSelectedCollider,target:s.waterTargetType,accepted:s.waterShotAccepted,
            origin:s.waterRayOrigin,direction:s.waterRayDirection,hit:s.waterHitPoint});
          if(v.z>0 && Math.abs(v.x-.5)<.025 && Math.abs(v.y-.5)<.025) return {x,y};
          let dx=(v.x-.5)*r.w*.8, dy=(.5-v.y)*r.h*.8;
          if(v.z<=0) {
            const q=field==='courierViewport'?s.courierPosition:s.courierDepot;
            const bearing=Math.atan2(q.x-s.position.x,q.z-s.position.z)*180/Math.PI;
            const delta=((bearing-s.cameraYaw+540)%360)-180;
            dx=Math.sign(delta || 1)*60;dy=0;
          }
          const limit=(n)=>Math.max(-60,Math.min(60,n));
          // The browser cursor has finite bounds. Re-anchor when an edge
          // prevents further orbit input, then continue feedback from center.
          if(x < r.x+65 || x > r.x+r.w-65 || y < r.y+65 || y > r.y+r.h-65) {
            x=Math.round(r.x+r.w*.5); y=Math.round(r.y+r.h*.5);
            await send('Input.dispatchMouseEvent',{type:'mouseMoved',x,y,button:'none'});
            await sleep(500); continue;
          }
          x=Math.round(Math.max(r.x+2,Math.min(r.x+r.w-2,x+limit(dx))));
          y=Math.round(Math.max(r.y+2,Math.min(r.y+r.h-2,y+limit(dy))));
          await send('Input.dispatchMouseEvent',{type:'mouseMoved',x,y,button:'none'});
          await sleep(500);
        }
        throw Error('Camera aim did not converge: '+JSON.stringify(aimTrace.slice(-6)));
      };
      for(let i=0;i<8;i++){
        state=await snapshot(); if(state.courierStage!==0)break;
        if(!state.courierFocus)throw Error('Courier inspection focus unavailable');
        // The interaction frames the socket. Avoid injecting mouse motion while
        // the camera guide is active, which cancels the guide.
        if(i>0) { await press('e'); await sleep(2500); }
        const {x,y}=await aim('courierViewport');
        await send('Input.dispatchMouseEvent',{type:'mousePressed',x,y,button:'left',clickCount:1});
        await sleep(900);
        await send('Input.dispatchMouseEvent',{type:'mouseReleased',x,y,button:'left',clickCount:1});
        await sleep(500);
        const shotState=await snapshot();
        aimTrace.push({stage:shotState.courierStage,guide:shotState.cameraGuideActive,
          pitch:shotState.cameraPitch,shots:shotState.waterShots,collider:shotState.waterSelectedCollider,
          target:shotState.waterTargetType,accepted:shotState.waterShotAccepted,
          origin:shotState.waterRayOrigin,direction:shotState.waterRayDirection,hit:shotState.waterHitPoint});
      }
      state=await snapshot(); if(state.courierStage!==1) throw Error('Water repair failed: '+JSON.stringify(aimTrace.slice(-6)));
      // Collect a supported pair if neither invention has been built.
      const ids=['rainbow_windcloth_lift','rainbow_spring_span'];
      const built=s=>ids.find(id=>(s.crafted||[]).includes(id));
      if(!built(state)) {
        const pair=['material_rainbow_field_resin','material_rainbow_field_coil'];
        for(const id of pair) {
          state=await snapshot();
          if((state.ownedFieldIds||[]).includes(id))continue;
          await walkTo(s=>(s.fieldNodes||[]).find(n=>n.id===id)?.position,1.1,180000);
          for(let j=0;j<5;j++){await press('e');await sleep(600);state=await snapshot();if((state.ownedFieldIds||[]).includes(id))break;}
          if(!(state.ownedFieldIds||[]).includes(id)) throw Error('Gather failed: '+id);
        }
        await press('b'); await sleep(1200);
        if(!(await snapshot()).fieldTableOpen)throw Error('Field table did not open');
        await canvasClick(.13+.74*(.05+.305+.1425),1-(.10+.80*(.57+.07)));await sleep(400);
        await canvasClick(.13+.74*(.05+.61+.1425),1-(.10+.80*(.57+.07)));await sleep(400);
        // Resin + Coil initially selects Spring Span, as in the field crafting runner.
        await canvasClick(.13+.74*.125,1-(.10+.80*.125));await sleep(1500);
        state=await snapshot();
        if(!built(state) && !state.isPlacing)throw Error('Spring Span assembly did not complete');
      }
      state=await snapshot();
      // Assembly starts placement at the material site. Carry the unlocked
      // invention back to the courier before committing it.
      if(state.isPlacing) { await press('Escape'); await sleep(1000); }
      await walkTo(s=>s.courierPosition,3,600000,s=>s.courierSteeringPosition);
      await focusCourier();
      await press('e'); await sleep(3000); // Frame the courier for placement.
      await press('b');await sleep(1200);
      if(!(await snapshot()).fieldTableOpen)throw Error('Field table did not open for placement');
      state=await snapshot();
      const isLift=built(state)==='rainbow_windcloth_lift';
      const sampleX=i=>.13+.74*(.05+(i%3)*.305+.1425);
      const sampleY=i=>1-(.10+.80*(.57-Math.floor(i/3)*.18+.07));
      await canvasClick(sampleX(isLift?0:1),sampleY(isLift?0:1));await sleep(400);
      await canvasClick(sampleX(isLift?3:2),sampleY(isLift?3:2));await sleep(400);
      // A reopened table resets to the first result, Spring Span.
      await canvasClick(.13+.74*.72,1-(.10+.80*.125));await sleep(1200);
      state=await snapshot();
      if(!state.isPlacing || !ids.includes(state.selectedId))throw Error('Repair placement did not start');
      // Shorten placement using normal scroll input if the initial heading
      // points away from the courier.
      const repairDistance=s=>Math.hypot(s.previewPosition.x-s.courierPosition.x,
        s.previewPosition.z-s.courierPosition.z);
      if(repairDistance(state)>4.8) {
        const r=await canvas(), x=Math.round(r.x+r.w*.5), y=Math.round(r.y+r.h*.5);
        for(let i=0;i<2;i++) {
          await send('Input.dispatchMouseEvent',{type:'mouseWheel',x,y,deltaX:0,deltaY:120});
          await sleep(600); state=await snapshot();
          if(state.previewValid && repairDistance(state)<=4.8) break;
        }
      }
      if(!state.previewValid) throw Error('Repair placement preview invalid');
      if(repairDistance(state)>4.8) throw Error('Preview is outside courier repair range: '+repairDistance(state).toFixed(2));
      await press('e');await sleep(1500);
      state=await snapshot(); if(!state.courierRepairPlaced)throw Error('Placement outside repair range');
      await walkTo(s=>s.courierPosition,3);
      await focusCourier();
      await press('e');await sleep(1000);
      state=await snapshot();if(state.courierStage!==2)throw Error('Courier fitting failed');
      // Keep the guide close enough for the courier to follow.
      const deadline=Date.now()+180000;
      while(Date.now()<deadline) {
        state=await snapshot();
        const p=state.position,c=state.courierPosition,d=state.courierDepot;
        if(state.courierBlockedSeconds>6)
          throw Error('Courier blocked: '+state.courierLastRejection+' for '+state.courierBlockedSeconds.toFixed(1)+'s');
        if(Math.hypot(c.x-d.x,c.z-d.z)<2.5)break;
        if(Math.hypot(c.x-p.x,c.z-p.z)>6){await steer([]);await sleep(800);continue;}
        const dx=d.x-p.x,dz=d.z-p.z,yaw=state.cameraYaw*Math.PI/180;
        const f=dx*Math.sin(yaw)+dz*Math.cos(yaw),r=dx*Math.cos(yaw)-dz*Math.sin(yaw),t=Math.hypot(f,r)*.414214,keys=[];
        if(f>t)keys.push('w');else if(f < -t)keys.push('s');
        if(r>t)keys.push('d');else if(r < -t)keys.push('a');
        await steer(keys);await sleep(350);
      }
      await steer([]);await walkTo(s=>s.courierDepot,1.5);await press('e');await sleep(1200);
      state=await snapshot();questResult={complete:state.courierStage===3,stage:state.courierStage};
      if(!questResult.complete)throw Error('Courier delivery not confirmed');
      await shot('CourierDelivered');
      // Reload the same origin and browser profile so Continue reads the actual
      // WebGL save. Do not create a new slot or inject game state.
      await sleep(2000);
      await send('Page.reload', {ignoreCache:false});
      let loaded=false;
      for(let i=0;i<150;i++) {
        await sleep(2000);
        try {
          loaded=await evaljs("document.querySelector('#unity-loading-bar')?.style.display === 'none' && performance.getEntriesByType('navigation')[0]?.type === 'reload'");
        } catch (_) { loaded=false; }
        if(loaded) break;
      }
      if(!loaded) throw Error('Reload title boot timed out');
      await sleep(3000);
      await click(470,522); // Selected occupied slot, Continue Adventure.
      let restored=false;
      for(let i=0;i<60;i++) {
        await sleep(2000);
        try {
          const s=await evaljs('window.spaceAndCraftsPlaytest');
          if(s?.scene==='RainbowWorld_Arrival' && s.hasPlayer) {
            state=s; restored=s.courierStage===3; break;
          }
        } catch (_) { /* scene loading */ }
      }
      questResult.reloaded=restored;
      questResult.restoredStage=state?.courierStage;
      if(!restored) throw Error('Courier delivery did not restore from Continue');
      await shot('CourierRestored');
    } catch(e) { questResult={complete:false,error:String(e),snapshot:await snapshot()};errors.push(String(e)); await shot('CourierFailure'); }
    finally { await steer([]); }
  }
  const result={reached,questResult,waypoint:index,position:state.position,elapsedSeconds:Math.round((Date.now()-started)/1000),trail,errors};
  fs.writeFileSync(path.join(output,'rainbow-courier-walk.json'),JSON.stringify(result,null,2));
  console.log(JSON.stringify({reached,waypoint:index,position:state.position,errors}));
  if (!reached || errors.length) process.exitCode = 2;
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






