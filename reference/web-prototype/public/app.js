/* Liar's Den app shell: menu, solo, host lobby, join. The host's browser runs the engine; everyone else gets their own view. */
(function(){
'use strict';
const E=window.LD_ENGINE, UI=window.LD_UI, NET=window.LD_TRANSPORT;
const app=document.getElementById('app');
const esc=s=>String(s==null?'':s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const cleanName=s=>String(s||'').replace(/[\u0000-\u001f\u007f<>]/g,'').trim().slice(0,12) || 'Sinner';
const cleanEmoji=s=>E.AVATARS.includes(s) ? s : '🦝';
const MODES={deck:'Liar’s Deck', poker:'Liar’s Poker'};
const BLURB={deck:'Play cards face down and claim they match the table card. Call “Liar!” if you don’t buy it. Get caught, or call it wrong, and you take the gun.',
             poker:'Texas Hold’em, but you bet bullets. Call to load another, fold and pull with what you’ve bet, or shove all 8 in. Losers spin the cylinder.'};
let mode='deck', ui=null, G=null, room=null, st=null, timers=[];

function cleanup(){ timers.forEach(clearInterval); timers=[]; if(room){ try{ room.leave(); }catch(e){} room=null; } ui=null; G=null; st=null; }
function every(ms,fn){ const id=setInterval(fn,ms); timers.push(id); return id; }
function notice(text, back){ app.innerHTML=`<div class="lobby"><div class="devil">😈</div><p class="fine" style="font-size:17px">${text}</p>${back?'<button class="btn ghost" data-go="menu">Back</button>':''}</div>`; app.onclick=e=>{ if(e.target.closest('[data-go="menu"]')) menu(); }; }
function makeCode(){ const A='ABCDEFGHJKMNPQRSTUVWXYZ'; let s=''; for(let i=0;i<4;i++) s+=A[Math.floor(Math.random()*A.length)]; return s; }
window.LD_onNetError = code => {
  const m = code==='not_permitted' ? 'You can watch but not play: ask the host to share this page with you as a Contributor.' : 'Connection hiccup. Hang tight.';
  if(ui) ui.error(m);
};

// ---------- menu ----------
function menu(){
  cleanup();
  app.innerHTML=`<div class="menu">
    <div class="devil" aria-hidden="true">😈</div>
    <h1 class="logo disp">Liar’s Den<small>The Devil’s Table</small></h1>
    <div class="seg" role="radiogroup" aria-label="Game">${Object.keys(MODES).map(m=>`<button data-m="${m}" class="${mode===m?'on':''}" role="radio" aria-checked="${mode===m}">${MODES[m]}</button>`).join('')}</div>
    <p class="fine">${BLURB[mode]}</p>
    <div class="modes">
      <button class="mode" data-go="solo"><h2 class="disp">Play solo</h2><p>You against Lou, Vex and Tony.</p></button>
      <button class="mode" data-go="host"><h2 class="disp">Host a game</h2><p>Put this screen on the TV, or play on it too. Friends join from phones or PCs.</p></button>
      <button class="mode" data-go="join"><h2 class="disp">Join a game</h2><p>Got a 4-letter code? Start here.</p></button>
    </div></div>`;
  app.onclick=e=>{
    UI.unlock();
    const m=e.target.closest('[data-m]'); if(m){ mode=m.dataset.m; return menu(); }
    const g=e.target.closest('[data-go]'); if(!g) return;
    ({solo, host:hostLobby, join:joinForm})[g.dataset.go]();
  };
}

// ---------- solo ----------
function solo(){
  cleanup();
  G=E.create(mode,[{name:'You', emoji:'🦝', key:'local'}], Date.now());
  ui=UI.create(app,{role:'player', send:a=>{ const e=E.act(G,0,a,Date.now()); if(e) ui.error(e); ui.render(E.view(G,0)); }, onAgain:solo, onLeave:menu});
  ui.render(E.view(G,0));
  every(100,()=>{ if(G && E.tick(G,Date.now())) ui.render(E.view(G,0)); });
}

// ---------- host ----------
async function hostLobby(){
  cleanup();
  notice('Opening a room…');
  if(!(await NET.init())) return notice(NET.unavailableText, true);
  const code=makeCode();
  try{ room=await NET.join(code); }catch(e){ room=null; return notice('Couldn’t open a room right now. Try again in a moment.', true); }
  st={code, hostPlays:true, hostName:'Host', started:false, keyToPid:{}, hostPid:-1, loop:null, lastPush:0, pushT:null};
  room.presence({role:'host'});
  room.onPeers(ch=>{
    if(!st) return;
    if(st.started && G){ ch.left.forEach(peer=>{ const pid=st.keyToPid[peer]; if(pid!=null){ E.botify(G,pid,Date.now()); delete st.keyToPid[peer]; renderHost(); pushState(); } }); }
    else updateLobby();
  });
  room.on('act', onAct);
  every(2000,()=>{ if(!st) return; if(st.started) pushState(true); else sendLobby(); });
  renderLobby();
}
const lobbyPeers=()=>room.peers().filter(p=>!p.isMe && p.presence && p.presence.role==='player' && p.presence.name);
function seatedPeers(){ return lobbyPeers().slice(0, st.hostPlays?3:4); }
function renderLobby(){
  app.innerHTML=`<div class="lobby">
    <div class="codebox"><div class="lbl">Room code</div><div class="code disp">${st.code}</div><p class="fine">${NET.joinHint}</p></div>
    <div class="seg" role="radiogroup" aria-label="Game">${Object.keys(MODES).map(m=>`<button data-m="${m}" class="${mode===m?'on':''}" role="radio" aria-checked="${mode===m}">${MODES[m]}</button>`).join('')}</div>
    <div class="panel">
      <label class="check"><input type="checkbox" data-k="hostPlays" ${st.hostPlays?'checked':''}> I’m playing on this screen too</label>
      <p class="fine lobby-help"></p>
      <input class="field" data-k="hostName" maxlength="12" value="${esc(st.hostName)}" aria-label="Your name" ${st.hostPlays?'':'hidden'}>
    </div>
    <div class="plist"></div>
    <p class="fine lobby-extra"></p>
    <div class="btns"><button class="btn brass" data-go="start">Start</button><button class="btn ghost" data-go="menu">Back</button></div>
  </div>`;
  app.onclick=e=>{
    UI.unlock();
    const m=e.target.closest('[data-m]'); if(m){ mode=m.dataset.m; app.querySelectorAll('[data-m]').forEach(b=>{ b.classList.toggle('on',b.dataset.m===mode); b.setAttribute('aria-checked',b.dataset.m===mode); }); return updateLobby(); }
    const g=e.target.closest('[data-go]'); if(!g) return;
    if(g.dataset.go==='menu') return menu();
    if(g.dataset.go==='start' && !g.disabled) return startHosted();
  };
  app.onchange=e=>{ if(e.target.dataset.k==='hostPlays'){ st.hostPlays=e.target.checked; app.querySelector('[data-k="hostName"]').hidden=!st.hostPlays; updateLobby(); } };
  app.oninput=e=>{ if(e.target.dataset.k==='hostName') st.hostName=e.target.value; };
  updateLobby();
}
function updateLobby(){
  if(!st || st.started) return;
  const list=app.querySelector('.plist'); if(!list) return;
  const seated=seatedPeers(), extra=lobbyPeers().length-seated.length;
  const rows=[];
  if(st.hostPlays) rows.push(`<div class="pl"><span>🦝</span>${esc(cleanName(st.hostName))} (this screen)</div>`);
  seated.forEach(p=>rows.push(`<div class="pl"><span>${esc(cleanEmoji(p.presence.emoji))}</span>${esc(cleanName(p.presence.name))}</div>`));
  while(rows.length<4) rows.push('<div class="pl bot"><span>🤖</span>A bot sits here</div>');
  list.innerHTML=rows.join('');
  app.querySelector('.lobby-help').textContent = st.hostPlays
    ? 'Online style: this screen shows your own cards. Everyone else plays from their own phone or PC.'
    : 'TV / stream style: this screen is just the table. Everyone plays from their phones.';
  app.querySelector('.lobby-extra').textContent = extra>0 ? `${extra} more waiting. The table seats 4, so they’ll watch.` : '';
  const humans=(st.hostPlays?1:0)+seated.length, btn=app.querySelector('[data-go="start"]');
  btn.disabled=!humans; btn.textContent = humans ? `Start ${MODES[mode]}` : 'Waiting for players…';
  sendLobby();
}
function sendLobby(){
  if(!room || !st) return;
  const names=[]; if(st.hostPlays) names.push(cleanName(st.hostName));
  seatedPeers().forEach(p=>names.push(cleanName(p.presence.name)));
  room.emit('lobby',{code:st.code, mode, names});
}
function startHosted(){
  const humans=[];
  if(st.hostPlays) humans.push({name:cleanName(st.hostName), emoji:'🦝', key:'@host'});
  seatedPeers().forEach(p=>humans.push({name:cleanName(p.presence.name), emoji:cleanEmoji(p.presence.emoji), key:p.peer}));
  if(!humans.length) return;
  G=E.create(mode, humans, Date.now());
  st.started=true; st.keyToPid={}; G.players.forEach(p=>{ if(p.human) st.keyToPid[p.key]=p.pid; });
  st.hostPid = st.hostPlays ? 0 : -1;
  app.onchange=null; app.oninput=null;
  ui=UI.create(app,{role:st.hostPlays?'player':'host', banner:`Room ${st.code}`,
    send:a=>{ const e=E.act(G,0,a,Date.now()); if(e) ui.error(e); renderHost(); pushState(); },
    onAgain:backToLobby, onLeave:menu});
  renderHost(); pushState(true);
  st.loop=setInterval(()=>{ if(G && E.tick(G,Date.now())){ renderHost(); pushState(); } },100);
}
function renderHost(){ if(ui && G) ui.render(E.view(G, st.hostPid)); }
function pushState(force){
  if(!room || !G || !st) return;
  const now=Date.now();
  if(!force && now-st.lastPush<120){ clearTimeout(st.pushT); st.pushT=setTimeout(()=>pushState(true),130); return; }
  st.lastPush=now;
  G.players.forEach(p=>{ if(p.human && p.key && p.key!=='@host') room.emitTo(p.key,'state',{v:E.view(G,p.pid)}); });
  room.emit('state',{to:'*', v:E.view(G,-1)});
}
function onAct(m){
  if(!st || !st.started || !G) return;
  const pid=st.keyToPid[m.peer]; if(pid==null) return;
  const e=E.act(G,pid,m.data && m.data.a, Date.now());
  if(e) room.emitTo(m.peer,'err',{e:String(e).slice(0,120)});
  else { renderHost(); pushState(); }
}
function backToLobby(){ clearInterval(st.loop); st.started=false; G=null; ui=null; renderLobby(); }

// ---------- join ----------
function joinForm(){
  cleanup();
  let emoji=E.AVATARS[Math.floor(Math.random()*E.AVATARS.length)];
  app.innerHTML=`<div class="lobby"><h2 class="disp big">Join a game</h2>
    <div class="panel">
      <label class="lbl" for="jc">Room code</label><input id="jc" class="field code-in" maxlength="4" autocomplete="off" autocapitalize="characters" spellcheck="false" placeholder="ABCD">
      <label class="lbl" for="jn">Your name</label><input id="jn" class="field" maxlength="12" placeholder="Sinner">
      <div class="lbl">Your face (tap to change)</div><button class="avatar" data-go="emoji" aria-label="Change face">${emoji}</button>
    </div>
    <p class="fine err" aria-live="polite"></p>
    <div class="btns"><button class="btn brass" data-go="go">Join</button><button class="btn ghost" data-go="menu">Back</button></div></div>`;
  app.onclick=e=>{
    UI.unlock();
    const g=e.target.closest('[data-go]'); if(!g) return;
    if(g.dataset.go==='menu') return menu();
    if(g.dataset.go==='emoji'){ emoji=E.AVATARS[(E.AVATARS.indexOf(emoji)+1)%E.AVATARS.length]; g.textContent=emoji; return; }
    if(g.dataset.go==='go'){
      const code=app.querySelector('#jc').value.toUpperCase().replace(/[^A-Z]/g,'');
      if(code.length!==4){ app.querySelector('.err').textContent='Room codes are 4 letters.'; return; }
      doJoin(code, cleanName(app.querySelector('#jn').value), emoji);
    }
  };
}
async function doJoin(code,name,emoji){
  notice(`Joining ${code}…`);
  if(!(await NET.init())) return notice(NET.unavailableText, true);
  try{ room=await NET.join(code); }catch(e){ room=null; return notice('Couldn’t reach that room. Check your connection and try again.', true); }
  st={code, name, lastT:0, hostSeen:false};
  room.presence({role:'player', name, emoji});
  const isHost=peer=>{ const p=room.peers().find(x=>x.peer===peer); return !!(p && p.presence && p.presence.role==='host'); };
  room.on('lobby', m=>{ if(!st || !isHost(m.peer)) return; st.hostSeen=true; if(ui){ ui=null; st.lastT=0; } waiting(m.data); });
  room.on('state', m=>{
    const d=m.data; if(!st || !d || !d.v || !isHost(m.peer)) return;
    const mine = room.me && d.to===room.me;
    if(mine) st.lastT=Date.now(); else if(d.to!=='*' || Date.now()-st.lastT<5000) return;
    st.hostSeen=true; st.hostPeer=m.peer;
    const role = mine ? 'player' : 'host';
    if(!ui || ui.role!==role) ui=UI.create(app,{role, banner: mine ? `Room ${code}` : `Watching ${code}`, send:a=>room.emitTo(st.hostPeer,'act',{a}), onAgain:null, onLeave:menu});
    ui.render(d.v);
  });
  room.on('err', m=>{ if(st && ui && m.data && m.data.to===room.me) ui.error(m.data.e); });
  waiting(null);
  setTimeout(()=>{ if(st && !st.hostSeen && !ui) waiting(null,true); }, 7000);
}
function waiting(info, notFound){
  if(!st) return;
  const names = info && Array.isArray(info.names) ? info.names : [];
  app.innerHTML=`<div class="lobby"><div class="devil">😈</div>
    <h2 class="disp big">${notFound ? 'Hmm.' : 'You’re in.'}</h2>
    <p class="fine">${notFound ? `No host is answering on <b>${esc(st.code)}</b> yet. Check the code, or keep this open: you’ll connect as soon as they’re there.`
      : `Room <b>${esc(st.code)}</b>${info && MODES[info.mode] ? `, playing ${MODES[info.mode]}` : ''}. Waiting for the host to start…`}</p>
    ${names.length ? `<div class="plist">${names.map(n=>`<div class="pl">${esc(n)}</div>`).join('')}</div>` : ''}
    <button class="btn ghost" data-go="menu">Leave</button></div>`;
  app.onclick=e=>{ if(e.target.closest('[data-go="menu"]')) menu(); };
}
menu();
})();
