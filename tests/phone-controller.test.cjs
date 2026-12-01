// Network lifecycle regressions without a browser dependency. UI rendering is tested in the real browser.
const {test} = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const source = fs.readFileSync(path.join(__dirname, '../Assets/StreamingAssets/phone/phone.js'), 'utf8');

function phone() {
  const sockets = [], timers = new Map(), handlers = {}, views = [], metadata = [], options = [], emotes = [], memory = new Map();
  let sequence = 0, disposed = 0;
  const inputs = {'#jc': {value: 'ABCD'}, '#jn': {value: 'Phone'}, '.err': {textContent: ''}};
  const app = {innerHTML: '', onclick: null, querySelector: key => inputs[key]};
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
  vm.runInNewContext(source, context, {filename:'phone.js'});
  const click = go => app.onclick({target:{closest:()=>({dataset:{go}})}});
  const wake = () => handlers.visibilitychange();
  const latest = () => sockets.at(-1);
  const receive = value => latest().message(value);
  const connect = () => {click('go');latest().open();receive({op:'welcome'});};
  const runTimer = delay => {
    const entry=[...timers].find(([,v])=>v.delay===delay);
    assert.ok(entry,`expected ${delay}ms timer`);
    timers.delete(entry[0]);entry[1].fn();
  };
  return {app,sockets,timers,views,metadata,options,emotes,click,wake,latest,receive,connect,runTimer,get disposed(){return disposed;}};
}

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
