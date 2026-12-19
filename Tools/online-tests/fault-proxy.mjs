// Sits between the game and the Firestore emulator so tests can simulate a bad connection.
// GET /__mode/ok | offline | busy | lost   (lost: the server saves, but its answer never arrives)
import http from 'node:http';
let mode = 'ok';
http.createServer((q, s) => {
  if (q.url.startsWith('/__mode/')) { mode = q.url.slice(8); s.setHeader('Access-Control-Allow-Origin', '*'); return s.end(mode); }
  if (mode === 'offline') return q.socket.destroy();
  if (mode === 'busy') { s.writeHead(q.method === 'OPTIONS' ? 204 : 503, { 'Content-Type': 'application/json', 'Access-Control-Allow-Origin': '*', 'Access-Control-Allow-Headers': 'authorization,content-type' }); return s.end('{"error":{"code":503,"status":"UNAVAILABLE","message":"test"}}'); }
  const lost = mode === 'lost';
  q.pipe(http.request({ host: '127.0.0.1', port: 8080, path: q.url, method: q.method, headers: { ...q.headers, host: '127.0.0.1:8080' } }, r => {
    if (lost) { r.resume(); r.on('end', () => q.socket.destroy()); return; }
    s.writeHead(r.statusCode, r.headers); r.pipe(s);
  }).on('error', () => q.socket.destroy()));
}).listen(8081, '127.0.0.1', () => console.log('fault proxy on 8081'));
