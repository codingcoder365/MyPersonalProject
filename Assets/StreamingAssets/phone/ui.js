/* Racket table UI. Renders any view from the engine; used for solo, host screen, and phone/PC players. */
(function(root){
'use strict';
const E = root.LD_ENGINE;
let AC=null, muted=false;
const CARD_PACK_KEY='liarsden-card-pack';
const CARD_PACKS=['classic','house','moonshine','gilded'];
let cardPack='classic';
try{ const saved=root.localStorage.getItem(CARD_PACK_KEY); if(CARD_PACKS.includes(saved)) cardPack=saved; }catch(e){}
const EMOTE_KEY='liarsden-emotes-muted';
const EMOTES={
  laugh:{label:'Ha!'}, suspect:{label:'Really?'}, panic:{label:'Uh-oh'},
  gg:{label:'Nice play'}, taunt:{label:'Your move'}, cheers:{label:'Cheers'}
};
let emotesMuted=false;
try{ emotesMuted=root.localStorage.getItem(EMOTE_KEY)==='1'; }catch(e){}
function emoteFace(id){
  return `<span class="emote-face emote-${id}" aria-hidden="true"><img class="emote-sticker" src="art/emotes/${id}.png" alt="" decoding="async" draggable="false"></span>`;
}
const packName=()=>cardPack[0].toUpperCase()+cardPack.slice(1);
function ac(){ if(!AC){ try{ AC=new (root.AudioContext||root.webkitAudioContext)(); }catch(e){} } if(AC && AC.state==='suspended') AC.resume(); return AC; }
function tone(f,d,type,v,slide,delay){ const a=ac(); if(!a) return; const t=a.currentTime+(delay||0); const o=a.createOscillator(), g=a.createGain(); o.type=type||'triangle'; o.frequency.setValueAtTime(f,t); if(slide) o.frequency.exponentialRampToValueAtTime(Math.max(30,f+slide),t+d); g.gain.setValueAtTime(v||.08,t); g.gain.exponentialRampToValueAtTime(.0001,t+d); o.connect(g).connect(a.destination); o.start(t); o.stop(t+d+.02); }
function noise(d,v,delay,lp){ const a=ac(); if(!a) return; const t=a.currentTime+(delay||0); const b=a.createBuffer(1,Math.floor(a.sampleRate*d),a.sampleRate), ch=b.getChannelData(0); for(let i=0;i<ch.length;i++) ch[i]=(Math.random()*2-1)*Math.pow(1-i/ch.length,2); const s=a.createBufferSource(), f=a.createBiquadFilter(), g=a.createGain(); f.type='lowpass'; f.frequency.value=lp||4000; s.buffer=b; g.gain.value=v||.2; s.connect(f).connect(g).connect(a.destination); s.start(t); }
function sfx(n){
  if(muted) return;
  switch(n){
    case 'card': noise(.07,.25,0,3000); break;
    case 'deal': for(let i=0;i<5;i++) noise(.05,.18,i*.07,3000); break;
    case 'bid': tone(523,.09,'triangle',.1); tone(784,.12,'triangle',.1,0,.08); break;
    case 'call': tone(330,.3,'sawtooth',.09,-180); tone(247,.3,'square',.05,-120,.05); break;
    case 'spin': for(let i=0;i<9;i++) noise(.025,.35,i*.09,6000); break;
    case 'click': noise(.03,.6,0,8000); tone(1900,.03,'square',.05); break;
    case 'bang': noise(.9,1,0,1600); tone(110,.5,'sine',.5,-70); tone(523,.1,'square',.06,0,.25); tone(659,.1,'square',.06,0,.35); break;
    case 'pour': [0,.18,.42].forEach((t,i)=>{tone(220+i*45,.13,'sine',.045,-100,t);noise(.045,.035,t,700);}); break;
    case 'gulp': tone(155,.13,'sine',.055,-60);noise(.10,.05,.15,800); break;
    case 'poof': noise(.35,.16,0,850);tone(185,.20,'triangle',.045,130,.12);tone(390,.18,'sine',.035,-120,.27); break;
    case 'lie': tone(392,.12,'square',.07); tone(311,.25,'square',.07,0,.12); break;
    case 'truth': tone(523,.1,'triangle',.1); tone(659,.1,'triangle',.1,0,.1); tone(784,.2,'triangle',.1,0,.2); break;
    case 'end': [523,659,784,1047].forEach((f,i)=>tone(f,.18,'triangle',.11,0,i*.12)); break;
  }
}
const esc=s=>String(s==null?'':s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const SCORE_CAST={'🐀':'LuckyLou','🐍':'MadameVex','🐷':'BigTony','🦝':'Rook','🦊':'Fox','🐸':'Frog','🦉':'Owl','🐙':'Octopus','🐔':'Rooster','🐱':'Ruby','🐺':'Dorian','😈':'Devil'};
const SCORE_STEP=66;
// Only public, bounded room metadata enters this renderer. Identity is the opaque host ID, never a name or seat.
function roomScores(metadata){
  if(!metadata || !Number.isSafeInteger(metadata.matches) || metadata.matches<0 || !Array.isArray(metadata.scores)) return null;
  const seen=new Set(), rows=metadata.scores.slice(0,64).filter(row=>{
    if(!row || !Number.isSafeInteger(row.id) || row.id<1 || seen.has(row.id) ||
      typeof row.name!=='string' || typeof row.emoji!=='string' || !Number.isSafeInteger(row.wins) || row.wins<0 || row.wins>metadata.matches) return false;
    seen.add(row.id);return true;
  }).map(row=>({...row,name:row.name.slice(0,32),emoji:row.emoji.slice(0,16),
    // Optional from newer hosts: placement points (max 12 per room identity per game; bot avatars can be grouped) and short award titles.
    points:Number.isSafeInteger(row.points)&&row.points>=0&&row.points<=metadata.matches*12?row.points:0,
    awards:Array.isArray(row.awards)?row.awards.filter(a=>typeof a==='string'&&a).slice(0,5).map(a=>a.slice(0,40)):[]}))
    .sort((a,b)=>b.points-a.points||b.wins-a.wins||a.id-b.id).slice(0,16);
  return {matches:metadata.matches,rows,points:rows.some(row=>row.points>0)};
}
// What the big number shows: placement points when the host sends them, otherwise wins (older hosts).
function scoreTally(row,usePoints){
  const n=usePoints?row.points:row.wins;
  return {n,unit:usePoints?(n===1?'pt':'pts'):(n===1?'win':'wins')};
}
// The small line under a name: wins (when ranking by points) and any awards, e.g. "2 wins · Eagle Eye ×3".
function scoreDetail(row,usePoints){
  const parts=[];
  if(usePoints && row.wins>0) parts.push(row.wins+(row.wins===1?' win':' wins'));
  return parts.concat(row.awards||[]).join(' · ');
}
function scoreAvatar(emoji){
  const cast=Object.prototype.hasOwnProperty.call(SCORE_CAST,emoji)?SCORE_CAST[emoji]:null;
  return `<span class="score-avatar" aria-hidden="true"><span>${esc(emoji)}</span>${cast?`<img src="art/portraits/${cast}.png" alt="" decoding="sync" draggable="false">`:''}</span>`;
}
function scoreRowHTML(row,index,usePoints){
  const tally=scoreTally(row,!!usePoints), detail=scoreDetail(row,!!usePoints);
  return `<li class="score-row${index===0?' score-leader':''}" data-score-id="${row.id}" style="transform:translateY(${index*SCORE_STEP}px)" aria-posinset="${index+1}"><span class="score-rank">${index+1}</span><span class="score-face">${scoreAvatar(row.emoji)}</span><span class="score-person"><span class="score-name">${esc(row.name)}</span><small class="score-kind">${row.human===false?(row.emoji==='😈'?'The House':'House bot'):'Player'}</small><small class="score-awards"${detail?'':' hidden'}>${esc(detail)}</small></span><span class="score-change" aria-hidden="true"></span><span class="score-tally"><b class="score-wins">${tally.n}</b><small class="score-unit">${tally.unit}</small></span></li>`;
}
function scoreAwardsHTML(rows){
  return rows.filter(row=>row.awards.length).map(row=>`<div class="score-award-person"><strong>${esc(row.name)}</strong><ul>${row.awards.map(award=>`<li>${esc(award)}</li>`).join('')}</ul></div>`).join('');
}
function scoreShell(matches,rows,usePoints){
  return `<section class="room-score" aria-label="Room leaderboard"><header class="score-heading"><span class="score-kicker">THE NIGHT SO FAR</span><strong>Room leaderboard</strong><span class="score-matches">${matches} ${matches===1?'game':'games'}</span></header><div class="score-scroll"><ol class="score-list" style="height:${rows.length*SCORE_STEP}px">${rows.map((row,index)=>scoreRowHTML(row,index,usePoints)).join('')}</ol></div><details class="score-award-details"${rows.some(row=>row.awards.length)?'':' hidden'}><summary>Night awards</summary><div class="score-award-list">${scoreAwardsHTML(rows)}</div></details><span class="score-announcement emote-announcement" role="status" aria-live="polite"></span></section>`;
}
function roomScoreHTML(metadata){
  const value=roomScores(metadata);
  return value && value.matches>0 && value.rows.length?scoreShell(value.matches,value.rows,value.points):'';
}
function createRoomScore(host,options){
  const entries=new Map(), timers=new Map();
  let last=roomScores(options&&options.baseline), mounted=false, disposed=false, awardCopy='';
  function clearTransient(id){
    clearTimeout(timers.get(id));timers.delete(id);
    const entry=entries.get(id);if(!entry) return;
    entry.el.classList.remove('score-win');entry.el.classList.remove('score-up');entry.el.classList.remove('score-down');
    entry.el.querySelector('.score-change').textContent='';
  }
  function reset(){
    for(const id of timers.keys()) clearTimeout(timers.get(id));timers.clear();
    entries.clear();host.innerHTML='';host.hidden=true;mounted=false;awardCopy='';
  }
  function render(metadata){
    if(disposed) return;
    const value=roomScores(metadata);
    if(!value || value.matches===0 || !value.rows.length){reset();last=value;return;}
    const resetMatch=last && value.matches<last.matches;
    if(resetMatch) reset();
    if(!mounted){host.innerHTML=scoreShell(value.matches,[]);host.hidden=false;mounted=true;}
    const list=host.querySelector('.score-list'), old=new Map((!resetMatch&&last?last.rows:[]).map((row,index)=>[row.id,{...row,index}]));
    const ids=new Set(value.rows.map(row=>row.id));
    for(const [id,entry] of entries) if(!ids.has(id)){clearTransient(id);entry.el.remove();entries.delete(id);}
    host.querySelector('.score-matches').textContent=value.matches+' '+(value.matches===1?'game':'games');
    list.style.height=(value.rows.length*SCORE_STEP)+'px';
    const announcement=[];
    for(let index=0;index<value.rows.length;index++){
      const row=value.rows[index], previous=old.get(row.id);
      let entry=entries.get(row.id);
      if(!entry){
        list.insertAdjacentHTML('beforeend',scoreRowHTML(row,previous?previous.index:index,value.points));
        entry={el:list.querySelector(`[data-score-id="${row.id}"]`),emoji:row.emoji};entries.set(row.id,entry);
        // Commit the previous position once when the result board first appears; ordinary updates reuse the node.
        if(previous && previous.index!==index) void entry.el.offsetWidth;
      }
      const el=entry.el;
      el.style.transform='translateY('+(index*SCORE_STEP)+'px)';
      el.setAttribute('aria-posinset',String(index+1));el.setAttribute('aria-setsize',String(value.rows.length));
      const tally=scoreTally(row,value.points), detail=scoreDetail(row,value.points);
      el.setAttribute('aria-label',`${index+1}. ${row.name}, ${tally.n} ${tally.unit}${detail?', '+detail:''}`);
      el.querySelector('.score-rank').textContent=String(index+1);
      el.querySelector('.score-name').textContent=row.name;
      el.querySelector('.score-kind').textContent=row.human===false?(row.emoji==='😈'?'The House':'House bot'):'Player';
      el.querySelector('.score-wins').textContent=String(tally.n);
      el.querySelector('.score-unit').textContent=tally.unit;
      const awards=el.querySelector('.score-awards');
      if(awards){awards.textContent=detail;awards.hidden=!detail;}
      if(entry.emoji!==row.emoji){el.querySelector('.score-face').innerHTML=scoreAvatar(row.emoji);entry.emoji=row.emoji;}
      el.classList.toggle('score-leader',index===0);
      // A gain is new points (or a new win from an older host that sends wins only).
      const before=previous?scoreTally(previous,value.points).n:0;
      const gained=previous && (tally.n>before || row.wins>previous.wins), moved=previous && index!==previous.index;
      if(gained || moved){
        clearTransient(row.id);
        el.classList.toggle('score-win',!!gained);el.classList.toggle('score-up',!!moved && index<previous.index);el.classList.toggle('score-down',!!moved && index>previous.index);
        el.querySelector('.score-change').textContent=moved?(index<previous.index?'↑':'↓')+Math.abs(previous.index-index):gained?'+'+Math.max(1,tally.n-before):'';
        if(gained) announcement.push(row.name+(row.wins>(previous.wins||0)?' wins':' scores')+(index===0?' and leads the room':'')+'.');
        timers.set(row.id,setTimeout(()=>{if(!disposed) clearTransient(row.id);},1800));
      }
    }
    const awards=scoreAwardsHTML(value.rows);
    host.querySelector('.score-award-details').hidden=!awards;
    if(awards!==awardCopy){host.querySelector('.score-award-list').innerHTML=awards;awardCopy=awards;}
    if(announcement.length) host.querySelector('.score-announcement').textContent=announcement.join(' ');
    last=value;
  }
  function dispose(){if(disposed) return;disposed=true;reset();last=null;}
  return {render,dispose};
}
const GUN=`<svg class="gun" viewBox="0 0 380 130" aria-hidden="true">
  <g class="flag"><line x1="232" y1="46" x2="276" y2="46" stroke="#cfd6dd" stroke-width="4"/>
  <path d="M272 16 h96 l-10 30 l10 30 h-96 z" fill="#fff3dc" stroke="#e0342b" stroke-width="4"/>
  <text x="318" y="56" text-anchor="middle" font-family="Alfa Slab One, Arial Black, sans-serif" font-size="28" fill="#e0342b">BANG!</text></g>
  <rect x="122" y="36" width="112" height="20" rx="5" fill="#9aa6b2" stroke="#2b2f36" stroke-width="4"/>
  <rect x="222" y="27" width="7" height="11" rx="2" fill="#2b2f36"/>
  <path d="M68 70 L40 116 Q36 124 46 124 L76 124 Q82 124 84 117 L98 72 Z" fill="#8a4a24" stroke="#2b1a10" stroke-width="4"/>
  <circle cx="60" cy="108" r="3" fill="#f2b632"/>
  <path d="M98 72 q2 24 28 20" fill="none" stroke="#2b2f36" stroke-width="4"/>
  <line x1="108" y1="72" x2="104" y2="86" stroke="#2b2f36" stroke-width="4" stroke-linecap="round"/>
  <rect x="62" y="28" width="66" height="46" rx="9" fill="#6f7c8a" stroke="#2b2f36" stroke-width="4"/>
  <rect x="80" y="30" width="50" height="40" rx="11" fill="#b6c0ca" stroke="#2b2f36" stroke-width="4"/>
  <line x1="94" y1="34" x2="94" y2="66" stroke="#7b8794" stroke-width="3"/><line x1="106" y1="34" x2="106" y2="66" stroke="#7b8794" stroke-width="3"/><line x1="118" y1="34" x2="118" y2="66" stroke="#7b8794" stroke-width="3"/>
  <path d="M64 30 L48 14 L56 8 L74 28 Z" fill="#4a525c" stroke="#2b2f36" stroke-width="3"/></svg>`;
const JUG=`<svg class="moon-jug" viewBox="0 0 260 230" aria-hidden="true">
  <g class="moon-fumes" fill="#acd477" stroke="#315340" stroke-width="3"><path d="M98 64 C65 48 73 18 101 26 C107 3 141 6 148 27 C174 9 198 36 179 55 C202 76 172 96 151 78 C132 101 102 88 98 64Z"/><circle cx="185" cy="18" r="7"/><circle cx="69" cy="55" r="5"/><path d="M118 42 q10-12 22 0 l-2 17 h-18z" fill="#eef4d0"/><circle cx="125" cy="45" r="2" fill="#315340"/><circle cx="135" cy="45" r="2" fill="#315340"/></g>
  <g class="jug-body"><ellipse cx="131" cy="211" rx="74" ry="10" fill="#170d10" opacity=".28"/>
  <path d="M164 79 C222 60 231 140 180 145 L171 125 C206 119 204 89 173 101Z" fill="#b99160" stroke="#392b23" stroke-width="7"/>
  <path d="M99 65 h50 v24 C158 100 187 115 189 163 C192 213 64 215 66 166 C67 121 93 101 99 88Z" fill="#e5d0a2" stroke="#392b23" stroke-width="7" stroke-linejoin="round"/>
  <path d="M82 151 C101 165 157 165 177 150 L177 181 C159 198 97 198 79 180Z" fill="#ae8553" opacity=".55"/>
  <path d="M91 114 q-12 13-13 33" fill="none" stroke="#fff0ca" stroke-width="7" stroke-linecap="round"/>
  <path d="M97 62 h55 v23 h-55z" fill="#c1a170" stroke="#392b23" stroke-width="5"/>
  <g class="jug-cork"><path d="M103 45 l39-3 5 22-44 2Z" fill="#795132" stroke="#392b23" stroke-width="5"/><path d="M112 48 l2 12 m15-13 2 12" stroke="#c49359" stroke-width="3"/></g>
  <path d="M89 120 l74-3 3 49-79 3Z" fill="#f7e9c5" stroke="#795132" stroke-width="2"/>
  <text x="126" y="132" text-anchor="middle" font-family="Georgia,serif" font-size="10" fill="#49382d">THE HOUSE</text>
  <text x="126" y="156" text-anchor="middle" font-family="Georgia,serif" font-size="25" font-weight="bold" fill="#95485a">XXX</text></g></svg>`;
const CARD_CAST={K:'LuckyLou',Q:'MadameVex',A:'Rook',J:'Devil'};
function portrait(code){ return CARD_CAST[code] ? `<span class="portrait-window" aria-hidden="true"><img src="art/${CARD_CAST[code]}.png" alt="" decoding="async"></span>` : ''; }
function classicImage(file){ const folder=cardPack==='classic'?'':cardPack+'/'; return `<img class="classic-face" src="art/cards/${folder}${file}.png" data-card-code="${file}" alt="" aria-hidden="true" decoding="async">`; }
function classicCard(rank,suit,file,extra,attrs,tag){
  const joker=file==='Joker',red=suit==='♥'||suit==='♦';
  return `<${tag} class="card classic pack-${cardPack} ${red?'redsuit':''} ${joker?'joker':''} ${extra}" ${attrs}><span class="r">${joker?'★':rank}</span><span class="s">${joker?'★':suit}</span><span class="rank-bottom" aria-hidden="true">${joker?'★':rank}</span>${classicImage(file)}</${tag}>`;
}
function dCard(c,extra,attrs,tag){ tag=tag||'div'; extra=extra||''; attrs=attrs||'';
  if(c==='J') attrs+=' aria-label="Joker"';
  if(c==='?') return `<${tag} class="card back ${cardPack!=='house'?'classic pack-'+cardPack:''} ${extra}" ${attrs}>${cardPack!=='house'?classicImage('Back'):''}</${tag}>`;
  if(cardPack!=='house') return classicCard(c,'♠',c==='J'?'Joker':c+'S',extra,attrs,tag);
  return `<${tag} class="card illustrated ${c==='Q'||c==='J'?'portrait-rose':''} ${c==='J'?'joker':''} ${extra}" ${attrs}>${portrait(c)}<span class="r">${c==='J'?'★':c}</span><span class="s">${E.ICON[c]}</span><span class="rank-bottom" aria-hidden="true">${c==='J'?'★':c}</span></${tag}>`; }
function pCard(c,extra,attrs,tag){ tag=tag||'div'; const rank=E.rl(c.r);
  if(cardPack!=='house') return classicCard(rank,E.SUITS[c.s],rank+'CDHS'[c.s],extra||'',attrs||'',tag);
  const art=portrait(rank); return `<${tag} class="card ${art?'illustrated':''} ${c.s===1||c.s===2?'redsuit portrait-rose':''} ${extra||''}" ${attrs||''}>${art}<span class="r">${rank}</span><span class="s">${E.SUITS[c.s]}</span>${art?`<span class="rank-bottom" aria-hidden="true">${rank}</span>`:''}</${tag}>`; }

function create(host, opts){
  const role=opts.role;
  host.innerHTML=`<div class="g ${role==='host'?'g-host':''}">
    <div class="top">${opts.banner?`<div class="banner">${esc(opts.banner)}</div>`:''}
      <details class="phone-options"><summary class="icon-btn" data-act="options">Options</summary><div class="phone-options-panel">
      <div class="house"><span aria-hidden="true">😈</span><span class="htxt"></span></div>
      <button class="icon-btn card-pack" data-act="pack" title="Change card artwork on this phone">Cards: ${packName()}</button>
      <button class="icon-btn" data-act="mute" aria-label="Toggle sound">${muted?'🔇':'🔊'}</button>
      <button class="icon-btn room-invite" data-act="room-invite" hidden title="Show the join QR on the shared screen">Invite · TV QR</button>
      <button class="icon-btn" data-act="leave">Leave</button></div></details></div>
    <div class="seats"></div><div class="table"></div><div class="msg" aria-live="polite"></div>
    <div class="emote-dock"><button class="icon-btn emote-open" data-act="emotes" aria-expanded="false" aria-controls="emote-tray">☺ Emotes</button>
      <div class="emote-tray" id="emote-tray" hidden>
        <div class="emote-heading"><b>Say it with a face</b><button class="icon-btn" data-act="emote-close" aria-label="Close emotes">×</button></div>
        <div class="emote-grid">${Object.keys(EMOTES).map(id=>`<button class="emote-choice" data-act="emote" data-emote="${id}" aria-label="Send ${EMOTES[id].label}">${emoteFace(id)}<span class="emote-label">${EMOTES[id].label}</span></button>`).join('')}</div>
        <div class="emote-footer"><span class="emote-hint"></span><button class="icon-btn" data-act="emote-mute" aria-pressed="${emotesMuted}">${emotesMuted?'Emotes: muted':'Mute emotes'}</button></div>
      </div></div>
    ${role==='player'?'<div class="controls"></div>':''}
  </div><div class="ov" role="dialog"><div class="ovbox"></div></div><div class="toast" role="status"></div>`;
  const q=s=>host.querySelector(s);
  function imageLoaded(e){
    const img=e.target;
    if(img.classList && img.classList.contains('classic-face') && img.parentElement) img.parentElement.classList.add('art-loaded');
  }
  function imageError(e){
    const img=e.target;
    if(!img.classList || !img.classList.contains('classic-face')) return;
    if(img.parentElement) img.parentElement.classList.remove('art-loaded');
    // A missing optional pack falls back to the same Classic face, then readable pips.
    // Back stays Back: a cosmetic switch can never reveal an unrevealed card.
    const file=img.dataset && img.dataset.cardCode;
    const fallback=file && 'art/cards/'+file+'.png';
    if(fallback && img.getAttribute('src')!==fallback){ img.setAttribute('src',fallback); return; }
    img.hidden=true;
  }
  host.addEventListener('load',imageLoaded,true);
  host.addEventListener('error',imageError,true);
  let V=null, built=false, seenB={}, lastFx=null, ovKey='', ovScene=-1, sel=new Set(), picking=false, pending=false, pendT=null, prevBoard=0, lastV=-1, bubT={};
  let choiceContext='', lastChoice=0;
  let nextEmote=0, emoteCooldownT=null, disposed=false;
  const seenEmotes={}, emoteTimers={};
  let punishment='revolver'; // Older hosts omitted presentation metadata and used the revolver.
  let roomMetadata=null, previousRoomMetadata=null, scoreBoard=null;
  function ownsRoom(){return !disposed && V && (V.over || role==='player' && V.me>=0 &&
    V.players.some(p=>p.pid===V.me && p.participating!==false)) && roomMetadata &&
    roomMetadata.roomControls===true && roomMetadata.phoneHost===true && typeof opts.onRoomAction==='function';}
  const moonshine=()=>punishment==='moonshine';
  function punishmentText(value){
    const text=String(value==null?'':value);
    return !moonshine()?text:text.replace(/picks up the revolver/g,'reaches for a shot')
      .replace('Everyone antes one bullet. Call to load another, or fold and pull with what you’ve bet.',
        'Every bet spikes one of 8 shots. Call to spike another, or fold and drink with what you’ve bet.')
      .replace(/takes the gun/g,'drinks a shot').replace(/bullets/g,'spiked shots').replace(/bullet/g,'spiked shot')
      .replace(/Call to load another/g,'Call to spike another').replace(/pull with/g,'drink with')
      .replace(/jams 5% of the time/g,'5% chance to spit it out').replace(/loaded/g,'spiked').replace(/Load it\./g,'Spike it.');
  }
  function selectionChanged(){
    const count=role==='player' && V && V.myTurn && !pending && V.players.some(p=>p.pid===V.me && p.participating!==false) ? (V.mode==='deck' ? sel.size : picking?1:0) : 0;
    if(count===lastChoice) return;
    lastChoice=count;
    if(opts.onSelection) opts.onSelection(count); // count only; never pass cards or indices
  }

  function buildSeats(){
    q('.seats').innerHTML=V.players.map(p=>`<div class="seat" data-pid="${p.pid}"><div class="ava" aria-hidden="true"></div><div class="nm"></div><div class="meta"></div><div class="cyl"></div><div class="odds"></div><div class="bubble"></div><div class="emote-bubble" role="status" aria-live="polite" aria-atomic="true"></div></div>`).join('');
  }
  function updateSeats(){
    const v=V;
    v.players.forEach(p=>{
      const el=q(`.seat[data-pid="${p.pid}"]`); if(!el) return;
      const empty=p.participating===false;
      el.classList.toggle('empty',empty);
      if(empty){
        el.classList.remove('active');el.classList.remove('dead');el.classList.remove('me');
        el.querySelector('.ava').textContent='';el.querySelector('.nm').textContent='Empty seat';
        el.querySelector('.meta').textContent='';el.querySelector('.cyl').innerHTML='';el.querySelector('.odds').textContent='';
        clearTimeout(bubT[p.pid]);el.querySelector('.bubble').textContent='';el.querySelector('.bubble').classList.remove('show');
        clearEmote(p.pid);return;
      }
      el.classList.toggle('active', v.turn===p.pid && p.alive && !v.over && v.phase==='turn');
      el.classList.toggle('dead', !p.alive);
      el.classList.toggle('me', p.pid===v.me);
      el.querySelector('.ava').textContent = p.alive ? p.emoji : '👻';
      el.querySelector('.nm').textContent = p.name + (p.pid===v.me && p.name!=='You' ? ' (you)' : '');
      let meta, cyl, odds;
      if(!p.alive){ meta='haunting the bar'; cyl=''; odds='R.I.P.'; }
      else if(v.mode==='poker' && v.poker){
        meta = p.coward ? 'coward-folded' : p.folded ? 'folded' : p.allin ? 'ALL IN' : 'in the hand';
        cyl = Array.from({length:8},(_,k)=>`<i class="${k<p.bet?'':'spent'}"></i>`).join('');
        odds = p.coward ? 'safe this hand' : `${p.bet} of 8 ${moonshine()?'shots spiked':'loaded'}${p.bet>=8?' · 5% escape':''}`;
      } else {
        meta = `${p.cards} card${p.cards===1?'':'s'}`;
        cyl = Array.from({length:6},(_,k)=>`<i class="${k<p.shots?'spent':''}"></i>`).join('');
        odds = moonshine()?`1 of ${6-p.shots} shot${p.shots===5?'':'s'} spiked`:`1 in ${6-p.shots} to die`;
      }
      el.querySelector('.cyl').classList.toggle('pours',moonshine());
      el.querySelector('.meta').textContent=meta; el.querySelector('.cyl').innerHTML=cyl; el.querySelector('.odds').textContent=odds;
    });
  }
  function renderTable(){
    const v=V, t=q('.table');
    if(v.mode==='deck'){
      const d=v.deck; if(!d){ t.innerHTML='<div class="lbl">Shuffling…</div>'; return; }
      const pile=Array.from({length:Math.min(d.pile,7)},(_,i)=>dCard('?','','style="transform:translate('+(i*2)+'px,'+(-i*2)+'px) rotate('+((i*37%15)-7)+'deg)"')).join('');
      const last=d.last, nm=last ? v.players[last.pid].name : '';
      const winner=v.phase==='busy' && !v.scene && !v.over && Number.isInteger(d.roundWinner) && d.roundWinner>=0
        ? v.players.find(p=>p.pid===d.roundWinner && p.participating!==false && p.alive) : null;
      t.innerHTML=`<div class="row"><div><div class="lbl">Table card</div>${dCard(d.table,'big')}</div>
        <div><div class="lbl">The pile (${d.pile})</div><div class="stack">${pile}</div></div></div>
        <div class="claim">${winner ? `<b>${esc(winner.name)}</b> wins the round. A fresh deal is coming…` : last ? `${esc(nm)} claims <b>${last.n} ${last.n===1?E.D1[d.table]:E.DK[d.table]}</b>` : 'Waiting for the first lie…'}</div>
        <p class="deck-composition">${esc(deckComposition(d))}</p>`;
    } else {
      const P=v.poker; if(!P){ t.innerHTML='<div class="lbl">Shuffling…</div>'; return; }
      const len=P.board.length, from = len>prevBoard ? prevBoard : 99; prevBoard=len;
      const board=[0,1,2,3,4].map(i=> i<len ? pCard(P.board[i], i>=from?'flip':'', i>=from?`style="animation-delay:${(i-from)*.15}s"`:'') : dCard('?')).join('');
      t.innerHTML=`<div class="lbl">${E.STAGES[P.stage]}</div><div class="board">${board}</div>
        <div class="claim">${P.allin>=0 ? `<b>${esc(v.players[P.allin].name)} went all in.</b> Match with 8 ${moonshine()?'spiked shots':'bullets'} or fold.` : `${moonshine()?'Spiked shots':'Bullets'} on the table: <b>${P.pot}</b>`}</div>`;
    }
  }
  function deckComposition(deck){
    let c=deck.composition;
    if(c==null){
      if(roomMetadata && roomMetadata.deckRule==='shifty') return 'Shifty Deck · full deck counts unavailable.';
      c={K:6,Q:6,A:6,J:2};
    }
    const ranks=[c.K,c.Q,c.A];
    if(!ranks.every(Number.isInteger) || c.J!==2 ||
      !(ranks.every(n=>n===6) || ranks.slice().sort((a,b)=>a-b).join(',')==='4,6,8')) return 'Full deck counts unavailable.';
    return (ranks[0]===6&&ranks[1]===6&&ranks[2]===6?'':'Shifty · ')+
      `Full 20-card deck: ${c.K} Kings · ${c.Q} Queens · ${c.A} Aces · 2 Jokers (wild).`;
  }
  function deckPlayLimit(){return V && V.deck && V.deck.maxPlayCards===5?5:3;}
  // The final challenge uses only the public last player and their public card count.
  function finalChancePlayer(){
    if(!V || V.mode!=='deck' || V.phase!=='turn' || V.over || deckPlayLimit()!==5 || !V.deck.last) return null;
    const last=V.deck.last, pid=Number.isInteger(V.deck.finalClaim)?V.deck.finalClaim:last.pid, player=V.players.find(p=>p.pid===pid);
    return pid===last.pid && pid!==V.me && player && player.alive && player.participating!==false && player.cards===0 ? player : null;
  }
  function canActDeck(){const p=V && V.players && V.players[V.me];return role==='player' && V && V.mode==='deck' && V.myTurn && !V.over && !pending && p && p.alive && p.participating!==false;}
  function canChooseDeck(){return canActDeck() && !finalChancePlayer();}
  function pokerSwapState(){
    const p=V && V.players && V.players[V.me], poker=V && V.poker;
    let reason='';
    if(!V || V.mode!=='poker' || role!=='player' || !p || !p.alive || p.participating===false) reason='Only players still in the hand can swap.';
    else if(V.over) reason='This match is over.';
    else if(p.folded) reason='You folded this hand.';
    else if(V.switched) reason='Already swapped this hand. Available again after the next deal.';
    else if(!poker || !Number.isInteger(poker.stage) || poker.stage<0) reason='Waiting for your cards.';
    else if(poker.allin>=0) reason='Swap closes when anyone goes all-in.';
    else if(poker.stage>1) reason='Swap closes after the flop (the first 3 shared cards).';
    else if(pending) reason='Waiting for the table to confirm your action…';
    else if(!V.myTurn || V.phase!=='turn') reason='Swap on your turn, before you Call, Fold or go All in.';
    return {allowed:!reason,reason};
  }
  function renderControls(){
    const v=V, c=q('.controls'); if(!c) return;
    const me=v.players[v.me]; if(!me){ c.innerHTML=''; return; }
    if(me.participating===false){sel.clear();picking=false;selectionChanged();c.innerHTML='<div class="turnflag">Watching this game.</div>';return;}
    const my=v.myTurn && !pending, dis=my?'':'disabled';
    if(!v.myTurn || finalChancePlayer()){ sel.clear(); picking=false; }
    if(v.mode==='poker' && !pokerSwapState().allowed) picking=false;
    selectionChanged();
    if(!me.alive){ c.innerHTML='<div class="turnflag">You’re a ghost now. Enjoy the show.</div>'; return; }
    const waitTxt = v.phase==='turn' ? `Waiting on ${esc(v.players[v.turn].name)}…` : '…';
    if(v.mode==='deck'){
      const d=v.deck; if(!d){ c.innerHTML=''; return; }
      const finishing=finalChancePlayer();
      if(finishing){
        c.innerHTML=`<div class="turnflag ${v.myTurn?'you':''}">${v.myTurn?`${esc(finishing.name)} is out of cards. One final challenge.`:waitTxt}</div>
          <div class="hand">${v.hand.map(x=>dCard(x)).join('')}</div>
          <div class="btns"><button class="btn red" data-act="liar" ${dis}>Liar!</button>
          <button class="btn brass" data-act="accept" ${dis}>Let ${esc(finishing.name)} win the round</button></div>`;
        return;
      }
      const forced=v.myTurn && !v.hand.length, canCall=my && d.last && d.last.pid!==v.me, n=sel.size;
      const flag = v.myTurn ? (forced ? 'You’re out of cards. You have to call it.' : `Your turn. Pick 1–${deckPlayLimit()} cards, or call liar.`) : waitTxt;
      c.innerHTML=`<div class="turnflag ${v.myTurn?'you':''}">${flag}</div>
        <div class="hand">${v.hand.map((x,i)=>dCard(x, sel.has(i)?'sel':'', `data-act="sel" data-i="${i}" aria-pressed="${sel.has(i)}" ${dis}`,'button')).join('') || '<span class="lbl">No cards left</span>'}</div>
        <div class="btns"><button class="btn brass" data-act="play" ${my&&n>0&&!forced?'':'disabled'}>Play ${n||''} as ${n===1?E.D1[d.table]:E.DK[d.table]}</button>
        <button class="btn red" data-act="liar" ${canCall?'':'disabled'}>Liar!</button></div>`;
    } else {
      const P=v.poker; if(!P){ c.innerHTML=''; return; }
      const meP=me, n=meP.bet;
      let flag;
      if(meP.folded) flag = meP.coward ? 'You coward-folded. Safe this hand.' : moonshine()?`You folded. ${n} of 8 shots spiked.`:`You folded. You’ll pull with ${n} bullet${n===1?'':'s'}.`;
      else if(v.myTurn) flag = P.allin>=0 ? 'Someone’s all in. Match or fold.' : picking ? 'Tap the card you want to swap.' : 'Your turn. Call or fold.';
      else flag=waitTxt;
      const swap=pokerSwapState(), canSwitch=swap.allowed;
      const swapHint=swap.reason || (picking?'Tap one private card to replace it. Your turn will continue.':'Replace 1 private card at random, once per hand. Swap first; your turn continues.');
      const cards=v.hand.map((x,i)=> picking&&canSwitch ? pCard(x,'pickable',`data-act="swap" data-i="${i}"`,'button') : pCard(x)).join('');
      const btns = P.allin>=0 && P.allin!==v.me
        ? `<button class="btn red" data-act="match" ${dis}>${moonshine()?'Match: all 8 spiked':'Match: 8 bullets'}</button><button class="btn ghost" data-act="fold" ${dis}>${moonshine()?`Fold: ${n}/8 spiked`:`Fold, pull with ${n}`}</button>`
        : `<button class="btn brass" data-act="call" ${dis}>Call: ${n} → ${Math.min(8,n+1)}</button><button class="btn ghost" data-act="fold" ${dis}>${moonshine()?`Fold: ${n}/8 spiked`:`Fold, pull with ${n}`}</button><button class="btn red" data-act="allin" ${dis}>All in</button>`;
      c.innerHTML=`<div class="turnflag ${v.myTurn?'you':''}">${flag}</div>
        <div class="hand">${cards}</div>
        <div class="hint">${v.hand.length ? `Your best hand: ${E.handName(E.bestHand([...v.hand,...P.board]))}` : ''}</div>
        <div class="swap-control"><button class="chip ${picking?'on':''}" data-act="pick" aria-describedby="swap-hint" aria-pressed="${picking}" ${canSwitch?'':'disabled'}>${picking?'Cancel swap':'Swap a card'}</button>
        <div class="hint swap-hint" id="swap-hint">${esc(swapHint)}</div></div>
        <div class="btns">${btns}</div>
        <div class="cats"><button class="chip" data-act="coward" ${my&&!v.cowardUsed?'':'disabled'}>Coward’s fold ${v.cowardUsed?'(used)':'(once per game)'}</button></div>`;
    }
  }
  function overHTML(v){
    const r=v.result, iWon = v.me>=0 && r.winner===v.me;
    const title = iWon ? 'You win' : r.winner<0 ? 'The House wins' : `${esc(r.name)} wins`;
    const sub = iWon ? 'The Devil tips his hat. <b>For now.</b>' : (v.me>=0 && !v.players[v.me].alive) ? 'The House collects your soul. <b>It was a pretty small soul.</b>' : 'Another night at the Devil’s table.';
    const cheers={'🐀':'Easy money!','🐍':'As foretold!','🐷':'Nobody beats Tony!','🦝':'Finders keepers!',
      '🦊':'How terribly predictable!','🐸':'Paid in full!','🦉':'Precisely as calculated!',
      '🐙':'Eight hands. One winner!','🐔':'Hold your applause!'};
    const exclaim='“'+(Object.prototype.hasOwnProperty.call(cheers,r.emoji)?cheers[r.emoji]:'The House always collects!')+'”';
    return `<div class="ovtitle disp ${iWon?'brass':'red'}">${title}</div><div class="bigemoji">${iWon?'🏆':esc(r.emoji)}</div><p class="winner-exclaim">${exclaim}</p><p>${sub}</p><div class="room-score-slot"></div>
      <div class="btns" style="margin-top:14px">${ownsRoom()?'<button class="btn brass" data-act="room-again">Play again</button>':opts.onAgain?'<button class="btn brass" data-act="again">Play again</button>':`<p>Waiting for ${esc(roomMetadata&&roomMetadata.phoneHostName||'the host')} to start another game…</p>`}
      <button class="btn ghost" data-act="leave">Leave</button></div>`;
  }
  function renderOverlay(){
    const v=V, s=v.scene, key = v.over ? 'over:'+punishment+':'+JSON.stringify([v.result,!!ownsRoom(),roomMetadata&&roomMetadata.phoneHostName]) : s ? s.id+':'+(s.stage||'')+':'+punishment : '';
    if(key===ovKey){if(scoreBoard) scoreBoard.render(roomMetadata);return;} ovKey=key;
    if(scoreBoard){scoreBoard.dispose();scoreBoard=null;}
    const ov=q('.ov'), box=q('.ovbox');
    if(!key){ ov.classList.remove('show'); ovScene=-1; return; }
    let h='';
    const P=pid=>v.players[pid];
    if(v.over) h=overHTML(v);
    else if(s.kind==='deckReveal'){
      const a=P(s.accused), cl=P(s.caller);
      h=`<div class="ovtitle disp ${s.lied?'red':'green'}">${s.lied?'Liar!':'Truth!'}</div>
        <p><b>${esc(a.name)}</b> claimed ${s.cards.length} ${s.cards.length===1?E.D1[s.table]:E.DK[s.table]}:</p>
        <div class="hand">${s.cards.map((c,i)=>dCard(c, 'flip '+(s.truth[i]?'good':'bad'), `style="animation-delay:${i*.18}s"`)).join('')}</div>
        <p style="margin-top:12px">${s.lied ? `<b>${esc(a.name)}</b> ${moonshine()?'drinks a shot':'takes the gun'}.` : `<b>${esc(cl.name)}</b> was wrong and ${moonshine()?'drinks a shot':'takes the gun'}.`}</p>`;
    } else if(s.kind==='showdown'){
      h=`<div class="ovtitle disp brass">Showdown</div><div class="revealrow">${s.board.map(c=>pCard(c,'sm')).join('')}</div>
        ${s.rows.map((r,k)=>`<div class="revealrow flip" style="animation-delay:${k*.25}s"><span class="e">${esc(P(r.pid).emoji)}</span>${r.hand.map(c=>pCard(c,'sm '+(r.win?'good':'bad'))).join('')}<span class="hn ${r.win?'win':''}">${esc(r.name)}</span></div>`).join('')}
        <p><b>${s.winners.map(id=>esc(P(id).name)).join(' & ')}</b> ${s.winners.length>1?'split the hand':'takes the hand'}.</p>`;
    } else if(s.kind==='pull'){
      const p=P(s.pid), you=s.pid===v.me, res=s.stage==='result';
      const who = you ? `You ${esc(s.why)}.` : `<b>${esc(p.name)}</b> ${esc(s.why)}.`;
      const out = !res ? '' : s.dead ? `<span style="color:var(--red)">${moonshine()?'SPIKED!':esc(s.line)}</span>` : `<span style="color:var(--green)">${moonshine()?(s.jam?'Spat it out!':'Clean shot.'):(s.jam?'It JAMMED!':'*click*')}</span>`;
      const sceneClass=moonshine()?(res?(s.dead?'bad-batch':'good-batch'):'moon-wait'):(res&&s.dead?'banged':'');
      const prop=moonshine()?JUG:GUN.replace('class="gun"', `class="gun ${res?'':'shaking'}"`);
      h=`${moonshine()?'<div class="lbl">SHOT-GLASS ROULETTE</div>':''}<p>${who} Odds: <b>${esc(punishmentText(s.odds))}</b></p>
        <div class="scene ${sceneClass}">${prop}<div class="victim ${res?(s.dead?'ghosted':''):moonshine()?'held-breath':'shaking'}">${res&&s.dead?'👻':esc(p.emoji)}</div></div>
        <div class="result disp ${res?'':'dots'}">${!res&&moonshine()?'Bottoms up…':out}</div>`;
      if(res && s.dead && you && root.navigator && navigator.vibrate) try{ navigator.vibrate([200,80,400]); }catch(e){}
    }
    box.innerHTML=h; ov.classList.add('show');
    if(v.over){scoreBoard=createRoomScore(q('.room-score-slot'),{baseline:previousRoomMetadata});scoreBoard.render(roomMetadata);}
    box.classList.toggle('flash', !!(!moonshine() && s && s.kind==='pull' && s.stage==='result' && s.dead));
    const sid = s ? s.id : 'over';
    if(sid!==ovScene){ box.style.animation='none'; void box.offsetWidth; box.style.animation=''; ovScene=sid; }
  }
  function doFx(){ const f=V.fx; if(!f) return; if(lastFx===null){ lastFx=f.n; return; } if(f.n!==lastFx){ lastFx=f.n; sfx(moonshine()?({spin:'pour',click:'gulp',bang:'poof'}[f.name]||f.name):f.name); } }
  function doBubbles(){
    const b=V.bubbles||{};
    Object.keys(b).forEach(pid=>{
      if(!V.players.some(p=>p.pid===Number(pid) && p.participating!==false)) return;
      const x=b[pid]; if(seenB[pid]===undefined && lastV<0){ seenB[pid]=x.n; return; }
      if(seenB[pid]===x.n) return; seenB[pid]=x.n;
      const el=q(`.seat[data-pid="${pid}"] .bubble`); if(!el) return;
      el.textContent=punishmentText(x.t); el.classList.add('show'); clearTimeout(bubT[pid]); bubT[pid]=setTimeout(()=>el.classList.remove('show'),2400);
    });
  }
  function canEmote(){
    return !disposed && role==='player' && V && Number.isInteger(V.me) && V.me>=0 && V.me<4 &&
      V.players.some(p=>p.pid===V.me && p.participating!==false) && typeof opts.onEmote==='function';
  }
  function closeEmotes(){
    q('.emote-tray').hidden=true;
    q('[data-act="emotes"]').setAttribute('aria-expanded','false');
  }
  function closeOptionsOnEscape(e){
    if(e.key!=='Escape') return;
    q('.phone-options').open=false;
    closeEmotes();
  }
  host.addEventListener('keydown',closeOptionsOnEscape);
  function refreshEmotes(){
    const cooling=Date.now()<nextEmote, enabled=canEmote();
    for(const id of Object.keys(EMOTES)) q(`[data-emote="${id}"]`).disabled=!enabled || cooling;
    q('.emote-hint').textContent=!enabled?'Watching the table':cooling?'Give it a moment…':'One face every 2.5 sec';
    const mute=q('[data-act="emote-mute"]');
    mute.textContent=emotesMuted?'Emotes: muted':'Mute emotes';
    mute.setAttribute('aria-pressed',String(emotesMuted));
  }
  function emote(message){
    if(disposed || !V || !message || !Number.isInteger(message.pid) || message.pid<0 || message.pid>3 ||
      typeof message.id!=='string' || !Object.prototype.hasOwnProperty.call(EMOTES,message.id) || !Number.isSafeInteger(message.n) || message.n<1 ||
      !V.players.some(p=>p.pid===message.pid && p.participating!==false) || message.n<=(seenEmotes[message.pid]||0)) return false;
    seenEmotes[message.pid]=message.n;
    if(emotesMuted) return false;
    const el=q(`.seat[data-pid="${message.pid}"] .emote-bubble`);
    if(!el) return false;
    const player=V.players.find(p=>p.pid===message.pid);
    el.innerHTML=emoteFace(message.id)+`<span class="emote-announcement">${esc(player.name)}: ${EMOTES[message.id].label}</span>`;
    el.classList.remove('show'); void el.offsetWidth; el.classList.add('show');
    clearTimeout(emoteTimers[message.pid]);
    emoteTimers[message.pid]=setTimeout(()=>clearEmote(message.pid),2300);
    return true;
  }
  function clearEmote(pid){
    clearTimeout(emoteTimers[pid]); delete emoteTimers[pid];
    const el=q(`.seat[data-pid="${pid}"] .emote-bubble`);
    if(el){ el.classList.remove('show'); el.innerHTML=''; }
  }
  function toggleEmoteMute(){
    emotesMuted=!emotesMuted;
    try{ root.localStorage.setItem(EMOTE_KEY,emotesMuted?'1':'0'); }catch(e){}
    if(emotesMuted) for(let pid=0;pid<4;pid++) clearEmote(pid);
    refreshEmotes();
    if(opts.onEmoteMute) opts.onEmoteMute(emotesMuted);
  }
  function render(v,metadata){
    if(!v) return;
    previousRoomMetadata=roomMetadata;
    if(metadata){punishment=metadata.punishment==='moonshine'?'moonshine':'revolver';roomMetadata=metadata;}
    const first=lastV<0;
    if(v.v!==lastV){ pending=false; clearTimeout(pendT); }
    V=v;
    q('.g').setAttribute('data-mode',v.mode==='poker'?'poker':'deck');
    const context=JSON.stringify([v.mode,v.me,v.turn,v.phase,v.over,v.hand,v.poker&&v.poker.stage,v.switched]);
    if(context!==choiceContext){ sel.clear(); picking=false; choiceContext=context; selectionChanged(); }
    if(v.mode==='deck' && sel.size>deckPlayLimit()){sel=new Set([...sel].slice(0,deckPlayLimit()));selectionChanged();}
    if(!built){ buildSeats(); built=true; }
    q('.htxt').innerHTML=`<b>The House:</b> “${esc(punishmentText(v.house))}”`;
    q('.msg').textContent=punishmentText(v.msg);
    updateSeats(); renderTable(); if(role==='player') renderControls(); renderOverlay(); doFx();
    q('[data-act="room-invite"]').hidden=!ownsRoom();
    if(first){ Object.keys(v.bubbles||{}).forEach(k=>seenB[k]=v.bubbles[k].n); }
    doBubbles(); refreshEmotes(); lastV=v.v;
  }
  function send(a){
    const player=V && V.players && V.players[V.me];
    if(disposed || pending || role!=='player' || !V || !V.myTurn || V.over || !player || !player.alive || player.participating===false) return;
    pending=true; renderControls();
    clearTimeout(pendT); pendT=setTimeout(()=>{ pending=false; if(V) renderControls(); }, 3000);
    opts.send(a);
  }
  function toast(m){ const t=q('.toast'); if(!t) return; t.textContent=m; t.classList.add('show'); clearTimeout(t._t); t._t=setTimeout(()=>t.classList.remove('show'),2600); }
  function error(m){ pending=false; toast(m); if(V) renderControls(); }
  host.onclick=e=>{
    if(disposed) return;
    const b=e.target.closest('[data-act]'); if(!b || b.disabled) return;
    const a=b.dataset.act, i=+b.dataset.i; ac();
    switch(a){
      case 'options': closeEmotes(); return;
      case 'emotes': {
        q('.phone-options').open=false;
        const tray=q('.emote-tray'); tray.hidden=!tray.hidden;
        b.setAttribute('aria-expanded',String(!tray.hidden)); refreshEmotes(); return;
      }
      case 'emote-close': closeEmotes(); return;
      case 'emote-mute': toggleEmoteMute(); return;
      case 'emote': {
        const id=b.dataset.emote;
        if(!canEmote() || Date.now()<nextEmote || typeof id!=='string' || !Object.prototype.hasOwnProperty.call(EMOTES,id)) return;
        nextEmote=Date.now()+2500; closeEmotes(); refreshEmotes();
        clearTimeout(emoteCooldownT); emoteCooldownT=setTimeout(()=>{ if(!disposed) refreshEmotes(); },2500);
        opts.onEmote(id); return;
      }
      case 'pack':
        cardPack=CARD_PACKS[(CARD_PACKS.indexOf(cardPack)+1)%CARD_PACKS.length];
        try{ root.localStorage.setItem(CARD_PACK_KEY,cardPack); }catch(e){}
        b.textContent='Cards: '+packName();
        if(V){ renderTable(); if(role==='player') renderControls(); ovKey=''; renderOverlay(); }
        return;
      case 'mute': muted=!muted; b.textContent=muted?'🔇':'🔊'; return;
      case 'leave': return opts.onLeave && opts.onLeave();
      case 'again': return opts.onAgain && opts.onAgain();
      case 'room-again': if(ownsRoom() && V.over) return opts.onRoomAction('rematch');return;
      case 'room-invite': if(ownsRoom()) return opts.onRoomAction('invite');return;
      case 'sel': if(!canChooseDeck() || !Number.isInteger(i) || i<0 || i>=V.hand.length) return; if(sel.has(i)) sel.delete(i); else if(sel.size<deckPlayLimit()) sel.add(i); sfx('card'); return renderControls();
      case 'play': if(!canChooseDeck() || !sel.size || sel.size>deckPlayLimit()) return; { const idx=[...sel]; sel.clear(); return send({type:'play', idx}); }
      case 'accept': if(canActDeck() && finalChancePlayer()) return send({type:'accept'});return;
      case 'pick': if(!pokerSwapState().allowed) return; picking=!picking; return renderControls();
      case 'swap': if(!picking || !pokerSwapState().allowed || !Number.isInteger(i) || i<0 || i>1 || i>=V.hand.length) return; picking=false; return send({type:'switch', idx:i});
      default: return send({type:a});
    }
  };
  function dispose(){
    if(scoreBoard){scoreBoard.dispose();scoreBoard=null;}
    disposed=true; closeEmotes(); clearTimeout(emoteCooldownT);
    for(let pid=0;pid<4;pid++) clearEmote(pid);
    sel.clear(); picking=false; pending=true; selectionChanged();
    clearTimeout(pendT);
    Object.values(bubT).forEach(clearTimeout);
    const t=q('.toast'); if(t) clearTimeout(t._t);
    V=null;
    host.removeEventListener('load',imageLoaded,true);
    host.removeEventListener('error',imageError,true);
    host.removeEventListener('keydown',closeOptionsOnEscape);
    host.onclick=null;
  }
  return {role, render, toast, error, dispose, emote};
}
root.LD_UI={create, sfx, unlock:ac, roomScoreHTML, createRoomScore};
})(window);
