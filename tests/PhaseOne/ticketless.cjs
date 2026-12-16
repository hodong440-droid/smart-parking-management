// Called by access-audit.cjs only on a fresh, isolated Development database.
module.exports=async function({base,sql,staffPassword}){
 const assert=require('node:assert/strict');
 const browser=await require('playwright').chromium.launch({channel:'msedge',headless:true});
 try {
 const p=await browser.newPage();
 p.setDefaultTimeout(6000);
 await p.route('**/*',r=>r.request().url().startsWith(base)?r.continue():r.abort());
 p.on('dialog',d=>d.accept());
 p.on('pageerror',e=>console.log('JS error',e.message.slice(0,120)));
 const post=(url,body={},grant=null,json=false)=>p.evaluate(async({url,body,grant,json})=>{
    const headers={RequestVerificationToken:document.querySelector('input[name=__RequestVerificationToken]').value,Accept:'application/json'};
    if(grant)headers['X-Parking-Access']=grant;
    if(json)headers['Content-Type']='application/json';
    const r=await fetch(url,{method:'POST',headers,body:json?JSON.stringify(body):new URLSearchParams(body)});
    return {status:r.status,data:await r.json().catch(()=>null)};
 },{url,body,grant,json});
 const gate=async(direction,plate,phone,parkingLotId=2)=>{
    const r=await fetch(base+'/api/gate/check-'+direction,{method:'POST',headers:{'Content-Type':'application/json','X-Api-Key':process.env.Security__GateApiKey},
        body:JSON.stringify({licensePlate:plate,parkingLotId,phone})});
    assert.equal(r.status,200,'gate '+direction);
    return r.json();
 };
 await p.goto(base+'/Account/Login');
 await p.fill('#loginEmail','staff@smartparking.vn');
 await p.fill('#loginPassword',staffPassword);
 await p.click('button[type=submit]');
 await p.waitForSelector('#plate-confirm');
 assert.equal(await p.locator('#hold-code').count(),0);
 sql("UPDATE ParkingLots SET OpenHours='24/7' WHERE Id=1");
 await p.fill('#plate-confirm','37A74001');
 // Synthetic canvas with no customer data or camera access.
 await p.evaluate(()=>{
    const canvas=document.querySelector('#gate-image');
    canvas.hidden=false;
    canvas.getContext('2d').fillText('37A74001',20,30);
 });
 await p.check('#keep-image');
 await p.click('form[action="/Staff/GateCheckIn"] button.btn-success');
 await p.waitForSelector('#plate-confirm');
 assert.equal(sql("SELECT COUNT(*) FROM ParkingSessions WHERE LicensePlateNormalized='37A74001' AND PhoneKey IS NULL"),'1');
 sql("UPDATE ParkingSessions SET CheckInAt=DATEADD(hour,-1,GETDATE()) WHERE LicensePlateNormalized='37A74001'");
 await p.fill('#plate-confirm','37A74001');await p.click('#inspect');
 await p.waitForSelector('#collect-amount');
 await p.waitForSelector('#entry-picture:visible');
 assert.equal(sql("SELECT COUNT(*) FROM GatePhotos"),'1');
 const old=await p.locator('#gate-payment').evaluate(f=>Object.fromEntries(new FormData(f)));
 await p.click('#collect-amount');await p.waitForSelector('#plate-confirm');
 assert.equal((await post('/Staff/Collect',old)).status,409);
 assert.equal(sql("SELECT COUNT(*) FROM PaymentTransactions WHERE Method='CASH' AND CollectedById IS NOT NULL"),'1');
 await p.fill('#plate-confirm','37A74001');await p.click('#inspect');await p.click('#allow-exit');
 await p.waitForSelector('#plate-confirm');
 assert.equal(sql("SELECT Status FROM ParkingSessions WHERE LicensePlateNormalized='37A74001'"),'COMPLETED');
 assert.equal(sql("SELECT COUNT(*) FROM GatePhotos"),'0');
 console.log('PASS photo removed, walk-in, gate collection, duplicate rejected, exit');
 await p.click('#deskNav form button');await p.goto(base);
 const guestPhone='0910000007';
 const guestPlate='37A74007';
 await gate('in',guestPlate,guestPhone);
 const plate='37A74002',phone='0910000002';
 const entered=await gate('in',plate,phone);
 assert.ok(!entered.ticket);
 const oldTicket=sql("SELECT Ticket FROM ParkingSessions WHERE LicensePlateNormalized='37A74002'");
 for(const path of ['public/lookup','payments/quote','payments/demo']){
    assert.ok((await post('/api/'+path,{ticket:oldTicket,paymentRef:'invalid'})).status>=400);
 }
 const issue=async data=>(await post('/api/public/otp',data,null,true)).data.demoPin;
 const verify=(data,pin)=>post('/api/public/verify',{...data,pin},null,true);
 const wrong={plate,phone:'0910000003'},none={plate:'37A74009',phone:'0910000004'};
 const bad=await verify(wrong,await issue(wrong));
 assert.equal(bad.status,400);
 assert.deepEqual(bad,await verify(none,await issue(none)));
 const locked={plate:guestPlate,phone:guestPhone};
 const lockedPin=await issue(locked);
 for(let i=0;i<5;i++)assert.equal((await verify(locked,'000000')).status,400);
 assert.equal((await verify(locked,lockedPin)).status,400);
 console.log('PASS old ticket excluded, uniform verification errors');
 sql("UPDATE ParkingSessions SET CheckInAt=DATEADD(hour,-1,GETDATE()) WHERE LicensePlateNormalized='37A74002'");
 await p.click('#pay');
 const inputs=p.locator('#panel-content input');
 await inputs.nth(0).fill(plate);await inputs.nth(1).fill(phone);
 await p.click('#panel-content .btn-outline-primary');
 await p.waitForSelector('#panel-content .alert-info:visible');
 const pin=(await p.locator('#panel-content .alert-info').innerText()).match(/\d{6}/)[0];
 await inputs.nth(2).fill(pin);
 const verified=p.waitForResponse(r=>r.url().endsWith('/public/verify'));
 await p.click('#panel-content .btn-primary');
 const grant=(await (await verified).json()).grant;
 assert.ok(grant);
 await p.waitForSelector('#panel-content h2');
 assert.equal((await verify({plate,phone},pin)).status,400);
 await p.click('#panel-content .btn-outline-primary');await p.click('#panel-content .btn-primary');
 await p.waitForFunction(()=>document.querySelector('#panel-content h2')?.textContent.endsWith(' 0 đ'));
 assert.equal(sql("SELECT COUNT(*) FROM PaymentTransactions WHERE Method='ONLINE' AND Status='COMPLETED'"),'1');
 const closed=p.waitForResponse(r=>r.url().endsWith('/public/close'));
 await p.click('#close-panel');await closed;
 assert.equal((await post('/api/public/lookup',{},grant)).status,409);
 await gate('out',plate);await gate('in',plate);
 assert.equal(sql("SELECT COUNT(*) FROM ParkingSessions WHERE LicensePlateNormalized='37A74002' AND PhoneKey IS NULL"),'1');
 console.log('PASS OTP view, simulated payment, revoke, no phone inheritance');
 const check={plate:'37A74008',phone:'0910000008'};
 await gate('in',check.plate,check.phone);
 const sessionGrant=(await verify(check,await issue(check))).data.grant;
 assert.ok(sessionGrant);
 await gate('out',check.plate);
 assert.ok((await post('/api/public/lookup',{},sessionGrant)).status>=400);
 console.log('PASS grant stops on exit');
 const reservation={lotId:3,minutes:10,demo:true,requestId:require('node:crypto').randomUUID(),phone:'0910000006',plate:'37A74003'};
 const otp=await post('/Booking/Otp',reservation,null,true);
 const confirmed=await post('/Booking/Confirm',{...reservation,pin:otp.data.demoPin},null,true);
 assert.equal(confirmed.status,200);
 await gate('in',reservation.plate,null,3);
 assert.equal(sql("SELECT COUNT(*) FROM Reservations r JOIN ParkingSessions s ON r.SessionId=s.Id WHERE s.PhoneKey=r.PhoneKey AND r.Status='USED'"),'1');
 console.log('PASS auto-match reservation and verified phone');
 } finally {await browser.close()}
};
