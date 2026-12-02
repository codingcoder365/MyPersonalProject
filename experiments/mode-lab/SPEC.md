# Mode lab contract, revision 2

These are isolated hypotheses, not replacement Unity rules. Four seats; 1–4 human seats in local pass-and-play, clearly labeled bots elsewhere. Existing Windows export is the actual baseline; this lab does not claim parity with the old JavaScript prototype. Four rounds, rotating first seat, no match elimination. Highest score wins, ties allowed. Results require Continue, never a hidden timer. UI uses current project portraits/fonts, no new generated art.

## Straight Face

20 cards: 6 Kings, 6 Queens, 6 Aces, 2 wild Jokers; 5 per player; public fixed target rank per round. Play 1–2 cards claiming target, or challenge the previous play. Playing accepts the previous play. Hands **persist** through challenges. If challenged: any wrong rank means caught liar loses 1 point and takes the challenged cards back; otherwise caller loses 1 point and the truthful cards stay discarded. The caller's turn is consumed; next clockwise seat plays. Previous accepted plays cannot be challenged again.

Empty-hand claims must be accepted or challenged by the next player. Accepted/truthful final claim wins the round for +3; a truthful challenged finish also costs caller 1. A false finish returns cards, costs liar 1, and play continues. No other way to skip a final claim. After 24 actions (including challenges), resolve any outstanding final claim first; otherwise smallest hand wins +3, tied smallest hands each get +3. Four rounds rotate starting seat. Scores can go negative. Make cap and tiebreak visible. Hypothesis: retaining progress and a visible bounded penalty feels fairer while false cards still need shedding.

## Open Tab

Not Hold'em: use this working title instead of suggesting familiar Poker rules that do not apply. Deal each seat 2 standard cards (Ace14, King13, Queen12, Jack11); higher **sum** wins. Ante 1 each round. Each player chooses one card to expose; choices remain concealed until all four choose. One short betting round follows, first seat rotates.

Before a raise: Check (stay at 1) or Raise (to 2 total; only one raise per round). Fold is intentionally unavailable here because free Check preserves every option and is strictly better. After a raise: Match (add 1) or Fold (lose what was committed). A raise requeues every other remaining player, including earlier checkers. One remaining player wins immediately. Otherwise reveal active hands and highest total wins the pot. Split ties in whole chips, odd chips clockwise from the first seat. No random punishment, no separate elimination roll; losing/folding costs exactly the visible committed chips. Scores are cumulative net chips, initial zero, permitted negative; a fresh equal two-chip spending limit each round prevents elimination. Four rounds. Folded/private cards stay hidden in public views, even at uncontested results. Hypothesis: choosing what to show creates a readable bluff without requiring poker-hand memorization.

## Shared code API

`engine.js` classic UMD: `window.RacketLab` and `module.exports`. Node and `file://` supported. No dependencies. Replay seeds belong to the local lab setup, not per-seat bot views; this pass-and-play experiment does not claim production multiplayer security.

- `create({ mode:'straight'|'open', seed:123, humans:1 })` returns internal state, four named seats (You/Rook, Lou, Vex, Tony). Human count 1–4; UI supplies player labels if needed.
- `view(state, seat)` returns a detached JSON-safe view: `mode, round, rounds:4, phase, turn, seats, hand, target, last, legal, message, result, winners, actionsRemaining`. Never expose another hidden hand or pending claim truth, internal RNG, stock or future deal.
- `seats`: `{id,name,human,score,count,openCard,bet,folded,ready}`. Scores net points/chips. Cards `{id,rank,suit,label}`; Straight rank K/Q/A/Joker, Open rank numeric2–14. `hand` only requesting seat's own cards. Public results may include correctly revealed cards. `last` contains only claimant id/count until resolution. `legal` only current seat's legal actions.
- Phases: `play` (Straight), `expose` / `bet` (Open), `result` (between rounds), `over`.
- `act(state, seat, action)` mutates only on legal action, returns `{ok:true}` or `{ok:false,error}`. Actions: `{type:'play',indices:[0,1]}`, `{type:'call'}`, `{type:'accept'}`, `{type:'expose',index:0}`, `{type:'check'}`, `{type:'raise'}`, `{type:'match'}`, `{type:'fold'}`, `{type:'continue'}`. Continue allowed at result, begins next round or transitions over after fourth; UI calls explicitly. Invalid actions leave state unchanged.
- Legal descriptors `{type,label,...}`; play includes `min:1,max:2`, expose requires index. UI may derive its card picking from mode/type.
- `bot(view, random, policy='balanced')` returns legal action; accepts **view only**, never internal state. `random` supplied separately from game RNG. Export `rng(seed)` for deterministic policy tests. Policy names and metrics may be extended by engine author; document them.
- Engine exports any helper evaluator explicitly for tests. Include deterministic completion, invalid-action atomicity, private views, ties, final-claim response/cap, raise requeue, hidden exposure commits, card conservation and bot-policy legality tests.

## UI and evidence

Start screen: two candidate cards with one-sentence hook, 1–4 humans, reproducible seed, concise rules/example on demand. Solo plays against 3 visibly named bots. Hotseat requires a neutral handoff/Ready screen hiding all private cards before the next human acts. Hide human cards during bot turns. Bots advance with bounded animation delay; provide pause/step for inspection. Result shows what happened, exact score change and next round; completion offers replay and local feedback export. Exports clearly marked synthetic or human-entered, never a fabricated user score.

All files remain in experiments/mode-lab. Engine author owns engine.js, engine.test.cjs, simulate.cjs, simulation-results.json. UI author owns index.html, style.css, app.js. Root owns integration/browser tests, packaging and baseline/reliability docs. No Assets changes or Unity mode rename in this experiment.
