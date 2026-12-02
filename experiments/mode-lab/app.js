(function () {
  'use strict';
  var E = window.RacketLab, app = document.getElementById('app'), sheet = document.getElementById('sheet');
  var config = { mode: 'open', humans: 1, seed: 123 }, game = null, unlocked = null, selection = [], paused = false;
  var hold = false, timer = null, epoch = 0, botRandom, log = [], feedback = [], error = '', startedAt = null;
  var portraits = ['Rook', 'LuckyLou', 'MadameVex', 'BigTony'];
  var rankNames = { K: 'Kings', Q: 'Queens', A: 'Aces' };
  function esc(s) { return String(s == null ? '' : s).replace(/[&<>"']/g, function (c) { return ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]; }); }
  function title() { return config.mode === 'straight' ? 'Straight Face' : 'Open Tab'; }
  function name(pid) { return pid < config.humans ? (config.humans === 1 ? 'You' : 'Player ' + (pid + 1)) : ['Rook', 'Lou', 'Vex', 'Tony'][pid]; }
  function signed(n) { return n > 0 ? '+' + n : String(n); }
  function publicText(text) { return String(text || '').replace(/You \/ Rook|\bLou\b|\bVex\b|\bTony\b/g, function (part) { return name(['You / Rook', 'Lou', 'Vex', 'Tony'].indexOf(part)); }); }
  function button(act, label, cls, disabled, extra) { return '<button type="button" data-act="' + act + '" class="' + (cls || '') + '"' + (disabled ? ' disabled' : '') + (extra || '') + '>' + label + '</button>'; }
  function suit(s) {
    var paths = { H: '<path d="M16 29C10 22 1 17 1 9A8 8 0 0116 5 8 8 0 0131 9C31 17 22 22 16 29Z"/>', D: '<path d="M16 1 30 16 16 31 2 16Z"/>', C: '<circle cx="16" cy="9" r="8"/><circle cx="8" cy="20" r="8"/><circle cx="24" cy="20" r="8"/><path d="M14 19h4l4 13H10Z"/>', S: '<path d="M16 1C12 7 1 12 1 21a8 8 0 0014 5l-4 6h10l-4-6a8 8 0 0014-5C31 12 20 7 16 1Z"/>' };
    return '<svg viewBox="0 0 32 34" aria-hidden="true">' + (paths[s] || '<path d="m16 1 4 10 11 1-8 7 3 11-10-6-10 6 3-11-8-7 11-1Z"/>') + '</svg>';
  }
  function card(c, opts) {
    opts = opts || {};
    if (!c) return '<span class="card back ' + (opts.compact ? 'compact' : '') + '" aria-label="Face-down card"></span>';
    var rank = typeof c.rank === 'number' ? ({ 11: 'J', 12: 'Q', 13: 'K', 14: 'A' })[c.rank] || c.rank : c.rank;
    var joker = rank === 'Joker', label = joker ? 'Joker, wild' : rank + (c.suit ? ' of ' + ({ C: 'clubs', D: 'diamonds', H: 'hearts', S: 'spades' })[c.suit] : '');
    var tag = opts.index != null ? 'button' : 'span', cls = 'card ' + (joker ? 'joker ' : '') + (c.suit === 'D' || c.suit === 'H' ? 'red ' : '') + (opts.compact ? 'compact ' : '') + (opts.index != null ? 'pick ' : '') + (opts.selected ? 'selected' : '');
    return '<' + tag + ' class="' + cls + '" aria-label="' + esc(label) + '"' + (opts.index != null ? ' type="button" data-act="pick" data-index="' + opts.index + '" aria-pressed="' + !!opts.selected + '"' : '') + '><span class="rank">' + (joker ? '★' : esc(rank)) + '</span>' + suit(c.suit) + '<span class="card-word">' + (joker ? 'JOKER' : c.suit ? '' : rankNames[c.rank] || '') + '</span><span class="rank corner">' + (joker ? '★' : esc(rank)) + '</span></' + tag + '>';
  }
  function stopTimer() { clearTimeout(timer); timer = null; }
  function announce(s) { document.getElementById('announcement').textContent = s; }
  function setup() {
    stopTimer();
    app.innerHTML = '<section class="setup"><header class="brand"><span class="brand-mark">THE RACKET</span><span class="chip">Local mode lab</span></header><div class="setup-intro"><p class="eyebrow">Same shady company. Two new bets.</p><h1>Keep a straight face.</h1><p>Try two small experiments. Four rounds. Everyone stays in. The highest score wins.</p></div><div class="mode-grid">' +
      '<button class="mode-card ' + (config.mode === 'straight' ? 'active' : '') + '" data-act="mode-straight" aria-pressed="' + (config.mode === 'straight') + '"><span class="eyebrow">Bluff &amp; shed</span><h2>Straight Face</h2><p>Lose the cards.<br>Keep your nerve.</p><img src="assets/LuckyLou.png" alt=""></button>' +
      '<button class="mode-card ' + (config.mode === 'open' ? 'active' : '') + '" data-act="mode-open" aria-pressed="' + (config.mode === 'open') + '"><span class="eyebrow">Show one. Bet small.</span><h2>Open Tab</h2><p>Two cards.<br>One readable bluff.</p><img src="assets/MadameVex.png" alt=""></button></div><div class="setup-summary"><p>' + (config.mode === 'straight' ? 'Claim the table rank with 1–2 cards. A wrong challenge costs 1 point; finishing your hand earns 3.' : 'Add your two card values. Choose one to show, then check or raise. Risk at most 2 chips per round.') + '</p>' + button('rules', 'How to play', 'small') + '</div><div class="setup-options"><label class="field"><span>People on this device</span><select id="humans">' + [1, 2, 3, 4].map(function (n) { return '<option value="' + n + '"' + (n === config.humans ? ' selected' : '') + '>' + n + (n === 1 ? ' · solo + 3 bots' : ' · pass & play' + (n < 4 ? ' + bots' : '')) + '</option>'; }).join('') + '</select></label><label class="field"><span>Replay seed</span><input id="seed" class="seed" type="number" min="0" max="4294967295" step="1" value="' + config.seed + '"></label>' + button('seed', 'Shuffle seed', 'small') + button('start', 'Deal me in', 'primary setup-start') + '</div>' + (error ? '<p role="alert" class="error">' + esc(error) + '</p>' : '') + '<p class="fine setup-foot">An isolated rules experiment, not an update to the Unity game. No account, microphone or internet needed. Bots are labeled; feedback stays on this device until you export it.</p></section>';
  }
  function readSetup() {
    var h = document.getElementById('humans'), s = document.getElementById('seed');
    if (h) config.humans = Number(h.value);
    if (s) { var n = Number(s.value); if (s.value.trim() === '' || !Number.isInteger(n) || n < 0 || n > 4294967295) { error = 'Choose a whole-number seed from 0 to 4294967295.'; return false; } config.seed = n; }
    error = ''; return true;
  }
  function start() {
    if (!readSetup()) { setup(); return; }
    epoch++; stopTimer(); game = E.create(config); botRandom = E.rng((config.seed ^ 0x65a1b992) >>> 0);
    unlocked = null; selection = []; hold = false; paused = false; log = []; feedback = []; error = ''; startedAt = new Date().toISOString();
    render();
  }
  function roster(v) { return '<div class="roster" aria-label="Players and scores">' + v.seats.map(function (s) { return '<div class="seat' + (v.turn === s.id && !hold ? ' active' : '') + (s.folded ? ' folded' : '') + '"><img class="avatar" src="assets/' + portraits[s.id] + '.png" alt=""><div class="seat-copy"><span class="seat-name">' + name(s.id) + '</span><span class="seat-role">' + (s.human ? 'Human' : 'Bot') + '</span><div class="seat-detail">' + (v.mode === 'straight' ? s.count + ' cards' : s.folded ? 'Folded · paid ' + s.bet : 'Paid ' + s.bet) + '</div></div><strong class="score" aria-label="' + s.score + ' ' + (v.mode === 'straight' ? 'points' : 'net chips') + '">' + signed(s.score) + '</strong></div>'; }).join('') + '</div>'; }
  function publicCards(groups) { return '<div class="reveals">' + (groups || []).map(function (g) { return '<div class="reveal-group"><span class="fine">' + name(g.pid) + (g.total != null ? ' · ' + g.total + ' total' : '') + '</span><div class="reveal-cards">' + g.cards.map(function (c) { return card(c, { compact: true }); }).join('') + '</div></div>'; }).join('') + '</div>'; }
  function resolution(v) {
    var r = v.lastResolution;
    return '<p class="eyebrow">Cards on the table</p><h2>' + (r.truthful ? 'A straight face.' : 'Caught bluffing.') + '</h2>' + publicCards(r.revealed) + '<p class="table-sub">' + name(r.loser) + ' ' + (r.loser === 0 && config.humans === 1 ? 'lose' : 'loses') + ' 1 point.' + (r.truthful ? ' The truthful cards stay out.' : ' The challenged cards go back.') + '</p>';
  }
  function table(v) {
    if (v.phase === 'over') return '<p class="eyebrow">Four rounds. No one left behind.</p><h2>' + v.winners.map(name).join(' & ') + (v.winners.length > 1 ? ' share the win.' : (v.winners[0] === 0 && config.humans === 1 ? ' win.' : ' wins.')) + '</h2><div class="final-scores">' + v.seats.slice().sort(function (a, b) { return b.score - a.score || a.id - b.id; }).map(function (s, i) { return '<div class="final-row"><span>' + (i + 1) + '</span><img class="avatar" src="assets/' + portraits[s.id] + '.png" alt=""><span>' + name(s.id) + '<small class="seat-role"> ' + (s.human ? 'Human' : 'Bot') + '</small></span><b>' + signed(s.score) + '</b></div>'; }).join('') + '</div><p class="table-foot">' + (v.mode === 'straight' ? 'Points' : 'Net chips, including every ante') + ' · Seed ' + config.seed + '</p>';
    if (v.phase === 'result') { var r = v.result; return '<p class="eyebrow">Round ' + v.round + ' settled</p><h2>' + r.winners.map(name).join(' & ') + (r.winners.length > 1 ? ' share it.' : (r.winners[0] === 0 && config.humans === 1 ? ' take it.' : ' takes it.')) + '</h2>' + publicCards(r.revealed) + '<p class="table-sub">' + esc(publicText(r.message)) + '</p><div class="result-delta">' + r.scoreChanges.map(function (n, i) { return '<span class="' + (n > 0 ? 'positive' : n < 0 ? 'negative' : '') + '">' + name(i) + ' ' + signed(n) + '</span>'; }).join('') + '</div><p class="table-foot">Round changes' + (v.mode === 'open' ? ' include the ante and all bets.' : '. No one is eliminated.') + '</p>'; }
    if (hold && v.lastResolution) return resolution(v);
    if (v.mode === 'straight') return '<p class="eyebrow">Everyone claims</p><div class="table-title">' + rankNames[v.target] + '</div>' + (v.last ? '<div class="claim-pile">' + Array.from({ length: v.last.count }, function () { return card(null, { compact: true }); }).join('') + '</div><p class="table-sub"><b>' + name(v.last.pid) + '</b> claimed ' + v.last.count + ' ' + rankNames[v.target].toLowerCase() + '.' + (v.seats[v.last.pid].count === 0 ? ' Empty hand — final challenge!' : '') + '</p>' : '<p class="table-sub">Target rank + Jokers are truthful.<br>Any other rank is a bluff.</p>') + '<p class="table-foot">' + v.actionsRemaining + '/' + v.actionLimit + ' actions left · Fewest cards wins at the limit</p>';
    return '<p class="eyebrow">' + (v.phase === 'expose' ? 'Choose what they see' : 'Higher two-card total wins') + '</p><div class="open-cards">' + v.seats.map(function (s) { return '<div class="open-slot' + (s.folded ? ' folded' : '') + '"><span class="fine">' + name(s.id) + '</span>' + card(s.openCard, { compact: true }) + '<span class="fine">' + (v.phase === 'expose' ? s.ready ? 'Chosen' : 'Choosing…' : s.folded ? 'Folded' : '+' + '?' + ' hidden') + '</span></div>'; }).join('') + '</div><p class="table-sub"><b>Pot ' + v.pot + '</b> · ' + (v.phase === 'expose' ? 'All choices reveal together.' : v.raised ? 'Raised. Match 1 or fold.' : 'Check for free, or raise by 1.') + '</p>';
  }
  function privatePanel(v) {
    if (v.phase === 'over') return '<div class="handoff"><p>How did the decisions feel?</p><div class="actions">' + button('feedback', 'Leave feedback', 'primary') + button('replay', 'Replay seed ' + config.seed, '') + '</div><div class="row">' + button('export', 'Export local record', 'quiet small') + button('setup', 'Try another mode', 'quiet small') + '</div></div>';
    if (v.phase === 'result') return '<div class="handoff"><p>' + (v.round < v.rounds ? 'Next round: ' + name(v.round % 4) + ' acts first.' : 'All four rounds are complete.') + '</p>' + button('continue', v.round < v.rounds ? 'Deal round ' + (v.round + 1) : 'See final scores', 'primary') + '</div>';
    if (hold) return '<div class="handoff"><p>Progress stays. Only the challenged play resolves.</p>' + button('resolve', 'Keep playing', 'primary') + '</div>';
    var current = v.seats[v.turn];
    if (!current.human) return '<div class="handoff"><div class="bot-state"><span class="thinking"></span><h2>' + name(v.turn) + ' · bot</h2></div><p>' + (paused ? 'Paused. Step advances one bot action.' : v.phase === 'expose' ? 'Choosing a card to show…' : 'Considering the public table…') + '</p>' + button('step', 'Step one bot action', 'small') + '</div>';
    if (unlocked !== v.turn) return '<div class="handoff"><p class="eyebrow">Private handoff</p><h2>Pass to ' + name(v.turn) + '</h2><p>Other players, look away.</p>' + button('ready', 'Ready — show my hand', 'primary') + '</div>';
    var own = E.view(game, v.turn), legal = own.legal, canPick = legal.some(function (a) { return a.type === 'play' || a.type === 'expose'; });
    var hint = v.mode === 'straight' ? (legal.some(function (a) { return a.type === 'accept'; }) ? 'Final claim: accept or challenge.' : 'Pick 1–2. Playing accepts the last claim.') : v.phase === 'expose' ? 'Pick one to show. Both count toward your total.' : 'Your total: ' + E.total(own.hand) + ' · already paid ' + current.bet;
    return '<div class="private-title"><h2>' + name(v.turn) + ' · your hand</h2>' + button('hide', 'Hide', 'quiet small') + '</div><p class="private-hint">' + hint + '</p><div class="hand">' + own.hand.map(function (c, i) { return card(c, canPick ? { index: i, selected: selection.indexOf(i) >= 0 } : {}); }).join('') + '</div><div class="actions">' + legal.map(function (a) {
      if (a.type === 'play') return button('play', 'Claim ' + (selection.length || '1–2') + ' ' + rankNames[v.target].toLowerCase() + '<small>Target + Jokers = truth</small>', 'primary', selection.length < a.min || selection.length > a.max);
      if (a.type === 'call') return button('call', 'Call bluff<small>Wrong call: you lose 1</small>', 'danger');
      if (a.type === 'accept') return button('accept', 'Accept finish<small>' + name(v.last.pid) + ' earns 3</small>', 'primary');
      if (a.type === 'expose') return button('expose', 'Show selected card<small>Locks in your choice</small>', 'primary', selection.length !== 1);
      if (a.type === 'check') return button('check', 'Check<small>Pay 0 · stay at 1</small>', 'primary');
      if (a.type === 'raise') return button('raise', 'Raise<small>Pay 1 · total 2</small>', 'gold');
      if (a.type === 'match') return button('match', 'Match<small>Pay 1 · total 2</small>', 'primary');
      if (a.type === 'fold') return button('fold', 'Fold<small>Lose the ' + current.bet + ' already paid</small>', 'danger');
      return '';
    }).join('') + '</div>';
  }
  function render() {
    stopTimer(); if (!game) { setup(); return; }
    var v = E.view(game, -1);
    if (config.humans === 1 && v.turn === 0 && !hold && unlocked !== 'hidden') unlocked = 0;
    app.innerHTML = '<section class="game" data-phase="' + v.phase + '"><header class="game-head"><div><p class="eyebrow">Mode lab · Round ' + v.round + ' / ' + v.rounds + '</p><h1>' + title() + '</h1></div><nav class="head-buttons" aria-label="Game controls">' + button('rules', 'Rules', 'quiet small') + button('pause', paused ? 'Resume bots' : 'Pause bots', 'small', v.phase === 'over') + button('options', 'Options', 'small') + '</nav></header>' + roster(v) + '<section class="table" aria-label="Public table">' + table(v) + '</section><section class="private-panel" aria-label="Your actions">' + (error ? '<p class="error" role="alert">' + esc(error) + '</p>' : '') + privatePanel(v) + '</section></section>';
    schedule(v);
  }
  function schedule(v) {
    stopTimer();
    if (paused || hold || document.hidden || sheet.open || v.turn < 0 || v.seats[v.turn].human) return;
    var ticket = epoch, turn = v.turn;
    timer = setTimeout(function () { timer = null; if (ticket !== epoch || paused || hold || document.hidden || sheet.open || !game) return; var current = E.view(game, -1); if (current.turn === turn && current.phase !== 'result') botStep(); }, 1050);
  }
  function doAction(pid, action, source) {
    if (!game) return;
    stopTimer(); var before = E.view(game, -1), answer = E.act(game, pid, action);
    if (!answer.ok) { error = answer.error; paused = true; render(); return; }
    log.push({ at: new Date().toISOString(), round: before.round, seat: pid, source: source, action: action.type, count: action.indices ? action.indices.length : undefined });
    if (log.length > 600) log.shift();
    unlocked = null; selection = []; error = '';
    var after = E.view(game, -1); hold = !!after.lastResolution && after.phase !== 'result' && after.phase !== 'over';
    if (after.lastResolution) log.push({ round: after.round, publicResolution: after.lastResolution });
    if (after.phase === 'result') log.push({ round: after.round, publicResult: after.result });
    announce(publicText(hold ? after.lastResolution.message : after.message)); render();
  }
  function botStep() {
    if (!game || hold || sheet.open || document.hidden) return;
    var v = E.view(game, -1); if (v.turn < 0 || v.seats[v.turn].human) return;
    var action = E.bot(E.view(game, v.turn), botRandom, 'balanced');
    if (!action) { error = 'Bot has no legal action. Export this record to inspect it.'; paused = true; render(); return; }
    doAction(v.turn, action, 'bot');
  }
  function rules() {
    var straight = config.mode === 'straight';
    var content = straight ? '<ol><li><b>Claim the table rank.</b> Pick 1–2 cards. Target cards and Jokers are true; any other rank makes the whole claim a bluff.</li><li><b>Play or call the last bluff.</b> Playing accepts it. Caught liar: −1 and takes those cards back. Truth: caller −1; cards stay out. A call uses your turn. Other progress stays.</li><li><b>Empty hand earns +3.</b> The next player must accept or call your final claim. Four rounds; highest score wins.</li></ol><div class="example"><div class="example-cards">' + card({ rank: 'K' }, { compact: true }) + card({ rank: 'Q' }, { compact: true }) + '</div><p>Claiming <b>Kings</b>?<br>K + Q is a bluff. If called: −1, take both back.</p></div><div class="example"><div class="example-cards">' + card({ rank: 'K' }, { compact: true }) + card({ rank: 'Joker' }, { compact: true }) + '</div><p>K + Joker is <b>true</b>.<br>If called: caller −1. Both cards stay out.</p></div><p class="rules-foot">Full deck: 6 Kings + 6 Queens + 6 Aces + 2 Jokers. Five cards each. At 24 actions, fewest cards wins +3; ties each get +3. Resolve a final claim first. Scores may go negative; nobody sits out.</p>' : '<ol><li><b>Two cards, higher sum.</b> Everyone antes 1 chip. Choose one card to show; all choices reveal together. Your other card stays private.</li><li><b>One small betting round.</b> Check costs nothing. Raise adds 1, for 2 total. Only one raise; everyone else must then match 1 or fold, even if they checked earlier.</li><li><b>Win the pot.</b> Higher total wins among players still in. If everyone else folds, you win without revealing. Four rounds; highest net chips wins.</li></ol><div class="example"><div class="example-cards">' + card({ rank: 12, suit: 'H' }, { compact: true }) + card({ rank: 7, suit: 'S' }, { compact: true }) + '</div><p>Queen 12 + 7 = <b>19</b></p></div><div class="example"><div class="example-cards">' + card({ rank: 11, suit: 'C' }, { compact: true }) + card({ rank: 9, suit: 'D' }, { compact: true }) + '</div><p>Jack 11 + 9 = <b>20. This hand wins.</b></p></div><p class="rules-foot">This is not Hold’em. No pairs, straights or suits to memorize. A=14, K=13, Q=12, J=11. Fold loses only what you already paid; max 2 per round. Ties split the pot; odd chips go clockwise from the first seat. Scores can go negative; everyone gets the same spending limit each round.</p>';
    openSheet('How to play ' + title(), '<div class="rules">' + content + '</div>');
  }
  function openSheet(heading, body) { stopTimer(); sheet.innerHTML = '<header class="dialog-head"><h2 id="sheet-title">' + heading + '</h2>' + button('close', 'Close', 'small') + '</header>' + body; if (!sheet.open) sheet.showModal(); }
  function closeSheet() { sheet.close(); if (game) schedule(E.view(game, -1)); }
  sheet.addEventListener('close', function () { if (game) schedule(E.view(game, -1)); });
  function exportRecord() {
    var record = { schema: 'racket-mode-lab-feedback-v1', prototype: 'Isolated experiment; not Unity baseline', config: Object.assign({}, config), startedAt: startedAt, exportedAt: new Date().toISOString(), evidence: 'Local actions include labeled human inputs and simulated bot policy decisions. Feedback is human-entered, not inferred.', publicView: game ? E.view(game, -1) : null, publicActions: log, feedback: feedback };
    var url = URL.createObjectURL(new Blob([JSON.stringify(record, null, 2)], { type: 'application/json' })), a = document.createElement('a');
    a.href = url; a.download = 'racket-' + config.mode + '-' + config.seed + '-feedback.json'; document.body.appendChild(a); a.click(); a.remove(); setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
  }
  function feedbackForm() { openSheet('How did it feel?', '<form id="feedback" class="feedback"><p class="fine">Your own impressions only. Nothing is sent anywhere.</p><div class="feedback-row"><label class="field"><span>Whose feedback?</span><select name="seat">' + Array.from({ length: config.humans }, function (_, i) { return '<option value="' + i + '">' + name(i) + '</option>'; }).join('') + '</select></label><label class="field"><span>Were your choices clear?</span><select name="clarity" required><option value="">Choose…</option><option>Yes</option><option>Mostly</option><option>No</option></select></label></div><div class="feedback-row"><label class="field"><span>Did your decisions matter?</span><select name="agency" required><option value="">Choose…</option><option value="1">1 · Not at all</option><option value="2">2</option><option value="3">3 · Sometimes</option><option value="4">4</option><option value="5">5 · A lot</option></select></label><label class="field"><span>Would you play another game?</span><select name="replay" required><option value="">Choose…</option><option>Yes</option><option>Maybe</option><option>No</option></select></label></div><label class="field"><span>One fun, unfair, or confusing moment (optional)</span><textarea name="moment" maxlength="1200" placeholder="What happened, and how did it feel?"></textarea></label><button class="primary" type="submit">Save on this device</button><p class="fine">Use Export to share the record yourself. Local storage may be unavailable in private browsing or file mode.</p></form>'); }
  document.addEventListener('submit', function (ev) {
    if (ev.target.id !== 'feedback') return; ev.preventDefault(); var f = new FormData(ev.target);
    var item = { evidenceType: 'human-entered', at: new Date().toISOString(), seat: Number(f.get('seat')), clarity: f.get('clarity'), agency: Number(f.get('agency')), replay: f.get('replay'), moment: String(f.get('moment') || '').slice(0, 1200) };
    feedback.push(item); var saved = false;
    try { var previous = JSON.parse(localStorage.getItem('racket-lab-feedback') || '[]'); if (!Array.isArray(previous)) previous = []; previous.push({ config: Object.assign({}, config), feedback: item }); localStorage.setItem('racket-lab-feedback', JSON.stringify(previous.slice(-40))); saved = true; } catch (_) {}
    openSheet('Feedback recorded', '<p>' + (saved ? 'Saved on this device.' : 'Kept for this session. Export it before closing this page.') + ' No data was sent.</p><div class="row wrap feedback-note">' + button('export', 'Export record', 'primary') + button('feedback', 'Another player’s feedback', '') + '</div>');
  });
  document.addEventListener('click', function (ev) {
    var b = ev.target.closest('[data-act]'); if (!b || b.disabled) return; var a = b.dataset.act;
    if (a === 'close') { closeSheet(); return; }
    if (a === 'rules') { if (!game) readSetup(); rules(); return; }
    if (a.indexOf('mode-') === 0) { readSetup(); config.mode = a.slice(5); error = ''; setup(); return; }
    if (a === 'seed') { readSetup(); config.seed = Math.floor(Math.random() * 4294967296); setup(); return; }
    if (a === 'start') { start(); return; }
    if (a === 'options') { openSheet('Table options', '<div class="option-list"><p class="fine">Seed ' + config.seed + ' · ' + config.humans + ' human' + (config.humans > 1 ? 's' : '') + ' · ' + (4 - config.humans) + ' bots</p>' + button('rules', 'Rules + worked example', '') + button('export', 'Export current record', '') + button('feedback', 'Give feedback now', '') + button('restart-confirm', 'Restart / change mode…', 'danger') + '</div>'); return; }
    if (a === 'restart-confirm') { openSheet('Leave this experiment?', '<p>Your current game will end. Export it first if you want to keep this run.</p><div class="row wrap feedback-note">' + button('export', 'Export record', '') + button('setup', 'Leave & change setup', 'danger') + '</div>'); return; }
    if (a === 'export') { exportRecord(); return; }
    if (a === 'feedback') { feedbackForm(); return; }
    if (a === 'setup') { epoch++; stopTimer(); game = null; hold = false; unlocked = null; selection = []; error = ''; if (sheet.open) sheet.close(); setup(); return; }
    if (a === 'replay') { if (sheet.open) sheet.close(); start(); return; }
    if (!game) return;
    var v = E.view(game, -1);
    if (a === 'pause') { paused = !paused; render(); return; }
    if (a === 'step') { paused = true; botStep(); return; }
    if (a === 'continue' && v.phase === 'result') { doAction(0, { type: 'continue' }, 'human'); return; }
    if (a === 'resolve' && hold) { hold = false; unlocked = null; render(); return; }
    if (v.turn < 0 || !v.seats[v.turn].human || hold) return;
    if (a === 'ready') { unlocked = v.turn; selection = []; render(); return; }
    if (a === 'hide') { unlocked = 'hidden'; selection = []; render(); return; }
    if (unlocked !== v.turn) return;
    var own = E.view(game, v.turn);
    if (a === 'pick') { var i = Number(b.dataset.index), pick = own.legal.find(function (l) { return l.type === 'play' || l.type === 'expose'; }); if (!pick || !Number.isInteger(i) || i < 0 || i >= own.hand.length) return; if (selection.indexOf(i) >= 0) selection = selection.filter(function (n) { return n !== i; }); else if (pick.max === 1) selection = [i]; else if (selection.length < pick.max) selection.push(i); render(); return; }
    if (!own.legal.some(function (l) { return l.type === a; })) return;
    var action = { type: a }; if (a === 'play') action.indices = selection.slice(); if (a === 'expose') action.index = selection[0]; doAction(v.turn, action, 'human');
  });
  document.addEventListener('visibilitychange', function () { if (document.hidden && game) { stopTimer(); paused = true; unlocked = 'hidden'; selection = []; render(); } });
  // Public-only diagnostics for local QA. No hidden cards, bot views, RNG or seed.
  window.RacketLabUI = Object.freeze({ snapshot: function () { return game ? E.view(game, -1) : null; } });
  if (!E) { app.innerHTML = '<section class="setup"><h1>Engine missing</h1><p>Keep engine.js beside index.html, then reopen this page.</p></section>'; return; }
  setup();
}());
