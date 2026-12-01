// Network lifecycle regressions without a browser dependency. UI rendering is tested in the real browser.
const {test} = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const source = fs.readFileSync(path.join(__dirname, '../Assets/StreamingAssets/phone/phone.js'), 'utf8');
const uiSource = fs.readFileSync(path.join(__dirname, '../Assets/StreamingAssets/phone/ui.js'), 'utf8');

function phone() {
  const sockets = [], timers = new Map(), handlers = {}, views = [], metadata = [], options = [], emotes = [], memory = new Map();
  let sequence = 0, disposed = 0;
  const inputs = {'#jc': {value: 'ABCD'}, '#jn': {value: 'Phone'}, '.err': {textContent: ''}};
  const nodes=new Map();let markup='',appWrites=0;
  function node(key){
    if(inputs[key]) return inputs[key];
    if(!nodes.has(key)){
      const values=new Set();
      nodes.set(key,{innerHTML:'',textContent:'',style:{},attributes:{},offsetWidth:1,
        classList:{add:x=>values.add(x),remove:x=>values.delete(x),contains:x=>values.has(x),toggle:(x,on)=>on?values.add(x):values.delete(x)},
        setAttribute(name,value){this.attributes[name]=value;},querySelector:s=>node(key+' '+s),
        insertAdjacentHTML(_where,html){this.innerHTML+=html;},remove(){nodes.delete(key);this.removed=true;}});
    }return nodes.get(key);
  }
  const app = {get innerHTML(){return markup+[...nodes.values()].map(n=>n.innerHTML).join('');},
    set innerHTML(value){markup=value;appWrites++;nodes.clear();},onclick:null,querySelector:node};
  class Socket {
    constructor(url) { this.url=url; this.readyState=0; this.sent=[]; sockets.push(this); }
    send(text) { this.sent.push(JSON.parse(text)); }
    close() { this.readyState=3; this.onclose?.(); }
    open() { this.readyState=1; this.onopen?.(); }
    message(value) { this.onmessage?.({data:JSON.stringify(value)}); }
  }
  const document = {visibilityState:'visible', getElementById:()=>app, addEventListener:(key,fn)=>handlers[key]=fn};
  const context = {
    window:{LD_ENGINE:{AVATARS:['raccoon']}, LD_UI:{unlock(){}, create(_app,opts){
      options.push(opts);
      return {role:opts.role, render:(v,meta)=>{views.push(v);metadata.push(meta);}, emote:m=>emotes.push(m), error(){}, dispose(){disposed++;}};
    }}}, document, location:{protocol:'http:',host:'127.0.0.1:3000',search:''},
    localStorage:{getItem:key=>memory.get(key),setItem:(key,value)=>memory.set(key,value)},
    WebSocket:Socket, URLSearchParams,
    setTimeout:(fn,delay)=>{const id=++sequence;timers.set(id,{fn,delay});return id;},
    clearTimeout:id=>timers.delete(id),
  };
  const mockUI=context.window.LD_UI;
  vm.runInNewContext(uiSource,context,{filename:'ui.js'});
  mockUI.roomScoreHTML=context.window.LD_UI.roomScoreHTML;
  mockUI.createRoomScore=context.window.LD_UI.createRoomScore;
  context.window.LD_UI=mockUI;
  vm.runInNewContext(source, context, {filename:'phone.js'});
  const click = go => app.onclick({target:{closest:()=>({dataset:{go}})}});
  const room=(action,value)=>{const button={dataset:{room:action,value},disabled:false};app.onclick({target:{closest:selector=>selector==='[data-room]'?button:null}});};
  const rules=value=>{const input={checked:value,disabled:false};app.onchange?.({target:{closest:selector=>selector==='[data-room="rules"]'?input:null}});return input;};
  const wake = () => handlers.visibilitychange();
  const latest = () => sockets.at(-1);
  const receive = value => latest().message(value);
  const connect = () => {click('go');latest().open();receive({op:'welcome'});};
  const runTimer = delay => {
    const entry=[...timers].find(([,v])=>v.delay===delay);
    assert.ok(entry,`expected ${delay}ms timer`);
    timers.delete(entry[0]);entry[1].fn();
  };
  return {app,sockets,timers,views,metadata,options,emotes,click,room,rules,wake,latest,receive,connect,runTimer,node,get appWrites(){return appWrites;},get disposed(){return disposed;}};
}

const ownerLobby=(changes={})=>({op:'lobby',code:'ABCD',mode:'deck',punishment:'moonshine',names:['Phone'],seated:true,
  fillEmptySeats:true,humans:1,canStart:true,roomControls:true,phoneHost:true,phoneHostName:'Phone',showRules:true,briefing:false,...changes});
const roomState=(changes={})=>({op:'state',role:'player',roomControls:true,phoneHost:true,phoneHostName:'Phone',showRules:false,briefing:false,
  v:{v:1,me:0,hand:['K'],over:false},...changes});

test('only an authoritative phone owner configures the room; changes await server snapshots',()=>{
  const p=phone();p.connect();p.room('start');assert.equal(p.latest().sent.length,1);
  p.receive(ownerLobby({phoneHost:false}));p.room('mode','poker');p.rules(false);assert.equal(p.latest().sent.length,1);
  assert.doesNotMatch(p.app.innerHTML,/Host room settings/);assert.match(p.app.innerHTML,/Phone<\/b> controls this room/);
  p.receive(ownerLobby());assert.match(p.app.innerHTML,/Host room settings/);assert.match(p.app.innerHTML,/data-room="rules" checked/);
  const writes=p.appWrites;p.receive(ownerLobby());assert.equal(p.appWrites,writes);
  p.room('mode','poker');assert.deepEqual(p.latest().sent.at(-1),{op:'room',action:'configure',mode:'poker'});
  assert.match(p.node('.phone-room-controls').innerHTML,/data-value="deck" aria-pressed="true"/,'Mode is not guessed locally.');
  p.room('punishment','revolver');assert.equal(p.latest().sent.length,2,'A pending update is not duplicated.');
  p.receive(ownerLobby({mode:'poker'}));p.room('punishment','revolver');assert.deepEqual(p.latest().sent.at(-1),{op:'room',action:'configure',punishment:'revolver'});
  p.receive(ownerLobby({mode:'poker',punishment:'revolver'}));p.room('fill');assert.deepEqual(p.latest().sent.at(-1),{op:'room',action:'configure',fillEmptySeats:false});
  p.receive(ownerLobby({fillEmptySeats:false,humans:2,canStart:true}));const checkbox=p.rules(false);
  assert.deepEqual(p.latest().sent.at(-1),{op:'room',action:'configure',showRules:false});assert.equal(checkbox.checked,true);
  p.receive(ownerLobby({showRules:false}));assert.doesNotMatch(p.node('.phone-room-controls').innerHTML,/data-room="rules" checked/);
  p.room('mode','bad');p.room('punishment','bad');assert.equal(p.latest().sent.length,5);
  assert.ok(p.latest().sent.every(m=>m.op==='hello'||m.op==='room'));
});

test('start respects readiness and the briefing is only a TV cue until the owner continues',()=>{
  const p=phone();p.connect();p.receive(ownerLobby({fillEmptySeats:false,humans:1,canStart:false}));
  assert.match(p.node('.phone-room-controls').innerHTML,/data-room="start" disabled/);p.room('start');assert.equal(p.latest().sent.length,1);
  p.receive(ownerLobby({fillEmptySeats:false,humans:2,canStart:true}));p.room('start');p.room('start');
  assert.deepEqual(p.latest().sent.at(-1),{op:'room',action:'start'});assert.equal(p.latest().sent.length,2);
  p.receive(ownerLobby({briefing:true,humans:2}));
  assert.match(p.app.innerHTML,/Look at the TV/);assert.match(p.app.innerHTML,/Everyone ready\? Continue/);
  assert.doesNotMatch(p.app.innerHTML,/Host room settings|waiting-summary|room-score|data-emote|Pick 1|Match or fold/);
  const writes=p.appWrites;p.receive(ownerLobby({briefing:true,humans:2}));assert.equal(p.appWrites,writes,'The cue stays mounted through keepalives.');
  p.room('mode','poker');p.room('start');assert.equal(p.latest().sent.length,2);
  p.room('continue');assert.deepEqual(p.latest().sent.at(-1),{op:'room',action:'continue'});
  p.receive(ownerLobby({briefing:true,phoneHost:false,phoneHostName:'<b>Friend</b>'}));
  assert.match(p.app.innerHTML,/&lt;b&gt;Friend&lt;\/b&gt; will start/);assert.doesNotMatch(p.app.innerHTML,/data-room="continue"|Host room settings/);
  p.room('continue');assert.equal(p.latest().sent.length,3);
  assert.match(p.app.innerHTML,/Leave room/);assert.ok(![...p.timers.values()].some(t=>t.delay!==8000),'No automatic tutorial dismissal timer.');
  p.receive(roomState());assert.equal(p.views.length,1);assert.doesNotMatch(p.node('.briefing-action').innerHTML,/Continue/);
});

test('owner transfer and reconnect reject stale room callbacks without recreating the private UI',()=>{
  const p=phone();p.connect();p.receive(roomState({phoneHost:false}));
  const action=p.options.at(-1).onRoomAction;assert.equal(action('invite'),false);
  p.receive(roomState());assert.equal(p.options.length,1);assert.equal(p.metadata.at(-1).phoneHost,true);
  assert.equal(action('rematch'),false);assert.equal(action('invite'),true);assert.deepEqual(p.latest().sent.at(-1),{op:'room',action:'invite'});
  p.receive(roomState({phoneHost:false,phoneHostName:'Friend',v:{v:1,me:0,hand:['K'],over:true}}));assert.equal(action('rematch'),false);
  p.receive(roomState({v:{v:1,me:0,hand:['K'],over:true}}));assert.equal(p.options.length,1);
  assert.equal(action('rematch'),true);assert.deepEqual(p.latest().sent.at(-1),{op:'room',action:'rematch'});
  p.receive(ownerLobby({briefing:true}));assert.equal(action('invite'),false,'An old game callback cannot cover the briefing with a QR.');
  p.receive(roomState());assert.equal(action('invite'),false,'A new game UI invalidates previous callbacks even on the same socket.');
  p.wake();assert.equal(action('invite'),false);p.latest().open();p.receive(roomState());
  const before=p.latest().sent.length;assert.equal(action('invite'),false);assert.equal(p.latest().sent.length,before);
  assert.equal(p.options.at(-1).onRoomAction('invite'),true);
  assert.ok(p.sockets.flatMap(s=>s.sent).every(m=>m.op==='hello'||m.op==='room'));
});

test('only the owner can cancel the briefing when a friends-only player disconnects',()=>{
  const p=phone();p.connect();p.receive(ownerLobby({briefing:true,fillEmptySeats:false,humans:1,canStart:false}));
  assert.match(p.app.innerHTML,/data-room="continue" disabled/);assert.match(p.app.innerHTML,/Back to lobby/);
  p.room('continue');assert.equal(p.latest().sent.length,1);
  p.room('cancel');assert.deepEqual(p.latest().sent.at(-1),{op:'room',action:'cancel'});
  p.receive(ownerLobby({briefing:false,fillEmptySeats:false,humans:1,canStart:false}));
  assert.doesNotMatch(p.app.innerHTML,/Look at the TV/);assert.match(p.app.innerHTML,/Host room settings/);
  p.room('cancel');assert.equal(p.latest().sent.length,2);
  p.room('fill');assert.deepEqual(p.latest().sent.at(-1),{op:'room',action:'configure',fillEmptySeats:true});
  p.receive(ownerLobby({briefing:true,phoneHost:false,canStart:false}));
  assert.doesNotMatch(p.app.innerHTML,/Back to lobby|data-room="continue"/);p.room('cancel');assert.equal(p.latest().sent.length,3);
});

test('lobby errors are safe, persist over unchanged keepalives, and clear on the next host request',()=>{
  const p=phone();p.connect();p.receive(ownerLobby());p.room('start');
  p.receive({op:'err',e:'<img src=x onerror=bad> Need one more friend.'});
  assert.equal(p.node('.room-error').textContent,'<img src=x onerror=bad> Need one more friend.');
  assert.doesNotMatch(p.app.innerHTML,/<img src=x/);p.receive(ownerLobby());
  assert.match(p.node('.room-error').textContent,/Need one more friend/);
  p.room('mode','poker');assert.equal(p.node('.room-error').textContent,'');
  p.receive(ownerLobby({phoneHost:false}));const stale=p.app.onclick;
  const button={dataset:{room:'start'},disabled:false};stale({target:{closest:s=>s==='[data-room]'?button:null}});
  assert.equal(p.latest().sent.filter(m=>m.op==='room').length,2);
  p.receive({op:'lobby',mode:'deck',names:['Phone'],seated:true});assert.doesNotMatch(p.app.innerHTML,/Host room settings/);
  p.room('start');assert.equal(p.latest().sent.filter(m=>m.op==='room').length,2,'Older hosts never accidentally grant room ownership.');
});

test('emotes use a fixed message channel and never carry private hand or action fields',()=>{
  const p=phone();p.connect();p.receive({op:'state',role:'player',v:{me:0,hand:['K','A']}});
  for(const id of ['laugh','suspect','panic','gg','taunt','cheers']){
    p.options.at(-1).onEmote(id);assert.deepEqual(p.latest().sent.at(-1),{op:'emote',id});
  }
  const before=p.latest().sent.length;
  for(const id of ['__proto__','constructor','other',null,['laugh'],{id:'laugh'}]) p.options.at(-1).onEmote(id);
  assert.equal(p.latest().sent.length,before);
  assert.ok(p.latest().sent.every(message=>message.op!=='act' && message.op!=='choice'));
  p.receive({op:'state',role:'watch',v:{me:-1}});assert.equal(p.options.at(-1).onEmote,null);
});

test('emote receive dispatch survives spectator mode and ignores a socket replaced on wake',()=>{
  const p=phone();p.connect();p.receive({op:'emote',pid:0,id:'laugh',n:1});assert.equal(p.emotes.length,0);
  p.receive({op:'state',role:'watch',v:{me:-1}});
  p.receive({op:'emote',pid:1,id:'cheers',n:2});assert.equal(p.emotes.length,1);assert.equal(p.views.length,1);
  const old=p.latest();p.wake();old.message({op:'emote',pid:2,id:'taunt',n:3});assert.equal(p.emotes.length,1);
  p.latest().open();p.receive({op:'state',role:'player',v:{me:0}});
  p.receive({op:'emote',pid:0,id:'gg',n:4});assert.equal(p.emotes.length,2);assert.equal(p.emotes.at(-1).id,'gg');
  p.receive({op:'lobby',mode:'deck',names:['Phone']});p.receive({op:'emote',pid:0,id:'laugh',n:5});
  assert.equal(p.emotes.length,2);
});

test('host punishment stays outside the Core view and reaches phone/lobby presentation',()=>{
  const p=phone();p.connect();
  p.receive({op:'lobby',mode:'deck',names:['Phone'],seated:true,punishment:'moonshine'});
  assert.match(p.app.innerHTML,/Moonshine · shot-glass roulette/);
  p.receive({op:'state',role:'player',punishment:'moonshine',v:{me:0,hand:['K']}});
  assert.equal(p.metadata[0].punishment,'moonshine');assert.equal(p.views[0].punishment,undefined);
  p.receive({op:'state',role:'player',v:{me:0,hand:['Q']}});
  assert.equal(p.metadata[1].punishment,undefined);
  p.receive({op:'lobby',mode:'poker',names:[],punishment:'revolver'});
  assert.match(p.app.innerHTML,/Classic revolver/);
});

test('joining sends identity and private player states render',()=>{
  const p=phone();p.connect();
  const hello=p.latest().sent[0];
  assert.equal(hello.op,'hello');assert.equal(hello.code,'ABCD');assert.equal(hello.name,'Phone');assert.ok(hello.id);
  p.receive({op:'state',role:'player',v:{me:0,hand:['K']}});
  assert.equal(p.views.length,1);
  assert.equal(p.views[0].hand[0],'K');
});

test('waking replaces even an OPEN socket and keeps the same identity',()=>{
  const p=phone();p.connect();const old=p.latest(), id=old.sent[0].id;
  p.wake();assert.equal(p.sockets.length,2);assert.equal(old.readyState,3);
  p.latest().open();assert.equal(p.latest().sent[0].id,id);
});

test('callbacks from replaced sockets cannot send or overwrite the new screen',()=>{
  const p=phone();p.connect();const old=p.latest();p.wake();
  old.open();old.message({op:'reject',reason:'stale rejection'});old.message({op:'state',role:'player',v:{stale:true}});
  assert.equal(p.latest().sent.length,0);assert.equal(p.views.length,0);
  p.latest().open();p.receive({op:'welcome'});
  assert.match(p.app.innerHTML,/You’re in/);
});

test('silent OPEN connection times out and reconnects with backoff',()=>{
  const p=phone();p.connect();const old=p.latest();
  p.runTimer(8000);assert.equal(old.readyState,3);assert.match(p.app.innerHTML,/Reconnecting/);
  p.runTimer(1000);assert.equal(p.sockets.length,2);
});

test('leave cancels retries, tears down UI and does not reconnect on wake',()=>{
  const p=phone();p.connect();p.receive({op:'state',role:'player',v:{me:0}});
  p.latest().close();assert.equal(p.disposed,1);p.click('leave');p.wake();
  assert.equal(p.timers.size,0);assert.equal(p.sockets.length,1);assert.match(p.app.innerHTML,/Join the table/);
});

test('rejection displays its reason without retrying',()=>{
  const p=phone();p.connect();p.receive({op:'reject',reason:'Wrong room'});p.wake();
  assert.match(p.app.innerHTML,/Wrong room/);assert.equal(p.timers.size,0);assert.equal(p.sockets.length,1);
});

test('rematch lobby disposes the previous game UI',()=>{
  const p=phone();p.connect();p.receive({op:'state',role:'player',v:{me:0}});
  p.receive({op:'lobby',code:'ABCD',mode:'poker',names:['Phone'],seated:true,waiting:0});
  assert.equal(p.disposed,1);assert.match(p.app.innerHTML,/Liar’s Poker/);
  p.receive({op:'state',role:'player',v:{me:0,round:2}});assert.equal(p.views.length,2);
});

test('replacement by another tab stops retries instead of fighting over the seat',()=>{
  const p=phone();p.connect();const old=p.latest();
  p.receive({op:'replaced',reason:'Continue in the other tab.'});old.close();p.wake();
  assert.match(p.app.innerHTML,/Continue in the other tab/);assert.equal(p.timers.size,0);assert.equal(p.sockets.length,1);
});

test('wake discards old game UI so a rematch cannot reuse its scene cache',()=>{
  const p=phone();p.connect();p.receive({op:'state',role:'player',v:{me:0,scene:{id:1}}});
  p.wake();assert.equal(p.disposed,1);assert.match(p.app.innerHTML,/Joining/);
  p.latest().open();p.receive({op:'state',role:'player',v:{me:0,scene:{id:1},newGame:true}});
  assert.equal(p.views.length,2);assert.equal(p.views[1].newGame,true);
});

test('selection intent sends only a bounded integer count and spectators have no callback',()=>{
  const p=phone();p.connect();p.receive({op:'state',role:'player',v:{me:0,hand:['K','A']}});
  p.options.at(-1).onSelection(2);
  assert.deepEqual(p.latest().sent.at(-1),{op:'choice',count:2});
  const before=p.latest().sent.length;
  for(const value of [-1,4,1.5,'1',{idx:[0]},NaN]) p.options.at(-1).onSelection(value);
  assert.equal(p.latest().sent.length,before);
  p.options.at(-1).onSelection(0);assert.deepEqual(p.latest().sent.at(-1),{op:'choice',count:0});
  p.receive({op:'state',role:'watch',v:{me:-1}});
  assert.equal(p.options.at(-1).onSelection,null);
});

test('host bot mode and connected humans explain lobby readiness; older hosts keep bot filling',()=>{
  const p=phone();p.connect();
  p.receive({op:'lobby',mode:'deck',seated:true,names:['Phone'],fillEmptySeats:false,humans:1,canStart:false});
  assert.match(p.app.innerHTML,/Fill empty seats: <b>Friends only<\/b> · 1\/4 connected/);
  assert.match(p.app.innerHTML,/At least 2 connected players are needed/);
  p.receive({op:'lobby',mode:'deck',seated:true,names:['Phone','Friend'],fillEmptySeats:false,humans:2,canStart:true});
  assert.match(p.app.innerHTML,/Waiting for the host to start/);assert.doesNotMatch(p.app.innerHTML,/At least 2/);
  p.receive({op:'lobby',mode:'deck',seated:true,names:['Phone']});
  assert.match(p.app.innerHTML,/Fill empty seats: <b>Bots<\/b>/);assert.doesNotMatch(p.app.innerHTML,/Room score/);
  assert.deepEqual(p.latest().sent.map(m=>m.op),['hello'],'Lobby preferences are host-owned, never phone actions.');
});

test('room scores reach game, rematch lobby and reconnect without becoming private view or actions',()=>{
  const p=phone();p.connect();
  const scores=[{id:11,name:'<b>Friend</b>',emoji:'🦊',wins:2,human:true},{id:3,name:'Lucky Lou',emoji:'🐀',wins:1,human:false}];
  p.receive({op:'state',role:'player',matches:3,scores,fillEmptySeats:false,v:{v:8,me:0,hand:['K','A']}});
  assert.deepEqual(JSON.parse(JSON.stringify(p.metadata.at(-1).scores)),scores);
  assert.equal(p.metadata.at(-1).matches,3);assert.equal(p.metadata.at(-1).fillEmptySeats,false);
  assert.equal(p.views.at(-1).scores,undefined);assert.equal(p.views.at(-1).matches,undefined);
  p.receive({op:'lobby',mode:'deck',seated:true,names:['Phone'],matches:3,scores,fillEmptySeats:false,humans:1,canStart:false});
  assert.match(p.app.innerHTML,/Room leaderboard/);assert.equal(p.node('.waiting-score .score-matches').textContent,'3 games');
  assert.match(p.app.innerHTML,/&lt;b&gt;Friend&lt;\/b&gt;/);assert.doesNotMatch(p.app.innerHTML,/<b>Friend<\/b>/);
  assert.equal(p.node('.waiting-score .score-list [data-score-id="3"] .score-kind').textContent,'House bot');
  const old=p.latest();p.wake();old.message({op:'lobby',matches:99,scores,names:[]});
  assert.doesNotMatch(p.app.innerHTML,/99 games/);
  p.latest().open();p.receive({op:'state',role:'watch',matches:3,scores,v:{v:1,me:-1,hand:[]}});
  assert.equal(p.options.at(-1).onSelection,null);assert.equal(p.options.at(-1).onEmote,null);
  assert.equal(p.metadata.at(-1).matches,3);
  assert.ok(p.sockets.flatMap(s=>s.sent).every(m=>m.op==='hello'));
  p.receive({op:'state',role:'watch',v:{v:2,me:-1,hand:[]}});
  assert.equal(p.metadata.at(-1).scores,undefined);assert.equal(p.metadata.at(-1).matches,undefined);
});

test('reconnect explains host-selected forfeit or bot takeover without changing transport behavior',()=>{
  const p=phone();p.connect();
  p.receive({op:'state',role:'player',fillEmptySeats:false,v:{me:0,hand:['A']}});
  p.latest().close();assert.match(p.app.innerHTML,/forfeits after 10 seconds offline/);assert.doesNotMatch(p.app.innerHTML,/bot takes over/);
  p.runTimer(1000);p.latest().open();
  p.receive({op:'lobby',mode:'deck',names:['Phone'],fillEmptySeats:false,humans:1});
  assert.match(p.app.innerHTML,/10 seconds to return before forfeiting/);
  p.receive({op:'state',role:'player',v:{me:0,hand:['Q']}});p.latest().close();
  assert.match(p.app.innerHTML,/a bot takes over after 10 seconds offline/);
  assert.ok(p.sockets.flatMap(s=>s.sent).every(m=>m.op==='hello'));
});

test('lobby keepalives reuse leaderboard nodes and score changes never reconnect or submit actions',()=>{
  const p=phone();p.connect();
  const scores=[{id:1,name:'Friend',emoji:'🦊',wins:1,human:true},{id:2,name:'Lou',emoji:'🐀',wins:0,human:false}];
  const lobby={op:'lobby',mode:'deck',names:['Phone'],seated:true,matches:1,scores,fillEmptySeats:true};
  p.receive(lobby);const writes=p.appWrites,row=p.node('.waiting-score .score-list [data-score-id="2"]');
  const summary=p.node('.waiting-summary').innerHTML;
  p.receive(lobby);assert.equal(p.appWrites,writes);assert.equal(p.node('.waiting-summary').innerHTML,summary);
  p.receive({...lobby,matches:2,scores:scores.map(s=>s.id===2?{...s,wins:1}:s)});
  assert.equal(p.appWrites,writes);assert.equal(p.node('.waiting-score .score-list [data-score-id="2"]'),row);
  assert.equal(row.querySelector('.score-wins').textContent,'1');assert.ok(row.classList.contains('score-win'));
  assert.equal(p.sockets.length,1);assert.deepEqual(p.latest().sent.map(s=>s.op),['hello']);
  p.receive({op:'state',role:'player',v:{me:0,hand:['A']}});
  assert.ok(![...p.timers.values()].some(t=>t.delay===1800),'Entering play disposes lobby flashes.');
  p.receive({...lobby,matches:2,scores:scores.map(s=>s.id===2?{...s,wins:1}:s)});
  assert.ok(!p.node('.waiting-score .score-list [data-score-id="2"]').classList.contains('score-win'),'Remounting a known room is not another win.');
  p.latest().close();assert.ok(![...p.timers.values()].some(t=>t.delay===1800));
  assert.match(p.app.innerHTML,/Reconnecting/);
});
