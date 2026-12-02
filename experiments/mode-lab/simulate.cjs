'use strict';
// Synthetic policy comparison only. Does not measure fun, perceived fairness or real-time pacing.
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const assert = require('node:assert/strict');
const E = require('./engine.js');
const arg = process.argv.find(x => x.startsWith('--seeds='));
const seedCount = arg ? Number(arg.split('=')[1]) : 500;
assert.ok(Number.isSafeInteger(seedCount) && seedCount > 0 && seedCount <= 100000, 'seeds must be1–100000');

const scenarios = [
  ['straight', 'balanced-table', ['balanced', 'balanced', 'balanced', 'balanced']],
  ['straight', 'truth-first-table', ['truth', 'truth', 'truth', 'truth']],
  ['straight', 'challenge-every-claim-table', ['always-call', 'always-call', 'always-call', 'always-call']],
  ['straight', 'mixed-personalities', ['balanced', 'truth', 'aggressive', 'random']],
  ['straight', 'challenge-heavy-mixed', ['balanced', 'truth', 'aggressive', 'always-call']],
  ['straight', 'truth-first-versus-balanced', ['truth', 'balanced', 'balanced', 'balanced']],
  ['straight', 'always-call-versus-balanced', ['always-call', 'balanced', 'balanced', 'balanced']],
  ['open', 'balanced-table', ['balanced', 'balanced', 'balanced', 'balanced']],
  ['open', 'check-match-table', ['call', 'call', 'call', 'call']],
  ['open', 'check-fold-table', ['fold', 'fold', 'fold', 'fold']],
  ['open', 'mixed-personalities', ['balanced', 'call', 'fold', 'aggressive']],
  ['open', 'random-mixed', ['balanced', 'random', 'call', 'fold']],
  ['open', 'check-match-versus-balanced', ['call', 'balanced', 'balanced', 'balanced']],
  ['open', 'check-fold-versus-balanced', ['fold', 'balanced', 'balanced', 'balanced']],
  ['open', 'aggressive-versus-check-match', ['aggressive', 'call', 'call', 'call']]
];
function bucket() {
  return { seatMatches: 0, scoreTotal: 0, matchWinCredit: 0, matchWinnerAppearances: 0, roundWinCredit: 0,
    decisions: 0, actionTypes: {}, plays: 0, cardsPlayed: 0, falsePlays: 0, mixedTruthAndLiePlays: 0 };
}
function bump(map, key, amount = 1) { map[key] = (map[key] || 0) + amount; }
function percentile(values, p) {
  const sorted = values.slice().sort((a, b) => a - b);
  return sorted[Math.max(0, Math.ceil(p * sorted.length) - 1)];
}
function checkCards(g) {
  const all = g.hands.flat().concat(g.stock, g.discard, g.last ? g.last.cards : []);
  assert.equal(all.length, g.mode === 'straight' ? 20 : 52);
  assert.equal(new Set(all.map(c => c.id)).size, all.length);
}
function uniquePermutations(items) {
  if (items.length === 0) return [[]];
  const result = [];
  for (const value of new Set(items)) {
    const rest = items.slice(); rest.splice(rest.indexOf(value), 1);
    for (const suffix of uniquePermutations(rest)) result.push([value, ...suffix]);
  }
  return result;
}
function runScenario(mode, name, lineup) {
  const arrangements = uniquePermutations(lineup);
  const stats = {
    mode, name, lineup, seedCount, uniqueSeatOrdersPerSeed: arrangements.length, matches: 0, hands: 0,
    completedMatches: 0, ties: 0, roundReasons: {}, capHands: 0,
    finalClaimResponsesPastCap: 0, caughtFinalAtCap: 0, caughtFinalAtCapStillWins: 0,
    decisions: 0, actionTypes: {}, maxActionsBetweenOwnDecisions: 0,
    maxRemainingActionsAfterFold: 0, policies: {}, seats: Array.from({ length: 4 }, bucket), adjacency: {}
  };
  const matchActions = [], handActions = [];
  for (let seed = 0; seed < seedCount; seed++) for (let rotation = 0; rotation < arrangements.length; rotation++) {
    // Deal RNG depends only on seed and mode. Same deals for all lineups/rotations.
    const g = E.create({ mode, seed, humans: 1 });
    const policies = arrangements[rotation];
    // Every seat has its own policy stream; never consumes or shares the deal RNG.
    const random = policies.map((_, seat) => E.rng((seed ^ 0x9e3779b9 ^ Math.imul(seat + 1, 0x85ebca6b)) >>> 0));
    policies.forEach((policy, seat) => {
      if (!stats.policies[policy]) stats.policies[policy] = bucket();
      stats.policies[policy].seatMatches++; stats.seats[seat].seatMatches++;
    });
    const lastDecision = [null, null, null, null], foldAt = [null, null, null, null];
    let steps = 0, matchDecisionCount = 0;
    while (g.phase !== 'over') {
      assert.ok(++steps <= 104, `${mode}/${name}/${seed}/${rotation} failed to complete`);
      checkCards(g);
      const seat = g.phase === 'result' ? 0 : g.turn;
      if (g.phase === 'result') {
        stats.hands++; handActions.push(g.actions); bump(stats.roundReasons, g.result.reason);
        if (g.result.capReached) stats.capHands++;
        g.result.winners.forEach(pid => { stats.policies[policies[pid]].roundWinCredit += 1 / g.result.winners.length; });
        for (let pid = 0; pid < 4; pid++) {
          if (foldAt[pid] != null) stats.maxRemainingActionsAfterFold = Math.max(stats.maxRemainingActionsAfterFold, g.actions - foldAt[pid]);
          foldAt[pid] = null;
        }
        assert.deepEqual(E.act(g, 0, { type: 'continue' }), { ok: true });
        continue;
      }
      const v = E.view(g, seat);
      assert.equal('seed' in v, false);
      const action = E.bot(v, random[seat], policies[seat]);
      assert.ok(v.legal.some(a => a.type === action.type));
      const pendingFinalPastCap = mode === 'straight' && g.actions >= E.actionLimit && g.last && g.hands[g.last.pid].length === 0;
      const finalPid = pendingFinalPastCap ? g.last.pid : null;
      const caughtAtCap = pendingFinalPastCap && action.type === 'call' && g.last.cards.some(c => c.rank !== g.target && c.rank !== 'Joker');
      if (pendingFinalPastCap) stats.finalClaimResponsesPastCap++;
      if (caughtAtCap) stats.caughtFinalAtCap++;
      for (const b of [stats.policies[policies[seat]], stats.seats[seat]]) {
        b.decisions++; bump(b.actionTypes, action.type);
        if (action.type === 'play') {
          const played = action.indices.map(i => v.hand[i]);
          const truthful = played.filter(c => c.rank === v.target || c.rank === 'Joker').length;
          b.plays++; b.cardsPlayed += played.length;
          if (truthful !== played.length) b.falsePlays++;
          if (truthful > 0 && truthful < played.length) b.mixedTruthAndLiePlays++;
        }
      }
      if (lastDecision[seat] != null) stats.maxActionsBetweenOwnDecisions = Math.max(stats.maxActionsBetweenOwnDecisions, matchDecisionCount - lastDecision[seat] - 1);
      lastDecision[seat] = matchDecisionCount;
      matchDecisionCount++; stats.decisions++; bump(stats.actionTypes, action.type);
      assert.deepEqual(E.act(g, seat, action), { ok: true });
      if (action.type === 'fold') foldAt[seat] = g.actions;
      if (caughtAtCap && g.phase === 'result' && g.result.reason === 'cap' && g.result.winners.includes(finalPid)) stats.caughtFinalAtCapStillWins++;
      if (mode === 'open') assert.ok(g.bets.every(b => b >= 1 && b <= 2));
    }
    checkCards(g);
    assert.equal(g.history.length, 4);
    if (mode === 'open') assert.equal(g.seats.reduce((sum, s) => sum + s.score, 0), 0, 'chips conserved');
    stats.matches++; stats.completedMatches++; if (g.winners.length > 1) stats.ties++;
    matchActions.push(matchDecisionCount);
    g.seats.forEach((s, pid) => {
      for (const b of [stats.policies[policies[pid]], stats.seats[pid]]) {
        b.scoreTotal += s.score;
        if (g.winners.includes(pid)) { b.matchWinCredit += 1 / g.winners.length; b.matchWinnerAppearances++; }
      }
      const key = policies[(pid + 3) % 4] + ' -> ' + policies[pid] + ' -> ' + policies[(pid + 1) % 4];
      if (!stats.adjacency[key]) stats.adjacency[key] = { seatMatches: 0, scoreTotal: 0, matchWinCredit: 0 };
      const a = stats.adjacency[key];
      a.seatMatches++; a.scoreTotal += s.score;
      if (g.winners.includes(pid)) a.matchWinCredit += 1 / g.winners.length;
    });
  }
  function summarize(b) {
    b.meanScore = b.scoreTotal / b.seatMatches;
    b.fractionalWinShare = b.matchWinCredit / b.seatMatches;
    b.anyWinRate = b.matchWinnerAppearances / b.seatMatches;
    b.falsePlayRate = b.plays ? b.falsePlays / b.plays : null;
    b.meanCardsPerPlay = b.plays ? b.cardsPlayed / b.plays : null;
  }
  Object.values(stats.policies).forEach(summarize); stats.seats.forEach(summarize);
  Object.values(stats.adjacency).forEach(a => { a.meanScore = a.scoreTotal / a.seatMatches; a.fractionalWinShare = a.matchWinCredit / a.seatMatches; });
  stats.capRate = stats.capHands / stats.hands;
  stats.tieRate = stats.ties / stats.matches;
  stats.actionsPerMatch = { mean: stats.decisions / stats.matches, median: percentile(matchActions, .5), p95: percentile(matchActions, .95), max: Math.max(...matchActions) };
  stats.actionsPerHand = { mean: handActions.reduce((a, b) => a + b, 0) / handActions.length, median: percentile(handActions, .5), p95: percentile(handActions, .95), max: Math.max(...handActions) };
  return stats;
}

const results = {
  schema: 1,
  kind: 'synthetic deterministic policy simulation; not human feedback',
  generatedAt: new Date().toISOString(),
  engineSha256: crypto.createHash('sha256').update(fs.readFileSync(path.join(__dirname, 'engine.js'))).digest('hex'),
  seedCount,
  policyDefinitions: {
    balanced: 'Straight: prefer pure honest plays, bluff only when out of target/wild cards, probabilistic public-only challenges. Open: expose stronger card70%, compare own sum with public strongest card plus coarse hidden prior, check/raise/match/fold.',
    truth: 'Straight: truthful available cards first, otherwise forced pure bluff; never challenge, accepts final claims. Open: same check/match behavior as call.',
    aggressive: 'Straight: higher challenge rate and35% pure bluff when available. Open: always expose stronger card, more bluff raises/calls.',
    random: 'Uniform/coin-based legal action and card choices, with separate RNG.',
    'always-call': 'Straight: challenge every available claim. Open: check/match alias.',
    fold: 'Open: check while free, always fold facing the only raise; pre-raise fold removed as dominated. This policy does not fold at an all-check table.',
    call: 'Open: always check before a raise, always match after; never raises.',
    check: 'Alias of check/match call policy: a check is not legal when facing a raise. Not counted as an independent strategy.'
  },
  methodology: {
    seeds: `integer seeds0 through${seedCount - 1}`,
    rotations: 'All UNIQUE lineup permutations for each identical deal seed: four distinct policies24,3+1 policies4, homogeneous1. This controls both physical seat and neighbor order. First player also rotates every round by rule. Repeated seeds across lineups are paired comparisons, not independent new deals.',
    randomness: 'One private engine deal stream; one independent policy stream per seat. Bots receive a detached view with no replay seed, stock or hidden opponents. Simulation alone inspects internal state for invariants and outcome metrics.',
    wins: 'Tied match winners receive fractional credit1/tie-size. anyWinRate also reports inclusive tied wins. Per-policy rate divides by seat appearances, not group count.',
    actionCounts: 'Decision counts include exposure and final response, exclude explicit between-round Continue. There are exactly4 completed hands per match.',
    downtime: 'No match elimination by rule. Open Tab folds wait until the current hand ends; action-distance metrics are not seconds or human engagement.',
    limits: 'Finite naive policies, not equilibrium search or proof of dominance. Unique permutations average adjacency but do not make the underlying neighbor sensitivity disappear. No measured fun, teaching success, human pacing or market demand.'
  },
  scenarios: []
};
for (const [mode, name, lineup] of scenarios) {
  const stats = runScenario(mode, name, lineup);
  results.scenarios.push(stats);
  console.log(`${mode}/${name}: ${stats.completedMatches}/${stats.matches} complete; cap=${(100 * stats.capRate).toFixed(2)}%; decisions/hand=${stats.actionsPerHand.mean.toFixed(2)}; ties=${(100 * stats.tieRate).toFixed(1)}%`);
}
results.totals = {
  matches: results.scenarios.reduce((n, s) => n + s.matches, 0),
  completedMatches: results.scenarios.reduce((n, s) => n + s.completedMatches, 0),
  hands: results.scenarios.reduce((n, s) => n + s.hands, 0),
  decisions: results.scenarios.reduce((n, s) => n + s.decisions, 0)
};
fs.writeFileSync(path.join(__dirname, 'simulation-results.json'), JSON.stringify(results, null, 2) + '\n');
console.log(JSON.stringify(results.totals));
