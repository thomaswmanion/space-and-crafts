#!/usr/bin/env node
// Opens a Unity WebGL build in a dedicated Chrome profile and sends bounded
// Chromium DevTools input events. No DOM event injection is used.
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import http from 'node:http';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import readline from 'node:readline';

const projectRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const defaults = {
  build: path.join(projectRoot, 'Builds', 'Iteration2836-HudNestedPanel-WebGL'),
  port: 49435,
  profile: path.join(projectRoot, 'Temp', 'WebGLHeldInputHarness', 'ChromeProfile'),
};

function parseArgs(argv) {
  const options = { ...defaults };
  for (let i = 0; i < argv.length; i += 1) {
    const arg = argv[i];
    if (arg === '--help' || arg === '-h') options.help = true;
    else if (arg === '--render-probe') options.renderProbe = true;
    else if (arg === '--inspect-arrival') {
      options.renderProbe = true;
      options.inspectArrival = true;
    }
    else if (['--build', '--port', '--profile', '--chrome'].includes(arg)) {
      if (!argv[i + 1]) throw new Error(`Missing value for ${arg}`);
      const value = argv[++i];
      if (arg === '--build') options.build = path.resolve(value);
      if (arg === '--port') options.port = Number(value);
      if (arg === '--profile') options.profile = path.resolve(value);
      if (arg === '--chrome') options.chrome = path.resolve(value);
    } else {
      throw new Error(`Unknown argument: ${arg}`);
    }
  }
  return options;
}

function usage() {
  console.log(`Usage: node tools/webgl-held-input.mjs [options]

Options:
  --build PATH    Unity WebGL build directory (default: Iteration 2836 build)
  --port NUMBER   Loopback HTTP port (default: 49435; fails if occupied)
  --profile PATH  Isolated Chrome profile (default: Temp/WebGLHeldInputHarness/ChromeProfile)
  --chrome PATH   Chrome executable (default: installed Chrome, then Edge)
  --render-probe  Enable the opt-in Unity renderer inspector
  --inspect-arrival  Load Arrival directly for rendering inspection

The dedicated browser profile preserves this harness origin's saves between
runs. It never uses the user's normal Chrome profile. Type help in the prompt
for controls; quit releases held keys and closes only the browser/server this
script started. CDP-driven gameplay is automated evidence, not human feel review.`);
}

function mimeType(filePath) {
  const withoutGzip = filePath.endsWith('.gz') ? filePath.slice(0, -3) : filePath;
  const ext = path.extname(withoutGzip).toLowerCase();
  return ({
    '.html': 'text/html; charset=utf-8', '.js': 'application/javascript; charset=utf-8',
    '.wasm': 'application/wasm', '.data': 'application/octet-stream',
    '.json': 'application/json; charset=utf-8', '.css': 'text/css; charset=utf-8',
    '.png': 'image/png', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg',
    '.ico': 'image/x-icon', '.svg': 'image/svg+xml', '.txt': 'text/plain; charset=utf-8',
  })[ext] ?? 'application/octet-stream';
}

function createStaticServer(buildRoot) {
  const root = path.resolve(buildRoot);
  const rootPrefix = root.endsWith(path.sep) ? root : `${root}${path.sep}`;
  return http.createServer((req, res) => {
    if (!['GET', 'HEAD'].includes(req.method ?? '')) {
      res.writeHead(405, { Allow: 'GET, HEAD' }).end();
      return;
    }
    let pathname;
    try { pathname = decodeURIComponent(new URL(req.url ?? '/', 'http://127.0.0.1').pathname); }
    catch { res.writeHead(400).end('Bad URL'); return; }
    if (pathname === '/') pathname = '/index.html';
    const candidate = path.resolve(root, `.${pathname}`);
    if (candidate !== root && !candidate.startsWith(rootPrefix)) {
      res.writeHead(403).end('Forbidden');
      return;
    }
    fs.stat(candidate, (statError, stat) => {
      if (statError || !stat.isFile()) { res.writeHead(404).end('Not found'); return; }
      const headers = {
        'Content-Type': mimeType(candidate),
        'Content-Length': stat.size,
        'Cache-Control': 'no-store',
        'X-Content-Type-Options': 'nosniff',
      };
      if (candidate.endsWith('.gz')) headers['Content-Encoding'] = 'gzip';
      res.writeHead(200, headers);
      if (req.method === 'HEAD') { res.end(); return; }
      fs.createReadStream(candidate).pipe(res);
    });
  });
}

function findChrome(explicitPath) {
  const candidates = explicitPath ? [explicitPath] : [
    'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
    'C:\\Program Files (x86)\\Google\\Chrome\\Application\\chrome.exe',
    'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
    'C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe',
  ];
  const found = candidates.find(candidate => fs.existsSync(candidate));
  if (!found) throw new Error('Chrome/Edge not found; pass --chrome PATH.');
  return found;
}

async function waitForDevTools(profileDir, child, timeoutMs = 20000) {
  const activePortFile = path.join(profileDir, 'DevToolsActivePort');
  const until = Date.now() + timeoutMs;
  while (Date.now() < until) {
    if (child.spawnFailure) throw child.spawnFailure;
    if (child.exitCode !== null) throw new Error(`Chrome exited early (code ${child.exitCode}).`);
    try {
      const lines = fs.readFileSync(activePortFile, 'utf8').trim().split(/\r?\n/);
      const port = Number(lines[0]);
      if (port > 0 && port < 65536) {
        const version = await fetch(`http://127.0.0.1:${port}/json/version`).then(r => r.ok ? r.json() : null);
        if (version?.webSocketDebuggerUrl) return { port, version };
      }
    } catch { /* Chrome has not written its debugging endpoint yet. */ }
    await new Promise(resolve => setTimeout(resolve, 200));
  }
  throw new Error('Chrome DevTools endpoint did not become ready within 20 seconds.');
}

class CdpConnection {
  constructor(url) {
    this.socket = new WebSocket(url);
    this.nextId = 1;
    this.pending = new Map();
    this.ready = new Promise((resolve, reject) => {
      this.socket.addEventListener('open', resolve, { once: true });
      this.socket.addEventListener('error', reject, { once: true });
    });
    this.socket.addEventListener('message', event => {
      let packet;
      try { packet = JSON.parse(event.data); } catch { return; }
      if (!packet.id) return;
      const pending = this.pending.get(packet.id);
      if (!pending) return;
      this.pending.delete(packet.id);
      if (packet.error) pending.reject(new Error(packet.error.message));
      else pending.resolve(packet.result ?? {});
    });
  }
  async send(method, params = {}) {
    await this.ready;
    const id = this.nextId++;
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        this.pending.delete(id);
        reject(new Error(`CDP command timed out: ${method}`));
      }, 10000);
      this.pending.set(id, {
        resolve: value => { clearTimeout(timer); resolve(value); },
        reject: error => { clearTimeout(timer); reject(error); },
      });
      this.socket.send(JSON.stringify({ id, method, params }));
    });
  }
  close() { this.socket.close(); }
}

const keyMap = {
  W: ['w', 'KeyW', 87], A: ['a', 'KeyA', 65], S: ['s', 'KeyS', 83], D: ['d', 'KeyD', 68],
  C: ['c', 'KeyC', 67],
  SPACE: [' ', 'Space', 32], E: ['e', 'KeyE', 69], F: ['f', 'KeyF', 70],
  Q: ['q', 'KeyQ', 81], R: ['r', 'KeyR', 82], SHIFT: ['Shift', 'ShiftLeft', 16],
  F9: ['F9', 'F9', 120],
  UP: ['ArrowUp', 'ArrowUp', 38], DOWN: ['ArrowDown', 'ArrowDown', 40],
  LEFT: ['ArrowLeft', 'ArrowLeft', 37], RIGHT: ['ArrowRight', 'ArrowRight', 39],
  ENTER: ['Enter', 'Enter', 13], RETURN: ['Enter', 'Enter', 13],
};

async function main() {
  if (typeof WebSocket !== 'function') throw new Error('Node.js 22+ with the built-in WebSocket client is required.');
  const options = parseArgs(process.argv.slice(2));
  if (options.help) { usage(); return; }
  if (!Number.isInteger(options.port) || options.port < 1024 || options.port > 65535)
    throw new Error('--port must be an integer between 1024 and 65535.');
  const buildRoot = path.resolve(options.build);
  if (!fs.existsSync(path.join(buildRoot, 'index.html')))
    throw new Error(`No index.html in build directory: ${buildRoot}`);

  const chromePath = findChrome(options.chrome);
  fs.mkdirSync(options.profile, { recursive: true });
  const lockPath = path.join(options.profile, '.webgl-held-input.lock');
  let lockFd;
  try { lockFd = fs.openSync(lockPath, 'wx'); }
  catch { throw new Error(`Harness profile is already locked: ${options.profile}. Close its existing harness first.`); }
  fs.writeFileSync(lockFd, String(process.pid));

  const server = createStaticServer(buildRoot);
  let child;
  let targetCdp;
  const held = new Map();
  let mouseHeld = false;
  let mousePosition = null;
  let stopPromise;
  const stop = () => stopPromise ??= (async () => {
    try {
      if (targetCdp) {
        for (const [code, key] of held) {
          try { await targetCdp.send('Input.dispatchKeyEvent', { type: 'keyUp', key: key[0], code, windowsVirtualKeyCode: key[2], nativeVirtualKeyCode: key[2] }); }
          catch { /* Chrome is already gone. */ }
        }
        if (mouseHeld && mousePosition) {
          try {
            await targetCdp.send('Input.dispatchMouseEvent', {
              type: 'mouseReleased', x: mousePosition.x, y: mousePosition.y,
              button: 'left', buttons: 0, clickCount: 1,
            });
          } catch { /* Chrome is already gone. */ }
          mouseHeld = false;
        }
      }
      targetCdp?.close();
    } finally {
      if (child && child.exitCode === null && child.pid) {
        child.kill();
        await new Promise(resolve => {
          const timer = setTimeout(resolve, 2000);
          child.once('exit', () => { clearTimeout(timer); resolve(); });
        });
      }
      if (server.listening) await new Promise(resolve => server.close(() => resolve()));
      try { fs.closeSync(lockFd); } catch { }
      try { fs.unlinkSync(lockPath); } catch { }
    }
  })();
  process.once('SIGINT', () => { void stop().finally(() => process.exit(130)); });
  process.once('SIGTERM', () => { void stop().finally(() => process.exit(143)); });

  try {
    await new Promise((resolve, reject) => {
      server.once('error', reject);
      server.listen(options.port, '127.0.0.1', resolve);
    });
    const url = `http://127.0.0.1:${options.port}/` +
      (options.renderProbe ? '?renderprobe=1' : '') +
      (options.inspectArrival ? '&inspectscene=arrival' : '');
    child = spawn(chromePath, [
      `--user-data-dir=${options.profile}`,
      '--remote-debugging-port=0',
      '--no-first-run', '--no-default-browser-check', '--disable-sync',
      '--disable-background-networking', '--new-window', '--window-size=1365,768', url,
    ], { stdio: 'ignore', windowsHide: false });
    child.once('error', error => { child.spawnFailure = error; });
    const debug = await waitForDevTools(options.profile, child);
    const targets = await fetch(`http://127.0.0.1:${debug.port}/json/list`).then(r => r.json());
    const target = targets.find(item => item.type === 'page' && item.url.startsWith(url));
    if (!target) throw new Error('Could not find the harness page in its isolated Chrome profile.');
    targetCdp = new CdpConnection(target.webSocketDebuggerUrl);
    const renderReports = [];
    const browserDiagnostics = [];
    targetCdp.socket.addEventListener('message', event => {
      try {
        const packet = JSON.parse(event.data);
        if (packet.method === 'Runtime.consoleAPICalled') {
          const message = packet.params.args.map(arg => arg.value ?? arg.description ?? '').join(' ');
          if (message.includes('[WebGLRenderInspector]')) renderReports.push(message);
          if (packet.params.type === 'error' || packet.params.type === 'warning' || message.includes('Unity')) {
            browserDiagnostics.push(`${packet.params.type}: ${message.slice(0, 1200)}`);
          }
        } else if (packet.method === 'Runtime.exceptionThrown') {
          browserDiagnostics.push(`exception: ${packet.params.exceptionDetails.exception?.description ?? packet.params.exceptionDetails.text}`);
        } else if (packet.method === 'Log.entryAdded' && packet.params.entry.level === 'error') {
          browserDiagnostics.push(`browser: ${packet.params.entry.text}`);
        } else if (packet.method === 'Network.loadingFailed') {
          browserDiagnostics.push(`network: ${packet.params.errorText}`);
        }
        if (browserDiagnostics.length > 100) browserDiagnostics.shift();
      } catch { }
    });
    await targetCdp.send('Page.enable');
    await targetCdp.send('Runtime.enable');
    await targetCdp.send('Log.enable');
    await targetCdp.send('Network.enable');
    await targetCdp.send('Page.bringToFront');
    console.log(`Serving ${buildRoot}`);
    console.log(`Isolated origin: ${url}`);
    console.log(`Chrome profile: ${options.profile}`);
    console.log('This driver sends browser-level CDP input to a dedicated profile. It does not use DOM KeyboardEvents.');
    console.log('Wait for Unity to load and click the game canvas once if it has not received focus. Type "help" for commands.');
    console.log('');

    const rl = readline.createInterface({ input: process.stdin, output: process.stdout, prompt: 'webgl> ' });
    let commandQueue = Promise.resolve();
    const sendKey = async (name, down) => {
      const keyName = name.toUpperCase();
      const key = keyMap[keyName];
      if (!key) throw new Error(`Unsupported key ${name}. Supported: ${Object.keys(keyMap).join(', ')}`);
      if (down && !held.has(key[1])) {
        await targetCdp.send('Input.dispatchKeyEvent', { type: 'keyDown', key: key[0], code: key[1], windowsVirtualKeyCode: key[2], nativeVirtualKeyCode: key[2] });
        held.set(key[1], key);
      } else if (!down && held.has(key[1])) {
        await targetCdp.send('Input.dispatchKeyEvent', { type: 'keyUp', key: key[0], code: key[1], windowsVirtualKeyCode: key[2], nativeVirtualKeyCode: key[2] });
        held.delete(key[1]);
      }
    };
    const canvasCenter = async () => {
      const value = await targetCdp.send('Runtime.evaluate', {
        expression: `(() => { const canvas = [...document.querySelectorAll('canvas')].sort((a,b) => b.width*b.height-a.width*a.height)[0]; if (!canvas) return null; const r = canvas.getBoundingClientRect(); return { x: r.left + r.width / 2, y: r.top + r.height / 2 }; })()`,
        returnByValue: true,
      });
      const point = value.result?.value;
      if (!point || !Number.isFinite(point.x) || !Number.isFinite(point.y))
        throw new Error('Could not find the Unity game canvas for a centered click.');
      return point;
    };
    const sendMouseMove = async point => {
      if (!Number.isFinite(point.x) || !Number.isFinite(point.y))
        throw new Error('Mouse coordinates must be finite numbers.');
      mousePosition = { x: Math.round(point.x), y: Math.round(point.y) };
      const { x, y } = mousePosition;
      await targetCdp.send('Input.dispatchMouseEvent', {
        type: 'mouseMoved', x, y, button: 'none', buttons: mouseHeld ? 1 : 0,
      });
    };
    const sendMouseDown = async point => {
      await sendMouseMove(point);
      if (mouseHeld) return;
      const { x, y } = mousePosition;
      await targetCdp.send('Input.dispatchMouseEvent', {
        type: 'mousePressed', x, y, button: 'left', buttons: 1, clickCount: 1,
      });
      mouseHeld = true;
    };
    const sendMouseUp = async () => {
      if (!mouseHeld || !mousePosition) return;
      const { x, y } = mousePosition;
      await targetCdp.send('Input.dispatchMouseEvent', {
        type: 'mouseReleased', x, y, button: 'left', buttons: 0, clickCount: 1,
      });
      mouseHeld = false;
    };
    const sendClick = async (point, duration) => {
      await sendMouseDown(point);
      try {
        await new Promise(resolve => setTimeout(resolve, duration));
      } finally {
        await sendMouseUp();
      }
    };
    const capture = async () => {
      const result = await targetCdp.send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true });
      const directory = path.join(projectRoot, 'Temp', 'WebGLHeldInputHarness', 'captures');
      fs.mkdirSync(directory, { recursive: true });
      const file = path.join(directory, `capture-${new Date().toISOString().replaceAll(':', '-')}.png`);
      fs.writeFileSync(file, Buffer.from(result.data, 'base64'));
      console.log(`Saved ${file}`);
    };
    const commandHelp = () => console.log(`Commands:
  hold KEY [ms]      Hold W/A/S/D/C/Space/E/F/Q/R/Shift/F9/arrows/Enter (default 1000 ms; max 5000)
  down KEY           Press and keep a key held until release
  up KEY             Release one held key
  release            Release every held key
  tap KEY [ms]       Tap a key (default 80 ms)
  click [ms]          Left-click the center of the Unity canvas (default 80 ms)
  click-at X Y [ms]  Left-click viewport CSS-pixel coordinates
  mouse-down [X Y]   Hold left mouse at canvas center or viewport coordinates
  mouse-up           Release left mouse button
  move-to X Y        Move the pointer without changing held buttons
  focus              Focus #unity-canvas without clicking or moving the mouse
  screenshot         Save current browser view under Temp/WebGLHeldInputHarness/captures
  inspect X Y        Inspect viewport fractions from bottom left with --render-probe
  status             Report page title, canvas size, and visible body text
  help               Show this help
  quit               Release keys and close this task-owned Chrome/server`);
    commandHelp();
    rl.prompt();
    rl.on('line', line => {
      commandQueue = commandQueue.then(async () => {
        const [commandRaw, ...args] = line.trim().split(/\s+/);
        const [key, durationRaw] = args;
        const command = (commandRaw ?? '').toLowerCase();
        try {
        if (!command) { rl.prompt(); return; }
        if (command === 'help') commandHelp();
        else if (command === 'quit' || command === 'exit') { rl.close(); return; }
        else if (command === 'release') {
          try {
            for (const [code, heldKey] of [...held]) {
              await targetCdp.send('Input.dispatchKeyEvent', { type: 'keyUp', key: heldKey[0], code, windowsVirtualKeyCode: heldKey[2], nativeVirtualKeyCode: heldKey[2] });
              held.delete(code);
            }
          } finally { await sendMouseUp(); }
          console.log('Released all held input.');
        } else if (command === 'down' || command === 'up') {
          if (!key) throw new Error('Specify a key.');
          await sendKey(key, command === 'down');
          console.log(`${command}: ${key.toUpperCase()}`);
        } else if (command === 'tap' || command === 'hold') {
          if (!key) throw new Error('Specify a key.');
          const duration = Number(durationRaw ?? (command === 'hold' ? 1000 : 80));
          if (!Number.isInteger(duration) || duration < 1 || duration > 5000)
            throw new Error('Duration must be an integer from 1 to 5000 ms.');
          await sendKey(key, true);
          await new Promise(resolve => setTimeout(resolve, duration));
          await sendKey(key, false);
          console.log(`${command}: ${key.toUpperCase()} for ${duration} ms`);
        } else if (command === 'click' || command === 'click-at') {
          let point;
          let duration = 80;
          if (command === 'click') {
            if (args.length > 1) throw new Error('Usage: click [ms]');
            if (args.length === 1) duration = Number(args[0]);
            point = await canvasCenter();
          } else {
            if (args.length < 2 || args.length > 3) throw new Error('Usage: click-at X Y [ms]');
            point = { x: Number(args[0]), y: Number(args[1]) };
            if (args.length === 3) duration = Number(args[2]);
          }
          if (!Number.isInteger(duration) || duration < 1 || duration > 5000)
            throw new Error('Click duration must be an integer from 1 to 5000 ms.');
          await sendClick(point, duration);
          console.log(`${command}: left button at (${Math.round(point.x)}, ${Math.round(point.y)}) for ${duration} ms`);
        } else if (command === 'mouse-down') {
          if (args.length !== 0 && args.length !== 2) throw new Error('Usage: mouse-down [X Y]');
          const point = args.length === 2
            ? { x: Number(args[0]), y: Number(args[1]) }
            : await canvasCenter();
          await sendMouseDown(point);
          console.log(`mouse-down: left button at (${mousePosition.x}, ${mousePosition.y})`);
        } else if (command === 'mouse-up') {
          if (args.length !== 0) throw new Error('Usage: mouse-up');
          await sendMouseUp();
          console.log('mouse-up: left button released');
        } else if (command === 'move-to') {
          if (args.length !== 2) throw new Error('Usage: move-to X Y');
          await sendMouseMove({ x: Number(args[0]), y: Number(args[1]) });
          console.log(`move-to: pointer at (${mousePosition.x}, ${mousePosition.y})${mouseHeld ? ' with left button held' : ''}`);
        } else if (command === 'focus') {
          if (args.length !== 0) throw new Error('Usage: focus');
          await targetCdp.send('Page.bringToFront');
          const value = await targetCdp.send('Runtime.evaluate', {
            expression: `(() => { const canvas = document.querySelector('#unity-canvas'); if (!canvas) return { focused: false, reason: 'Unity canvas #unity-canvas was not found.' }; canvas.focus({ preventScroll: true }); return { focused: document.activeElement === canvas, canvasId: canvas.id, activeElement: document.activeElement?.tagName ?? null }; })()`,
            returnByValue: true,
          });
          const result = value.result?.value ?? value;
          console.log(`focus: ${result.focused ? 'Unity canvas focused' : 'Unity canvas focus failed'}${result.reason ? ` (${result.reason})` : ''}`);
        } else if (command === 'inspect') {
          const x = Number(args[0]), y = Number(args[1]);
          if (!options.renderProbe || args.length !== 2 || !Number.isFinite(x) || !Number.isFinite(y)
            || x < 0 || x > 1 || y < 0 || y > 1)
            throw new Error('Usage: --render-probe, then inspect X Y (0..1, bottom left).');
          renderReports.length = 0;
          const result = await targetCdp.send('Runtime.evaluate', {
            expression: `(() => { if (!window.__spaceCraftsRenderProbe) return false; window.__spaceCraftsRenderProbe.SendMessage('WebGL Render Inspector', 'InspectNormalized', '${x},${y}'); return true; })()`,
            returnByValue: true
          });
          if (!result.result?.value) throw new Error('Render probe is not ready.');
          await new Promise(resolve => setTimeout(resolve, 500));
          console.log(renderReports.join('\n') || 'No inspector report received.');
        } else if (command === 'screenshot') await capture();
        else if (command === 'console') {
          console.log(browserDiagnostics.join('\n') || 'No browser diagnostics captured.');
        } else if (command === 'status') {
          const value = await targetCdp.send('Runtime.evaluate', { expression: `(() => ({ title: document.title, canvases: [...document.querySelectorAll('canvas')].map(c => ({ width: c.width, height: c.height, rect: (() => { const r = c.getBoundingClientRect(); return {x:Math.round(r.x),y:Math.round(r.y),width:Math.round(r.width),height:Math.round(r.height)}; })() })), text: document.body.innerText.slice(0, 1200) }))()`, returnByValue: true });
          console.log(JSON.stringify(value.result?.value ?? value, null, 2));
        } else throw new Error('Unknown command. Type help.');
        } catch (error) {
          console.error(error.message);
        }
        rl.prompt();
      }).catch(error => { console.error(error.message); rl.prompt(); });
    });
    rl.on('close', () => { void stop(); });
    await new Promise(resolve => rl.on('close', resolve));
  } finally {
    await stop();
  }
}

main().catch(error => { console.error(`webgl-held-input: ${error.message}`); process.exitCode = 1; });
