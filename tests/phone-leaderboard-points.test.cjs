// Placement points and awards on the phone leaderboard (Claude, 2026-12-01). Same harness style as phone-ui-selection.
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const vm=require('node:vm');
const phoneRoot=process.env.RACKET_PHONE_ROOT || path.join(__dirname,'../Assets/StreamingAssets/phone');
const source=fs.readFileSync(path.join(phoneRoot,'ui.js'),'utf8');

function classes(){
  const values=new Set();
  return {add:value=>values.add(value),remove:value=>values.delete(value),contains:value=>values.has(value),
    toggle:(value,on)=>on?values.add(value):values.delete(value)};
}
function load(){
  const nodes=new Map(),timers=new Map();let timerId=0;
  function node(key){if(!nodes.has(key)) nodes.set(key,{innerHTML:'',textContent:'',style:{},attributes:{},offsetWidth:1,classList:classes(),
    setAttribute(name,value){this.attributes[name]=value;},querySelector:s=>node(key+' '+s),
    insertAdjacentHTML(_where,html){this.innerHTML+=html;},remove(){nodes.delete(key);this.removed=true;}});return nodes.get(key);}
  const E={ICON:{K:'♚',Q:'♛',A:'♠',J:'★'},D1:{K:'King'},DK:{K:'Kings'},STAGES:['Pre-flop'],SUITS:['♣','♦','♥','♠'],rl:r=>String(r),bestHand:()=>0,handName:()=>'High card'};
  const context={window:{LD_ENGINE:E,localStorage:{getItem:()=>null,setItem:()=>{}}},Date:{now:()=>1000},
    setTimeout:fn=>{const id=++timerId;timers.set(id,fn);return id;},clearTimeout:id=>timers.delete(id)};
  vm.runInNewContext(source,context,{filename:'ui.js'});
  return {ctx:context.window.LD_UI,node,timers};
}
const mom={id:1,name:'Mom',emoji:'🦝',wins:1,human:true,points:5,awards:['Eagle Eye ×2']};
const dad={id:2,name:'Dad',emoji:'🦊',wins:2,human:true,points:4};

test('leaderboard ranks by placement points and shows wins and awards under the name',()=>{
  const {ctx}=load();
  const html=ctx.roomScoreHTML({matches:2,scores:[dad,mom]});
  assert.ok(html.indexOf('Mom')<html.indexOf('Dad'),'more points outranks more wins');
  assert.match(html,/<b class="score-wins">5<\/b><small class="score-unit">pts<\/small>/);
  assert.match(html,/1 win · Eagle Eye ×2/);
  assert.match(html,/2 wins<\/small>/);
});

test('older hosts without points still rank and label by wins; bad points and awards are ignored or escaped',()=>{
  const {ctx}=load();
  const old=ctx.roomScoreHTML({matches:3,scores:[{id:1,name:'A',emoji:'🦝',wins:1,human:true},{id:2,name:'B',emoji:'🦊',wins:3,human:true}]});
  assert.ok(old.indexOf('>B<')<old.indexOf('>A<'));
  assert.match(old,/<small class="score-unit">wins<\/small>/);
  assert.doesNotMatch(old,/pts/);
  const odd=ctx.roomScoreHTML({matches:1,scores:[{id:1,name:'A',emoji:'🦝',wins:1,human:true,points:13,awards:['<b>x</b>',7]}]});
  assert.doesNotMatch(odd,/>13</,'points beyond 12 per identity per game are ignored');
  assert.match(odd,/&lt;b&gt;x&lt;\/b&gt;/,'award text is escaped');
  const grouped=ctx.roomScoreHTML({matches:1,scores:[{id:1,name:'Grouped bot',emoji:'🦝',wins:0,human:false,points:4}]});
  assert.match(grouped,/<b class="score-wins">4<\/b>/,'One public bot avatar may aggregate several participating seats.');
});

test('a points gain animates once and updates the tally, unit and awards in place',()=>{
  const {ctx,node,timers}=load();
  const board=ctx.createRoomScore(node('board'));
  board.render({matches:1,scores:[{...mom,points:2,wins:0,awards:[]},{...dad,points:3,wins:1}]});
  const row=node('board .score-list [data-score-id="1"]');
  assert.equal(timers.size,0,'a first snapshot is not a new score');
  board.render({matches:2,scores:[mom,dad]});
  assert.equal(node('board .score-list [data-score-id="1"]'),row,'the same player keeps the same row');
  assert.equal(row.querySelector('.score-wins').textContent,'5');
  assert.equal(row.querySelector('.score-unit').textContent,'pts');
  assert.equal(row.querySelector('.score-awards').textContent,'1 win · Eagle Eye ×2');
  assert.ok(row.classList.contains('score-win'));
  assert.match(row.attributes['aria-label'],/^1\. Mom, 5 pts, 1 win · Eagle Eye ×2$/);
  const scheduled=[...timers.keys()];
  board.render({matches:2,scores:[mom,dad]});
  assert.deepEqual([...timers.keys()],scheduled,'Keepalives do not extend or duplicate the gain animation.');
  for(const callback of [...timers.values()]) callback();
  assert.equal(timers.size,0);assert.ok(!row.classList.contains('score-win'));
  board.render({matches:2,scores:[mom,dad]});
  assert.equal(timers.size,0,'The same completed score cannot celebrate twice after expiry.');
  board.dispose();assert.equal(timers.size,0);
  board.render({matches:3,scores:[{...mom,points:8,wins:2},dad]});
  assert.equal(node('board').innerHTML,'','A disposed result board cannot repaint or schedule work.');
  assert.equal(timers.size,0);
});

test('every bounded award can be expanded without replacing rank rows or covering result controls',()=>{
  const {ctx,node,timers}=load(),host=node('board'),board=ctx.createRoomScore(host);
  const awards=['Smooth Talker ×9','Eagle Eye ×8','Wrongful Accuser ×7','Nine Lives ×6','High Roller ×5'];
  const snapshot={matches:3,scores:[{...mom,awards},dad]};board.render(snapshot);
  const details=host.querySelector('.score-award-details'),body=host.querySelector('.score-award-list'),row=host.querySelector('.score-list').querySelector('[data-score-id="1"]');
  assert.equal(details.hidden,false);for(const award of awards) assert.ok(body.innerHTML.includes(award));
  details.open=true;board.render(snapshot);assert.equal(details.open,true);assert.equal(host.querySelector('.score-list').querySelector('[data-score-id="1"]'),row);
  assert.equal(timers.size,0,'Opening or refreshing historical awards is not a new score.');
  const css=fs.readFileSync(path.join(phoneRoot,'style.css'),'utf8');assert.match(css,/\.score-award-list\{[^}]*max-height:200px;[^}]*overflow-y:auto/);
  board.render({matches:3,scores:[{...mom,awards:[]},dad]});assert.equal(details.hidden,true);assert.equal(body.innerHTML,'');
  board.dispose();assert.equal(timers.size,0);
});
