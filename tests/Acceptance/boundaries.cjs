// Run once on a freshly seeded disposable P23 database.
const {client,sql,base}=require('../PhaseTwoThree/verify-p2-p3.cjs');
const {randomUUID}=require('node:crypto');
const assert=require('node:assert/strict');
assert.equal(base,'http://localhost:5177');
(async()=>{
 sql("UPDATE ParkingLots SET UsesMap=0,Capacity=1,OpenHours='24/7' WHERE Id=2");
 assert.equal(sql("SELECT COUNT(*) FROM ParkingSessions WHERE ParkingLotId=2 AND Status IN ('PARKING','PAID')"),'0');
 const guests=await Promise.all([1,2].map(async i=>{
   const c=client(), f={phone:'091830000'+i,plate:'37A8300'+i,lotId:2,demo:true,requestId:randomUUID()};
   const post=(action,data)=>c.postJson('/Booking/'+action,data);
   f.minutes=(await post('Estimate',f)).json.minutes;
   f.pin=(await post('Otp',f)).json.demoPin;
   assert.ok(f.pin);
   return {post,f};
 }));
 const res=await Promise.all(guests.map(({post,f})=>post('Confirm',f)));
 console.log('Last space',res.map(x=>x.status));
 assert.equal(res.filter(x=>x.status===200).length,1);
 const i=res.findIndex(x=>x.status===200),{post,f}=guests[i],{code,expires}=res[i].json[0];
 const count=()=>sql("SELECT COUNT(*) FROM Reservations WHERE ParkingLotId=2 AND Status='HELD'");
 assert.equal(count(),'1');
 assert.equal((await post('Confirm',{...f,pin:String(f.pin)==='123456'?'234567':'123456'})).status,400);
 const retry=(await post('Confirm',f)).json[0];
 assert.ok(retry.code===code&&retry.expires===expires);
 await new Promise(resolve=>setTimeout(resolve,31000));
 const r={recover:true,phone:f.phone};
 r.pin=(await post('Otp',r)).json.demoPin;
 const recovered=(await post('Confirm',r)).json[0];
 assert.ok(recovered.code===code&&recovered.expires===expires);
 assert.equal((await post('Confirm',r)).status,400);
 for(let n=0;n<2;n++)assert.equal((await client().postForm('/Booking/Cancel',{code})).status,200);
 assert.equal(count(),'0');
 assert.equal(sql("SELECT COUNT(*) FROM Reservations WHERE ParkingLotId=2"),'1');
 console.log('PASS TC-002-2/3');
})().catch(e=>{console.error(e.message.slice(0,160),e.stack.split('\n').find(l=>l.includes('boundaries.cjs')));process.exitCode=1});
