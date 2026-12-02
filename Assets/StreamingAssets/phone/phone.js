/* Racket phone controller. Served by the Unity host on the local network; joins with the room code on the TV.
   Protocol (JSON over WebSocket at /ws), see Assets/LiarsDen/Net/Protocol/Protocol.cs:
     phone → host: {op:'hello', code, name, emoji, id}   {op:'act', a:{type, idx}}   {op:'choice', count} {op:'emote', id}
     host → phone: {op:'welcome'} {op:'reject'|'replaced', reason} {op:'lobby', code, mode, names, seated, waiting}
                   {op:'state', role:'player'|'watch', v:<view>} {op:'err', e} {op:'emote', pid, id, n}
   The host is authoritative; this page only renders the private view it is sent. */
(function(){
'use strict';
const E=window.LD_ENGINE, UI=window.LD_UI;
const app=document.getElementById('app');
const esc=s=>String(s==null?'':s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const cleanName=s=>String(s||'').replace(/[\u0000-\u001f\u007f<>]/g,'').trim().slice(0,12) || 'Sinner';
const EMOTE_IDS=['laugh','suspect','panic','gg','taunt','cheers'];
const MODES={deck:'Liar’s Deck', poker:'Liar’s Poker'};
const store={ get:k=>{ try{ return localStorage.getItem(k); }catch(e){ return null; } },
              set:(k,v)=>{ try{ localStorage.setItem(k,v); }catch(e){} } };
// A stable id per phone lets the host give you your seat back after a screen lock or Wi-Fi blip.
const clientId = store.get('ld_id') || (Math.random().toString(36).slice(2)+Date.now().toString(36));
store.set('ld_id', clientId);

let ws=null, ui=null, me=null, lobby=null, retries=0, leaving=false, retryT=null, watchdogT=null, fillEmptySeats=true;
let waitingScore=null, waitingCopy='';
let waitingKind='', controlCopy='', roomError='', roomPending=false, roomSnapshot=null, snapshotKey='', gameOver=false, uiGeneration=0, choiceLimit=3;

function applyRoomSnapshot(message){
  roomSnapshot={roomControls:message.roomControls===true,phoneHost:message.phoneHost===true,
    phoneHostName:typeof message.phoneHostName==='string'?message.phoneHostName.slice(0,32):'',
    showRules:message.showRules!==false,briefing:message.briefing===true,deckRule:message.deckRule==='shifty'?'shifty':'standard',maxPlayCards:message.maxPlayCards===5?5:3};
  const key=JSON.stringify([roomSnapshot,message.mode,message.punishment,message.fillEmptySeats,message.canStart]);
  if(key!==snapshotKey) roomError='';snapshotKey=key;roomPending=false;
}
function resetRoom(){roomSnapshot=null;snapshotKey='';roomPending=false;roomError='';gameOver=false;choiceLimit=3;}
function isPhoneHost(){return roomSnapshot && roomSnapshot.roomControls && roomSnapshot.phoneHost;}
function lobbyReady(){
  if(!lobby) return false;
  if(typeof lobby.canStart==='boolean') return lobby.canStart;
  const humans=Number.isInteger(lobby.humans)?lobby.humans:Array.isArray(lobby.names)?lobby.names.length:0;
  return humans>=(lobby.fillEmptySeats===false?2:1);
}
function requestRoom(action,changes){
  if(!isPhoneHost() || roomPending || !ws || ws.readyState!==1) return false;
  const message={op:'room',action};
  if(action==='configure'){
    if(!lobby || ui || roomSnapshot.briefing || !changes || typeof changes!=='object') return false;
    const keys=Object.keys(changes);
    if(!keys.length || keys.some(key=>!['mode','punishment','fillEmptySeats','showRules','deckRule','maxPlayCards'].includes(key))) return false;
    if('mode' in changes && !['deck','poker'].includes(changes.mode) || 'punishment' in changes && !['moonshine','revolver'].includes(changes.punishment) ||
      'fillEmptySeats' in changes && typeof changes.fillEmptySeats!=='boolean' || 'showRules' in changes && typeof changes.showRules!=='boolean') return false;
    if('deckRule' in changes && (!['standard','shifty'].includes(changes.deckRule) || (changes.mode||lobby.mode)!=='deck' || !['standard','shifty'].includes(lobby.deckRule))) return false;
    if('maxPlayCards' in changes && (![3,5].includes(changes.maxPlayCards) || (changes.mode||lobby.mode)!=='deck' || ![3,5].includes(lobby.maxPlayCards))) return false;
    Object.assign(message,changes);
  }else if(action==='start'){
    if(ui || !lobbyReady() || roomSnapshot.briefing) return false;
  }else if(action==='continue'){
    if(ui || !lobbyReady() || !roomSnapshot.briefing) return false;
  }else if(action==='cancel'){
    if(ui || !lobby || !roomSnapshot.briefing) return false;
  }else if(action==='rematch'){
    if(!ui || !gameOver) return false;
  }else if(action!=='invite' || roomSnapshot.briefing) return false;
  roomPending=true;roomError='';if(!send(message)) return false;
  if(!ui) waiting();
  return true;
}

function send(o){
  if(!ws || ws.readyState!==1) return false;
  const sock=ws;
  try{sock.send(JSON.stringify(o));return true;}
  catch(e){if(ws===sock){dropSocket();if(me && !leaving) lost();}return false;}
}
function dropSocket(){ clearTimeout(retryT); clearTimeout(watchdogT); if(ws){ const s=ws; ws=null; try{ s.close(); }catch(e){} } }
function clearUi(){ if(ui && ui.dispose) ui.dispose(); ui=null; uiGeneration++; }
function clearWaiting(){if(waitingScore) waitingScore.dispose();waitingScore=null;waitingCopy='';waitingKind='';controlCopy='';app.onchange=null;}
function watchSocket(sock){
  clearTimeout(watchdogT);
  // The host sends a lobby/state at least every two seconds. OPEN alone does not detect a Wi-Fi black hole.
  watchdogT=setTimeout(()=>{ if(ws!==sock || leaving) return; dropSocket(); lost(); },8000);
}
function notice(text, buttons){
  clearWaiting();
  app.innerHTML=`<div class="lobby"><div class="devil" aria-hidden="true">😈</div><p class="fine" style="font-size:17px">${text}</p>${buttons||''}</div>`;
}

// ---------- join form ----------
function form(err){
  dropSocket(); clearUi(); clearWaiting(); resetRoom(); me=null; lobby=null; fillEmptySeats=true;
  const q=new URLSearchParams(location.search);
  const code=(q.get('code')||store.get('ld_code')||'').toUpperCase().replace(/[^A-Z]/g,'').slice(0,4);
  const name=store.get('ld_name')||'';
  let emoji=store.get('ld_emoji'); if(!E.AVATARS.includes(emoji)) emoji=E.AVATARS[Math.floor(Math.random()*E.AVATARS.length)];
  app.innerHTML=`<div class="lobby"><div class="devil" aria-hidden="true">😈</div>
    <h1 class="logo disp">THE RACKET<small>Join the table</small></h1>
    <div class="panel">
      <label class="lbl" for="jc">Room code (it’s on the TV)</label><input id="jc" class="field code-in" maxlength="4" autocomplete="off" autocapitalize="characters" spellcheck="false" placeholder="ABCD" value="${esc(code)}">
      <label class="lbl" for="jn">Your name</label><input id="jn" class="field" maxlength="12" placeholder="Sinner" value="${esc(name)}">
      <div class="lbl">Your face (tap to change)</div><button class="avatar" data-go="emoji" aria-label="Change face">${emoji}</button>
    </div>
    <p class="fine err" aria-live="polite">${esc(err||'')}</p>
    <div class="btns"><button class="btn brass" data-go="go">Join</button></div></div>`;
  app.onclick=e=>{
    UI.unlock();
    const g=e.target.closest('[data-go]'); if(!g) return;
    if(g.dataset.go==='emoji'){ emoji=E.AVATARS[(E.AVATARS.indexOf(emoji)+1)%E.AVATARS.length]; g.textContent=emoji; return; }
    if(g.dataset.go==='go'){
      const c=app.querySelector('#jc').value.toUpperCase().replace(/[^A-Z]/g,'');
      if(c.length!==4){ app.querySelector('.err').textContent='Room codes are 4 letters.'; return; }
      me={code:c, name:cleanName(app.querySelector('#jn').value), emoji};
      store.set('ld_code',c); store.set('ld_name',me.name); store.set('ld_emoji',emoji);
      retries=0; connect();
    }
  };
}

// ---------- connection ----------
function connect(){
  dropSocket(); leaving=false;
  clearUi();resetRoom();lobby=null;
  notice(`Joining <b>${esc(me.code)}</b>…`);
  let sock;
  try{ sock=new WebSocket((location.protocol==='https:'?'wss://':'ws://')+location.host+'/ws'); }catch(e){ return lost(); }
  ws=sock;
  watchSocket(sock);
  sock.onopen=()=>{ if(ws!==sock) return; send({op:'hello', code:me.code, name:me.name, emoji:me.emoji, id:clientId}); };
  sock.onmessage=ev=>{ if(ws!==sock) return; let m; try{ m=JSON.parse(ev.data); }catch(e){ return; } watchSocket(sock); handle(m); };
  sock.onclose=()=>{ if(ws!==sock) return; ws=null; clearTimeout(watchdogT); if(!leaving) lost(); };
}

function handle(m){
  switch(m.op){
    case 'welcome': retries=0; applyRoomSnapshot(m); if(!ui) waiting(); return;
    case 'reject': leaving=true; return form(m.reason||'The host turned you away.');
    case 'replaced': leaving=true; return form(m.reason||'This phone joined in another tab. Continue playing there, or tap Join to return here.');
    case 'lobby': lobby=m; applyRoomSnapshot(m);gameOver=false; fillEmptySeats=m.fillEmptySeats!==false; clearUi(); return waiting();
    case 'state': {
      if(!m.v) return;
      applyRoomSnapshot(m);gameOver=m.v.over===true;lobby=null;
      choiceLimit=m.v.mode==='poker'?1:m.v.deck && m.v.deck.maxPlayCards===5?5:3;
      clearWaiting();
      fillEmptySeats=m.fillEmptySeats!==false;
      const role = m.role==='player' ? 'player' : 'host'; // ui.js's 'host' role is the no-controls table view
      if(!ui || ui.role!==role){
        clearUi();
        const ownerSocket=ws, ownerGeneration=uiGeneration;
        const current=()=>ws===ownerSocket && ui && uiGeneration===ownerGeneration;
        ui=UI.create(app,{role, banner: role==='player' ? `Room ${me.code}` : `Watching ${me.code}`,
          send:a=>current() && role==='player' && send({op:'act', a}), onAgain:null, onLeave:()=>{if(current()) leave();},
          onRoomAction:action=>current()?requestRoom(action):false,
          onEmote: role==='player' ? id=>{ if(current() && EMOTE_IDS.includes(id)) send({op:'emote',id}); } : null,
          onSelection: role==='player' ? count=>{
            if(current() && Number.isInteger(count) && count>=0 && count<=choiceLimit) send({op:'choice', count});
          } : null});
      }
      ui.render(m.v,{punishment:m.punishment,scores:m.scores,matches:m.matches,fillEmptySeats:m.fillEmptySeats,...roomSnapshot});
      return;
    }
    case 'emote': if(ui && ui.emote) ui.emote(m); return;
    case 'err': roomPending=false;roomError=typeof m.e==='string'?m.e.slice(0,512):'The room could not make that change.';
      if(ui) ui.error(roomError);else if(me) waiting();return;
  }
}

function waiting(){
  const briefing=!!(roomSnapshot && roomSnapshot.briefing),kind=briefing?'briefing':'lobby';
  if(waitingKind!==kind){
    clearWaiting();waitingKind=kind;
    if(briefing){
      app.innerHTML='<main class="phone-briefing"><div class="tv-mark" aria-hidden="true"><span>TV</span></div><p class="briefing-kicker">THE HOUSE HAS A FEW RULES</p><h1 class="disp">Look at the TV</h1><div class="briefing-action"></div><p class="room-error" role="status" aria-live="polite"></p><button class="briefing-leave" data-go="leave">Leave room</button></main>';
    }else{
      app.innerHTML='<div class="lobby phone-waiting"><div class="waiting-brand"><span aria-hidden="true">😈</span><b>THE RACKET</b></div><h2 class="disp big">You’re in.</h2><div class="waiting-summary"></div><div class="phone-room-controls"></div><p class="room-error" role="status" aria-live="polite"></p><div class="waiting-score"></div><button class="btn ghost" data-go="leave">Leave</button></div>';
      waitingScore=UI.createRoomScore(app.querySelector('.waiting-score'));
    }
  }
  bindWaiting();
  app.querySelector('.room-error').textContent=roomError;
  if(briefing){
    const text=isPhoneHost()?`<p>Read the rules together, then start the table.</p><button class="btn brass" data-room="continue" ${!lobbyReady()||roomPending?'disabled':''}>${roomPending?'Updating…':'Everyone ready? Continue'}</button><button class="briefing-back" data-room="cancel" ${roomPending?'disabled':''}>Back to lobby</button>`
      :`<p>${esc(roomSnapshot.phoneHostName||'Your host')} will start when everyone’s ready.</p>`;
    if(text!==controlCopy){app.querySelector('.briefing-action').innerHTML=text;controlCopy=text;}
    return;
  }
  const L=lobby, names=L && Array.isArray(L.names) ? L.names : [];
  const where = L && MODES[L.mode] ? `, playing ${MODES[L.mode]}` : '';
  const seat = !L ? '' : L.seated ? ' You’ve got a seat.' : ' The table’s full, so you’ll watch this one.';
  const penalty = L && L.punishment==='moonshine' ? 'Moonshine · shot-glass roulette' : 'Classic revolver';
  const fills = !L || L.fillEmptySeats!==false;
  const humans = L && Number.isInteger(L.humans) && L.humans>=0 && L.humans<=4 ? L.humans : names.length;
  const ready = lobbyReady();
  const start = !fills && !ready ? ' At least 2 connected players are needed.' : isPhoneHost() ? ' Ready when you are.' : ' Waiting for the host to start…';
  const shifty=L && L.deckRule==='shifty';
  const composition=shifty?'Shifty Deck · 20 cards: each round assigns 4, 6 and 8 copies to Kings, Queens and Aces, plus 2 wild Jokers. Everyone sees the counts.'
    :'Standard · 20 cards: 6 Kings + 6 Queens + 6 Aces + 2 Jokers (wild).';
  const summary=`
    <p class="fine">Room <b>${esc(me.code)}</b>${where}.${seat}${start}</p>
    <p class="fine punishment-setting">${penalty}</p>
    ${L && L.mode==='deck'?`<p class="fine deck-rule-summary">${composition} ${L.maxPlayCards===5?'First Out · play up to 5. Empty your hand, then survive one final challenge to win the round.':'Classic · play 1–3 cards.'}</p>`:''}
    <p class="fine party-setting">Fill empty seats: <b>${fills?'Bots':'Friends only'}</b>${!fills?` · ${humans}/4 connected`:''}</p>
    ${!fills?'<p class="fine">During a game, disconnected players have 10 seconds to return before forfeiting.</p>':''}
    ${names.length ? `<div class="plist">${names.map(n=>`<div class="pl">${esc(n)}</div>`).join('')}</div>` : ''}`;
  if(summary!==waitingCopy){app.querySelector('.waiting-summary').innerHTML=summary;waitingCopy=summary;}
  const disabled=roomPending?'disabled':'',hostName=roomSnapshot&&roomSnapshot.phoneHostName;
  const controls=isPhoneHost() && L ? `<section class="room-settings" aria-label="Host room settings"><div class="room-host-label">You’re the host</div>
    <fieldset ${disabled}><legend>Game</legend><div class="room-segment">${['deck','poker'].map(mode=>`<button data-room="mode" data-value="${mode}" aria-pressed="${L.mode===mode}">${MODES[mode]}</button>`).join('')}</div></fieldset>
    ${L.mode==='deck' && ['standard','shifty'].includes(L.deckRule)?`<fieldset ${disabled}><legend>Deck preset · optional</legend><div class="room-segment"><button data-room="deck-rule" data-value="standard" aria-pressed="${!shifty}">Standard</button><button data-room="deck-rule" data-value="shifty" aria-pressed="${shifty}">Shifty Deck</button></div></fieldset>`:''}
    ${L.mode==='deck' && [3,5].includes(L.maxPlayCards)?`<fieldset ${disabled}><legend>Round rules</legend><div class="room-segment"><button data-room="play-limit" data-value="3" aria-pressed="${L.maxPlayCards!==5}">Classic (1–3)</button><button data-room="play-limit" data-value="5" aria-pressed="${L.maxPlayCards===5}">First Out (up to 5)</button></div></fieldset>`:''}
    <fieldset ${disabled}><legend>The House’s punishment</legend><div class="room-segment">${['moonshine','revolver'].map(value=>`<button data-room="punishment" data-value="${value}" aria-pressed="${L.punishment===value}">${value==='moonshine'?'Moonshine':'Revolver'}</button>`).join('')}</div></fieldset>
    <button class="room-fill" data-room="fill" ${disabled}>Fill empty seats: <b>${fills?'Bots':'Friends only'}</b><span>Change</span></button>
    <label class="room-rules"><input type="checkbox" data-room="rules" ${roomSnapshot.showRules?'checked':''} ${disabled}> Show quick rules on the TV</label>
    <button class="btn brass room-start" data-room="start" ${!ready||roomPending?'disabled':''}>${roomPending?'Updating…':roomSnapshot.showRules?'Start · quick rules first':'Start game'}</button>
    ${!ready?`<p class="room-ready-note">${fills?'Waiting for a connected player.':'At least 2 connected players are needed.'}</p>`:''}</section>`
    :roomSnapshot&&roomSnapshot.roomControls?`<p class="room-owner"><b>${esc(hostName||'The host')}</b> controls this room.</p>`:'';
  if(controls!==controlCopy){app.querySelector('.phone-room-controls').innerHTML=controls;controlCopy=controls;}
  waitingScore.render(L);
}

function bindWaiting(){
  const ownerSocket=ws;
  app.onclick=e=>{
    UI.unlock();if(ws!==ownerSocket) return;
    if(e.target.closest('[data-go="leave"]')){leave();return;}
    const button=e.target.closest('[data-room]');if(!button || button.disabled) return;
    const action=button.dataset.room;
    if(action==='mode') requestRoom('configure',{mode:button.dataset.value});
    else if(action==='deck-rule') requestRoom('configure',{deckRule:button.dataset.value});
    else if(action==='play-limit') requestRoom('configure',{maxPlayCards:Number(button.dataset.value)});
    else if(action==='punishment') requestRoom('configure',{punishment:button.dataset.value});
    else if(action==='fill') requestRoom('configure',{fillEmptySeats:lobby&&lobby.fillEmptySeats===false});
    else if(action==='start'||action==='continue'||action==='cancel') requestRoom(action);
  };
  app.onchange=e=>{
    if(ws!==ownerSocket) return;
    const input=e.target.closest('[data-room="rules"]');if(!input || input.disabled) return;
    requestRoom('configure',{showRules:input.checked===true});
    // Restore the server's checkbox until the next authoritative snapshot acknowledges the change.
    input.checked=!!(roomSnapshot && roomSnapshot.showRules);
  };
}

function leave(){ leaving=true; form(); }

function lost(){
  clearUi();resetRoom();
  if(retries<6){
    const wait=Math.min(8000, 1000*Math.pow(2, retries++));
    notice('Lost the table. Reconnecting…<br><small>During a game, '+(fillEmptySeats?'a bot takes over after 10 seconds offline.':'a disconnected player forfeits after 10 seconds offline.')+'</small>', '<button class="btn ghost" data-go="leave">Leave</button>');
    app.onclick=e=>{ if(e.target.closest('[data-go="leave"]')) leave(); };
    retryT=setTimeout(connect, wait);
    return;
  }
  notice('Can’t reach the table. Is the game still open on the TV, and is this phone on the same Wi-Fi?',
    '<div class="btns"><button class="btn brass" data-go="retry">Try again</button><button class="btn ghost" data-go="leave">Back</button></div>');
  app.onclick=e=>{ if(e.target.closest('[data-go="retry"]')){ retries=0; connect(); } else if(e.target.closest('[data-go="leave"]')) leave(); };
}

// Phones freeze background tabs. Coming back to the page reconnects straight away (the seat is held briefly).
function resume(){if(document.visibilityState==='visible' && me && !leaving){ retries=0; connect(); }}
document.addEventListener('visibilitychange',()=>{
  // A suspended socket may still report OPEN after the network underneath it has disappeared.
  resume();
});
// Returning Wi-Fi and Safari's back/forward cache need not produce a visibility transition.
window.addEventListener('online',resume);
window.addEventListener('pageshow',event=>{if(event.persisted) resume();});

form();
})();
