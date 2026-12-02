'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const E = require('./engine.js');

function card(rank, n = 0, suit = null) { return { id: `${rank}-${n}-${suit}`, rank, suit, label: String(rank) }; }
function straight(hands) {
  const g = E.create({ mode: 'straight', seed: 33 });
  g.target = 'K';
  if (hands) g.hands = hands.map((hand, pid) => hand.map((rank, n) => card(rank, pid * 10 + n)));
  return g;
}
function open(hands) {
  const g = E.create({ mode: 'open', seed: 33 });
  if (hands) g.hands = hands.map((hand, pid) => hand.map((rank, n) => card(rank, pid * 10 + n, 'CDHS'[pid])));
  return g;
}
function act(g, seat, action) { assert.deepEqual(E.act(g, seat, action), { ok: true }); }
function invalid(g, seat, action) {
  const before = JSON.stringify(g);
  assert.equal(E.act(g, seat, action).ok, false);
  assert.equal(JSON.stringify(g), before, 'invalid action must not consume RNG, points or a turn');
}
function types(g, seat = g.turn) { return E.view(g, seat).legal.map(a => a.type); }
function exposeAll(g, indices = [0, 0, 0, 0]) {
  while (g.phase === 'expose') act(g, g.turn, { type: 'expose', index: indices[g.turn] });
}
function conservation(g) {
  const cards = g.hands.flat().concat(g.stock, g.discard, g.last ? g.last.cards : []);
  assert.equal(cards.length, g.mode === 'straight' ? 20 : 52);
  assert.equal(new Set(cards.map(c => c.id)).size, cards.length);
}
function complete(g, policies = ['balanced', 'balanced', 'balanced', 'balanced'], seed = 77) {
  const random = E.rng(seed), starts = [g.first];
  let steps = 0;
  while (g.phase !== 'over') {
    assert.ok(++steps <= 110, 'four bounded hands must finish');
    conservation(g);
    const seat = g.phase === 'result' ? 0 : g.turn;
    const wasResult = g.phase === 'result';
    act(g, seat, E.bot(E.view(g, seat), random, policies[seat]));
    if (wasResult && g.phase !== 'over') starts.push(g.first);
  }
  conservation(g);
  return { steps, starts };
}

test('classic UMD runs without require, DOM, network or module scripts', () => {
  const context = vm.createContext({});
  vm.runInContext(fs.readFileSync(require.resolve('./engine.js'), 'utf8'), context);
  assert.equal(typeof context.RacketLab.create, 'function');
  assert.equal(context.RacketLab.view(context.RacketLab.create({ mode: 'straight', seed: 1 }), -1).hand.length, 0);
});

test('validated configuration, deterministic deal and independent policy RNG', () => {
  assert.throws(() => E.create({ mode: 'poker' }), /Unknown/);
  for (const humans of [0, 5, 1.5]) assert.throws(() => E.create({ mode: 'straight', humans }), /humans/);
  assert.throws(() => E.create({ mode: 'straight', seed: NaN }), /Seed/);
  const a = straight(), b = straight();
  assert.deepEqual(a, b);
  const before = JSON.stringify(a), random = E.rng(100);
  for (let i = 0; i < 100; i++) E.bot(E.view(a, a.turn), random);
  assert.equal(JSON.stringify(a), before, 'thinking cannot mutate the game/deal RNG');
  assert.deepEqual(E.view(a, -1).legal, []);
  assert.equal('seed' in E.view(a, 0), false);
});

test('fixed deck composition, Ace14 sums and future deals do not depend on thinking/actions', () => {
  const s = straight(), cards = s.hands.flat();
  assert.deepEqual(Object.fromEntries(['K', 'Q', 'A', 'Joker'].map(rank => [rank, cards.filter(c => c.rank === rank).length])), { K: 6, Q: 6, A: 6, Joker: 2 });
  const o = open(), standard = o.hands.flat().concat(o.stock);
  assert.equal(new Set(standard.map(c => c.rank + c.suit)).size, 52);
  assert.equal(E.total([card(14), card(13)]), 27);
  function deals(policy) {
    const g = E.create({ mode: 'straight', seed: 718 }), random = E.rng(8), seen = [];
    while (g.phase !== 'over') {
      if (g.actions === 0 && g.phase === 'play') seen.push(JSON.stringify({ hands: g.hands, target: g.target }));
      const seat = g.phase === 'result' ? 0 : g.turn;
      act(g, seat, E.bot(E.view(g, seat), random, policy));
    }
    return seen;
  }
  assert.deepEqual(deals('balanced'), deals('always-call'));
});

test('Straight Face target/wild truth, persistent hands, penalty and consumed caller turn', () => {
  const g = straight([['K', 'Joker', 'Q'], ['A', 'Q'], ['K', 'A'], ['Q', 'A']]);
  act(g, 0, { type: 'play', indices: [0, 1] });
  act(g, 1, { type: 'call' });
  assert.deepEqual(g.hands[0].map(c => c.rank), ['Q']);
  assert.equal(g.seats[1].score, -1);
  assert.equal(g.turn, 2);
  assert.equal(g.last, null);
  assert.equal(E.view(g, -1).lastResolution.truthful, true);
  assert.deepEqual(g.discard.map(c => c.rank), ['K', 'Joker']);
  invalid(g, 2, { type: 'call' });
});

test('caught bluff returns only challenged cards; older accepted claim cannot be challenged', () => {
  const g = straight([['K', 'K'], ['Q', 'A'], ['K', 'A'], ['Q', 'A']]);
  act(g, 0, { type: 'play', indices: [0] });
  act(g, 1, { type: 'play', indices: [0] });
  act(g, 2, { type: 'call' });
  assert.equal(g.hands[0].length, 1);
  assert.deepEqual(g.hands[1].map(c => c.rank), ['A', 'Q']);
  assert.equal(g.seats[1].score, -1);
  assert.equal(g.turn, 3);
  assert.deepEqual(g.discard.map(c => c.rank), ['K']);
  assert.equal(E.view(g, -1).lastResolution.revealed[0].cards[0].rank, 'Q');
});

test('accepted final claim wins without disclosing truth, and may not be skipped by play', () => {
  const g = straight([['Q', 'A'], ['K', 'A'], ['K', 'A'], ['Q', 'A']]);
  act(g, 0, { type: 'play', indices: [0, 1] });
  assert.deepEqual(types(g), ['call', 'accept']);
  assert.deepEqual(E.view(g, -1).last, { pid: 0, count: 2 });
  invalid(g, 1, { type: 'play', indices: [0] });
  act(g, 1, { type: 'accept' });
  assert.equal(g.phase, 'result');
  assert.equal(g.seats[0].score, 3);
  assert.deepEqual(g.result.revealed, []);
  assert.equal(g.lastResolution, null);
  assert.equal(E.view(g, -1).hand.length, 0);
});

test('truthful called finish awards3, caller loses1; false finish resumes play', () => {
  const g = straight([['K', 'Joker'], ['Q', 'A'], ['K', 'A'], ['Q', 'A']]);
  act(g, 0, { type: 'play', indices: [0, 1] }); act(g, 1, { type: 'call' });
  assert.deepEqual(g.result.scoreChanges, [3, -1, 0, 0]);
  assert.equal(g.result.reason, 'proven-finish');
  const f = straight([['K', 'Q'], ['Q', 'A'], ['K', 'A'], ['Q', 'A']]);
  act(f, 0, { type: 'play', indices: [0, 1] }); act(f, 1, { type: 'call' });
  assert.equal(f.phase, 'play'); assert.equal(f.hands[0].length, 2);
  assert.equal(f.seats[0].score, -1); assert.equal(f.turn, 2);
});

test('24-action cap scores tied smallest hands, but outstanding final claim gets a response', () => {
  const g = straight([['K', 'Q'], ['K'], ['K', 'A'], ['Q', 'A']]);
  g.actions = 23;
  act(g, 0, { type: 'play', indices: [0] });
  assert.equal(g.phase, 'result');
  assert.deepEqual(g.result.winners, [0, 1]);
  assert.deepEqual(g.result.scoreChanges, [3, 3, 0, 0]);
  assert.equal(g.result.reason, 'cap');
  const f = straight([['Q'], ['K', 'A'], ['K', 'A'], ['Q', 'A']]);
  f.actions = 23;
  act(f, 0, { type: 'play', indices: [0] });
  assert.equal(f.phase, 'play'); assert.equal(E.view(f, 1).actionsRemaining, 0);
  act(f, 1, { type: 'call' });
  assert.equal(f.phase, 'result'); assert.equal(f.actions, 25);
  assert.equal(f.hands[0].length, 1);
  assert.equal(f.seats[0].score, 2, 'cap still applies after the false final claim is returned, as specified');
});

test('invalid actions are atomic, including malformed indices and out-of-turn calls', () => {
  const g = straight();
  for (const action of [null, [], {}, { type: 'fly' }, { type: 'continue' }, { type: 'call' }, { type: 'accept' },
    { type: 'play', indices: [] }, { type: 'play', indices: [0, 1, 2] }, { type: 'play', indices: [0, 0] },
    { type: 'play', indices: [-1] }, { type: 'play', indices: [5] }, { type: 'play', indices: [0.5] },
    { type: 'play', indices: ['0'] }, { type: 'play', indices: null }]) invalid(g, 0, action);
  for (const seat of [-1, 1, 9, '0', null]) invalid(g, seat, { type: 'play', indices: [0] });
  const o = open();
  for (const index of [-1, 2, null, '0', 0.5]) invalid(o, 0, { type: 'expose', index });
  exposeAll(o);
  invalid(o, o.turn, { type: 'fold' });
  invalid(o, o.turn, { type: 'match' });
  act(o, o.turn, { type: 'raise' });
  invalid(o, o.turn, { type: 'raise' }); invalid(o, o.turn, { type: 'check' });
});

test('private views are detached and counterfactually independent of hidden cards/seed', () => {
  const g = straight([['K', 'Q', 'A'], ['K', 'A'], ['Q', 'A'], ['K', 'A']]);
  act(g, 0, { type: 'play', indices: [0] });
  const before = E.view(g, 1), action = E.bot(before, E.rng(95));
  g.last.cards[0].rank = 'Q'; g.hands[2][0].rank = 'K'; g.seed = 900; g.randomState = 333;
  assert.deepEqual(E.view(g, 1), before);
  assert.deepEqual(E.bot(E.view(g, 1), E.rng(95)), action);
  before.hand[0].rank = 'tampered'; before.seats[0].score = 999; before.last.count = 99;
  assert.notEqual(g.hands[1][0].rank, 'tampered'); assert.notEqual(g.seats[0].score, 999);
  const serialized = JSON.stringify(E.view(g, -1));
  for (const key of ['randomState', 'stock', 'hands', 'seed']) assert.equal(serialized.includes(`"${key}":`), false);
});

test('Open Tab commits exposure secretly, then reveals all choices together and debits ante', () => {
  const g = open();
  assert.deepEqual(g.seats.map(s => s.score), [-1, -1, -1, -1]);
  act(g, 0, { type: 'expose', index: 1 });
  const before = E.view(g, 1);
  assert.equal(before.seats[0].ready, true);
  assert.ok(before.seats.every(s => s.openCard === null));
  g.exposed[0] = 0;
  assert.deepEqual(E.view(g, 1), before, 'another seat cannot discover the pending selection');
  exposeAll(g);
  assert.ok(E.view(g, -1).seats.every(s => s.openCard));
  assert.equal(g.phase, 'bet'); assert.equal(g.turn, 0);
  assert.deepEqual(types(g), ['check', 'raise']);
});

test('raise requeues previous checkers once, only one raise and spending cap2', () => {
  const g = open(); exposeAll(g);
  act(g, 0, { type: 'check' }); act(g, 1, { type: 'check' });
  act(g, 2, { type: 'raise' });
  assert.deepEqual(g.queue, [3, 0, 1]);
  for (const seat of [3, 0, 1]) {
    assert.equal(g.turn, seat); assert.deepEqual(types(g), ['match', 'fold']);
    act(g, seat, { type: 'match' });
  }
  assert.equal(g.phase, 'result'); assert.deepEqual(g.bets, [2, 2, 2, 2]);
  assert.equal(g.result.pot, 8);
  assert.equal(g.seats.reduce((a, s) => a + s.score, 0), 0);
});

test('uncontested winner keeps hidden card hidden, folded opponents never reveal', () => {
  const g = open(); exposeAll(g);
  act(g, 0, { type: 'raise' });
  for (const seat of [1, 2, 3]) act(g, seat, { type: 'fold' });
  const v = E.view(g, -1);
  assert.equal(v.result.reason, 'uncontested');
  assert.deepEqual(v.result.revealed, []); assert.deepEqual(v.hand, []);
  assert.deepEqual(g.seats.map(s => s.score), [3, -1, -1, -1]);
  const frozen = JSON.stringify(v);
  for (let pid = 0; pid < 4; pid++) g.hands[pid][1].rank = 999;
  assert.equal(JSON.stringify(E.view(g, -1)), frozen, 'even the uncontested winning hidden card stays private');
});

test('showdown reveals active hands only; highest sum and odd-chip split follow starting seat', () => {
  const g = open([[10, 10], [9, 11], [8, 8], [7, 7]]); exposeAll(g);
  act(g, 0, { type: 'raise' }); act(g, 1, { type: 'match' });
  act(g, 2, { type: 'match' }); act(g, 3, { type: 'fold' });
  assert.equal(g.result.pot, 7);
  assert.deepEqual(g.result.winners, [0, 1]);
  assert.deepEqual(g.result.revealed.map(x => x.pid), [0, 1, 2]);
  assert.deepEqual(g.result.scoreChanges, [2, 1, -2, -1]);
  const rotated = open([[10, 10], [9, 11], [8, 8], [7, 7]]);
  rotated.first = 1; rotated.turn = 1; exposeAll(rotated);
  act(rotated, 1, { type: 'raise' }); act(rotated, 2, { type: 'match' });
  act(rotated, 3, { type: 'fold' }); act(rotated, 0, { type: 'match' });
  assert.deepEqual(rotated.result.scoreChanges, [1, 2, -2, -1]);
});

test('four rounds rotate first seat, Continue is explicit, negative scores never eliminate', () => {
  for (const mode of ['straight', 'open']) {
    const g = E.create({ mode, seed: 4, humans: 4 });
    const { starts } = complete(g);
    assert.deepEqual(starts, [0, 1, 2, 3]);
    assert.equal(g.history.length, 4); assert.equal(g.round, 4);
    assert.ok(g.winners.length >= 1);
    assert.ok(g.winners.every(pid => g.seats[pid].score === Math.max(...g.seats.map(s => s.score))));
    invalid(g, 0, { type: 'continue' });
  }
});

test('all declared policies choose legal actions using views only; seeded games conserve cards', () => {
  for (const mode of ['straight', 'open']) for (let seed = 0; seed < 80; seed++) {
    const policy = E.policies[seed % E.policies.length];
    const g = E.create({ mode, seed });
    complete(g, [policy, 'balanced', 'aggressive', 'random'], seed + 900);
    if (mode === 'open') assert.equal(g.seats.reduce((a, s) => a + s.score, 0), 0);
  }
});

test('identical seed+policy stream reproduces every action, score and public result', () => {
  for (const mode of ['straight', 'open']) {
    const a = E.create({ mode, seed: 987 }), b = E.create({ mode, seed: 987 });
    const ra = E.rng(3), rb = E.rng(3);
    while (a.phase !== 'over') {
      const seat = a.phase === 'result' ? 0 : a.turn;
      const aa = E.bot(E.view(a, seat), ra), ab = E.bot(E.view(b, seat), rb);
      assert.deepEqual(aa, ab); act(a, seat, aa); act(b, seat, ab);
      assert.deepEqual(E.view(a, -1), E.view(b, -1));
    }
  }
});
