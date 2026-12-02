// Requires playwright-core and Edge/Chromium. Uses only isolated local browser contexts.
// RACKET_PLAYWRIGHT_PATH may point to an existing playwright-core installation.
// Start server.cjs first; optional argv[2] overrides the local lab URL.
const {chromium} = require(process.env.RACKET_PLAYWRIGHT_PATH || 'playwright-core');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const base = process.argv[2] || 'http://127.0.0.1:8794';
const out = path.resolve(__dirname, '../../work/mode-lab');
fs.mkdirSync(out, {recursive:true});
const report = {kind:'Automated browser QA; no human preference data', browser:'Edge/Chromium isolated context', checks:[], errors:[], startedAt:new Date().toISOString()};
const record = (name, detail) => { report.checks.push({name, detail}); fs.writeFileSync(path.join(out,'browser-report.json'),JSON.stringify(report,null,2)); };
const snapshot = p => p.evaluate(()=>window.RacketLabUI.snapshot());
const act = (p, name) => p.locator('[data-act="'+name+'"]').click();
async function exists(p, name) { return (await p.locator('[data-act="'+name+'"]').count()) > 0; }
async function fit(p, label) {
  const v = await p.evaluate(()=>{
    const rect=e=>{const r=e.getBoundingClientRect();return {name:e.dataset.act||e.className,x:r.x,y:r.y,right:r.right,bottom:r.bottom,width:r.width,height:r.height};};
    const table=document.querySelector('.table'),tr=table.getBoundingClientRect();
    return {tableTop:tr.top,tableFirstTop:table.firstElementChild.getBoundingClientRect().top,seatBottom:Math.max(...[...document.querySelectorAll('.seat')].map(e=>e.getBoundingClientRect().bottom)),width:innerWidth,height:innerHeight,scrollHeight:document.documentElement.scrollHeight,scrollWidth:document.documentElement.scrollWidth,scrollY,
      controls:[...document.querySelectorAll('.private-panel button,.private-panel .card,.head-buttons button')].filter(e=>e.checkVisibility()).map(rect)};
  });
  assert(v.seatBottom<=v.tableTop+1,label+': roster overlaps table');
  assert(v.tableFirstTop>=v.tableTop-1,label+': table content above scroll origin');
  assert(v.scrollWidth<=v.width+1,label+': horizontal overflow');
  assert(v.scrollHeight<=v.height+1,label+': document scrolls '+v.scrollHeight+' > '+v.height);
  assert.equal(v.scrollY,0,label+': action required scrolling');
  for(const c of v.controls) {
    assert(c.x>=-1&&c.y>=-1&&c.right<=v.width+1&&c.bottom<=v.height+1,label+': clipped '+JSON.stringify(c));
    assert(c.height>=43.5,label+': short touch target '+JSON.stringify(c));
  }
  record(label,v);
}
async function start(p, mode, humans=1) {
  await p.goto(base); await act(p,'mode-'+mode);
  await p.locator('#humans').selectOption(String(humans)); await p.locator('#seed').fill('123');
  await act(p,'start'); await act(p,'pause'); await p.evaluate(()=>document.fonts.ready);
}
async function choose(p, v, count) {
  if(await exists(p,'pick')) {
    await p.locator('[data-act=pick]').first().click();
    if(v.mode==='straight'&&await p.locator('[data-act=pick]').count()>1) await p.locator('[data-act=pick]').nth(1).click();
    await act(p,v.mode==='straight'?'play':'expose');
  } else if(await exists(p,'accept')) await act(p,count%3===0?'call':'accept');
  else if(await exists(p,'raise')) await act(p,v.turn%2?'raise':'check');
  else if(await exists(p,'match')) await act(p,v.turn===2?'fold':'match');
  else throw Error('No known actionable controls: '+JSON.stringify(v));
}
async function complete(p, mode, humans) {
  await start(p,mode,humans); let steps=0,handoffs=0,holds=0;
  const seen=new Set();
  while((await snapshot(p)).phase!=='over'&&steps++<250) {
    const v=await snapshot(p); assert.deepEqual(v.hand,[],'QA snapshot has no private hand'); seen.add(v.phase);
    if(v.phase==='result') {
      if(v.round===1&&humans===4){for(const size of [{width:320,height:568},{width:375,height:667},{width:390,height:844},{width:844,height:390}]){await p.setViewportSize(size);await fit(p,mode+' result '+size.width+'x'+size.height);await p.screenshot({path:path.join(out,mode+'-result-'+size.width+'x'+size.height+'.png')});}await p.setViewportSize({width:1365,height:900});}
      await act(p,'continue'); continue; }
    if(await exists(p,'resolve')) { holds++; await act(p,'resolve'); continue; }
    if(await exists(p,'step')) { assert.equal(await p.locator('.hand .card').count(),0,'bot turn hides human cards'); await act(p,'step'); continue; }
    if(await exists(p,'ready')) { assert.equal(await p.locator('.hand .card').count(),0,'handoff has no private cards in DOM'); handoffs++; await act(p,'ready'); }
    assert.equal(await p.locator('.hand .card').count(),v.seats[v.turn].count,'active player sees exactly own card count');
    if(mode==='straight'&&await exists(p,'call')&&steps%5===0) await act(p,'call');
    else await choose(p,v,steps);
    assert.equal(await p.locator('[role=alert]').count(),0,'no illegal-action error');
  }
  const end=await snapshot(p); assert.equal(end.phase,'over','complete match'); assert.equal(end.round,4);
  await fit(p,mode+' '+humans+' humans complete');
  record(mode+' complete interaction', {humans,steps,handoffs,holds,phases:[...seen],scores:end.seats.map(s=>s.score),winners:end.winners});
  return end;
}
(async()=>{
  const browser=await chromium.launch({executablePath:process.env.RACKET_BROWSER_PATH || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true});
  try {
    const context=await browser.newContext({viewport:{width:1365,height:900},acceptDownloads:true});
    const p=await context.newPage(); p.on('pageerror',e=>report.errors.push(e.message));
    const sizes=[{width:1365,height:900},{width:390,height:844},{width:375,height:667},{width:320,height:568},{width:844,height:390}];
    for(const mode of ['straight','open']) {
      await p.setViewportSize(sizes[0]); await start(p,mode);
      await act(p,'rules'); assert(await p.locator('#sheet').evaluate(e=>e.open)); assert.match(await p.locator('#sheet').innerText(),/example|Example|19|Joker/); await act(p,'close');
      for(const size of sizes) { await p.setViewportSize(size); await p.evaluate(()=>document.fonts.ready); await fit(p,mode+' hand '+size.width+'x'+size.height); await p.screenshot({path:path.join(out,mode+'-'+size.width+'x'+size.height+'.png')}); }
      await p.setViewportSize(sizes[0]);
      await act(p,'hide'); assert.equal(await p.locator('.hand .card').count(),0); await act(p,'ready');
      await complete(p,mode,1); await complete(p,mode,4);
    }
    // Real form validation and download, explicitly marked automated test data.
    await act(p,'feedback'); await p.locator('[name=clarity]').selectOption('Mostly'); await p.locator('[name=agency]').selectOption('3'); await p.locator('[name=replay]').selectOption('Maybe');
    await p.locator('[name=moment]').fill('AUTOMATED QA ONLY — not human playtester feedback.'); await p.locator('#feedback button[type=submit]').click();
    const promise=p.waitForEvent('download'); await p.locator('#sheet [data-act=export]').click(); const download=await promise;
    const exportPath=path.join(out,'qa-only-feedback-export.json'); await download.saveAs(exportPath);
    const exported=JSON.parse(fs.readFileSync(exportPath,'utf8')); assert.deepEqual(exported.publicView.hand,[]); assert.match(exported.feedback[0].moment,/AUTOMATED QA ONLY/);
    assert(!JSON.stringify(exported).includes('randomState')); assert(!JSON.stringify(exported).includes('"stock"'));
    record('Local feedback/export',{feedbackFormSaved:true,explicitlyAutomatedTest:true,publicViewOnly:true});
    // Representative touch actions, isolated from the desktop mouse checks.
    const touch=await browser.newContext({viewport:{width:390,height:844},isMobile:true,hasTouch:true});
    const tp=await touch.newPage();tp.on('pageerror',e=>report.errors.push(e.message));
    for(const mode of ['straight','open']) {
      await tp.goto(base);await tp.locator('[data-act=mode-'+mode+']').tap();await tp.locator('[data-act=start]').tap();await tp.locator('[data-act=pause]').tap();
      await fit(tp,mode+' touch before action');await tp.locator('[data-act=pick]').first().tap();await tp.locator('[data-act='+(mode==='straight'?'play':'expose')+']').tap();
      assert.equal(await tp.locator('.hand .card').count(),0,'touch action hides hand on bot turn');
      await tp.locator('[data-act=step]').tap();assert.equal(await tp.locator('[role=alert]').count(),0);
      record(mode+' real touch actions',{cardTap:true,primaryActionTap:true,botStepTap:true});
    }
    await touch.close();
    // Direct file opening is the delivery path, so exercise it separately from HTTP.
    const file=await context.newPage(); file.on('pageerror',e=>report.errors.push(e.message));
    await file.goto('file:///'+path.join(__dirname,'index.html').replace(/\\/g,'/')); await act(file,'mode-open'); await act(file,'start'); assert.equal((await snapshot(file)).mode,'open');
    record('Offline file entry',{opened:true,engineLoaded:true,assetsLoaded:await file.locator('img').evaluateAll(es=>es.every(e=>e.complete&&e.naturalWidth>0))});
    assert.equal(report.errors.length,0,'JavaScript errors');
    report.completedAt=new Date().toISOString(); report.ok=true; console.log(JSON.stringify({checks:report.checks.length,errors:report.errors,ok:true}));
  } finally { await browser.close(); fs.writeFileSync(path.join(out,'browser-report.json'),JSON.stringify(report,null,2)); }
})().catch(e=>{report.failure=e.message;fs.writeFileSync(path.join(out,'browser-report.json'),JSON.stringify(report,null,2)); console.error(e.stack);process.exitCode=1;});
