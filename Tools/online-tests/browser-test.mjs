// Runs the online test build (Builds/OnlineTestWeb) in a real Chrome or Edge with an empty temporary profile: accounts and
// saves first, then the whole play-through. The game runs as on itch.io: in a frame, from another address, in a subfolder,
// and compressed files are announced from their content.
// It fails on a failed check and also on graphics errors, because a world that is not drawn does not fail any account check.
// Start the emulators and fault-proxy.mjs first. Usage: node Tools/online-tests/browser-test.mjs [accounts|play] [folder]
// "accounts" and "play" run one part only and can run at the same time.
import http from 'node:http'; import fs from 'node:fs'; import os from 'node:os'; import path from 'node:path';
import { spawn } from 'node:child_process';

const root = path.resolve(process.argv[3] || 'Builds/OnlineTestWeb');
const part = process.argv[2] || '', port = part === 'play' ? 8091 : 8090, debugPort = port + 1000;
const browser = ['C:/Program Files/Google/Chrome/Application/chrome.exe', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].find(f => fs.existsSync(f));
const types = { '.html': 'text/html', '.js': 'text/javascript', '.wasm': 'application/wasm', '.css': 'text/css', '.json': 'application/json', '.png': 'image/png' };
const shots = path.resolve('Logs/BrowserTest' + (part && '-' + part)), limit = 25 * 60000;

fs.rmSync(shots, { recursive: true, force: true }); fs.mkdirSync(shots, { recursive: true });

// The page stands for itch.io, the frame for its file server.
const server = http.createServer((q, s) => {
  const url = decodeURIComponent(q.url.split('?')[0]);
  if (url === '/') { s.writeHead(200, { 'Content-Type': 'text/html' }); return s.end('<body style="margin:0;background:#333"><iframe src="http://localhost:' + port + '/html/123/index.html' + (part && '?only=' + part) + '" allow="autoplay; fullscreen *; gamepad" allowfullscreen style="border:0;width:1280px;height:720px;display:block"></iframe>'); }
  const f = path.join(root, url.replace(/^\/html\/123/, ''));
  if (!url.startsWith('/html/123/') || !f.startsWith(root + path.sep) || !fs.existsSync(f) || fs.statSync(f).isDirectory()) { if (!url.endsWith('favicon.ico')) console.log('NOT FOUND', url); s.writeHead(404); return s.end(); }
  const start = Buffer.alloc(2), h = fs.openSync(f, 'r'); fs.readSync(h, start, 0, 2, 0); fs.closeSync(h);
  const head = { 'Content-Type': types[path.extname(f)] || 'application/octet-stream', 'Content-Length': fs.statSync(f).size };
  if (start[0] === 0x1f && start[1] === 0x8b) head['Content-Encoding'] = 'gzip';
  s.writeHead(200, head); fs.createReadStream(f).pipe(s);
}).listen(port);

const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'lk-browser-'));
const child = spawn(browser, ['--headless=new', '--use-angle=d3d11', '--ignore-gpu-blocklist', '--remote-debugging-port=' + debugPort, '--user-data-dir=' + profile, '--no-first-run', '--mute-audio', '--window-size=1280,760', 'about:blank']);
const sleep = ms => new Promise(r => setTimeout(r, ms));
let page;
for (let i = 0; i < 60 && !page; i++) { await sleep(500); try { page = (await (await fetch('http://127.0.0.1:' + debugPort + '/json')).json()).find(t => t.type === 'page'); } catch { } }
if (!page) { child.kill(); throw new Error('the browser did not start'); }

const ws = new WebSocket(page.webSocketDebuggerUrl); await new Promise(r => ws.onopen = r);
let id = 0, done, graphicsErrors = 0, popups = 0; const waiting = new Map(), finished = new Promise(r => done = r);
const send = (method, params = {}, sessionId) => new Promise(r => { waiting.set(++id, r); ws.send(JSON.stringify({ id, method, params, sessionId })); });
let frame;
async function takeMouse() {
  for (const type of ['mousePressed', 'mouseReleased']) await send('Input.dispatchMouseEvent', { type, x: 640, y: 360, button: 'left', clickCount: 1 });
  await sleep(2500);
  const held = await send('Runtime.evaluate', { expression: 'const h = !!document.pointerLockElement; document.exitPointerLock(); h', returnByValue: true }, frame);
  console.log('the browser gave the mouse to the game:', held?.result?.value);
}
ws.onmessage = e => {
  const m = JSON.parse(e.data);
  if (m.id) { waiting.get(m.id)?.(m.result); waiting.delete(m.id); return; }
  if (m.method === 'Target.attachedToTarget') {
    const s = m.params.sessionId; if (m.params.targetInfo.type === 'iframe') frame = s;
    send('Runtime.enable', {}, s); send('Log.enable', {}, s); send('Page.enable', {}, s); send('Runtime.runIfWaitingForDebugger', {}, s); return;
  }
  if (m.method === 'Page.javascriptDialogOpening') { popups++; console.log('POP-UP WINDOW (it stops the game):', m.params.message.slice(0, 300)); send('Page.handleJavaScriptDialog', { accept: true }, m.sessionId); return; }
  if (m.method === 'Runtime.exceptionThrown') console.log('PAGE EXCEPTION', m.params.exceptionDetails.exception?.description || m.params.exceptionDetails.text);
  if (m.method === 'Log.entryAdded' && /GL_INVALID|GL ERROR/.test(m.params.entry.text) && graphicsErrors++ < 5) console.log('GRAPHICS ERROR', m.params.entry.text);
  if (m.method !== 'Runtime.consoleAPICalled') return;
  const text = m.params.args.map(a => a.value ?? a.description ?? '').join(' ');
  const shot = text.match(/LKTEST SHOT (\w+)/); if (shot) { picture(shot[1]); return; }
  if (/LKTEST TAKE MOUSE/.test(text)) { takeMouse(); return; }
  if (/LKTEST/.test(text)) console.log(text.split('\n')[0]); else if (m.params.type === 'error') console.log('CONSOLE ERROR', text.slice(0, 600));
  const end = text.match(/LKTEST ALL TESTS FINISHED: (\d+) failed/); if (end) done(+end[1]);
};
await send('Runtime.enable'); await send('Log.enable'); await send('Page.enable');
await send('Target.setAutoAttach', { autoAttach: true, waitForDebuggerOnStart: true, flatten: true });
await send('Page.bringToFront'); await send('Emulation.setFocusEmulationEnabled', { enabled: true }); // As a player's focused window; without it Chrome refuses the mouse.
const started = Date.now(); await send('Page.navigate', { url: 'http://127.0.0.1:' + port + '/' });
const picture = async name => {
  const p = await Promise.race([send('Page.captureScreenshot'), sleep(6000)]);
  if (p?.data) fs.writeFileSync(path.join(shots, (name || 'end') + '.png'), Buffer.from(p.data, 'base64'));
};
const failed = await Promise.race([finished, sleep(limit).then(() => -1)]);
await picture();
console.log(failed < 0 ? 'TIMED OUT' : 'finished', 'after', Math.round((Date.now() - started) / 1000), 's;', graphicsErrors, 'graphics errors,', popups, 'pop-up windows; pictures in', shots);
await Promise.race([send('Browser.close'), sleep(5000)]); child.kill(); server.close(); await sleep(1500);
try { fs.rmSync(profile, { recursive: true, force: true }); } catch { }
process.exit(failed === 0 && graphicsErrors === 0 && popups === 0 ? 0 : 1);
