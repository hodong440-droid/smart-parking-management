// Run on a fresh SmartParking_Test_P23_<8HEX> with --seed-demo --balanced.
const assert=require('node:assert/strict');
const {randomUUID}=require('node:crypto');
const {chromium}=require('playwright');
const {base,sql,uid,client,adminPass,gateApi}=require('../PhaseTwoThree/verify-p2-p3.cjs');
assert.equal(base,'http://localhost:5177');
(async()=>{
  assert.equal(sql("SELECT COUNT(*) FROM ParkingMapCells WHERE Status='OCCUPIED'"),'0');
  assert.equal(sql("SELECT COUNT(*) FROM PaymentTransactions WHERE Status='COMPLETED' AND Amount=50000 AND IsSimulated=1"),'1');
  assert.equal(sql("SELECT COUNT(*) FROM ParkingSessions s WHERE s.AmountPaid<>COALESCE((SELECT SUM(Amount) FROM PaymentTransactions WHERE SessionId=s.Id AND Status='COMPLETED'),0)"),'0');
  console.log('PASS A4 balanced seed');
  const owner=client(),admin=client(),guest=client(),pw=randomUUID();
  await admin.login('admin',adminPass);
  await admin.postForm('/Admin/ResetOwnerPassword',{userId:uid('owner1'),lotId:1,newPassword:pw},'/Admin/LotDetails/1');
  await owner.login('owner1',pw);
  const terms={id:1,name:'Bãi thử Vinh',address:'Vinh',openHours:'24/7',pricePerUnit:25000,unitMinutes:60,graceMinutes:15,exitWindowMinutes:15,maxDailyPrice:200000};
  const update=patch=>owner.postForm('/Owner/UpdateLot',{...terms,...patch},'/Owner/Infrastructure',{Accept:'application/json'});
  for(const invalid of [{openHours:'08:00-08:00'},{pricePerUnit:-1},{unitMinutes:0},{pricePerUnit:0},{maxDailyPrice:-1},{graceMinutes:''}]){
    assert.equal((await update(invalid)).status,409);
  }
  assert.equal((await update({})).status,302);
  const state=async()=>JSON.parse((await guest.get('/Home/Capacity')).body).find(l=>l.id===1);
  const before=await state();
  const book=async (i,revision)=>{
    const req={lotId:1,plate:'37A9100'+i,phone:'091820000'+i,demo:true,minutes:17,requestId:randomUUID(),revision};
    const otp=await guest.postJson('/Booking/Otp',req);
    return guest.postJson('/Booking/Confirm',{...req,pin:otp.json.demoPin});
  };
  assert.equal((await update({pricePerUnit:28000})).status,302);
  const changed=await book(1,before.revision);
  assert.equal(changed.status,400);
  assert.match(changed.json.message,/giá/);
  assert.equal((await book(2,(await state()).revision)).status,200);
  const hhmm=offset=>new Date(Date.now()+offset*60000).toTimeString().slice(0,5);
  const earlier=hhmm(-60)+' - '+hhmm(5);
  assert.equal((await update({openHours:earlier})).status,409);
  assert.equal(sql("SELECT OpenHours FROM ParkingLots WHERE Id=1"),'24/7');
  assert.equal(sql("SELECT COUNT(*) FROM Reservations WHERE Status='HELD'"),'1');
  // Reproduce an arrival 90 seconds before closure, with a live verification window.
  const closed=hhmm(-90)+' - '+hhmm(0);
  sql("UPDATE Reservations SET Status='ARRIVED',ArrivedUtc=DATEADD(second,-90,GETUTCDATE()),ExpiresUtc=DATEADD(second,90,GETUTCDATE()) WHERE Plate='37A91002'; UPDATE ParkingLots SET OpenHours='"+closed+"' WHERE Id=1");
  assert.equal((await gateApi('in',{parkingLotId:1,licensePlate:'37A91003'})).status,409);
  assert.equal((await gateApi('in',{parkingLotId:1,licensePlate:'37A91002'})).status,200);
  assert.equal((await state()).label,'Đã đóng cửa');
  console.log('PASS A1 A2 input, protected hold, gate after close and price change');
  const browser=await chromium.launch({channel:'msedge',headless:true});
  try{
    const p=await browser.newPage(), errors=[];
    p.setDefaultTimeout(8000);
    p.on('pageerror',e=>errors.push(e.message));
    await p.route('**/*',r=>r.request().url().startsWith(base+'/')?r.continue():r.abort());
    for(const path of ['/','/Home/Pricing','/Home/Map']){
      await p.goto(base+path);
      await p.getByText('Đã đóng cửa',{exact:true}).first().waitFor();
    }
    const live=await browser.newPage();
    await live.route('**/*',r=>r.request().url().startsWith(base+'/')?r.continue():r.abort());
    await live.goto(base+'/Home/Pricing');
    assert.equal(await live.innerText('[data-live-lot="1"]'),'Đã đóng cửa');
    await p.goto(base+'/Account/Login');
    await p.fill('#loginEmail','owner1@smartparking.vn');
    await p.fill('#loginPassword',pw);
    await p.click('button[type=submit]');
    await p.waitForSelector('#deskNav',{state:'attached'});
    await p.goto(base+'/Owner/Infrastructure');
    await p.locator('button[data-fields]').first().click();
    const form=p.locator('#editLotModal form');
    await form.locator('.all-day').check();
    await form.locator('#editLotPrice').fill('0');
    assert.ok(await form.locator('[name=confirmFree]').isVisible());
    await form.locator('#editLotPrice').fill('25000');
    await form.locator('button[type=submit]').click();
    await p.waitForURL('**/Infrastructure?lotId=1');
    assert.equal(sql("SELECT OpenHours FROM ParkingLots WHERE Id=1"),'24/7');
    await live.bringToFront();
    await live.evaluate(()=>document.dispatchEvent(new Event('visibilitychange')));
    await live.locator('[data-live-lot="1"]').filter({hasText:'Còn'}).waitFor({timeout:8000});
    await live.close();
    await p.goto(base+'/');
    await p.click('#lot-1 .btn-primary');
    await p.fill('#action-panel input[type=number]','65');
    await p.getByText(/Tạm tính 25.000 đ/).waitFor();
    assert.deepEqual(errors,[]);
    console.log('PASS A3 public states, owner editor and 65-minute estimate');
  }finally{await browser.close()}
})().catch(e=>{console.error(e.message.slice(0,350),e.stack.split('\n').find(l=>l.includes('phase-a.cjs')));process.exitCode=1});