// Isolated development database, synthetic plates only. Never request real camera or GPS.
const {base,sql,uid,client,adminPass,gateApi}=require('../PhaseTwoThree/verify-p2-p3.cjs');
const {chromium}=require('playwright');
const {randomUUID}=require('node:crypto');
const assert=require('node:assert/strict');
assert.equal(base,'http://localhost:5177');
const plate='37A12346', second='37A93102';
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
const guest=client();
async function free(){
 const data=JSON.parse((await guest.get('/Home/Capacity')).body);
 return data.find(l=>l.id===3).free;
}
async function otp(p,phone,vehicle,action){
 const panel=p.locator('#action-panel');
 if(vehicle)await panel.getByPlaceholder('37A12345').fill(vehicle);
 await panel.locator('input[type=tel]').fill(phone);
 await panel.getByRole('button',{name:'Nhận OTP'}).click();
 const hint=await panel.getByText(/OTP mô phỏng/).first().innerText();
 const pin=hint.match(/\b\d{6}\b/)[0];
 await panel.getByPlaceholder('6 chữ số').fill(pin);
 await panel.getByRole('button',{name:action}).click();
}
async function submit(p,selector){
 const response=p.waitForResponse(r=>r.request().method()==='POST' && r.url().includes('/Staff/'));
 await p.locator(selector).click();
 const r=await response;
 assert.equal(r.status(),302,r.url().split('/').pop());
 await p.waitForLoadState('domcontentloaded');
}
async function photo(p,text){
 await p.evaluate(async label=>{
   const canvas=document.createElement('canvas');canvas.width=960;canvas.height=240;
   const ctx=canvas.getContext('2d');ctx.fillStyle='white';ctx.fillRect(0,0,960,240);
   ctx.fillStyle='black';ctx.font='bold 148px Arial';ctx.fillText(label,40,173);
   const data=new DataTransfer();
   data.items.add(new File([await new Promise(ok=>canvas.toBlob(ok))],'plate.png',{type:'image/png'}));
   const input=document.querySelector('#plate-photo');
   input.files=data.files;input.dispatchEvent(new Event('change'));
 },text);
 await p.waitForFunction(()=>!document.querySelector('#plate-photo').files.length,null,{timeout:30000});
}
(async()=>{
 const admin=client(), owner=client(), pw=randomUUID(), staffPw=randomUUID();
 await admin.login('admin',adminPass);
 await admin.postForm('/Admin/ResetOwnerPassword',{userId:uid('owner'),lotId:3,newPassword:pw},'/Admin/LotDetails/3');
 await owner.login('owner',pw);
 const reset=password=>owner.postForm('/Owner/ResetStaffPassword',{staffId:uid('staff3'),newPassword:password},'/Owner/Staff');
 await reset(staffPw);
 const browser=await chromium.launch({channel:'msedge',headless:true,args:['--disable-webgl']});
 try{
 const errors=[];
 const context=await browser.newContext();
 const staff=await browser.newPage(), driver=await context.newPage();
 for(const p of [staff,driver]){
   p.setDefaultTimeout(10000);
   p.on('pageerror',e=>errors.push(e.message));
   await p.context().route('**/*',r=>r.request().url().startsWith(base+'/')?r.continue():r.abort());
   await p.addInitScript(()=>Object.defineProperty(navigator,'mediaDevices',{value:{getUserMedia:async()=>{throw new DOMException('Denied','NotAllowedError')}}}));
 }
 staff.on('dialog',d=>d.accept());
 await staff.goto(base+'/Account/Login');
 await staff.fill('#loginEmail','staff3@smartparking.vn');await staff.fill('#loginPassword',staffPw);
 await staff.click('button[type=submit]');await staff.waitForSelector('#gate');
 await driver.goto(base+'/');
 const n=await free();
 // Drop the HTTP response only after the application has committed.
 await driver.route('**/Booking/Confirm',async route=>{
   const res=await route.fetch();
   assert.equal(res.status(),200);
   await route.abort('failed');
 },{times:1});
 await driver.click('#lot-3 .btn-primary');
 await otp(driver,'0918300902',second,'Xác nhận giữ chỗ');
 await driver.locator('#feedback').filter({hasText:/Mất kết nối/}).waitFor();
 const lostAt=Date.now();
 const original=sql("SELECT CONCAT(Code,'/',CONVERT(varchar(33),ExpiresUtc,126)) FROM Reservations WHERE Plate='37A93102'");
 assert.ok(original);
 await driver.reload();
 assert.equal(await free(),n-1);
 await driver.click('#lot-3 .btn-primary');
 await otp(driver,'0918300901',plate,'Xác nhận giữ chỗ');
 await driver.locator('#action-panel code').waitFor();
 const bookedAt=Date.now();
 await driver.keyboard.press('Escape');
 assert.equal(await free(),n-2);
 await staff.reload();
 await staff.click('#camera-start');
 await staff.getByText(/Chưa mở được webcam/).waitFor();
 assert.equal(await staff.inputValue('#plate-confirm'),'');
 await photo(staff,'37A-123.45');
 assert.equal(await staff.inputValue('#plate-confirm'),'37A12345');
 await staff.setInputFiles('#plate-photo',{name:'bad.png',mimeType:'image/png',buffer:Buffer.from('broken')});
 await staff.getByText('Tệp ảnh không hợp lệ.').waitFor();
 assert.equal(await staff.inputValue('#plate-confirm'),'');
 assert.equal(await staff.inputValue('#ocr-plate'),'');
 await photo(staff,'37A-123.46');
 assert.equal(await staff.inputValue('#plate-confirm'),plate);
 const row=staff.locator('.use-hold[data-plate="37A12346"]').locator('..');
 await row.locator('.hold-arrival button').click();
 await row.locator('button[name=release]').waitFor();
 assert.ok(await staff.isVisible('#gate-image'));
 await submit(staff,'form[action="/Staff/GateCheckIn"] button[type=submit]:visible');
 const id=Number(sql("SELECT Id FROM ParkingSessions WHERE LicensePlateNormalized='37A12346'"));
 assert.ok(id>0);
 assert.equal(await free(),n-2);
 const slot=()=>Number(sql('SELECT SlotId FROM ParkingSessions WHERE Id='+id));
 const originalSlot=slot();assert.ok(originalSlot>0);
 const car=staff.locator('tr').filter({has:staff.locator('.inspect-row[data-plate="37A12346"]')});
 await car.locator('summary').click();
 const select=car.locator('select[name=slotId]');
 const target=await select.locator('option:not([value=""])').first().getAttribute('value');
 const snapshots=[];
 function observeSlots(){
   for(const key of [originalSlot,Number(target)]){
     const count=Number(sql("SELECT COUNT(*) FROM ParkingSessions WHERE Status IN ('PARKING','PAID') AND SlotId="+key));
     assert.ok(count===0||count===1);
     snapshots.push({kind:'slot',id:String(snapshots.length),value:count===1});
   }
 }
 observeSlots();
 await select.selectOption(target);
 await submit(staff,'tr:has(.inspect-row[data-plate="37A12346"]) form[action="/Staff/AssignSlot"] button');
 assert.equal(slot(),Number(target));assert.notEqual(slot(),originalSlot);observeSlots();
 assert.equal(await free(),n-2);
 assert.equal(sql('SELECT COUNT(*) FROM GatePhotos WHERE SessionId='+id),'0');
 console.log('PASS camera denial, stale OCR reset, real engine on synthetic text, arrival and reassignment');
 await sleep(Math.max(0,lostAt+30700-Date.now()));
 await driver.click('#find-code');
 await otp(driver,'0918300902',null,'Xem suất của tôi');
 const recoveredAt=Date.now();
 const recovered=await driver.locator('#action-panel code').innerText();
 assert.ok(original.split('/')[0].replaceAll('-','').toLowerCase()===recovered.trim().toLowerCase());
 assert.ok(original===sql("SELECT CONCAT(Code,'/',CONVERT(varchar(33),ExpiresUtc,126)) FROM Reservations WHERE Plate='37A93102'"));
 await driver.keyboard.press('Escape');
 await sleep(Math.max(0,bookedAt+30700-Date.now()));
 sql("UPDATE ParkingSessions SET CheckInAt=DATEADD(minute,-40,GETDATE()) WHERE Id="+id);
 await driver.click('#pay');
 await otp(driver,'0918300901',plate,'Xác minh và xem phí');
 const href=await driver.locator('#action-panel a[href*="slot="]').getAttribute('href');
 assert.equal(new URL(href,base).searchParams.get('slot'),target);
 const map=await driver.context().newPage();
 await map.goto(new URL(href,base).href);
 await map.getByText(/Tuyến đến ô đã gán/).first().waitFor();
 const code=sql('SELECT SlotCode FROM ParkingMapCells WHERE Id='+Number(target));
 assert.ok((await map.locator('#cadGrid .target-slot').first().innerText()).includes(code));
 await map.close();
 await driver.getByText('Lấy báo giá 5 phút').click();
 await driver.getByRole('button',{name:/Thanh toán mô phỏng/}).click();
 await driver.getByText(/Đã thanh toán, chờ ra cổng/).waitFor();
 await driver.click('#close-panel');
 assert.equal(await free(),n-2);
 await staff.fill('#plate-confirm',plate);
 await staff.click('#inspect');
 await staff.waitForSelector('#allow-exit');
 observeSlots();
 await submit(staff,'#allow-exit');
 observeSlots();
 const batch={source:'test',batch:'E01'};
 const scored=require('./evaluate.cjs').evaluate(
   {...batch,rows:[true,false,false,true,false,true,false,false].map((value,i)=>({id:String(i),kind:'slot',value}))},
   {...batch,rows:snapshots});
 assert.equal(scored.slot.accuracy,1);
 console.log('E01 SQL occupancy',scored.slot);
 assert.equal(await free(),n-1);
 assert.equal(sql("SELECT COUNT(*) FROM Reservations r JOIN ParkingSessions s ON s.Id=r.SessionId JOIN PaymentTransactions t ON t.SessionId=s.Id WHERE r.Status='USED' AND s.Status='COMPLETED' AND t.Status='COMPLETED' AND t.Amount=20000 AND s.Id="+id),'1');
 console.log('PASS E01 same reservation, OCR, two different slots, 2D path, payment and exit');
 const carry=await gateApi('in',{parkingLotId:3,licensePlate:'37A93103'});
 assert.equal(carry.status,200);
 const carryId=Number(carry.json.sessionId);
 sql("UPDATE ParkingSessions SET CheckInAt=DATEADD(minute,1319,CAST(DATEADD(day,CASE WHEN DATEPART(hour,GETDATE())<22 THEN -1 ELSE 0 END,CONVERT(date,GETDATE())) AS datetime2)) WHERE Id="+carryId);
 await staff.reload();
 await staff.click('#shift-history > summary');
 const boundary=staff.locator('#shift-history details[data-shift$="T22:00"]');
 await boundary.locator('summary').click();
 const line=boundary.locator('[data-handover-id="'+carryId+'"]');
 assert.match(await line.innerText(),/37A93103.*21:59/);
 assert.equal(sql("SELECT COUNT(*) FROM ParkingSessions WHERE LicensePlateNormalized='37A93103'"),'1');
 console.log('PASS TC-005-3 21:59 to 22:00, same active session in dashboard');
 const stale=staff.locator('.use-hold[data-plate="37A93102"]').locator('..').locator('.hold-arrival button');
 await stale.waitFor();
 await owner.postForm('/Owner/ToggleStaffStatus',{staffId:uid('staff3')},'/Owner/Staff');
 assert.equal(sql("SELECT IsActive FROM Users WHERE Id="+uid('staff3')),'0');
 const denied=staff.waitForResponse(r=>r.url().endsWith('/Staff/Arrival'));
 await stale.click();
 assert.ok([302,401,403].includes((await denied).status()));
 assert.equal(sql("SELECT COUNT(*) FROM Reservations WHERE Plate='37A93102' AND Status='HELD'"),'1');
 await sleep(Math.max(0,recoveredAt+30700-Date.now()));
 await driver.click('#find-code');
 await otp(driver,'0918300902',null,'Xem suất của tôi');
 driver.on('dialog',d=>d.accept());
 await driver.locator('#action-panel button').filter({hasText:/Hủy/}).first().click();
 await driver.getByText(/Suất không còn hiệu lực/).waitFor();
 assert.equal(await free(),n-1); // only the handover car remains
 assert.equal(sql("SELECT COUNT(*) FROM Reservations WHERE Plate='37A93102'"),'1');
 console.log('PASS E05 post-commit network loss, reload, OTP recovery, revoked stale form and single cancellation');
 assert.deepEqual(errors,[]);
 }finally{await browser.close()}
})().catch(e=>{console.error(e.message.slice(0,280),e.stack.split('\n').find(l=>l.includes('phase-b.cjs')));process.exitCode=1});