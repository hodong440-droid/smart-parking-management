// Run only against a disposable demo database and its dedicated test site.
const assert = require('node:assert/strict');
const {execFileSync} = require('node:child_process');
const {randomUUID}=require('node:crypto');
const db=process.env.SP_TEST_DB, base='http://localhost:5176';
if(!/^SmartParking_Test_P1_[A-F0-9]{8}$/.test(db||'')) throw Error('Requires SP_TEST_DB');
const sql=q=>execFileSync('sqlcmd.exe',['-S','.\\SQLEXPRESS','-E','-d',db,'-b','-I','-h','-1','-W','-Q','SET NOCOUNT ON; '+q],{encoding:'utf8'}).trim();
const id=n=>sql("SELECT Id FROM Users WHERE Email='"+n+"@smartparking.vn'");
const staff=id('staff'), owner=id('owner1'), admin=id('admin');
const pass=process.env.SP_TEST_PASSWORD;
if(!pass || !staff || !owner || !admin) throw Error('Requires isolated seed users');
const pw={admin:pass,owner1:randomUUID(),owner2:randomUUID(),staff:randomUUID()};
const site=()=>{
  const cookies=new Map();
  const request=async(path,form)=>{
    const headers={Cookie:Array.from(cookies,([k,v])=>k+'='+v).join('; ')};
    const r=await fetch(base+path,{method:form?'POST':'GET',redirect:'manual',headers,body:form?new URLSearchParams(form):undefined});
    for(const item of r.headers.getSetCookie()){
      const pair=item.split(';')[0], i=pair.indexOf('=');
      cookies.set(pair.slice(0,i),pair.slice(i+1));
    }
    return {status:r.status,location:r.headers.get('location')||'',body:await r.text()};
  };
  async function post(path,form,source='/'){
    const view=await request(source);
    const token=view.body.match(/name="__RequestVerificationToken" type="hidden" value="([^"]+)"/);
    if(!token)throw Error('Missing token at '+source+' HTTP '+view.status);
    return request(path,{...form,__RequestVerificationToken:token[1]});
  }
  async function login(name,password=pw[name]){
    const r=await post('/Account/Login',{Email:name+'@smartparking.vn',Password:password},'/Account/Login');
    assert.equal(r.status,302,'Login '+name);
    return r.location;
  }
  return {get:request,post,login};
};
const denied=r=>[401,403,404].includes(r.status)||r.location.includes('AccessDenied')||r.location.includes('/Account/Login');
const done=s=>console.log('PASS',s);
(async()=>{
 const a=site(),o=site(),s=site(),other=site(),old=site();
 await a.login('admin'); for(const [name,lotId] of [['owner1',1],['owner2',2]]){
   assert.equal((await a.post('/Admin/ResetOwnerPassword',{userId:id(name),lotId,newPassword:pw[name]})).status,302);
 }
 await o.login('owner1');
 assert.equal((await o.post('/Owner/ResetStaffPassword',{staffId:staff,newPassword:pw.staff})).status,302); await other.login('owner2');
 assert.match(await s.login('staff'),/Staff/);
 assert.ok(denied(await s.get('/Admin')) && denied(await s.get('/Owner')));
 assert.ok(denied(await a.get('/Staff')) && denied(await o.get('/Admin')));
 assert.ok(denied(await other.post('/Owner/ToggleStaffStatus',{staffId:staff})));
 assert.equal(sql('SELECT IsActive FROM Users WHERE Id='+staff),'1');
 done('TC-003-1 role and staff ownership');
 const cross=await a.post('/Admin/ToggleUserFromLot',{userId:staff,lotId:2});
 assert.ok(denied(cross));
 assert.ok(denied(await a.post('/Admin/ResetOwnerPassword',{userId:owner,lotId:2,newPassword:randomUUID()})));
 await a.post('/Admin/ToggleUserActive',{id:admin});
 assert.equal(sql('SELECT IsActive FROM Users WHERE Id='+admin),'1');
 assert.equal(sql('SELECT IsActive FROM Users WHERE Id='+staff),'1');
 done('TC-011-1 wrong lot, self-lock and wrong reset');
 assert.equal(sql("SELECT COUNT(*) FROM Users WHERE Id="+staff+" AND LEN(PasswordHash)>64"),'1');
 const count=()=>Number(sql('SELECT COUNT(*) FROM AuditEvents'));
 const n=count();
 const toggle=()=>a.post('/Admin/ToggleUserFromLot',{userId:staff,lotId:1});
 assert.equal((await toggle()).status,302);
 assert.equal(count(),n+1);
 assert.equal(sql('SELECT IsActive FROM Users WHERE Id='+staff),'0');
 assert.ok(denied(await s.get('/Staff')));
 await toggle();
 assert.ok(denied(await s.get('/Staff')));
 await s.login('staff');
 sql("UPDATE Users SET Role='OWNER' WHERE Id="+staff);
 try {assert.ok(denied(await s.get('/Staff')))} finally {sql("UPDATE Users SET Role='STAFF' WHERE Id="+staff)}
 await s.login('staff');
 await s.post('/Account/Logout',{});
 assert.ok(denied(await s.get('/Staff')));
 done('TC-003-2 and TC-011-2 immediate revocation, unlock, one audit event');
 await s.login('staff');await old.login('staff');
 const profile={FullName:'Phase One QA',Role:'ADMIN',Email:'spoof@example.invalid',Phone:'0900000011'};
 assert.equal((await s.post('/Account/Profile',profile)).status,302);
 assert.equal(sql("SELECT COUNT(*) FROM Users WHERE Id="+staff+" AND Role='STAFF' AND FullName='Phase One QA' AND Email='staff@smartparking.vn'"),'1');
 done('TC-003-3 immutable role and email');
 const first=randomUUID(),second=randomUUID();
 assert.equal((await s.post('/Account/Profile',{...profile,CurrentPassword:'incorrect',NewPassword:first})).status,200);
 assert.equal((await s.post('/Account/Profile',{...profile,CurrentPassword:pw.staff,NewPassword:first})).status,302);
 assert.ok(denied(await old.get('/Staff')));
 assert.equal((await s.get('/Staff')).status,200);
 await old.login('staff',first);
 const reset=await o.post('/Owner/ResetStaffPassword',{staffId:staff,newPassword:second});
 assert.equal(reset.status,302);
 assert.ok(!(await o.get('/Owner/Staff')).body.includes(second));
 assert.ok(denied(await old.get('/Staff'))&&denied(await s.get('/Staff')));
 await s.login('staff',second);
 done('TC-003-4 change, reset and other active cookies');
 const lot={id:1,name:'QA Lot',address:'Demo only',openHours:'24/7',pricePerUnit:31000,graceMinutes:15,unitMinutes:60,maxDailyPrice:150000,exitWindowMinutes:15};
 assert.ok(denied(await other.post('/Owner/UpdateLot',lot)));
 const before=count();
 assert.equal((await o.post('/Owner/UpdateLot',lot)).status,302);
 assert.equal(count(),before+1);
 const ref=sql("SELECT TOP 1 CorrelationId FROM AuditEvents WHERE ParkingLotId=1 AND Action='Lot.Price' ORDER BY Id DESC");
 assert.match(ref,/^[a-f0-9-]{36}$/i);
 const path='/Audit?lotId=1&actionCode=Lot.Price&correlation='+ref;
 const listed=r=>r.status===200 && r.body.toLowerCase().includes('<code class="text-break">'+ref.toLowerCase()+'</code>');
 const log=await o.get(path);
 assert.equal(log.status,200);
 assert.ok(listed(log) && log.body.includes('25000') && log.body.includes('31000'));
 const wrong=await other.get(path);
 assert.ok(wrong.status===200&&!listed(wrong)&&!wrong.body.includes("QA Lot")&&!wrong.body.includes("31000"));
 assert.ok(!listed(await other.get('/Audit')));
 assert.ok(denied(await s.get('/Audit')) && denied(await site().get('/Audit')));
 assert.ok(listed(await a.get(path)));
 assert.ok(!listed(await a.get(path+'&to=2000-01-01')));
 done('TC-011-3 price before/after, lot and date filters');
 const txt=sql("SELECT CONCAT(Action,ActorRole,Reason,Changes,TargetType,Result) FROM AuditEvents");
 for(const secret of [first,second,profile.Phone,'@smartparking.vn',profile.FullName])assert.ok(!txt.includes(secret));
 const events=count();
 const guard='PhaseOneReject'+randomUUID().replaceAll('-','');
 sql("ALTER TABLE AuditEvents ADD CONSTRAINT "+guard+" CHECK (Action <> 'Lot.Price' OR Id<="+sql('SELECT MAX(Id) FROM AuditEvents')+")");
 try {
    const blocked=await o.post('/Owner/UpdateLot',{...lot,pricePerUnit:42000});
    assert.ok(blocked.status>=400 || blocked.status===302);
    assert.equal(sql('SELECT CAST(PricePerUnit AS INT) FROM ParkingLots WHERE Id=1'),'31000');
    assert.equal(count(),events);
 } finally {sql('ALTER TABLE AuditEvents DROP CONSTRAINT '+guard)}
 done('TC-011-4 rollback on audit failure and redaction');
 if(process.env.SP_TEST_TICKETLESS==='1') await require('./ticketless.cjs')({base,sql,staffPassword:second});
})().catch(e=>{console.error(e.message,e.stack.split('\n').slice(-3).join('\n'));process.exitCode=1});
