// Public pages, read-only, local demo. No GPS or camera permissions.
const assert=require('node:assert/strict');
const {chromium}=require('playwright');
const base='http://localhost:5177';
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try{
  const p=await browser.newPage({deviceScaleFactor:0.75});
  p.setDefaultTimeout(5000);
  const issues=[];
  p.on('pageerror',e=>issues.push(e.message));
  await p.route('**/*',r=>r.request().url().startsWith(base+'/')?r.continue():r.abort());
  async function check(label){
    const delta=await p.evaluate(()=>document.documentElement.scrollWidth-innerWidth);
    if(delta>1)issues.push(label+' overflow '+delta);
  }
  for(const path of ['/','/Home/About','/Home/Pricing','/Home/Map']){
    assert.equal((await p.goto(base+path)).status(),200);
    assert.equal(await p.locator('a[href^="tel:"]').count(),0);
    for(const width of [1440,1120,960,768,390,320]){
      await p.setViewportSize({width,height:930});
      await p.waitForTimeout(160);
      await check(path+' '+width);
      if(path==='/' && (width===1440||width===390) && process.env.SP_HOME_PREVIEW==='1')
        await p.screenshot({path:'../home-'+width+'.jpg'});
    }
  }
  await p.setViewportSize({width:1360,height:920});
  await p.goto(base+'/');
  await p.click('#phone-view');
  assert.equal(await p.locator('body').evaluate(el=>el.clientWidth),414);
  await p.click('#menu-toggle');
  await p.click('#site-links [href="/#lien-he"]');
  await p.waitForURL('**/#lien-he');
  await p.click('#view-map');
  assert.ok(await p.isVisible('#parking-map'));
  await p.click('#phone-view');
  assert.ok(await p.isVisible('#site-links'));
  await p.selectOption('#order','price');
  await p.fill('#search','zzzzzz');
  assert.equal(await p.innerText('#resultCount'),'0');
  await p.fill('#search','');
  await p.click('#demo');
  await p.locator('#results .btn-primary').first().waitFor();
  for(const selector of ['#find-code','#pay','#results .btn-primary']){
    await p.locator(selector).first().click();
    assert.ok(await p.isVisible('#action-panel'));
    await p.keyboard.press('Escape');
  }
  assert.deepEqual(issues,[]);
  console.log('PASS public pages, responsive layout, navigation, search, holds and payment dialogs');
 }finally{await browser.close()}
})().catch(e=>{console.error(e.message.slice(0,500),e.stack.split('\n').find(l=>l.includes('home.cjs')));process.exitCode=1});
