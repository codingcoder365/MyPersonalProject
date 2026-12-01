/* Liar's Den game engine. Runs in the browser or in Node. Pure game state: no DOM, no network. */
(function(root){
'use strict';
const E = {};
const rand = a => a[Math.floor(Math.random()*a.length)];
function shuffle(a){ for(let i=a.length-1;i>0;i--){ const j=Math.floor(Math.random()*(i+1)); const t=a[i]; a[i]=a[j]; a[j]=t; } return a; }
const T = {think:[900,1800], act:650, call:1100, reveal:2800, showdown:3800, spin:1700, result:2100, round:1000, stage:1100, allFold:1400, gap:450};

E.BOTS = [
  {name:'Lucky Lou', emoji:'🐀', bluff:.5, suspicion:.04, lines:{
    play:['Easy money.','Trust me, pal.','Read ’em and weep.','Honest as the day is long.'],
    call:['LIAR! I can smell it.','Nah. Nah nah nah. Liar.','You’re sweatin’, pal.'],
    caught:['…okay, bad lie.','Hey, worth a shot!','I was testin’ ya.'],
    survive:['HA! Still breathin’!','Lucky Lou, baby!','Can’t kill a rat.']}},
  {name:'Madame Vex', emoji:'🐍', bluff:.25, suspicion:.12, lines:{
    play:['Mmm. Obviously.','As foretold.','The cards told me so.'],
    call:['Darling, you’re lying.','How tragic. Liar.','I can see your soul, and it’s lying.'],
    caught:['A tiny fib. Hardly a crime.','Ugh. Fine.'],
    survive:['The spirits favor me.','Not today, sweetie.']}},
  {name:'Big Tony', emoji:'🐷', bluff:.65, suspicion:-.04, lines:{
    play:['Yeah. That’s what I got.','Don’t look at me like that.','Tony don’t lie.'],
    call:['You’re lyin’ to Tony?!','LIAR! I’m insulted.','Show me. Now.'],
    caught:['Ey, it was a joke!','Tony don’t wanna talk about it.'],
    survive:['Tony don’t go down like that.','Ha! Bulletproof.']}}
];
const HUMAN = {play:['Trust me.'], call:['LIAR!'], caught:['…okay, fair.'], survive:['Phew.','Still here, baby.','Not today.']};
E.AVATARS = ['🦝','🦊','🐸','🦉','🐙','🐔','🐱','🐺']; // the eight playable regulars; matches Core Content.Avatars
E.HOUSE = ['Place your lies, sinners.','The House always collects.','Nobody leaves this table clean.','Lie well, or lie down.','Every chamber has a story.','I love a good liar. I love a bad one more.'];
E.DEATH = ['…and that’s a wrap.','Should’ve told the truth.','See you downstairs.','The House collects.','Another soul for the jar.'];
E.DK = {K:'Kings', Q:'Queens', A:'Aces'}; E.D1 = {K:'King', Q:'Queen', A:'Ace'};
E.ICON = {K:'👑', Q:'💋', A:'♠️', J:'😈'};
E.SUITS = ['♣','♦','♥','♠'];
const RL = {11:'J',12:'Q',13:'K',14:'A'}, RNAME = {11:'Jack',12:'Queen',13:'King',14:'Ace'};
E.rl = r => RL[r] || String(r);
const one = r => RNAME[r] || String(r);
const many = r => r<=10 ? `${r}s` : `${RNAME[r]}s`;
E.STAGES = ['Pre-flop','The flop','The turn','The river'];
const SHOWN = [0,3,4,5];

// ---------- poker hand evaluation ----------
function evalAny(cs){
  const rs=cs.map(c=>c.r).sort((a,b)=>b-a), cnt={};
  rs.forEach(r=>cnt[r]=(cnt[r]||0)+1);
  const g=Object.keys(cnt).map(r=>[cnt[r],+r]).sort((x,y)=>y[0]-x[0]||y[1]-x[1]);
  const kick=k=>g.slice(k).map(x=>x[1]);
  let sh=0, fl=false;
  if(cs.length===5){
    fl=cs.every(c=>c.s===cs[0].s);
    if(g.length===5){ if(rs[0]-rs[4]===4) sh=rs[0]; else if(rs[0]===14 && rs[1]===5) sh=5; }
  }
  if(sh && fl) return [8,sh];
  if(g[0][0]===4) return [7,g[0][1],...kick(1)];
  if(g[0][0]===3 && g[1] && g[1][0]>=2) return [6,g[0][1],g[1][1]];
  if(fl) return [5,...rs];
  if(sh) return [4,sh];
  if(g[0][0]===3) return [3,g[0][1],...kick(1)];
  if(g[0][0]===2 && g[1] && g[1][0]===2) return [2,g[0][1],g[1][1],...kick(2)];
  if(g[0][0]===2) return [1,g[0][1],...kick(1)];
  return [0,...rs];
}
function cmpS(a,b){ const n=Math.max(a.length,b.length); for(let i=0;i<n;i++){ const d=(a[i]||0)-(b[i]||0); if(d) return d; } return 0; }
function bestHand(cards){
  const n=cards.length; if(!n) return [0]; if(n<=5) return evalAny(cards);
  let best=null;
  if(n===6){ for(let i=0;i<6;i++){ const s=evalAny(cards.filter((_,k)=>k!==i)); if(!best||cmpS(s,best)>0) best=s; } return best; }
  for(let i=0;i<n;i++) for(let j=i+1;j<n;j++){ const s=evalAny(cards.filter((_,k)=>k!==i&&k!==j)); if(!best||cmpS(s,best)>0) best=s; }
  return best;
}
function handName(s){
  const [k,a,b]=s;
  return ['', `a pair of ${many(a)}`, `${many(a)} and ${many(b)}`, `three ${many(a)}`, `a straight to the ${one(a)}`, 'a flush', `${many(a)} full of ${many(b)}`, `four ${many(a)}`, 'a straight flush'][k] || `${one(a)} high`;
}
E.bestHand=bestHand; E.handName=handName; E.cmpS=cmpS;
function newDeck(){ const d=[]; for(let s=0;s<4;s++) for(let r=2;r<=14;r++) d.push({r,s}); return d; }

// ---------- core ----------
const alive = G => G.players.filter(p=>p.alive);
function nextAlive(G,i){ let j=i; for(let k=0;k<4;k++){ j=(j+1)%4; if(G.players[j].alive) return j; } return i; }
function say(G,pid,t){ G.bubbles[pid]={t, n:++G.bn}; }
function fx(G,name){ G.fxs={name, n:++G.fn}; }
function wait(G,ms,k,extra){ G.wait=Object.assign({at:G.now+ms, k}, extra||{}); G.phase='busy'; }

E.create = function(mode, humans, now){
  const players=[];
  humans.slice(0,4).forEach((h,i)=>players.push({pid:i, name:h.name, emoji:h.emoji, human:true, key:h.key, bluff:0, suspicion:0, lines:HUMAN}));
  let b=0;
  while(players.length<4){ const bot=E.BOTS[b++]; players.push({pid:players.length, name:bot.name, emoji:bot.emoji, human:false, key:null, bluff:bot.bluff, suspicion:bot.suspicion, lines:bot.lines}); }
  players.forEach(p=>Object.assign(p,{alive:true, gun:{bullet:Math.floor(Math.random()*6), shots:0}, hand:[], truthPlayed:0, cowardUsed:false}));
  const G={mode, v:1, players, turn:0, phase:'busy', wait:null, scene:null, sceneId:0, msg:'Shuffling…', bubbles:{}, bn:0, fxs:null, fn:0,
           house:rand(E.HOUSE), over:false, result:null, deck:null, ph:null, pulls:[], after:null, pullDead:false, caller:-1, now};
  G.wait={at:now+T.round, k:'round', starter:Math.floor(Math.random()*4)};
  return G;
};
E.botify = function(G,pid,now){
  G.now=now; const p=G.players[pid]; if(!p||!p.human) return;
  const b=E.BOTS[pid%3]; p.human=false; p.name=p.name+' 🤖'; p.lines=b.lines; p.bluff=b.bluff; p.suspicion=b.suspicion; G.v++;
  if(checkOver(G)) return;
  if(G.phase==='turn' && G.turn===pid && !G.wait) G.wait={at:now+800, k:'bot'};
};
function checkOver(G){
  if(G.over) return true;
  const al=alive(G), humans=al.filter(p=>p.human).length;
  if(al.length<=1 || humans===0){
    G.over=true; G.phase='over'; G.wait=null; G.scene=null;
    const w = al.length===1 ? al[0] : null;
    G.result={winner: w ? w.pid : -1, name: w ? w.name : 'The House', emoji: w ? w.emoji : '😈'};
    G.msg = w ? `${w.name} is the last sinner standing.` : 'The House wins.';
    fx(G, 'end');
    return true;
  }
  return false;
}
function beginTurn(G){
  if(checkOver(G)) return;
  G.phase='turn';
  const p=G.players[G.turn];
  if(!p.human) G.wait={at:G.now+T.think[0]+Math.random()*(T.think[1]-T.think[0]), k:'bot'};
}
E.tick = function(G,now){
  G.now=now;
  if(G.over || !G.wait || now<G.wait.at) return false;
  const w=G.wait; G.wait=null;
  run(G,w); G.v++; return true;
};
function run(G,w){
  switch(w.k){
    case 'round': return G.mode==='deck' ? deckRound(G,w.starter) : pokerRound(G,w.starter);
    case 'bot': {
      const p=G.players[G.turn]; if(!p.alive) return;
      const a = G.mode==='deck' ? botDeck(G,p) : botPoker(G,p);
      const err=apply(G,p.pid,a);
      if(err){ // safety net: never let a bot stall the table
        if(G.mode==='deck') apply(G,p.pid, G.deck.last && G.deck.last.pid!==p.pid ? {type:'liar'} : {type:'play', idx:[0]});
        else apply(G,p.pid, G.ph.allin>=0 ? {type:'match'} : {type:'call'});
      }
      return;
    }
    case 'turn': return beginTurn(G);
    case 'deckReveal': return deckReveal(G);
    case 'pulls': return nextPull(G);
    case 'pullResult': return pullResult(G);
    case 'pullDone': return pullDone(G);
    case 'pokerNext': return pokerNext(G);
  }
}
E.act = function(G,pid,a,now){
  G.now=now;
  if(G.over) return 'The game is over.';
  const p=G.players[pid];
  if(!p || !p.human || !p.alive) return 'You’re not in this hand.';
  if(G.phase!=='turn' || G.turn!==pid) return 'Not your turn.';
  const err=apply(G,pid,a);
  if(!err) G.v++;
  return err || null;
};
function apply(G,pid,a){
  if(!a || typeof a!=='object' || typeof a.type!=='string') return 'Bad action.';
  return G.mode==='deck' ? deckApply(G,pid,a) : pokerApply(G,pid,a);
}

// ---------- shared: the revolver ----------
function nextPull(G){
  G.scene=null;
  while(G.pulls.length && !G.players[G.pulls[0].pid].alive) G.pulls.shift();
  if(checkOver(G)) return;
  if(!G.pulls.length){
    const a=G.after;
    if(a.k==='deck') return deckRound(G, G.players[a.from].alive ? a.from : nextAlive(G,a.from));
    return pokerRound(G, nextAlive(G,a.from));
  }
  const pl=G.pulls.shift(), p=G.players[pl.pid];
  let odds;
  if(G.mode==='deck'){ odds=`1 in ${6-p.gun.shots}`; G.pullDead = p.gun.shots===p.gun.bullet; }
  else { const b=pl.bullets; odds=`${b} of 8 loaded${b>=8?', jams 5% of the time':''}`; G.pullDead = Math.random() < (b>=8 ? .95 : b/8); }
  G.pullFull = G.mode==='poker' && pl.bullets>=8;
  G.scene={id:++G.sceneId, kind:'pull', pid:p.pid, why:pl.why, odds, stage:'spin'};
  G.msg=`${p.name} picks up the revolver…`;
  fx(G,'spin');
  wait(G, T.spin+Math.random()*600, 'pullResult');
}
function pullResult(G){
  const s=G.scene, p=G.players[s.pid], dead=G.pullDead;
  s.stage='result'; s.dead=dead; s.jam=G.pullFull && !dead; s.line = dead ? rand(E.DEATH) : '';
  if(dead){ p.alive=false; p.hand=[]; fx(G,'bang'); G.msg=`${p.name} is dead.`; }
  else { if(G.mode==='deck') p.gun.shots++; fx(G,'click'); G.msg=`${p.name} survives.`; }
  wait(G,T.result,'pullDone');
}
function pullDone(G){
  const s=G.scene, p=G.players[s.pid]; G.scene=null;
  if(!s.dead) say(G,p.pid,rand(p.lines.survive));
  wait(G,T.gap,'pulls');
}

// ---------- Liar's Deck ----------
const isTruth = (G,c) => c===G.deck.table || c==='J';
function deckRound(G,starter){
  const deck=shuffle([...Array(6).fill('K'),...Array(6).fill('Q'),...Array(6).fill('A'),'J','J']);
  G.players.forEach(p=>{ p.hand = p.alive ? deck.splice(0,5) : []; p.truthPlayed=0; });
  G.deck={table:rand(['K','Q','A']), last:null, pile:0, claims:[0,0,0,0]};
  G.turn=starter; G.house=rand(E.HOUSE); G.scene=null;
  G.msg=`New round. Everything played is supposedly ${E.DK[G.deck.table]}.`;
  fx(G,'deal');
  beginTurn(G);
}
function deckApply(G,pid,a){
  const p=G.players[pid], d=G.deck;
  if(a.type==='play'){
    if(!Array.isArray(a.idx)) return 'Bad action.';
    const idx=[...new Set(a.idx)].filter(i=>Number.isInteger(i) && i>=0 && i<p.hand.length);
    if(!p.hand.length) return 'You’re out of cards. You have to call it.';
    if(idx.length<1 || idx.length>3) return 'Play 1 to 3 cards.';
    idx.sort((x,y)=>y-x);
    const cards=idx.map(i=>p.hand.splice(i,1)[0]);
    p.truthPlayed += cards.filter(c=>isTruth(G,c)).length;
    d.last={pid, cards}; d.pile+=cards.length; d.claims[pid]+=cards.length;
    const claim=`${cards.length} ${cards.length===1 ? E.D1[d.table] : E.DK[d.table]}`;
    G.msg=`${p.name} played ${claim}. Allegedly.`;
    say(G,pid, p.human ? `${claim}.` : (Math.random()<.5 ? `${claim}. ${rand(p.lines.play)}` : `${claim}.`));
    fx(G,'card');
    G.turn=nextAlive(G,pid);
    wait(G,T.act,'turn');
    return null;
  }
  if(a.type==='liar'){
    if(!d.last || d.last.pid===pid) return 'There’s nothing to call yet.';
    const acc=G.players[d.last.pid];
    say(G,pid, p.human ? 'LIAR!' : rand(p.lines.call));
    G.msg=`${p.name} calls liar on ${acc.name}!`; fx(G,'call');
    G.caller=pid;
    wait(G,T.call,'deckReveal');
    return null;
  }
  return 'Bad action.';
}
function deckReveal(G){
  const d=G.deck, last=d.last, ci=G.caller;
  const lied=last.cards.some(c=>!isTruth(G,c)), loser = lied ? last.pid : ci;
  G.scene={id:++G.sceneId, kind:'deckReveal', accused:last.pid, caller:ci, cards:last.cards, truth:last.cards.map(c=>isTruth(G,c)), table:d.table, lied};
  fx(G, lied ? 'lie' : 'truth');
  if(lied && !G.players[last.pid].human) say(G,last.pid,rand(G.players[last.pid].lines.caught));
  G.pulls=[{pid:loser, why: lied ? 'got caught lying' : 'called it wrong'}];
  G.after={k:'deck', from:loser};
  wait(G,T.reveal,'pulls');
}
function botDeck(G,p){
  const d=G.deck, hand=p.hand, it=c=>isTruth(G,c);
  if(d.last && d.last.pid!==p.pid){
    if(!hand.length) return {type:'liar'};
    const myTruth=hand.filter(it).length + p.truthPlayed;
    const others=d.claims.reduce((s,v,i)=> i===p.pid ? s : s+v, 0);
    const maxP=8-myTruth;
    let pc;
    if(others>maxP) pc=1;
    else {
      pc=.16 + .13*(d.last.cards.length-1) + .4*(others/Math.max(1,maxP)) + p.suspicion;
      if(!hand.some(it)) pc+=.2;
      if(!G.players[d.last.pid].hand.length) pc+=.1;
      pc=Math.min(.92, Math.max(.05, pc));
    }
    if(Math.random()<pc) return {type:'liar'};
  }
  const ti=hand.map((c,i)=>it(c)?i:-1).filter(i=>i>=0), li=hand.map((c,i)=>!it(c)?i:-1).filter(i=>i>=0);
  let pick;
  if(ti.length && Math.random() > p.bluff*.35){
    pick=shuffle(ti).slice(0, 1+Math.floor(Math.random()*Math.min(3,ti.length)));
    if(li.length && pick.length<3 && Math.random()<p.bluff*.4) pick.push(rand(li));
  } else pick=shuffle(hand.map((_,i)=>i)).slice(0, Math.random()<.65 ? 1 : Math.min(2,hand.length));
  return {type:'play', idx:pick};
}

// ---------- Liar's Poker: Hold'em with bullets ----------
const activeIds = G => G.players.filter(p=>p.alive && !G.ph.folded[p.pid]).map(p=>p.pid);
function orderFrom(start, ids){ const out=[]; for(let k=0;k<4;k++){ const j=(start+k)%4; if(ids.includes(j)) out.push(j); } return out; }
function pokerRound(G,starter){
  const deck=shuffle(newDeck());
  const ph={deck, board:[], shown:0, stage:0, bets:[0,0,0,0], folded:[true,true,true,true], coward:[false,false,false,false], switched:[false,false,false,false], allin:-1, starter, queue:[]};
  G.players.forEach(p=>{ p.hand = p.alive ? deck.splice(0,2) : []; if(p.alive){ ph.bets[p.pid]=1; ph.folded[p.pid]=false; } });
  ph.board=deck.splice(0,5);
  G.ph=ph; G.house=rand(E.HOUSE); G.scene=null;
  ph.queue=orderFrom(starter, activeIds(G));
  G.msg='Everyone antes one bullet. Call to load another, or fold and pull with what you’ve bet.';
  fx(G,'deal');
  pokerNext(G);
}
function pokerNext(G){
  const ph=G.ph;
  if(activeIds(G).length<=1) return pokerShow(G);
  ph.queue=ph.queue.filter(id=>!ph.folded[id] && G.players[id].alive);
  if(!ph.queue.length){
    if(ph.allin>=0 || ph.stage>=3) return pokerShow(G);
    ph.stage++; ph.shown=SHOWN[ph.stage];
    G.msg=`${E.STAGES[ph.stage]}. Call or fold.`; fx(G,'deal');
    ph.queue=orderFrom(ph.starter, activeIds(G));
    G.turn=ph.queue[0];
    return wait(G,T.stage,'turn');
  }
  G.turn=ph.queue[0];
  beginTurn(G);
}
function pokerApply(G,pid,a){
  const ph=G.ph, p=G.players[pid], who=p.name, t=a.type;
  if(ph.folded[pid]) return 'You already folded.';
  if(t==='switch'){
    if(ph.switched[pid] || ph.allin>=0 || ph.stage>1) return 'You can’t switch right now.';
    if(a.idx!==0 && a.idx!==1) return 'Bad action.';
    p.hand[a.idx]=ph.deck.pop(); ph.switched[pid]=true;
    say(G,pid,'Switch!'); fx(G,'card'); G.msg=`${who} swapped a card.`;
    return null;
  }
  if(ph.allin>=0){ if(!['match','fold','coward'].includes(t)) return 'Someone’s all in. Match or fold.'; }
  else if(!['call','fold','coward','allin'].includes(t)) return 'Bad action.';
  if(t==='coward' && p.cowardUsed) return 'You already used your coward’s fold.';
  ph.queue.shift();
  if(t==='call'){ ph.bets[pid]=Math.min(8,ph.bets[pid]+1); say(G,pid, p.human?'Call.':rand(['Call.','I’m in.','Load it.','Another one.'])); fx(G,'bid'); G.msg=`${who} called. ${ph.bets[pid]} bullets riding.`; }
  if(t==='fold'){ ph.folded[pid]=true; say(G,pid, p.human?'I fold.':rand(['I’m out.','Fold. Don’t look at me.','Nope.'])); fx(G,'card'); G.msg=`${who} folded and will pull with ${ph.bets[pid]} bullet${ph.bets[pid]===1?'':'s'}.`; }
  if(t==='coward'){ ph.folded[pid]=true; ph.coward[pid]=true; p.cowardUsed=true; say(G,pid,'Coward’s fold!'); fx(G,'card'); G.msg=`${who} burned the one coward’s fold. No trigger this hand.`; }
  if(t==='allin'){ ph.bets[pid]=8; ph.allin=pid; say(G,pid,'ALL IN.'); fx(G,'call'); G.msg=`${who} went all in with 8 bullets! Everyone else: match or fold.`; ph.queue=orderFrom((pid+1)%4, activeIds(G)).filter(id=>id!==pid); }
  if(t==='match'){ ph.bets[pid]=8; say(G,pid, p.human?'I match.':rand(['Fine. Match.','You don’t scare me.','Let’s dance.'])); fx(G,'bid'); G.msg=`${who} matched the all-in.`; }
  wait(G,T.act,'pokerNext');
  return null;
}
function pokerShow(G){
  const ph=G.ph, act=activeIds(G);
  let winners=act, losers=[];
  if(act.length>1){
    ph.shown=5; ph.stage=3;
    const sc={}; act.forEach(id=>sc[id]=bestHand([...G.players[id].hand, ...ph.board]));
    let top=null; act.forEach(id=>{ if(!top || cmpS(sc[id],top)>0) top=sc[id]; });
    winners=act.filter(id=>cmpS(sc[id],top)===0); losers=act.filter(id=>!winners.includes(id));
    G.scene={id:++G.sceneId, kind:'showdown', board:ph.board.slice(), rows:act.map(id=>({pid:id, hand:G.players[id].hand.slice(), name:handName(sc[id]), win:winners.includes(id)})), winners};
    fx(G,'truth'); G.msg='Showdown!';
  } else G.msg=`Everyone else folded. ${G.players[act[0]].name} takes the hand.`;
  winners.forEach(id=>say(G,id, G.players[id].human ? 'Ha!' : rand(['Easy.','The House loves me.','Read ’em and weep.'])));
  G.pulls=[];
  G.players.forEach(p=>{ if(p.alive && ph.bets[p.pid]>0 && ph.folded[p.pid] && !ph.coward[p.pid]) G.pulls.push({pid:p.pid, bullets:ph.bets[p.pid], why:'folded'}); });
  losers.forEach(id=>G.pulls.push({pid:id, bullets:ph.bets[id], why:'lost the showdown'}));
  G.after={k:'poker', from:ph.starter};
  wait(G, act.length>1 ? T.showdown : T.allFold, 'pulls');
}
function winProb(G,p,N){
  const ph=G.ph, known=[...p.hand, ...ph.board.slice(0,ph.shown)];
  const ks=new Set(known.map(c=>c.r*4+c.s));
  const pool=newDeck().filter(c=>!ks.has(c.r*4+c.s));
  const opp=activeIds(G).filter(id=>id!==p.pid).length, need=opp*2+(5-ph.shown);
  let wins=0;
  for(let t=0;t<N;t++){
    for(let k=0;k<need;k++){ const j=k+Math.floor(Math.random()*(pool.length-k)); const x=pool[k]; pool[k]=pool[j]; pool[j]=x; }
    const board=[...ph.board.slice(0,ph.shown), ...pool.slice(opp*2,need)];
    const mine=bestHand([...p.hand, ...board]);
    let ok=true;
    for(let o=0;o<opp && ok;o++) if(cmpS(bestHand([pool[o*2],pool[o*2+1],...board]),mine)>0) ok=false;
    if(ok) wins++;
  }
  return wins/N;
}
function botPoker(G,p){
  const ph=G.ph, id=p.pid;
  if(ph.allin<0 && ph.stage<=1 && !ph.switched[id]){
    const lo = p.hand[0].r<=p.hand[1].r ? 0 : 1;
    if(p.hand[0].r!==p.hand[1].r && p.hand[lo].r<=8 && Math.random()<.6) pokerApply(G,id,{type:'switch', idx:lo});
  }
  const n=ph.bets[id], w=winProb(G,p,220), act=activeIds(G).length, brave=1-p.bluff*.35;
  if(ph.allin>=0){
    if((1-w)*.95*brave < n/8 + .1 + (Math.random()-.5)*.15) return {type:'match'};
    if(!p.cowardUsed && w<.5) return {type:'coward'};
    return {type:'fold'};
  }
  if(ph.stage>=1 && ((w>.78-p.bluff*.1 && Math.random()<.45) || Math.random()<p.bluff*.04)) return {type:'allin'};
  const thresh=(1/act)*(1.05-p.bluff*.5)*(1-(n-1)*.12) + (Math.random()-.5)*.12;
  if(w<thresh){
    if(!p.cowardUsed && n>=2 && w<.3) return {type:'coward'};
    return {type:'fold'};
  }
  return {type:'call'};
}

// ---------- what each seat is allowed to see ----------
E.view = function(G,pid){
  const me = pid>=0 ? G.players[pid] : null, ph=G.ph;
  const v={mode:G.mode, v:G.v, turn:G.turn, phase:G.phase, msg:G.msg, house:G.house, bubbles:G.bubbles, fx:G.fxs, over:G.over, result:G.result, me:pid, scene:G.scene,
    players:G.players.map(p=>{
      const o={pid:p.pid, name:p.name, emoji:p.emoji, human:p.human, alive:p.alive, cards:p.hand.length, shots:p.gun.shots};
      if(G.mode==='poker' && ph){ o.bet=ph.bets[p.pid]; o.folded=ph.folded[p.pid]; o.coward=ph.coward[p.pid]; o.allin=ph.allin===p.pid; }
      return o;
    })};
  if(G.mode==='deck' && G.deck) v.deck={table:G.deck.table, pile:G.deck.pile, last: G.deck.last ? {pid:G.deck.last.pid, n:G.deck.last.cards.length} : null};
  if(G.mode==='poker' && ph) v.poker={stage:ph.stage, board:ph.board.slice(0,ph.shown), allin:ph.allin, pot:ph.bets.reduce((a,b)=>a+b,0)};
  if(me){ v.hand=me.hand.slice(); v.cowardUsed=me.cowardUsed; v.switched=ph ? ph.switched[pid] : false; v.myTurn = G.phase==='turn' && G.turn===pid && me.alive && me.human && !G.over; }
  return v;
};

if(typeof module!=='undefined' && module.exports) module.exports=E; else root.LD_ENGINE=E;
})(typeof window!=='undefined' ? window : globalThis);
