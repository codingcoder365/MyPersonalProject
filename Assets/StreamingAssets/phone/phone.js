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

function send(o){ if(ws && ws.readyState===1) ws.send(JSON.stringify(o)); }
function dropSocket(){ clearTimeout(retryT); clearTimeout(watchdogT); if(ws){ const s=ws; ws=null; try{ s.close(); }catch(e){} } }
function clearUi(){ if(ui && ui.dispose) ui.dispose(); ui=null; }
function clearWaiting(){if(waitingScore) waitingScore.dispose();waitingScore=null;waitingCopy='';}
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
  dropSocket(); clearUi(); clearWaiting(); me=null; lobby=null; fillEmptySeats=true;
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
  clearUi();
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
    case 'welcome': retries=0; if(!ui) waiting(); return;
    case 'reject': leaving=true; return form(m.reason||'The host turned you away.');
    case 'replaced': leaving=true; return form(m.reason||'This phone joined in another tab. Continue playing there, or tap Join to return here.');
    case 'lobby': lobby=m; fillEmptySeats=m.fillEmptySeats!==false; clearUi(); return waiting();
    case 'state': {
      if(!m.v) return;
      clearWaiting();
      fillEmptySeats=m.fillEmptySeats!==false;
      const role = m.role==='player' ? 'player' : 'host'; // ui.js's 'host' role is the no-controls table view
      if(!ui || ui.role!==role){
        clearUi();
        ui=UI.create(app,{role, banner: role==='player' ? `Room ${me.code}` : `Watching ${me.code}`,
          send:a=>send({op:'act', a}), onAgain:null, onLeave:leave,
          onEmote: role==='player' ? id=>{ if(EMOTE_IDS.includes(id)) send({op:'emote',id}); } : null,
          onSelection: role==='player' ? count=>{
            if(Number.isInteger(count) && count>=0 && count<=3) send({op:'choice', count});
          } : null});
      }
      ui.render(m.v,{punishment:m.punishment,scores:m.scores,matches:m.matches,fillEmptySeats:m.fillEmptySeats});
      return;
    }
    case 'emote': if(ui && ui.emote) ui.emote(m); return;
    case 'err': if(ui) ui.error(m.e); return;
  }
}

function waiting(){
  const L=lobby, names=L && Array.isArray(L.names) ? L.names : [];
  const where = L && MODES[L.mode] ? `, playing ${MODES[L.mode]}` : '';
  const seat = !L ? '' : L.seated ? ' You’ve got a seat.' : ' The table’s full, so you’ll watch this one.';
  const penalty = L && L.punishment==='moonshine' ? 'Moonshine · shot-glass roulette' : 'Classic revolver';
  const fills = !L || L.fillEmptySeats!==false;
  const humans = L && Number.isInteger(L.humans) && L.humans>=0 && L.humans<=4 ? L.humans : names.length;
  const ready = L && typeof L.canStart==='boolean' ? L.canStart : humans>=(fills?1:2);
  const start = !fills && !ready ? ' At least 2 connected players are needed.' : ' Waiting for the host to start…';
  if(!waitingScore){
    app.innerHTML='<div class="lobby phone-waiting"><div class="waiting-brand"><span aria-hidden="true">😈</span><b>THE RACKET</b></div><h2 class="disp big">You’re in.</h2><div class="waiting-summary"></div><div class="waiting-score"></div><button class="btn ghost" data-go="leave">Leave</button></div>';
    waitingScore=UI.createRoomScore(app.querySelector('.waiting-score'));
  }
  const summary=`
    <p class="fine">Room <b>${esc(me.code)}</b>${where}.${seat}${start}</p>
    <p class="fine punishment-setting">${penalty}</p>
    <p class="fine party-setting">Fill empty seats: <b>${fills?'Bots':'Friends only'}</b>${!fills?` · ${humans}/4 connected`:''}</p>
    ${!fills?'<p class="fine">During a game, disconnected players have 10 seconds to return before forfeiting.</p>':''}
    ${names.length ? `<div class="plist">${names.map(n=>`<div class="pl">${esc(n)}</div>`).join('')}</div>` : ''}`;
  if(summary!==waitingCopy){app.querySelector('.waiting-summary').innerHTML=summary;waitingCopy=summary;}
  waitingScore.render(L);
  app.onclick=e=>{ UI.unlock(); if(e.target.closest('[data-go="leave"]')) leave(); };
}

function leave(){ leaving=true; form(); }

function lost(){
  clearUi();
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
document.addEventListener('visibilitychange',()=>{
  // A suspended socket may still report OPEN after the network underneath it has disappeared.
  if(document.visibilityState==='visible' && me && !leaving){ retries=0; connect(); }
});

form();
})();
