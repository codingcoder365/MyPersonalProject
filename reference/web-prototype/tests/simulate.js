// Simulation test for engine.js. Run: node tests/simulate.js
// Plays hundreds of full games per mode with a random-but-legal human seat plus 3 bots.
// Fails if any game stalls, any action errors unexpectedly, or a view leaks another player's hand.
const E = require('../public/engine.js');
let failed = false;

function legalHumanAction(G, mode) {
  const p = G.players[0];
  if (mode === 'deck') {
    const canCall = G.deck.last && G.deck.last.pid !== 0;
    if (!p.hand.length) return { type: 'liar' };
    if (canCall && Math.random() < 0.4) return { type: 'liar' };
    return { type: 'play', idx: [0] };
  }
  if (G.ph.allin >= 0) return { type: Math.random() < 0.5 ? 'match' : 'fold' };
  const opts = ['call', 'call', 'fold', 'allin'];
  if (!p.cowardUsed) opts.push('coward');
  return { type: opts[Math.floor(Math.random() * opts.length)] };
}

for (const mode of ['deck', 'poker']) {
  let finished = 0, maxViewBytes = 0;
  for (let g = 0; g < 300; g++) {
    const G = E.create(mode, [{ name: 'Human', emoji: '🦝', key: 'h' }], 0);
    let now = 0, steps = 0;
    while (!G.over && steps < 20000) {
      now += 100; steps++;
      if (G.phase === 'turn' && G.turn === 0 && G.players[0].alive) {
        const err = E.act(G, 0, legalHumanAction(G, mode), now);
        if (err) { console.error(`[${mode}] unexpected error: ${err}`); failed = true; }
      }
      E.tick(G, now);
      const v = E.view(G, 0);
      maxViewBytes = Math.max(maxViewBytes, JSON.stringify(v).length);
      // Privacy: the seat view must never contain other players' hands (outside reveal scenes).
      if (v.players.some(pl => 'hand' in pl)) { console.error(`[${mode}] view leaked a hand`); failed = true; }
    }
    if (!G.over) { console.error(`[${mode}] game ${g} stalled in phase ${G.phase}`); failed = true; break; }
    finished++;
  }
  console.log(`${mode}: ${finished} games finished, largest view ${maxViewBytes} bytes`);
}

// Disconnect test: 3 humans, two leave mid-game, game must still finish.
{
  const G = E.create('poker', [{ name: 'A', emoji: '🦝', key: 'a' }, { name: 'B', emoji: '🦊', key: 'b' }, { name: 'C', emoji: '🐸', key: 'c' }], 0);
  let now = 0;
  for (let i = 0; i < 30; i++) { now += 100; E.tick(G, now); }
  E.botify(G, 1, now); E.botify(G, 2, now);
  let s = 0;
  while (!G.over && s < 50000) {
    now += 100; s++;
    if (G.phase === 'turn' && G.turn === 0) E.act(G, 0, { type: G.ph.allin >= 0 ? 'match' : 'call' }, now);
    E.tick(G, now);
  }
  if (!G.over) { console.error('disconnect test stalled'); failed = true; } else console.log('disconnect test: finished');
}

if (failed) { console.error('FAILED'); process.exit(1); } else console.log('ALL PASSED');
