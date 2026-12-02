(function (root, factory) {
  'use strict';
  if (typeof module === 'object' && module.exports) module.exports = factory();
  else root.RacketLab = factory();
}(typeof globalThis !== 'undefined' ? globalThis : this, function () {
  'use strict';

  // Isolated research prototype. No Unity/reference-engine dependency.
  var ROUNDS = 4, CAP = 24, TARGETS = ['K', 'Q', 'A'];
  var SUITS = ['C', 'D', 'H', 'S'];
  var POLICIES = ['balanced', 'truth', 'aggressive', 'random', 'always-call', 'fold', 'check', 'call'];

  function copy(value) { return value == null ? value : JSON.parse(JSON.stringify(value)); }
  function seedValue(seed) {
    if (!Number.isSafeInteger(seed)) throw new TypeError('Seed must be a safe integer.');
    return seed >>> 0;
  }
  function randomStep(value) {
    var next = (value + 0x6D2B79F5) >>> 0;
    var t = next;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return { state: next, value: ((t ^ (t >>> 14)) >>> 0) / 4294967296 };
  }
  function rng(seed) {
    var state = seedValue(seed);
    return function () { var step = randomStep(state); state = step.state; return step.value; };
  }
  function draw(g) { var step = randomStep(g.randomState); g.randomState = step.state; return step.value; }
  function shuffle(g, cards) {
    for (var i = cards.length - 1; i > 0; i--) {
      var j = Math.floor(draw(g) * (i + 1)), card = cards[i];
      cards[i] = cards[j]; cards[j] = card;
    }
    return cards;
  }
  function order(first) { return [first, (first + 1) % 4, (first + 2) % 4, (first + 3) % 4]; }
  function validSeat(seat) { return Number.isInteger(seat) && seat >= 0 && seat < 4; }
  function total(cards) { return cards.reduce(function (sum, card) { return sum + card.rank; }, 0); }
  function truthful(card, target) { return card.rank === target || card.rank === 'Joker'; }
  function makeDeck(g) {
    var cards = [], id = 0;
    function add(rank, suit, label) {
      cards.push({ id: g.round + '-' + id++, rank: rank, suit: suit, label: label });
    }
    if (g.mode === 'straight') {
      TARGETS.forEach(function (rank) { for (var n = 0; n < 6; n++) add(rank, null, rank); });
      add('Joker', null, 'Joker'); add('Joker', null, 'Joker');
    } else {
      SUITS.forEach(function (suit) {
        for (var rank = 2; rank <= 14; rank++) {
          var label = ({ 11: 'J', 12: 'Q', 13: 'K', 14: 'A' })[rank] || String(rank);
          add(rank, suit, label + suit);
        }
      });
    }
    return shuffle(g, cards);
  }
  function create(options) {
    options = options || {};
    if (options.mode !== 'straight' && options.mode !== 'open') throw new TypeError('Unknown mode.');
    var humans = options.humans == null ? 1 : options.humans;
    if (!Number.isInteger(humans) || humans < 1 || humans > 4) throw new RangeError('Choose 1–4 humans.');
    var seed = seedValue(options.seed == null ? 123 : options.seed);
    var g = {
      mode: options.mode, seed: seed, randomState: seed, round: 0, rounds: ROUNDS,
      seats: ['You / Rook', 'Lou', 'Vex', 'Tony'].map(function (name, id) {
        return { id: id, name: name, human: id < humans, score: 0 };
      }),
      hands: [[], [], [], []], phase: 'result', turn: -1, first: 0,
      target: null, last: null, lastResolution: null, result: null, winners: [],
      message: '', actions: 0, actionsTotal: 0, history: []
    };
    startRound(g);
    return g;
  }
  function startRound(g) {
    g.round++; g.first = (g.round - 1) % 4; g.turn = g.first;
    g.roundStartScores = g.seats.map(function (s) { return s.score; });
    g.actions = 0; g.last = null; g.lastResolution = null; g.result = null;
    g.discard = []; g.hands = [[], [], [], []]; g.exposed = [null, null, null, null];
    g.exposureComplete = false; g.folded = [false, false, false, false];
    g.bets = [0, 0, 0, 0]; g.raised = false; g.queue = [];
    g.stock = makeDeck(g);
    var count = g.mode === 'straight' ? 5 : 2;
    for (var i = 0; i < count; i++) order(g.first).forEach(function (pid) { g.hands[pid].push(g.stock.pop()); });
    if (g.mode === 'straight') {
      g.target = TARGETS[Math.floor(draw(g) * TARGETS.length)];
      g.phase = 'play';
      g.message = 'Claim ' + g.target + '. Keep your progress after a challenge. First out earns 3 points.';
    } else {
      g.target = null; g.phase = 'expose';
      g.seats.forEach(function (s) { s.score--; g.bets[s.id] = 1; });
      g.message = 'Ante 1 each. Choose one card to show. All choices reveal together.';
    }
  }
  function finish(g, winners, reason, message, revealed) {
    g.phase = 'result'; g.turn = -1; g.queue = [];
    g.result = {
      reason: reason, winners: winners.slice(), message: message,
      scoreChanges: g.seats.map(function (s, i) { return s.score - g.roundStartScores[i]; }),
      revealed: copy(revealed || []), actions: g.actions, capReached: reason === 'cap'
    };
    if (g.mode === 'open') g.result.pot = g.bets.reduce(function (a, b) { return a + b; }, 0);
    g.message = message; g.history.push(copy(g.result));
  }
  function acceptLast(g) {
    if (g.last) g.discard.push.apply(g.discard, g.last.cards);
    g.last = null;
  }
  function finalClaim(g) { return !!(g.last && g.hands[g.last.pid].length === 0); }
  function capRound(g) {
    if (g.phase !== 'play' || g.actions < CAP || finalClaim(g)) return;
    acceptLast(g);
    var smallest = Math.min.apply(null, g.hands.map(function (h) { return h.length; }));
    var winners = g.seats.filter(function (s) { return g.hands[s.id].length === smallest; }).map(function (s) { return s.id; });
    winners.forEach(function (pid) { g.seats[pid].score += 3; });
    finish(g, winners, 'cap', '24-action limit: smallest hand earns 3 points. Ties each earn 3.', []);
  }
  function legal(g, seat) {
    if (!validSeat(seat) || g.phase === 'over') return [];
    if (g.phase === 'result') return [{ type: 'continue', label: g.round === ROUNDS ? 'See final scores' : 'Next round' }];
    if (g.turn !== seat) return [];
    if (g.phase === 'play') {
      if (finalClaim(g)) return [
        { type: 'call', label: 'Challenge final claim' },
        { type: 'accept', label: 'Accept their round win' }
      ];
      var actions = [{ type: 'play', label: 'Claim ' + g.target, min: 1, max: Math.min(2, g.hands[seat].length) }];
      if (g.last) actions.push({ type: 'call', label: 'Challenge previous play' });
      return actions;
    }
    if (g.phase === 'expose') return [{ type: 'expose', label: 'Choose a card to show', min: 1, max: 1 }];
    if (g.phase === 'bet') {
      if (g.raised) return [{ type: 'match', label: 'Match · add 1' }, { type: 'fold', label: 'Fold · lose ' + g.bets[seat] }];
      return [{ type: 'check', label: 'Check · stay at 1' }, { type: 'raise', label: 'Raise · add 1' }];
    }
    return [];
  }
  function validate(g, seat, action) {
    if (!action || typeof action !== 'object' || Array.isArray(action) || typeof action.type !== 'string') return 'An action is required.';
    if (!legal(g, seat).some(function (a) { return a.type === action.type; })) return 'That action is not available now.';
    if (action.type === 'play') {
      var idx = action.indices;
      if (!Array.isArray(idx) || idx.length < 1 || idx.length > 2) return 'Choose 1–2 cards.';
      if (new Set(idx).size !== idx.length || idx.some(function (i) { return !Number.isInteger(i) || i < 0 || i >= g.hands[seat].length; })) return 'Choose distinct cards from your hand.';
    }
    if (action.type === 'expose' && (!Number.isInteger(action.index) || action.index < 0 || action.index > 1)) return 'Choose one of your two cards.';
    return null;
  }
  function act(g, seat, action) {
    var error = validate(g, seat, action);
    if (error) return { ok: false, error: error };
    if (action.type === 'continue') {
      if (g.round === ROUNDS) {
        g.phase = 'over'; g.turn = -1;
        var high = Math.max.apply(null, g.seats.map(function (s) { return s.score; }));
        g.winners = g.seats.filter(function (s) { return s.score === high; }).map(function (s) { return s.id; });
        g.message = 'Four rounds complete. Highest score wins; ties share the win.';
      } else startRound(g);
      return { ok: true };
    }
    g.actions++; g.actionsTotal++; g.lastResolution = null;
    if (g.mode === 'straight') actStraight(g, seat, action);
    else actOpen(g, seat, action);
    return { ok: true };
  }
  function actStraight(g, seat, action) {
    if (action.type === 'play') {
      acceptLast(g);
      var cards = action.indices.map(function (i) { return g.hands[seat][i]; });
      action.indices.slice().sort(function (a, b) { return b - a; }).forEach(function (i) { g.hands[seat].splice(i, 1); });
      g.last = { pid: seat, cards: cards };
      g.turn = (seat + 1) % 4;
      g.message = g.seats[seat].name + ' claims ' + cards.length + ' ' + g.target + (finalClaim(g) ? '. Final claim: challenge or accept.' : '. Play to accept, or challenge.');
    } else if (action.type === 'accept') {
      var winner = g.last.pid;
      acceptLast(g); g.seats[winner].score += 3;
      finish(g, [winner], 'accepted-finish', g.seats[winner].name + ' goes out: accepted claim, +3 points.', []);
    } else {
      var claim = g.last, honest = claim.cards.every(function (card) { return truthful(card, g.target); });
      var finished = g.hands[claim.pid].length === 0;
      var loser = honest ? seat : claim.pid;
      g.seats[loser].score--;
      var revealed = [{ pid: claim.pid, cards: copy(claim.cards) }];
      if (honest) g.discard.push.apply(g.discard, claim.cards);
      else g.hands[claim.pid].push.apply(g.hands[claim.pid], claim.cards);
      g.last = null; g.turn = (seat + 1) % 4;
      g.message = honest ? 'Truthful claim. ' + g.seats[seat].name + ' loses 1 point; cards stay discarded.' : 'Caught bluff. ' + g.seats[claim.pid].name + ' loses 1 point and takes those cards back.';
      g.lastResolution = { claimant: claim.pid, caller: seat, truthful: honest, loser: loser, revealed: revealed, message: g.message };
      if (honest && finished) {
        g.seats[claim.pid].score += 3;
        finish(g, [claim.pid], 'proven-finish', g.seats[claim.pid].name + ' goes out truthfully: +3 points; caller loses 1.', revealed);
      }
    }
    capRound(g);
  }
  function active(g) { return g.seats.filter(function (s) { return !g.folded[s.id]; }).map(function (s) { return s.id; }); }
  function settleOpen(g, uncontested) {
    var remaining = active(g), winners = remaining.slice(), revealed = [];
    if (!uncontested) {
      var high = Math.max.apply(null, remaining.map(function (pid) { return total(g.hands[pid]); }));
      winners = remaining.filter(function (pid) { return total(g.hands[pid]) === high; });
      revealed = remaining.map(function (pid) { return { pid: pid, cards: copy(g.hands[pid]), total: total(g.hands[pid]) }; });
    }
    var pot = g.bets.reduce(function (a, b) { return a + b; }, 0);
    var share = Math.floor(pot / winners.length), odd = pot % winners.length;
    winners.forEach(function (pid) { g.seats[pid].score += share; });
    order(g.first).forEach(function (pid) { if (odd > 0 && winners.indexOf(pid) >= 0) { g.seats[pid].score++; odd--; } });
    finish(g, winners, uncontested ? 'uncontested' : 'showdown', uncontested ? g.seats[winners[0]].name + ' takes the pot. Hidden cards stay hidden.' : 'Highest two-card sum wins. Ties split; odd chips go clockwise from the starting seat.', revealed);
  }
  function actOpen(g, seat, action) {
    if (action.type === 'expose') {
      g.exposed[seat] = action.index;
      var next = order(g.first).find(function (pid) { return g.exposed[pid] === null; });
      if (next === undefined) {
        g.exposureComplete = true; g.phase = 'bet'; g.queue = order(g.first); g.turn = g.first;
        g.message = 'All choices revealed. Higher two-card sum wins; maximum spend is 2 this round.';
      } else { g.turn = next; g.message = 'Choice locked. Exposed cards reveal together after everyone chooses.'; }
      return;
    }
    if (action.type === 'fold') g.folded[seat] = true;
    if (action.type === 'raise' || action.type === 'match') { g.seats[seat].score--; g.bets[seat]++; }
    if (action.type === 'raise') {
      g.raised = true;
      g.queue = order((seat + 1) % 4).filter(function (pid) { return pid !== seat && !g.folded[pid]; });
      g.message = g.seats[seat].name + ' raises to 2. Everyone still in must match or fold.';
    } else {
      g.queue.shift();
      g.message = g.seats[seat].name + (action.type === 'fold' ? ' folds.' : action.type === 'match' ? ' matches to 2.' : ' checks.');
    }
    if (active(g).length === 1) settleOpen(g, true);
    else if (g.queue.length === 0) settleOpen(g, false);
    else g.turn = g.queue[0];
  }
  function view(g, seat) {
    // Deliberately no replay seed: policies receive only their private/public information.
    var v = {
      mode: g.mode, round: g.round, rounds: ROUNDS, phase: g.phase, turn: g.turn,
      me: validSeat(seat) ? seat : -1, first: g.first,
      seats: g.seats.map(function (s) {
        return {
          id: s.id, name: s.name, human: s.human, score: s.score, count: g.hands[s.id].length,
          openCard: g.mode === 'open' && g.exposureComplete ? g.hands[s.id][g.exposed[s.id]] : null,
          bet: g.bets[s.id], folded: g.folded[s.id], ready: g.mode === 'open' && g.exposed[s.id] !== null
        };
      }),
      hand: validSeat(seat) ? g.hands[seat] : [], target: g.target,
      last: g.last ? { pid: g.last.pid, count: g.last.cards.length } : null,
      legal: legal(g, seat), message: g.message, result: g.result, lastResolution: g.lastResolution,
      winners: g.winners, actionsRemaining: g.mode === 'straight' ? Math.max(0, CAP - g.actions) : null,
      actionLimit: g.mode === 'straight' ? CAP : null,
      pot: g.mode === 'open' ? g.bets.reduce(function (a, b) { return a + b; }, 0) : null,
      raised: g.mode === 'open' && g.raised
    };
    return copy(v);
  }

  function bot(v, random, policy) {
    policy = policy || 'balanced';
    if (POLICIES.indexOf(policy) < 0) throw new TypeError('Unknown policy: ' + policy);
    if (typeof random !== 'function') throw new TypeError('A separate policy RNG is required.');
    function roll() { var n = random(); if (!(n >= 0 && n < 1)) throw new RangeError('RNG must return [0,1).'); return n; }
    function has(type) { return v.legal.some(function (a) { return a.type === type; }); }
    if (!v.legal.length) return null;
    if (has('continue')) return { type: 'continue' };
    if (v.mode === 'straight') {
      var good = [], bad = [];
      v.hand.forEach(function (c, i) { (truthful(c, v.target) ? good : bad).push(i); });
      var callChance = policy === 'aggressive' ? 0.55 : policy === 'random' ? 0.5 : policy === 'truth' ? 0 : 0.20 + (v.last && v.last.count === 2 ? 0.1 : 0) + (good.length >= 4 ? 0.2 : 0);
      if (has('call') && (policy === 'always-call' || roll() < callChance)) return { type: 'call' };
      if (has('accept')) return { type: 'accept' };
      var indices;
      if (policy === 'random') {
        var available = v.hand.map(function (_, i) { return i; });
        indices = [available.splice(Math.floor(roll() * available.length), 1)[0]];
        if (available.length && roll() < 0.5) indices.push(available[Math.floor(roll() * available.length)]);
      } else {
        // Honest available cards are the default. Deliberate bluff drops only false cards,
        // rather than contaminating a safe truthful play with one unnecessary lie.
        var bluff = bad.length && (!good.length || (policy === 'aggressive' && roll() < 0.35));
        indices = (bluff ? bad : good).slice(0, 2);
      }
      return { type: 'play', indices: indices };
    }
    if (has('expose')) {
      if (policy === 'random') return { type: 'expose', index: Math.floor(roll() * 2) };
      var stronger = v.hand[0].rank >= v.hand[1].rank ? 0 : 1;
      return { type: 'expose', index: policy === 'aggressive' || roll() < 0.7 ? stronger : 1 - stronger };
    }
    if (policy === 'fold') return { type: has('fold') ? 'fold' : 'check' };
    if (policy === 'check' || policy === 'call' || policy === 'truth' || policy === 'always-call') return { type: has('check') ? 'check' : 'match' };
    if (policy === 'random') return { type: v.legal[Math.floor(roll() * v.legal.length)].type };
    var own = total(v.hand);
    var otherShown = v.seats.filter(function (s) { return s.id !== v.me && !s.folded && s.openCard; }).map(function (s) { return s.openCard.rank; });
    var strongestShown = otherShown.length ? Math.max.apply(null, otherShown) : 2;
    // Coarse public-only heuristic, not an equilibrium solver. Rank2–14 hidden prior is8.
    var strong = own >= 21 || own >= strongestShown + 10;
    if (has('raise')) {
      if (strong || (policy === 'aggressive' && roll() < 0.4)) return { type: 'raise' };
      return { type: 'check' };
    }
    if (strong || own >= strongestShown + 6 || (policy === 'aggressive' && roll() < 0.5)) return { type: 'match' };
    return { type: 'fold' };
  }
  return Object.freeze({ create: create, view: view, act: act, bot: bot, rng: rng, total: total, policies: POLICIES.slice(), rounds: ROUNDS, actionLimit: CAP });
}));
