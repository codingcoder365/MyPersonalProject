// Liar's Den server: serves the game and relays room messages between the host screen and players.
// Run: npm install && npm start   →   open the printed address on your PC, phones join on the same Wi-Fi.
const http = require('http');
const fs = require('fs');
const path = require('path');
const os = require('os');
const crypto = require('crypto');
const { WebSocketServer } = require('ws');

const PORT = Number(process.env.PORT) || 3000;
const PUB = path.join(__dirname, 'public');
const TYPES = { '.html':'text/html; charset=utf-8', '.js':'text/javascript; charset=utf-8', '.css':'text/css; charset=utf-8', '.svg':'image/svg+xml', '.png':'image/png', '.json':'application/json' };

function lanUrls(){
  const out = [];
  for (const list of Object.values(os.networkInterfaces()))
    for (const a of list || []) if (a.family === 'IPv4' && !a.internal) out.push(`http://${a.address}:${PORT}`);
  return out;
}

const server = http.createServer((req, res) => {
  let p = decodeURIComponent((req.url || '/').split('?')[0]);
  if (p === '/info') { res.writeHead(200, {'Content-Type':'application/json'}); return res.end(JSON.stringify({ urls: lanUrls() })); }
  if (p === '/') p = '/index.html';
  const file = path.normalize(path.join(PUB, p));
  if (!file.startsWith(PUB)) { res.writeHead(403); return res.end(); }
  fs.readFile(file, (err, data) => {
    if (err) { res.writeHead(404); return res.end('Not found'); }
    res.writeHead(200, { 'Content-Type': TYPES[path.extname(file)] || 'application/octet-stream', 'Cache-Control': 'no-cache' });
    res.end(data);
  });
});

// Rooms: 4-letter code -> Map(peerId -> { ws, presence })
const rooms = new Map();
const wss = new WebSocketServer({ server, path: '/ws', maxPayload: 32 * 1024 });
const send = (ws, obj) => { if (ws.readyState === 1) ws.send(JSON.stringify(obj)); };
const peerList = room => [...room.entries()].map(([peer, c]) => ({ peer, presence: c.presence }));
const announce = room => { const peers = peerList(room); room.forEach(c => send(c.ws, { op:'peers', peers })); };

wss.on('connection', ws => {
  const peer = crypto.randomBytes(6).toString('hex');
  let code = null, room = null;
  ws.on('message', raw => {
    let m; try { m = JSON.parse(raw); } catch { return; }
    if (m.op === 'join' && !room) {
      code = String(m.room || '').toUpperCase().replace(/[^A-Z]/g, '').slice(0, 4);
      if (code.length !== 4) return;
      room = rooms.get(code) || new Map(); rooms.set(code, room);
      room.set(peer, { ws, presence: {} });
      send(ws, { op:'you', you: peer });
      return announce(room);
    }
    if (!room) return;
    if (m.op === 'presence' && m.p && typeof m.p === 'object') { room.get(peer).presence = m.p; return announce(room); }
    if (m.op === 'emit' && typeof m.topic === 'string') {
      const msg = { op:'msg', topic: m.topic, data: m.data, peer };
      if (m.to) { const c = room.get(m.to); if (c) send(c.ws, msg); }   // private message: only that player gets it
      else room.forEach(c => send(c.ws, msg));
    }
  });
  ws.on('close', () => {
    if (!room) return;
    room.delete(peer);
    if (room.size === 0) rooms.delete(code); else announce(room);
  });
});

server.listen(PORT, () => {
  console.log(`\n😈  Liar's Den is open.\n`);
  console.log(`   On this computer:   http://localhost:${PORT}`);
  lanUrls().forEach(u => console.log(`   Phones on your Wi-Fi: ${u}`));
  console.log(`\n   Host on the PC/TV, then friends tap "Join a game" and type the room code.\n`);
});
