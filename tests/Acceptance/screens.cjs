// Isolated demo only. Real camera requires explicit opt-in on a separate run.
const {client,sql,uid,base,adminPass}=require('../PhaseTwoThree/verify-p2-p3.cjs');
const {randomUUID}=require('node:crypto');
const assert=require('node:assert/strict');
const {chromium}=require('playwright');
assert.equal(base,'http://localhost:5177');
(async()=>{
 const admin=client(),owner=client(), pass=randomUUID(), staffPass=randomUUID();
 await admin.login('admin',adminPass);
 await admin.postForm('/Admin/ResetOwnerPassword',{userId:uid('owner1'),lotId:1,newPassword:pass},'/Admin/LotDetails/1');
 await owner.login('owner1',pass);
 await owner.postForm('/Owner/ResetStaffPassword',{staffId:uid('staff'),newPassword:staffPass},'/Owner/Staff');
 const browser=await chromium.launch({channel:'msedge',headless:true,args:['--disable-webgl']});
 const real=process.env.SP_CAMERA_ONCE==='yes';
 try{
 console.log('Edge',browser.version());
 const p=await browser.newPage();
 p.setDefaultTimeout(8000);
 const issues=[];
 p.on('pageerror',e=>issues.push(e.message.slice(0,90)));
 await p.route('**/*',r=>r.request().url().startsWith(base+'/')?r.continue():r.abort());
 async function login(user,password){
   await p.goto(base+'/Account/Login');
   await p.fill('#loginEmail',user+'@smartparking.vn');await p.fill('#loginPassword',password);
   await p.click('button[type=submit]');await p.waitForSelector('#deskNav',{state:'attached'});
 }
 if(real){
   await login('staff',staffPass);
   await p.context().grantPermissions(['camera'],{origin:base});
   await p.route('**/*',r=>r.request().method()==='GET' && r.request().url().startsWith(base+'/')?r.continue():r.abort());
   await p.click('#camera-start');
   await p.waitForFunction(()=>!document.querySelector('#capture').disabled||document.querySelector('#ocr-message').textContent.includes('Chưa mở'));
   if(await p.isDisabled('#capture'))throw Error('Camera unavailable');
   console.log('Live dimensions',await p.locator('video#gate-video').evaluate(v=>[v.videoWidth,v.videoHeight]));
   await p.click('#capture');await p.click('#camera-stop');
   await p.waitForFunction(()=>!document.querySelector('#plate-photo').disabled,null,{timeout:30000});
   console.log('Camera stopped; OCR finished without error:',await p.evaluate(()=>!document.querySelector('#gate-video').srcObject&&!document.querySelector('#ocr-message').textContent.includes('Không đọc được ảnh')));
   return;
 }
 async function screen(path){
   const res=await p.goto(base+path);
   assert.equal(res.status(),200,path);
   assert.equal(new URL(p.url()).pathname.toLowerCase(),path.toLowerCase(),path);
   for(const width of [390,768,1360,680]){
     await p.setViewportSize({width,height:850});await p.waitForTimeout(100);
     const overflow=await p.evaluate(()=>document.documentElement.scrollWidth-innerWidth);
     if(overflow>1)issues.push(path+' '+width+' overflow '+overflow+' '+await p.evaluate(()=>[...document.querySelectorAll('main *')].filter(el=>el.getBoundingClientRect().right>innerWidth+1&&!el.closest('.table-responsive')).slice(0,3).map(el=>el.tagName+'.'+el.className).join(',')));
   }
 }
 for(const path of ['/','/Account/Login','/Home/Map','/Home/Pricing','/Home/IndoorMap/3'])await screen(path);
 assert.ok(await p.isVisible('#webglFallbackNotice')&&await p.isVisible('#cadGrid'));
 const slot=Number(sql("SELECT TOP 1 Id FROM ParkingMapCells WHERE ParkingLotId=3 AND CellType='SLOT' AND Status='OCCUPIED' ORDER BY Id"));
 assert.ok(slot>0);
 await p.goto(base+'/Home/IndoorMap/3?slot='+slot);
 await p.getByText(/Tuyến đến ô đã gán/).first().waitFor();
 await p.goto(base+'/');
 await p.evaluate(()=>Object.defineProperty(navigator,'geolocation',{value:{getCurrentPosition:(_,fail)=>fail({code:1})}}));
 await p.click('#gps');
 assert.match(await p.innerText('#source'),/Đã chặn/);
 await p.fill('#search','zzz-empty');
 assert.equal(await p.locator('.sp-lot').count(),0);
 await p.fill('#search','Vinh');
 assert.ok(await p.locator('.sp-lot').count()>0);
 await p.click('#pay');await p.keyboard.press('Escape');
 await p.waitForFunction(()=>document.activeElement.id==='pay');
 sql("UPDATE ParkingLots SET OpenHours='24/7' WHERE Id=1");
 const c=client(), req={lotId:1,plate:'37A81001',phone:'0918000001',demo:true,minutes:17,requestId:randomUUID()};
 const otp=await c.postJson('/Booking/Otp',req);
 assert.equal((await c.postJson('/Booking/Confirm',{...req,pin:otp.json.demoPin})).status,200);
 console.log('PASS GPS refusal, search, empty list and focus');
 for(const [name,password,paths] of [
 ['admin',adminPass,['/Admin','/Admin/Lots','/Admin/LotDetails/1','/Admin/ServicePlans','/Admin/Users','/Audit']],
 ['owner1',pass,['/Owner','/Owner/Staff','/Owner/Billing','/Owner/Infrastructure','/Audit']],
 ['staff',staffPass,['/Staff/Cameras','/Account/Profile','/Staff']]]){
    await login(name,password);
    for(const path of paths)await screen(path);
    console.log('Checked',name,paths.length);
    await p.setViewportSize({width:1360,height:820});
    if(name==='staff'){
      async function photo(label){
        await p.evaluate(async text=>{
          const canvas=document.createElement('canvas');canvas.width=960;canvas.height=240;
          const ctx=canvas.getContext('2d');ctx.fillStyle='white';ctx.fillRect(0,0,960,240);
          ctx.fillStyle='black';ctx.font='bold 148px Arial';ctx.fillText(text,40,173);
          const data=new DataTransfer();
          data.items.add(new File([await new Promise(ok=>canvas.toBlob(ok))],'test.png',{type:'image/png'}));
          const input=document.querySelector('#plate-photo');
          input.files=data.files;input.dispatchEvent(new Event('change'));
        },label);
        await p.waitForFunction(()=>!document.querySelector('#plate-photo').files.length,null,{timeout:35000});
        assert.doesNotMatch(await p.innerText('#ocr-message'),/Không đọc được ảnh|không hợp lệ\.$/);
      }
      await photo('');
      assert.equal(await p.inputValue('#plate-confirm'),'');
      await photo('37A-123.45');
      assert.equal(await p.inputValue('#plate-confirm'),'37A12345');
      await p.evaluate(()=>window.synthetic=document.querySelector('#gate-image').toDataURL());
      await p.click('.hold-arrival button');
      await p.waitForSelector('.hold-arrival button[name=release]');
      assert.ok(await p.evaluate(()=>window.synthetic===document.querySelector('#gate-image').toDataURL()));
      await p.fill('#plate-confirm',req.plate);
      assert.ok(await p.locator('#correction input').evaluate(el=>el.required));
      console.log('PASS synthetic OCR, blank image, arrival and correction');
    }
    await p.click('#deskNav form button');
 }
 console.log('UI findings',JSON.stringify(issues));
 assert.equal(issues.length,0);
 }finally{await browser.close()}
})().catch(e=>{console.error(e.message.slice(0,900));process.exitCode=1});
