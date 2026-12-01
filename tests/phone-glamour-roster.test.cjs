const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const vm=require('node:vm');
const phoneRoot=process.env.RACKET_PHONE_ROOT || path.join(__dirname,'../Assets/StreamingAssets/phone');

test('Ruby and Dorian extend the playable phone roster while the original bots stay unchanged',()=>{
  const context={window:{}};
  vm.runInNewContext(fs.readFileSync(path.join(phoneRoot,'engine.js'),'utf8'),context);
  const E=context.window.LD_ENGINE;
  assert.deepEqual(Array.from(E.AVATARS),['🦝','🦊','🐸','🦉','🐙','🐔','🐱','🐺']);
  assert.equal(new Set(E.AVATARS).size,8);
  assert.deepEqual(Array.from(E.BOTS,b=>[b.name,b.emoji,b.bluff,b.suspicion]),[
    ['Lucky Lou','🐀',.5,.04],['Madame Vex','🐍',.25,.12],['Big Tony','🐷',.65,-.04]]);
});

test('both new phone leaderboard portraits resolve by avatar with literal player names',()=>{
  const context={window:{LD_ENGINE:{},localStorage:{getItem(){return null;}}}};
  vm.runInNewContext(fs.readFileSync(path.join(phoneRoot,'ui.js'),'utf8'),context);
  const html=context.window.LD_UI.roomScoreHTML({matches:1,scores:[
    {id:1,name:'<b>Ruby</b>',emoji:'🐱',wins:1,human:true},
    {id:2,name:'Dorian',emoji:'🐺',wins:0,human:true}]});
  assert.match(html,/art\/portraits\/Ruby\.png/);
  assert.match(html,/art\/portraits\/Dorian\.png/);
  assert.match(html,/&lt;b&gt;Ruby&lt;\/b&gt;/);
  assert.doesNotMatch(html,/<b>Ruby<\/b>/);
});
