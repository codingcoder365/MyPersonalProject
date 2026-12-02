const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const vm=require('node:vm');
const crypto=require('node:crypto');
const phoneRoot=process.env.RACKET_PHONE_ROOT || path.join(__dirname,'../Assets/StreamingAssets/phone');
const source=fs.readFileSync(path.join(phoneRoot,'ui.js'),'utf8');
const packs=['classic','house','moonshine','gilded'];

test('compact options and emotes never compete or change selected private cards',()=>{
  const p=setup();p.click('sel',0);p.click('sel',2);
  p.node('.phone-options').open=true;p.node('.emote-tray').hidden=true;
  p.click('emotes');assert.equal(p.node('.phone-options').open,false);assert.equal(p.node('.emote-tray').hidden,false);
  p.click('options');assert.equal(p.node('.emote-tray').hidden,true);
  p.click('pack');p.click('mute');
  assert.deepEqual(p.counts,[1,2]);assert.deepEqual(p.actions,[]);
  p.click('play');assert.deepEqual(p.actions,[{type:'play',idx:[0,2]}]);
});

test('Escape closes compact drawers without canceling a Poker swap and its listener is disposed',()=>{
  const p=setup('poker');p.click('pick');
  p.node('.phone-options').open=true;p.node('.emote-tray').hidden=false;
  const escape=p.listeners.get('keydown');assert.equal(typeof escape,'function');
  escape({key:'Escape'});assert.equal(p.node('.phone-options').open,false);assert.equal(p.node('.emote-tray').hidden,true);
  assert.deepEqual(p.counts,[1]);assert.deepEqual(p.actions,[]);
  p.click('swap',1);assert.deepEqual(p.actions,[{type:'switch',idx:1}]);
  p.ui.dispose();assert.equal(p.listeners.has('keydown'),false);
});

function classes(){
  const values=new Set();
  return {add:value=>values.add(value),remove:value=>values.delete(value),contains:value=>values.has(value),
    toggle:(value,on)=>on?values.add(value):values.delete(value)};
}

function cardImage(src,code){
  const img={hidden:false,dataset:{cardCode:code},classList:classes(),parentElement:{classList:classes()},
    getAttribute:name=>name==='src'?src:null,setAttribute:(name,value)=>{if(name==='src') src=value;}};
  img.classList.add('classic-face');return img;
}

function imagePaths(html){return [...html.matchAll(/<img[^>]+src="([^"]+)"/g)].map(match=>match[1]);}
function packPath(pack,code){return 'art/cards/'+(pack==='classic'?'':pack+'/')+code+'.png';}

function setup(mode='deck',storedPack,settings={}){
  const nodes=new Map(),counts=[],actions=[],emotes=[],roomActions=[],muteChanges=[],storage=new Map(),listeners=new Map(),timers=new Map();
  let now=1000,timerId=0;
  if(storedPack) storage.set('liarsden-card-pack',storedPack);
  if(settings.muted) storage.set('liarsden-emotes-muted','1');
  function node(key){if(!nodes.has(key)) nodes.set(key,{innerHTML:'',textContent:'',style:{},attributes:{},offsetWidth:1,classList:classes(),
    setAttribute(name,value){this.attributes[name]=value;},querySelector:s=>node(key+' '+s),
    insertAdjacentHTML(_where,html){this.innerHTML+=html;},remove(){nodes.delete(key);this.removed=true;}});return nodes.get(key);}
  const host=node('host');host.querySelector=node;
  host.addEventListener=(type,handler)=>listeners.set(type,handler);
  host.removeEventListener=(type,handler)=>{if(listeners.get(type)===handler) listeners.delete(type);};
  const E={ICON:{K:'♚',Q:'♛',A:'♠',J:'★'},D1:{K:'King'},DK:{K:'Kings'},STAGES:['Pre-flop'],SUITS:['♣','♦','♥','♠'],rl:r=>({11:'J',12:'Q',13:'K',14:'A'}[r]||String(r)),bestHand:()=>0,handName:()=> 'High card'};
  const context={window:{LD_ENGINE:E,localStorage:{getItem:key=>storage.get(key),setItem:(key,value)=>storage.set(key,value)}},Date:{now:()=>now},
    setTimeout:(fn,delay)=>{const id=++timerId;timers.set(id,{fn,due:now+delay});return id;},clearTimeout:id=>timers.delete(id)};
  vm.runInNewContext(source,context,{filename:'ui.js'});
  const ui=context.window.LD_UI.create(host,{role:settings.role||'player',onSelection:n=>counts.push(n),send:a=>actions.push(JSON.parse(JSON.stringify(a))),
    onRoomAction:action=>roomActions.push(action),
    onEmote:settings.role==='host'?null:id=>emotes.push(id),onEmoteMute:muted=>muteChanges.push(muted)});
  let view={v:1,mode,me:0,turn:0,phase:'turn',over:false,myTurn:true,house:'',msg:'',bubbles:{},fx:null,scene:null,switched:false,
    players:[0,1,2,3].map(pid=>({pid,name:'Player'+pid,emoji:'x',alive:true,cards:4,shots:0,bet:1,folded:false})),
    hand:mode==='deck'?['K','Q','A','J']:[{r:13,s:0},{r:12,s:1}],deck:{table:'K',pile:0,last:null},poker:{stage:0,board:[],pot:0,allin:-1}};
  ui.render(view);
  const click=(act,i,id)=>{const button=node('[data-act="'+act+'"]');button.disabled=false;button.dataset={act,i:String(i),emote:id};host.onclick({target:{closest:()=>button}});};
  const render=(change,metadata)=>{view={...view,...change};ui.render(view,metadata);};
  const advance=ms=>{now+=ms;for(const [id,timer] of [...timers]) if(timer.due<=now){timers.delete(id);timer.fn();}};
  return {ui,counts,actions,emotes,roomActions,muteChanges,click,render,node,host,storage,listeners,timers,advance,
    roomScoreHTML:context.window.LD_UI.roomScoreHTML,createRoomScore:context.window.LD_UI.createRoomScore};
}

test('room ownership transfers in place without changing selected cards or the poker picker',()=>{
  const p=setup();p.click('sel',0);p.click('sel',2);
  p.render({}, {roomControls:true,phoneHost:false,phoneHostName:'Friend'});
  p.click('room-invite');assert.deepEqual(p.roomActions,[]);assert.equal(p.node('[data-act="room-invite"]').hidden,true);
  p.render({}, {roomControls:true,phoneHost:true,phoneHostName:'Player0'});
  assert.equal(p.node('[data-act="room-invite"]').hidden,false);p.click('room-invite');assert.deepEqual(p.roomActions,['invite']);
  p.click('room-again');assert.deepEqual(p.roomActions,['invite'],'An active table cannot request a rematch.');
  assert.deepEqual(p.counts,[1,2]);assert.equal((p.node('.controls').innerHTML.match(/aria-pressed="true"/g)||[]).length,2);
  p.render({}, {roomControls:true,phoneHost:false});p.click('room-invite');assert.deepEqual(p.roomActions,['invite']);
  p.render({}, {});assert.equal(p.node('[data-act="room-invite"]').hidden,true);
  p.click('play');assert.deepEqual(p.actions,[{type:'play',idx:[0,2]}]);
  const poker=setup('poker');poker.click('pick');poker.render({}, {roomControls:true,phoneHost:true});poker.click('room-invite');
  assert.deepEqual(poker.counts,[1]);assert.equal((poker.node('.controls').innerHTML.match(/data-act="swap"/g)||[]).length,2);
  poker.click('swap',1);assert.deepEqual(poker.actions,[{type:'switch',idx:1}]);
});

test('only the current phone host sees and sends rematch; transfer does not replay score wins',()=>{
  const p=setup(),result={winner:1,name:'Friend',emoji:'🦊'},scores=[{id:1,name:'Friend',emoji:'🦊',wins:1,human:true}];
  p.render({over:true,myTurn:false,result},{roomControls:true,phoneHost:false,phoneHostName:'<b>Friend</b>',scores,matches:1});
  assert.doesNotMatch(p.node('.ovbox').innerHTML,/data-act="room-again"/);assert.match(p.node('.ovbox').innerHTML,/&lt;b&gt;Friend&lt;\/b&gt;/);
  p.click('room-again');assert.deepEqual(p.roomActions,[]);
  p.render({}, {roomControls:true,phoneHost:true,phoneHostName:'Player0',scores,matches:1});
  assert.match(p.node('.ovbox').innerHTML,/data-act="room-again"/);assert.equal(p.timers.size,0);
  p.click('room-again');assert.deepEqual(p.roomActions,['rematch']);assert.deepEqual(p.actions,[]);assert.deepEqual(p.emotes,[]);
  p.render({}, {roomControls:true,phoneHost:false,phoneHostName:'Friend',scores,matches:1});
  assert.doesNotMatch(p.node('.ovbox').innerHTML,/data-act="room-again"/);p.click('room-again');assert.deepEqual(p.roomActions,['rematch']);
  const watcher=setup('deck',null,{role:'host'});watcher.render({me:-1,hand:[],over:true,myTurn:false,result},{roomControls:true,phoneHost:false});
  watcher.click('room-again');watcher.click('room-invite');assert.deepEqual(watcher.roomActions,[],'Ordinary spectators have no room controls.');
});

test('a server-appointed replacement host can recover a finished room without receiving a private seat',()=>{
  const watcher=setup('deck',null,{role:'host'}),result={winner:1,name:'The House',emoji:'😈'};
  watcher.render({me:-1,hand:[],over:false,myTurn:false},{roomControls:true,phoneHost:true});
  watcher.click('room-again');watcher.click('room-invite');assert.deepEqual(watcher.roomActions,[],'Watching a live game never grants room actions.');
  watcher.render({over:true,result},{roomControls:true,phoneHost:true});
  assert.match(watcher.node('.ovbox').innerHTML,/data-act="room-again"/);
  watcher.click('room-again');assert.deepEqual(watcher.roomActions,['rematch']);
  assert.deepEqual(watcher.actions,[]);assert.deepEqual(watcher.counts,[]);assert.deepEqual(watcher.emotes,[]);
  watcher.render({}, {roomControls:true,phoneHost:false});watcher.click('room-again');
  assert.deepEqual(watcher.roomActions,['rematch'],'A later authority change revokes the callback immediately.');
});

test('the rules-only TV cue does not replace private gameplay or expose future pull outcomes',()=>{
  const p=setup();p.render({phase:'busy',myTurn:false,scene:{id:88,kind:'pull',stage:'spin',pid:1,why:'called it wrong',odds:'1 in 6',dead:true,jam:true,line:'hidden future'}},
    {roomControls:true,phoneHost:true,punishment:'moonshine'});
  assert.doesNotMatch(p.host.innerHTML+p.node('.ovbox').innerHTML+p.node('.controls').innerHTML,/Look at the TV|hidden future|SPIKED!/);
  assert.match(p.node('.controls').innerHTML,/data-act="sel"[^>]*disabled/,'Busy shared scenes do not invent playable actions.');
  assert.match(p.host.innerHTML,/data-act="emotes"/);p.click('emote',null,'suspect');assert.deepEqual(p.emotes,['suspect']);
  p.render({phase:'turn',myTurn:true,scene:null},{roomControls:true,phoneHost:true});p.click('sel',1);
  assert.deepEqual(p.counts,[1]);assert.deepEqual(p.actions,[]);
});

test('six emotes use their own cooldown without clearing or submitting a selected hand',()=>{
  const p=setup();p.click('sel',0);p.click('sel',2);
  const ids=['laugh','suspect','panic','gg','taunt','cheers'];
  for(const id of ids){
    p.click('emotes');p.click('emote',null,id);p.click('emote',null,'laugh');p.render({});
    assert.equal(p.emotes.at(-1),id);
    assert.deepEqual(p.counts,[1,2]);assert.equal(p.actions.length,0);
    assert.equal((p.node('.controls').innerHTML.match(/aria-pressed="true"/g)||[]).length,2);
    assert.equal(p.node('.emote-tray').hidden,true);
    p.advance(2499);p.click('emote',null,id);assert.equal(p.emotes.at(-1),id);
    p.advance(1);
  }
  assert.deepEqual(p.emotes,ids);
  p.click('play');assert.deepEqual(p.actions,[{type:'play',idx:[0,2]}]);assert.deepEqual(p.counts,[1,2,0]);
});

test('emotes and mute preserve the poker switch picker; incoming emotes never enter the action path',()=>{
  const p=setup('poker');p.click('pick');p.click('emote',null,'suspect');p.click('emote-mute');
  p.ui.emote({pid:1,id:'gg',n:1});p.render({});
  assert.deepEqual(p.counts,[1]);assert.equal(p.actions.length,0);
  assert.equal((p.node('.controls').innerHTML.match(/data-act="swap"/g)||[]).length,2);
  p.click('swap',1);assert.deepEqual(p.actions,[{type:'switch',idx:1}]);assert.deepEqual(p.counts,[1,0]);
  assert.deepEqual(p.emotes,['suspect']);assert.deepEqual(p.muteChanges,[true]);
});

test('seated ghosts can emote out of turn; spectators and invalid IDs cannot send',()=>{
  const p=setup();p.render({myTurn:false,players:[0,1,2,3].map(pid=>({pid,name:'Ghost'+pid,alive:false}))});
  for(const id of ['constructor','__proto__','<script>',null,['laugh']]) p.click('emote',null,id);
  assert.deepEqual(p.emotes,[]);p.click('emote',null,'gg');assert.deepEqual(p.emotes,['gg']);
  const spectator=setup('deck',null,{role:'host'});spectator.render({me:-1,hand:[],myTurn:false});
  spectator.click('emote',null,'laugh');assert.deepEqual(spectator.emotes,[]);assert.deepEqual(spectator.actions,[]);
  spectator.click('emote-mute');assert.deepEqual(spectator.muteChanges,[true]);
  p.advance(2500);p.render({me:-1,hand:[]});p.click('emote',null,'laugh');assert.deepEqual(p.emotes,['gg']);
});

test('received emotes are bounded, deduplicated and only use original local sticker assets',()=>{
  const p=setup(),bubble=p.node('.seat[data-pid="1"] .emote-bubble');
  assert.equal(p.ui.emote({pid:1,id:'suspect',n:4}),true);
  assert.match(bubble.innerHTML,/art\/emotes\/suspect.png/);assert.match(bubble.innerHTML,/Really\?/);
  assert.ok(bubble.classList.contains('show'));
  for(const message of [{pid:1,id:'laugh',n:4},{pid:1,id:'laugh',n:3},{pid:4,id:'laugh',n:5},
    {pid:'1',id:'laugh',n:5},{pid:1,id:'__proto__',n:5},{pid:1,id:'<img onerror=x>',n:5},
    {pid:1,id:['laugh'],n:5},{pid:1,id:'laugh',n:1.5},{pid:1,id:'laugh',n:Infinity}]){
    assert.equal(p.ui.emote(message),false);
  }
  assert.match(bubble.innerHTML,/Really\?/);assert.deepEqual(p.actions,[]);assert.deepEqual(p.counts,[]);
  p.advance(2300);assert.equal(bubble.classList.contains('show'),false);assert.equal(bubble.innerHTML,'');
  assert.equal(p.ui.emote({pid:1,id:'cheers',n:5}),true);
  for(const src of imagePaths(p.host.innerHTML)) if(src.startsWith('art/')) assert.ok(fs.existsSync(path.join(phoneRoot,src)));
});

test('all six drawn stickers have accessible names, distinct local artwork and no visible caption',()=>{
  const p=setup(),bubble=p.node('.seat[data-pid="1"] .emote-bubble');
  const labels={laugh:'Ha!',suspect:'Really?',panic:'Uh-oh',gg:'Nice play',taunt:'Your move',cheers:'Cheers'};
  const hashes=new Set();let sequence=1;
  p.click('sel',2);
  for(const [id,label] of Object.entries(labels)){
    assert.ok(p.host.innerHTML.includes(`data-emote="${id}" aria-label="Send ${label}"`));
    assert.equal(p.ui.emote({pid:1,id,n:sequence++}),true);
    assert.deepEqual(imagePaths(bubble.innerHTML),[`art/emotes/${id}.png`]);
    assert.ok(bubble.innerHTML.includes(`class="emote-face emote-${id}"`));
    assert.ok(bubble.innerHTML.includes(`<span class="emote-announcement">Player1: ${label}</span>`));
    assert.ok(!/<strong|emote-mark|emote-label/.test(bubble.innerHTML), 'received reactions have art and screen-reader text only');
    const bytes=fs.readFileSync(path.join(phoneRoot,'art/emotes',id+'.png'));
    assert.equal(bytes.subarray(1,4).toString(),'PNG');
    assert.equal(bytes.readUInt32BE(16),512);assert.equal(bytes.readUInt32BE(20),512);
    assert.equal(bytes[25],6,'stickers retain RGBA transparency');
    hashes.add(crypto.createHash('sha256').update(bytes).digest('hex'));
  }
  assert.equal(hashes.size,6);assert.deepEqual(p.actions,[]);assert.deepEqual(p.counts,[1]);
  const css=fs.readFileSync(path.join(phoneRoot,'style.css'),'utf8');
  const reduced=css.slice(css.lastIndexOf('@media (prefers-reduced-motion:reduce)'));
  assert.match(reduced,/\.emote-sticker/);assert.match(reduced,/animation:none!important/);assert.match(reduced,/transition:none!important/);
  for(const id of Object.keys(labels)) assert.ok(css.includes(`.emote-${id} .emote-sticker{animation:emote-${id} `));
});

test('a replacement sticker gets its full lifetime and expiry clears both art and announcement',()=>{
  const p=setup(),bubble=p.node('.seat[data-pid="0"] .emote-bubble');
  p.ui.emote({pid:0,id:'laugh',n:1});p.advance(1500);
  p.ui.emote({pid:0,id:'panic',n:2});p.advance(800);
  assert.ok(bubble.classList.contains('show'));assert.match(bubble.innerHTML,/art\/emotes\/panic.png/);
  assert.ok(!bubble.innerHTML.includes('emote-laugh'));assert.equal(p.timers.size,1);
  p.advance(1499);assert.ok(bubble.classList.contains('show'));
  p.advance(1);assert.equal(bubble.classList.contains('show'),false);assert.equal(bubble.innerHTML,'');
  assert.equal(p.timers.size,0);assert.deepEqual(p.actions,[]);assert.deepEqual(p.counts,[]);
});

test('room scores update at the same game version without clearing hand selection or poker picking',()=>{
  const scores=[{id:31,name:'Friend',emoji:'🦊',wins:1,human:true,points:3,awards:['Smooth Talker ×2']}];
  const p=setup();p.click('sel',0);p.click('sel',2);
  p.render({}, {scores,matches:1,fillEmptySeats:false});p.render({}, {scores:[{...scores[0],wins:2,points:6,awards:['Eagle Eye ×3']}],matches:2});
  assert.deepEqual(p.counts,[1,2]);assert.deepEqual(p.actions,[]);assert.deepEqual(p.emotes,[]);
  assert.equal((p.node('.controls').innerHTML.match(/aria-pressed="true"/g)||[]).length,2);
  assert.doesNotMatch(p.node('.ovbox').innerHTML,/Room leaderboard|winner-exclaim|Eagle Eye|Smooth Talker/);
  p.click('play');assert.deepEqual(p.actions,[{type:'play',idx:[0,2]}]);
  const poker=setup('poker');poker.click('pick');poker.render({}, {scores,matches:1});
  poker.render({}, {scores:[{...scores[0],points:6,awards:['High Roller ×4']}],matches:2});
  assert.deepEqual(poker.counts,[1]);assert.equal((poker.node('.controls').innerHTML.match(/data-act="swap"/g)||[]).length,2);
  poker.click('swap',0);assert.deepEqual(poker.actions,[{type:'switch',idx:0}]);
});

test('completed-game scores refresh independently, escape names, and never auto-send a winner emote',()=>{
  const p=setup(),scores=[{id:9,name:'<img src=x onerror=bad>',emoji:'🦊',wins:1,human:true},
    {id:4,name:'Lucky Lou',emoji:'🐀',wins:0,human:false}];
  p.render({over:true,myTurn:false,result:{winner:1,name:'<b>Winner</b>',emoji:'🦊'}},{scores,matches:1});
  let html=p.node('.ovbox').innerHTML;
  assert.match(p.node('.room-score-slot').innerHTML,/Room leaderboard/);assert.match(html,/How terribly predictable!/);
  assert.match(html,/&lt;b&gt;Winner&lt;\/b&gt;/);
  const row=p.node('.room-score-slot .score-list [data-score-id="9"]');
  assert.equal(row.querySelector('.score-name').textContent,'<img src=x onerror=bad>');
  assert.match(p.node('.room-score-slot .score-list').innerHTML,/&lt;img src=x onerror=bad&gt;/);
  assert.doesNotMatch(html,/<img src=x|<b>Winner/);
  assert.equal(p.node('.room-score-slot .score-list [data-score-id="4"] .score-kind').textContent,'House bot');
  p.render({}, {scores:[{...scores[0],wins:2},scores[1]],matches:2});
  assert.equal(p.node('.ovbox').innerHTML,html,'Updating scores preserves the actual result DOM.');
  assert.equal(p.node('.room-score-slot .score-matches').textContent,'2 games');assert.equal(row.querySelector('.score-wins').textContent,'2');
  p.render({}, {});assert.equal(p.node('.room-score-slot').innerHTML,'','Old-host metadata cannot reuse a previous scoreboard.');
  p.render({over:false,myTurn:true,scene:null,result:null,v:1,hand:['A','A']},{scores,matches:2});
  assert.equal(p.node('.ov').classList.contains('show'),false);
  assert.deepEqual(p.actions,[]);assert.deepEqual(p.emotes,[]);
  for(const bad of [{scores,matches:-1},{scores,matches:Infinity},{scores:'bad',matches:1},
    {scores:[{id:1,name:'x',emoji:'x',wins:-1}],matches:1}]) assert.equal(p.roomScoreHTML(bad),'');
  assert.equal((p.roomScoreHTML({scores:[scores[0],scores[0]],matches:1}).match(/data-score-id=/g)||[]).length,1);
});

test('leaderboard keeps opaque row identities and animates wins and rank changes once in stable order',()=>{
  const p=setup(),host=p.node('board'),board=p.createRoomScore(host);
  const scores=[{id:30,name:'Same name',emoji:'🐸',wins:1,human:true},
    {id:10,name:'Lou',emoji:'🐀',wins:2,human:false},{id:20,name:'Same name',emoji:'🦊',wins:1,human:true}];
  board.render({matches:4,scores});
  const first=p.node('board .score-list [data-score-id="10"]'),
    climbing=p.node('board .score-list [data-score-id="30"]'),falling=p.node('board .score-list [data-score-id="20"]');
  assert.equal(first.style.transform,'translateY(0px)');assert.equal(falling.style.transform,'translateY(66px)');
  assert.equal(climbing.style.transform,'translateY(132px)');assert.equal(p.timers.size,0,'A first snapshot is not a new win.');
  const rowsMarkup=p.node('board .score-list').innerHTML;
  board.render({matches:5,scores:scores.map(row=>row.id===30?{...row,wins:2,name:'New name'}:row)});
  assert.equal(p.node('board .score-list [data-score-id="30"]'),climbing,'Renaming cannot create a different player row.');
  assert.equal(p.node('board .score-list').innerHTML,rowsMarkup,'Updates do not replace or append existing row nodes.');
  assert.equal(climbing.style.transform,'translateY(66px)');assert.equal(falling.style.transform,'translateY(132px)');
  assert.equal(climbing.querySelector('.score-name').textContent,'New name');
  assert.equal(climbing.querySelector('.score-wins').textContent,'2');
  assert.ok(climbing.classList.contains('score-win'));assert.ok(climbing.classList.contains('score-up'));assert.ok(falling.classList.contains('score-down'));
  assert.equal(climbing.querySelector('.score-change').textContent,'↑1');assert.equal(falling.querySelector('.score-change').textContent,'↓1');
  assert.equal(climbing.attributes['aria-posinset'],'2');assert.equal(climbing.attributes['aria-setsize'],'3');
  assert.match(climbing.attributes['aria-label'],/^2\. New name, 2 wins$/);
  assert.equal(p.timers.size,2);
  p.advance(900);board.render({matches:5,scores:scores.map(row=>row.id===30?{...row,wins:2,name:'New name'}:row)});
  p.advance(900);assert.equal(p.timers.size,0,'Keepalives cannot extend win flashes forever.');
  assert.ok(!climbing.classList.contains('score-win'));assert.equal(climbing.querySelector('.score-change').textContent,'');
  assert.deepEqual(p.actions,[]);assert.deepEqual(p.emotes,[]);
});

test('new result celebrates an observed win but late joins, resets and removed rows do not manufacture wins',()=>{
  const scores=[{id:1,name:'Rook',emoji:'🦝',wins:0,human:true},{id:2,name:'Vex',emoji:'🐍',wins:0,human:false}];
  const p=setup();p.render({}, {scores,matches:0});
  const result={winner:0,name:'Rook',emoji:'🦝'},won=scores.map(row=>({...row,wins:row.id===1?1:0}));
  p.render({over:true,myTurn:false,result},{scores:won,matches:1});
  const winner=p.node('.room-score-slot .score-list [data-score-id="1"]');
  assert.ok(winner.classList.contains('score-win'));assert.equal(p.timers.size,1);
  p.click('mute');p.render({}, {scores:won,matches:1});assert.equal(p.timers.size,1,'Mute adds no scoreboard sound or repeated win.');
  const pending=[...p.timers.values()][0].fn;p.ui.dispose();assert.equal(p.timers.size,0);pending();
  assert.equal(p.node('.room-score-slot').innerHTML,'');
  const late=setup();late.render({over:true,myTurn:false,result},{scores:won,matches:1});
  assert.equal(late.timers.size,0);assert.ok(!late.node('.room-score-slot .score-list [data-score-id="1"]').classList.contains('score-win'));
  const board=late.createRoomScore(late.node('second-board'));
  board.render({scores:won,matches:1});const gone=late.node('second-board .score-list [data-score-id="2"]');
  board.render({scores:[won[0]],matches:1});assert.equal(gone.removed,true);
  board.render({scores,matches:0});assert.equal(late.node('second-board').hidden,true);assert.equal(late.timers.size,0);
  board.render({scores:won,matches:1});assert.equal(late.timers.size,1,'A new match after an observed zero baseline is a real win.');
  board.dispose();assert.equal(late.timers.size,0);board.render({scores:won,matches:1});assert.equal(late.node('second-board').innerHTML,'');
});

test('leaderboard uses original local cast portraits, bounded visible rows and reduced-motion transitions',()=>{
  const p=setup(),emojis=['🐀','🐍','🐷','🦝','🦊','🐸','🦉','🐙','🐔','😈'];
  const scores=emojis.map((emoji,id)=>({id:id+1,name:'Cast '+id,emoji,wins:0,human:true}));scores[0].wins=1;
  const html=p.roomScoreHTML({scores,matches:1});
  const house=p.roomScoreHTML({scores:[{id:99,name:'The House',emoji:'😈',wins:1,human:false}],matches:1});
  assert.match(house,/<small class="score-kind">The House<\/small>/);
  assert.doesNotMatch(house,/House bot|House regular/);
  const portraits=imagePaths(html);assert.equal(portraits.length,10);assert.equal(new Set(portraits).size,10);
  for(const portrait of portraits){assert.match(portrait,/^art\/portraits\/[A-Za-z]+\.png$/);assert.ok(fs.existsSync(path.join(phoneRoot,portrait)));}
  const big=Array.from({length:70},(_,id)=>({id:id+1,name:'x',emoji:'x',wins:id===63?1:0,human:true}));
  const bounded=p.roomScoreHTML({scores:big,matches:1});assert.equal((bounded.match(/data-score-id=/g)||[]).length,16);
  assert.ok(bounded.indexOf('data-score-id="64"')<bounded.indexOf('data-score-id="1"'),'Sort before trimming visible rows.');
  const css=fs.readFileSync(path.join(phoneRoot,'style.css'),'utf8');
  assert.match(css,/transition:transform \.55s cubic-bezier/);
  const reduced=css.slice(css.lastIndexOf('@media (prefers-reduced-motion:reduce)'));
  assert.match(reduced,/\.score-row/);assert.match(reduced,/\.score-tally/);assert.match(reduced,/animation:none!important;transition:none!important/);
});

test('non-participating slots stay empty rather than ghosted and cannot emit or retain reactions',()=>{
  const p=setup();p.click('sel',1);p.ui.emote({pid:0,id:'laugh',n:1});
  const players=[0,1,2,3].map(pid=>({pid,name:'Player'+pid,emoji:'🦝',alive:pid===1,cards:4,shots:0,participating:pid<2}));
  players[0].participating=false;
  p.render({players,bubbles:{0:{n:77,t:'must not appear'}}});
  const seat=p.node('.seat[data-pid="0"]');
  assert.ok(seat.classList.contains('empty'));assert.ok(!seat.classList.contains('dead'));
  assert.equal(p.node('.seat[data-pid="0"] .nm').textContent,'Empty seat');
  assert.equal(p.node('.seat[data-pid="0"] .ava').textContent,'');
  assert.equal(p.node('.seat[data-pid="0"] .cyl').innerHTML,'');
  assert.equal(p.node('.seat[data-pid="0"] .odds').textContent,'');
  assert.equal(p.node('.seat[data-pid="0"] .emote-bubble').innerHTML,'');
  assert.equal(p.node('.seat[data-pid="0"] .bubble').textContent,'');
  assert.deepEqual(p.counts,[1,0]);assert.match(p.node('.controls').innerHTML,/Watching this game/);
  p.click('emote',null,'laugh');assert.deepEqual(p.emotes,[]);
  assert.equal(p.ui.emote({pid:0,id:'gg',n:2}),false);
  players[0]={pid:0,name:'Ghost',emoji:'🦝',alive:false};p.render({players,myTurn:false});
  assert.ok(!seat.classList.contains('empty'));assert.ok(seat.classList.contains('dead'));
  assert.equal(p.node('.seat[data-pid="0"] .ava').textContent,'👻');
  p.click('emote',null,'gg');assert.deepEqual(p.emotes,['gg']);assert.deepEqual(p.actions,[]);
});

test('sticker exit drifts only eight pixels, respects reduced motion, and still expires while muted',()=>{
  const css=fs.readFileSync(path.join(phoneRoot,'style.css'),'utf8');
  assert.match(css,/\.emote-bubble\.show\{[^}]*animation:emote-fade-up 2\.3s linear both/);
  assert.match(css,/@keyframes emote-fade-up\{[^\n]*87%\{opacity:1;transform:translate\(-50%,-11px\)[^\n]*100%\{opacity:0;transform:translate\(-50%,-19px\)/);
  assert.match(css.slice(css.lastIndexOf('@media (prefers-reduced-motion:reduce)')),/\.emote-bubble[^}]*animation:none!important/);
  const p=setup();p.ui.emote({pid:0,id:'cheers',n:1});p.advance(2100);p.click('emote-mute');p.advance(500);
  assert.equal(p.node('.seat[data-pid="0"] .emote-bubble').innerHTML,'');assert.equal(p.timers.size,0);
  assert.deepEqual(p.actions,[]);
});

test('local mute removes visible emotes, remembers preference and never replays muted arrivals',()=>{
  const p=setup(),bubble=p.node('.seat[data-pid="0"] .emote-bubble');
  p.ui.emote({pid:0,id:'laugh',n:1});p.click('emote-mute');
  assert.equal(bubble.classList.contains('show'),false);assert.equal(bubble.innerHTML,'');assert.equal(p.storage.get('liarsden-emotes-muted'),'1');
  assert.equal(p.ui.emote({pid:0,id:'panic',n:2}),false);
  p.click('emote-mute');assert.equal(p.ui.emote({pid:0,id:'panic',n:2}),false);
  assert.equal(p.ui.emote({pid:0,id:'panic',n:3}),true);
  const restored=setup('deck',null,{muted:true});assert.equal(restored.ui.emote({pid:0,id:'laugh',n:1}),false);
  assert.equal(restored.node('[data-act="emote-mute"]').textContent,'Emotes: muted');
  assert.deepEqual(p.actions,[]);
});

test('disposing emotes cancels all transient timers and ignores late messages',()=>{
  const p=setup();p.click('emote',null,'taunt');p.ui.emote({pid:0,id:'taunt',n:1});
  assert.ok(p.timers.size>=2);p.ui.dispose();assert.equal(p.timers.size,0);
  assert.equal(p.node('.seat[data-pid="0"] .emote-bubble').innerHTML,'');
  assert.equal(p.ui.emote({pid:0,id:'laugh',n:2}),false);assert.equal(p.host.onclick,null);
  assert.deepEqual(p.emotes,['taunt']);assert.deepEqual(p.actions,[]);
});

test('deck selection emits counts only, caps at three and preserves intent over keepalives',()=>{
  const p=setup();p.click('sel',0);p.click('sel',1);p.click('sel',2);p.click('sel',3);p.render({});
  assert.deepEqual(p.counts,[1,2,3]);
  p.click('sel',0);assert.deepEqual(p.counts,[1,2,3,2]);
  assert.ok(p.counts.every(Number.isInteger));assert.equal(p.actions.length,0);
  p.click('play');assert.equal(p.counts.at(-1),0);assert.deepEqual(p.actions,[{type:'play',idx:[1,2]}]);
});

test('the full public Deck composition stays independent of private cards, pile count and selections',()=>{
  const p=setup();assert.match(p.node('.table').innerHTML,/Full 20-card deck: 6 Kings · 6 Queens · 6 Aces · 2 Jokers/);
  p.click('sel',0);p.click('sel',2);
  p.render({deck:{table:'K',pile:3,last:{pid:1,n:3},composition:{K:4,Q:8,A:6,J:2}}},{deckRule:'shifty'});
  assert.match(p.node('.table').innerHTML,/Shifty · Full 20-card deck: 4 Kings · 8 Queens · 6 Aces · 2 Jokers/);
  assert.equal((p.node('.controls').innerHTML.match(/aria-pressed="true"/g)||[]).length,2);
  assert.deepEqual(p.counts,[1,2]);assert.deepEqual(p.actions,[]);
  p.render({hand:['J'],players:[0,1,2,3].map(pid=>({pid,name:'Guest',alive:pid<2,participating:pid<2,cards:pid===0?1:0,shots:0})),deck:{table:'K',pile:12,last:null,composition:{K:4,Q:8,A:6,J:2}}},{deckRule:'shifty'});
  assert.match(p.node('.table').innerHTML,/Full 20-card deck: 4 Kings · 8 Queens · 6 Aces · 2 Jokers/,'Two players and played cards do not turn full-deck counts into remaining counts.');
  p.render({mode:'poker',hand:[],poker:{stage:0,board:[],pot:0,allin:-1}},{deckRule:'shifty'});
  assert.doesNotMatch(p.node('.table').innerHTML,/Full 20-card deck|Shifty/);
});

test('malformed composition is never printed or guessed; legacy hosts keep the Standard explanation',()=>{
  const p=setup();
  for(const composition of [{K:8,Q:8,A:8,J:2},{K:'<img src=x>',Q:6,A:6,J:2},{K:4,Q:6,A:8,J:3}]){
    p.render({deck:{table:'K',pile:0,last:null,composition}},{deckRule:'shifty'});
    assert.match(p.node('.table').innerHTML,/Full deck counts unavailable/);assert.doesNotMatch(p.node('.table').innerHTML,/<img src=x>/);
  }
  p.render({deck:{table:'K',pile:0,last:null}},{deckRule:'shifty'});
  assert.match(p.node('.table').innerHTML,/full deck counts unavailable/);
  p.render({deck:{table:'K',pile:0,last:null}},{});
  assert.match(p.node('.table').innerHTML,/6 Kings · 6 Queens · 6 Aces · 2 Jokers/);
  assert.deepEqual(p.actions,[]);
});

test('hand replacement and turn/phase changes clear UI cosmetic intent',()=>{
  const p=setup();p.click('sel',0);p.render({hand:['Q','Q','A','J']});assert.equal(p.counts.at(-1),0);
  p.click('sel',1);p.render({phase:'busy',myTurn:false});assert.equal(p.counts.at(-1),0);
  p.render({phase:'turn',myTurn:true,v:2});p.click('sel',0);p.render({turn:1,myTurn:false});assert.equal(p.counts.at(-1),0);
});

test('poker switch picker raises one back then clears on cancel or switch',()=>{
  const p=setup('poker');p.click('pick');p.click('pick');p.click('pick');p.click('swap',1);
  assert.deepEqual(p.counts,[1,0,1,0]);assert.deepEqual(p.actions,[{type:'switch',idx:1}]);
});

test('Deck play and every Poker action send once while awaiting an authoritative update',()=>{
  const deck=setup();deck.click('sel',0);deck.click('sel',2);deck.click('play');deck.click('liar');deck.render({});deck.click('liar');
  assert.deepEqual(deck.actions,[{type:'play',idx:[0,2]}],'A keepalive cannot unlock an already submitted action.');
  for(const action of ['call','fold','allin','match','coward']){
    const poker=setup('poker');poker.click(action);poker.click(action);poker.render({});poker.click(action);
    assert.deepEqual(poker.actions,[{type:action}],action+' stays pending across same-version keepalives.');
    poker.render({v:2,myTurn:false,turn:1});poker.click(action);
    assert.equal(poker.actions.length,1,'A stale enabled button cannot act on another player’s turn.');
  }
});

test('watchers, ghosts, inactive seats and disposed controls cannot emit gameplay actions',()=>{
  for(const mode of ['deck','poker']){
    for(const state of ['watcher','ghost','empty','over','disposed']){
      const p=setup(mode,null,state==='watcher'?{role:'host'}:{});
      if(state==='ghost'||state==='empty') p.render({players:[0,1,2,3].map(pid=>({pid,name:'Player'+pid,alive:pid!==0,cards:4,shots:0,bet:1,participating:state==='empty'?pid!==0:true}))});
      if(state==='over') p.render({over:true,result:{winner:1,name:'Friend',emoji:'🦊'}});
      const staleClick=p.host.onclick;
      if(state==='disposed') p.ui.dispose();
      const button={disabled:false,dataset:{act:mode==='deck'?'liar':'call'}};
      staleClick({target:{closest:()=>button}});
      assert.deepEqual(p.actions,[],mode+' '+state+' cannot send an action.');
    }
  }
});

test('phone result dialogs allow scrolling instead of clipping rematch controls on short screens',()=>{
  const css=fs.readFileSync(path.join(phoneRoot,'style.css'),'utf8');
  const overlay=css.match(/\.ov\{([^}]+)\}/)[1],box=css.match(/\.ovbox\{([^}]+)\}/)[1];
  assert.match(overlay,/overflow-y:auto/);assert.match(overlay,/align-items:flex-start/);
  assert.match(box,/margin:auto 0/);assert.match(box,/flex-shrink:0/);
  assert.match(overlay,/safe-area-inset-bottom/);
});

test('disposing selection clears the host pose and leaves no click handler',()=>{
  const p=setup();p.click('sel',2);p.ui.dispose();assert.deepEqual(p.counts,[1,0]);assert.equal(p.host.onclick,null);
});

test('optional House cards retain readable ranks and use the agreed local cast assets',()=>{
  const p=setup('deck','house');const html=p.node('.controls').innerHTML;
  for(const id of ['LuckyLou','MadameVex','Rook','Devil']) assert.ok(html.includes('art/'+id+'.png'));
  assert.ok(html.includes('class="r">K'));assert.ok(html.includes('aria-label="Joker"'));
  assert.ok(!html.includes('>WILD<'));assert.ok(!html.includes('>JOKER<'));
});

test('Classic is the default and uses conventional card assets with readable fallback faces',()=>{
  const p=setup();const html=p.node('.controls').innerHTML;
  for(const face of ['KS','QS','AS','Joker']) assert.ok(html.includes('art/cards/'+face+'.png'));
  assert.ok(!html.includes('portrait-window'));assert.ok(html.includes('class="s">♠'));
  assert.ok(html.includes('aria-label="Joker"'));assert.ok(!html.includes('>JOKER<'));assert.ok(!html.includes('>WILD<'));
  assert.ok(p.host.innerHTML.includes('Cards: Classic'));
  const q=setup('poker');assert.ok(q.node('.controls').innerHTML.includes('art/cards/KC.png'));
  assert.ok(q.node('.controls').innerHTML.includes('art/cards/QD.png'));
});

test('all four packs cycle in order, preserving selected cards and sending exactly one play',()=>{
  const p=setup();p.click('sel',0);p.click('sel',2);
  for(const pack of ['house','moonshine','gilded','classic']){
    p.click('pack');p.render({});
    assert.equal(p.storage.get('liarsden-card-pack'),pack);
    assert.equal(p.node('[data-act="pack"]').textContent,'Cards: '+pack[0].toUpperCase()+pack.slice(1));
    const html=p.node('.controls').innerHTML;
    assert.ok(html.includes(pack==='house'?'art/LuckyLou.png':packPath(pack,'KS')));
    assert.equal((html.match(/aria-pressed="true"/g)||[]).length,2);
    assert.deepEqual(p.counts,[1,2]);assert.equal(p.actions.length,0);
  }
  p.click('play');p.click('pack');p.click('play');
  assert.deepEqual(p.counts,[1,2,0]);assert.deepEqual(p.actions,[{type:'play',idx:[0,2]}]);
});

test('poker picker survives every pack and resets correctly on cancel, switch and new hand',()=>{
  const p=setup('poker');p.click('pick');
  for(let i=0;i<4;i++){
    p.click('pack');p.render({});
    assert.equal((p.node('.controls').innerHTML.match(/data-act="swap"/g)||[]).length,2);
    assert.deepEqual(p.counts,[1]);assert.equal(p.actions.length,0);
  }
  p.click('pick');assert.deepEqual(p.counts,[1,0]);
  p.click('pick');p.click('swap',1);p.click('pack');
  assert.deepEqual(p.counts,[1,0,1,0]);assert.deepEqual(p.actions,[{type:'switch',idx:1}]);
  assert.ok(!p.node('.controls').innerHTML.includes('data-act="swap"'));
  p.render({v:2,hand:[{r:2,s:2},{r:3,s:3}]});p.click('pick');
  p.render({v:3,hand:[{r:14,s:2},{r:10,s:3}]});
  assert.deepEqual(p.counts,[1,0,1,0,1,0]);
  assert.ok(p.node('.controls').innerHTML.includes('art/Rook.png'));
  assert.ok(!p.node('.controls').innerHTML.includes('data-act="swap"'));
});

test('valid pack preferences survive recreation; unknown preferences fall back to Classic',()=>{
  for(const pack of packs){
    const p=setup('deck',pack);
    assert.ok(p.host.innerHTML.includes('Cards: '+pack[0].toUpperCase()+pack.slice(1)));
    assert.ok(p.node('.controls').innerHTML.includes(pack==='house'?'art/LuckyLou.png':packPath(pack,'KS')));
    p.click('pack');const saved=p.storage.get('liarsden-card-pack');p.ui.dispose();
    const next=setup('deck',saved);
    assert.ok(next.host.innerHTML.includes('Cards: '+saved[0].toUpperCase()+saved.slice(1)));
  }
  for(const invalid of ['unknown','Gilded','../../other','3','null']){
    const p=setup('deck',invalid);
    assert.ok(p.host.innerHTML.includes('Cards: Classic'));
    assert.ok(p.node('.controls').innerHTML.includes('art/cards/KS.png'));
  }
});

test('all traditional packs map 52 ranks and suits, Joker and Back to real distinct artwork',()=>{
  const hand=[];for(let suit=0;suit<4;suit++) for(let rank=2;rank<=14;rank++) hand.push({r:rank,s:suit});
  for(const pack of ['classic','moonshine','gilded']){
    const p=setup('poker',pack);p.render({hand});
    const faces=imagePaths(p.node('.controls').innerHTML);
    const codes=hand.map(c=>({11:'J',12:'Q',13:'K',14:'A'}[c.r]||String(c.r))+'CDHS'[c.s]);
    assert.deepEqual(faces,codes.map(code=>packPath(pack,code)));
    for(const code of [...codes,'Joker','Back']){
      const png=fs.readFileSync(path.join(phoneRoot,packPath(pack,code)));
      assert.equal(png.subarray(1,4).toString(),'PNG');
      assert.equal(png.readUInt32BE(16),512);assert.equal(png.readUInt32BE(20),712);
      if(pack!=='classic') assert.notDeepEqual(png,fs.readFileSync(path.join(phoneRoot,packPath('classic',code))));
    }
    const deck=setup('deck',pack);assert.ok(imagePaths(deck.node('.controls').innerHTML).includes(packPath(pack,'Joker')));
  }
});

test('unrevealed table cards remain backs through all packs and hand resets',()=>{
  const p=setup('poker');
  for(const pack of packs){
    if(pack!=='classic') p.click('pack');
    const paths=imagePaths(p.node('.table').innerHTML);
    assert.deepEqual(paths,pack==='house'?[]:Array(5).fill(packPath(pack,'Back')));
    assert.ok(!p.node('.table').innerHTML.includes('KC.png'));
  }
  p.render({v:2,hand:[],myTurn:false,phase:'busy'});p.click('pack');
  assert.equal(imagePaths(p.node('.controls').innerHTML).length,0);
  assert.deepEqual(imagePaths(p.node('.table').innerHTML),Array(5).fill(packPath('classic','Back')));
  assert.deepEqual(p.actions,[]);assert.deepEqual(p.counts,[]);
});

test('public reveal artwork updates with the pack without restoring a previous reveal',()=>{
  const p=setup();
  p.render({v:2,myTurn:false,phase:'busy',scene:{id:7,kind:'deckReveal',accused:1,caller:0,lied:true,cards:['Q','J'],truth:[false,true],table:'K'}});
  for(const pack of packs){
    if(pack!=='classic') p.click('pack');
    assert.deepEqual(imagePaths(p.node('.ovbox').innerHTML),pack==='house'?['art/MadameVex.png','art/Devil.png']:[packPath(pack,'QS'),packPath(pack,'Joker')]);
  }
  p.render({v:3,scene:null});p.click('pack');
  assert.equal(p.node('.ov').classList.contains('show'),false);
  assert.deepEqual(p.actions,[]);
});

test('loaded art owns its silhouette; failed themes use the same Classic face then readable fallback',()=>{
  const p=setup('deck','moonshine');
  const image=cardImage('art/cards/moonshine/QS.png','QS');
  p.listeners.get('load')({target:image});assert.equal(image.parentElement.classList.contains('art-loaded'),true);
  p.listeners.get('error')({target:image});
  assert.equal(image.getAttribute('src'),'art/cards/QS.png');assert.equal(image.hidden,false);
  assert.equal(image.parentElement.classList.contains('art-loaded'),false);
  p.listeners.get('error')({target:image});assert.equal(image.hidden,true);
  assert.ok(p.node('.controls').innerHTML.includes('class="r">Q'));
  const back=cardImage('art/cards/gilded/Back.png','Back');p.listeners.get('error')({target:back});
  assert.equal(back.getAttribute('src'),'art/cards/Back.png');
  p.listeners.get('error')({target:back});assert.equal(back.hidden,true);
  assert.deepEqual(p.actions,[]);assert.deepEqual(p.counts,[]);
  p.ui.dispose();assert.equal(p.listeners.size,0);
});

test('Moonshine suspense never reads an outcome and preserves exact six/eight-slot public odds',()=>{
  const players=change=>[0,1,2,3].map(pid=>({pid,name:'Player'+pid,emoji:'x',alive:true,cards:4,shots:0,bet:1,folded:false,...(pid===0?change:{})}));
  const hiddenScene=(id,odds)=>{
    const scene={id,kind:'pull',pid:0,why:'called it wrong',odds,stage:'spin'};
    for(const key of ['dead','jam','line']) Object.defineProperty(scene,key,{get(){throw new Error('Early outcome read: '+key);}});
    return scene;
  };
  const p=setup();
  for(let shots=0;shots<6;shots++){
    const left=6-shots;
    assert.doesNotThrow(()=>p.render({players:players({shots}),scene:hiddenScene(21+shots,`1 in ${left}`),myTurn:false,phase:'busy'},{punishment:'moonshine'}));
    const html=p.node('.ovbox').innerHTML,cyl=p.node('.seat[data-pid="0"] .cyl').innerHTML;
    assert.ok(html.includes('class="moon-jug"'));assert.ok(html.includes('Bottoms up…'));
    assert.ok(html.includes(`1 in ${left}`));assert.ok(!html.includes('class="gun'));
    assert.ok(!html.includes('scene bad-batch'));assert.ok(!html.includes('ghosted'));
    assert.ok(!html.includes('SPIKED!'));assert.ok(!html.includes('Clean shot.'));
    assert.equal(p.node('.seat[data-pid="0"] .odds').textContent,`1 of ${left} shot${left===1?'':'s'} spiked`);
    assert.equal((cyl.match(/<i /g)||[]).length,6);assert.equal((cyl.match(/class="spent"/g)||[]).length,shots);
  }
  const q=setup('poker');
  for(let bet=1;bet<=8;bet++){
    const odds=`${bet} of 8 loaded${bet===8?', jams 5% of the time':''}`;
    assert.doesNotThrow(()=>q.render({players:players({bet}),scene:hiddenScene(40+bet,odds)},{punishment:'moonshine'}));
    const html=q.node('.ovbox').innerHTML,cyl=q.node('.seat[data-pid="0"] .cyl').innerHTML;
    assert.ok(html.includes(`${bet} of 8 spiked`));assert.equal(html.includes('5% chance to spit it out'),bet===8);
    assert.equal(p.node('.ovbox').innerHTML.includes('5% chance to spit it out'),false);
    assert.equal((cyl.match(/<i /g)||[]).length,8);assert.equal((cyl.match(/class=""/g)||[]).length,bet);
    assert.equal(q.node('.seat[data-pid="0"] .odds').textContent,`${bet} of 8 shots spiked${bet===8?' · 5% escape':''}`);
    assert.ok(q.node('.controls').innerHTML.includes(`Fold: ${bet}/8 spiked`));
    q.render({players:players({bet,folded:true})});assert.ok(q.node('.controls').innerHTML.includes(`You folded. ${bet} of 8 shots spiked.`));
  }
  q.render({players:players({bet:8}),poker:{stage:0,board:[],pot:12,allin:1}});
  assert.ok(q.node('.controls').innerHTML.includes('Match: all 8 spiked'));
  assert.ok(q.node('.table').innerHTML.includes('Match with 8 spiked shots or fold.'));
  q.render({players:players({bet:0,folded:true,coward:true}),poker:{stage:0,board:[],pot:12,allin:-1}});
  assert.equal(q.node('.seat[data-pid="0"] .odds').textContent,'safe this hand');
  assert.ok(q.node('.table').innerHTML.includes('Spiked shots on the table: <b>12</b>'));
  assert.deepEqual(p.actions,[]);assert.deepEqual(q.actions,[]);assert.deepEqual(p.counts,[]);assert.deepEqual(q.counts,[]);
});

test('Moonshine outcomes use spiked-shot language, while old hosts keep the revolver',()=>{
  const p=setup();const scene={id:25,kind:'pull',pid:0,why:'got caught lying',odds:'1 in 4',stage:'result',dead:false,jam:false};
  p.render({scene},{punishment:'moonshine'});assert.ok(p.node('.ovbox').innerHTML.includes('Clean shot.'));
  p.render({scene:{...scene,id:26,jam:true}});assert.ok(p.node('.ovbox').innerHTML.includes('Spat it out!'));
  p.render({scene:{...scene,id:27,dead:true,line:'old revolver gag'}});
  assert.ok(p.node('.ovbox').innerHTML.includes('SPIKED!'));assert.ok(p.node('.ovbox').innerHTML.includes('scene bad-batch'));
  assert.ok(!p.node('.ovbox').innerHTML.includes('old revolver gag'));
  p.render({},{});assert.ok(p.node('.ovbox').innerHTML.includes('class="gun'));assert.ok(p.node('.ovbox').innerHTML.includes('old revolver gag'));
  const q=setup();q.render({scene});assert.ok(q.node('.ovbox').innerHTML.includes('*click*'));
  q.render({scene:{...scene,id:28,jam:true}},{punishment:'revolver'});assert.ok(q.node('.ovbox').innerHTML.includes('It JAMMED!'));
  for(const lied of [false,true]){
    const reveal={id:lied?30:29,kind:'deckReveal',accused:1,caller:2,cards:['K'],truth:[!lied],table:'K',lied};
    p.render({scene:reveal},{punishment:'moonshine'});
    assert.ok(p.node('.ovbox').innerHTML.includes(lied?'Player1</b> drinks a shot.':'Player2</b> was wrong and drinks a shot.'));
    p.render({},{punishment:'revolver'});
    assert.ok(p.node('.ovbox').innerHTML.includes(lied?'Player1</b> takes the gun.':'Player2</b> was wrong and takes the gun.'));
  }
});

test('host punishment metadata is cosmetic and cannot clear selection or send an action',()=>{
  const p=setup();p.click('sel',1);p.click('sel',3);
  p.render({msg:'Player1 picks up the revolver…'},{punishment:'moonshine'});
  assert.equal(p.node('.msg').textContent,'Player1 reaches for a shot…');
  assert.equal((p.node('.controls').innerHTML.match(/aria-pressed="true"/g)||[]).length,2);
  const intro='Everyone antes one bullet. Call to load another, or fold and pull with what you’ve bet.';
  p.render({msg:intro});assert.equal(p.node('.msg').textContent,'Every bet spikes one of 8 shots. Call to spike another, or fold and drink with what you’ve bet.');
  p.render({},{punishment:'revolver'});assert.equal(p.node('.msg').textContent,intro);
  assert.deepEqual(p.counts,[1,2]);assert.deepEqual(p.actions,[]);
  p.click('play');assert.deepEqual(p.actions,[{type:'play',idx:[1,3]}]);
});

test('First Out can select five cards; Classic and malformed limits cap at three despite room metadata',()=>{
  const p=setup(),hand=['K','Q','A','J','K'];
  p.render({hand,deck:{table:'K',pile:0,last:null,maxPlayCards:3}},{maxPlayCards:5});
  for(let i=0;i<5;i++) p.click('sel',i);
  assert.deepEqual(p.counts,[1,2,3]);assert.match(p.node('.controls').innerHTML,/Pick 1–3/);
  p.render({deck:{table:'K',pile:0,last:null,maxPlayCards:5}},{maxPlayCards:3});p.click('sel',3);p.click('sel',4);
  assert.deepEqual(p.counts,[1,2,3,4,5]);assert.match(p.node('.controls').innerHTML,/Pick 1–5/);
  p.render({});assert.equal(p.counts.length,5,'Keepalives preserve five-card intent.');
  p.click('play');p.click('play');assert.deepEqual(p.actions,[{type:'play',idx:[0,1,2,3,4]}]);
  const clamp=setup();clamp.render({hand,deck:{table:'K',pile:0,last:null,maxPlayCards:5}});
  for(let i=0;i<5;i++) clamp.click('sel',i);
  clamp.render({deck:{table:'K',pile:0,last:null,maxPlayCards:9}});
  assert.equal(clamp.counts.at(-1),3);clamp.click('play');assert.deepEqual(clamp.actions,[{type:'play',idx:[0,1,2]}]);
  const waiting=setup();waiting.render({hand,myTurn:false,deck:{table:'K',pile:0,last:null,maxPlayCards:5}});
  for(let i=0;i<5;i++) waiting.click('sel',i);waiting.click('play');
  assert.deepEqual(waiting.counts,[]);assert.deepEqual(waiting.actions,[]);
});

test('First Out final challenge offers only Liar or acceptance from public state, with stale actions gated',()=>{
  const players=[0,1,2,3].map(pid=>({pid,name:pid===1?'<b>Friend</b>':'Player'+pid,emoji:'x',alive:true,cards:pid===1?0:4,shots:0}));
  const deck={table:'K',pile:5,last:{pid:1,n:5},maxPlayCards:5,finalClaim:1};
  const p=setup();p.click('sel',0);p.render({players,deck});
  const html=p.node('.controls').innerHTML;
  assert.match(html,/Let &lt;b&gt;Friend&lt;\/b&gt; win the round/);assert.doesNotMatch(html,/data-act="sel"|data-act="play"|<b>Friend/);
  assert.deepEqual(p.counts,[1,0]);p.click('sel',0);p.click('play');assert.deepEqual(p.actions,[]);
  p.click('accept');p.click('accept');assert.deepEqual(p.actions,[{type:'accept'}]);
  const challenge=setup();challenge.render({players,deck});challenge.click('liar');assert.deepEqual(challenge.actions,[{type:'liar'}]);
  const ordinary=setup();ordinary.render({players,deck:{...deck,finalClaim:-1}});ordinary.click('accept');
  assert.deepEqual(ordinary.actions,[]);assert.match(ordinary.node('.controls').innerHTML,/data-act="play"/);
  ordinary.render({players,deck:{...deck,maxPlayCards:3}});ordinary.click('accept');assert.deepEqual(ordinary.actions,[]);
  const late=setup();late.render({players,deck,myTurn:false});late.click('accept');late.click('sel',0);assert.deepEqual(late.actions,[]);
  late.render({players,deck,myTurn:true});late.render({phase:'busy',myTurn:false,scene:null});late.click('accept');assert.deepEqual(late.actions,[]);
});

test('accepted First Out wins replace the stale claim only during the public between-round pause',()=>{
  const p=setup(),players=[0,1,2,3].map(pid=>({pid,name:pid===1?'<b>Friend</b>':'Player'+pid,alive:true,cards:pid===1?0:4,shots:0}));
  const deck={table:'K',pile:5,last:{pid:1,n:5},maxPlayCards:5,finalClaim:-1,roundWinner:1};
  p.render({players,deck,phase:'busy',myTurn:false,msg:'',scene:null});
  assert.match(p.node('.table').innerHTML,/&lt;b&gt;Friend&lt;\/b&gt;<\/b> wins the round/);
  assert.doesNotMatch(p.node('.table').innerHTML,/claims|<b>Friend<\/b>/);assert.deepEqual(p.actions,[]);
  p.render({deck:{...deck,roundWinner:-1}});assert.match(p.node('.table').innerHTML,/claims/);assert.doesNotMatch(p.node('.table').innerHTML,/wins the round/);
  p.render({deck,scene:{id:9,kind:'deckReveal',accused:1,caller:0,cards:['K'],truth:[true],table:'K',lied:false}});
  assert.doesNotMatch(p.node('.table').innerHTML,/wins the round/,'An explicit winner in the reveal snapshot cannot bypass its verdict presentation.');
  p.render({scene:null,over:true,result:{winner:1,name:'Friend',emoji:'🦊'}});assert.doesNotMatch(p.node('.table').innerHTML,/wins the round/);
  p.render({scene:null,over:false,phase:'turn',myTurn:true,deck:{table:'Q',pile:0,last:null,maxPlayCards:5,roundWinner:-1}});
  assert.doesNotMatch(p.node('.table').innerHTML,/wins the round/);assert.match(p.node('.table').innerHTML,/Waiting for the first lie/);
});

test('Poker swap works for a later seat on its own pre-flop or flop turn, without ending that turn',()=>{
  for(const stage of [0,1]){
    const p=setup('poker'),poker={stage,board:[],pot:4,allin:-1};
    p.render({me:2,turn:0,myTurn:false,poker});p.click('pick');
    assert.deepEqual(p.counts,[]);assert.deepEqual(p.actions,[]);
    assert.match(p.node('.controls').innerHTML,/Swap on your turn, before you Call, Fold or go All in/);
    p.render({v:2,turn:2,myTurn:true,poker});
    const html=p.node('.controls').innerHTML,button=html.match(/<button[^>]*data-act="pick"[^>]*>/)[0];
    assert.doesNotMatch(button,/disabled/);assert.match(html,/Replace 1 private card at random/);
    assert.ok(html.indexOf('data-act="pick"')<html.indexOf('data-act="call"'),'The optional swap comes before the turn-ending actions.');
    p.click('pick');assert.match(p.node('.controls').innerHTML,/Cancel swap/);assert.deepEqual(p.counts,[1]);
    p.click('swap',1);assert.deepEqual(p.actions,[{type:'switch',idx:1}]);
    assert.match(p.node('.controls').innerHTML,/Waiting for the table to confirm/);
    p.render({v:3,switched:true,hand:[{r:13,s:0},{r:14,s:2}],myTurn:true,turn:2});
    assert.match(p.node('.controls').innerHTML,/Already swapped this hand/);p.click('pick');
    assert.deepEqual(p.counts,[1,0]);p.click('call');assert.deepEqual(p.actions,[{type:'switch',idx:1},{type:'call'}]);
  }
});

test('Poker swap gives the actual restriction and clears a picker when its eligibility changes',()=>{
  const cases=[
    {change:{switched:true},reason:/Already swapped this hand/},
    {change:{poker:{stage:1,board:[],pot:8,allin:1}},reason:/Swap closes when anyone goes all-in/},
    {change:{poker:{stage:2,board:[],pot:4,allin:-1}},reason:/Swap closes after the flop \(the first 3 shared cards\)/},
    {change:{poker:{stage:3,board:[],pot:4,allin:-1}},reason:/Swap closes after the flop/},
    {change:{phase:'busy',myTurn:false},reason:/Swap on your turn/},
    {change:{players:[0,1,2,3].map(pid=>({pid,name:'Player'+pid,alive:true,participating:true,folded:pid===0,bet:1,cards:2,shots:0}))},reason:/You folded this hand/}
  ];
  for(const {change,reason} of cases){
    const p=setup('poker');p.click('pick');p.render(change);
    const html=p.node('.controls').innerHTML;assert.match(html,reason);
    assert.doesNotMatch(html,/data-act="swap"/);assert.deepEqual(p.counts,[1,0]);
    p.click('pick');p.click('swap',0);assert.deepEqual(p.actions,[]);
  }
});

test('Poker swap rejects stale picker taps, repeated submissions and invalid private-card indices',()=>{
  const p=setup('poker');p.click('swap',0);assert.deepEqual(p.actions,[],'A stale card element cannot swap when the picker is closed.');
  p.click('pick');for(const index of [-1,2,1.5,NaN]) p.click('swap',index);
  assert.deepEqual(p.actions,[]);assert.deepEqual(p.counts,[1]);
  p.render({poker:{stage:0,board:[],pot:8,allin:1}});p.click('swap',1);assert.deepEqual(p.actions,[],'A stale picker is no authority after an all-in.');
  p.render({poker:{stage:0,board:[],pot:4,allin:-1}});p.click('pick');p.click('swap',0);p.click('pick');p.click('swap',1);
  assert.deepEqual(p.actions,[{type:'switch',idx:0}]);p.render({});assert.deepEqual(p.actions,[{type:'switch',idx:0}]);
  assert.doesNotMatch(p.node('.controls').innerHTML,/data-act="swap"/);
});

test('Poker swap acknowledgement, error and timeout restore controls without an automatic replay',()=>{
  const p=setup('poker');p.click('pick');p.click('swap',0);p.render({});
  assert.match(p.node('.controls').innerHTML,/Waiting for the table to confirm/);p.advance(2999);
  p.click('pick');assert.doesNotMatch(p.node('.controls').innerHTML,/data-act="swap"/);
  p.advance(1);assert.match(p.node('.controls').innerHTML,/Replace 1 private card at random/);assert.equal(p.actions.length,1);
  p.click('pick');p.click('swap',1);p.ui.error('Cannot switch now.');
  assert.equal(p.actions.length,2);assert.match(p.node('.controls').innerHTML,/Replace 1 private card at random/);
  p.render({v:2,switched:true,hand:[{r:2,s:0},{r:14,s:3}]});p.advance(4000);p.click('pick');p.click('swap',0);
  assert.equal(p.actions.length,2);assert.match(p.node('.controls').innerHTML,/Already swapped this hand/);
  p.render({v:3,switched:false,poker:{stage:0,board:[],pot:4,allin:-1},hand:[{r:10,s:0},{r:8,s:3}]});
  p.click('pick');assert.match(p.node('.controls').innerHTML,/data-act="swap"/,'A fresh hand restores its one swap.');
});
