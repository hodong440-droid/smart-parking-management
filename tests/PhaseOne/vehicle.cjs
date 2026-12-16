// Use only a fresh disposable demo site started with a random gate key.
const assert = require('node:assert/strict');
const {execFileSync} = require('node:child_process');
const db = process.env.SP_TEST_DB, key = process.env.Security__GateApiKey;
if (!/^SmartParking_Test_P1_[A-F0-9]{8}$/.test(db || '') || !key) throw Error('Missing test configuration');
const sql = q => execFileSync('sqlcmd.exe',['-S','.\\SQLEXPRESS','-E','-d',db,'-b','-h','-1','-W','-Q','SET NOCOUNT ON; '+q],{encoding:'utf8'}).trim();
async function gate(direction,licensePlate,parkingLotId=2) {
    const response = await fetch('http://localhost:5176/api/gate/check-'+direction,{
        method:'POST',headers:{'Content-Type':'application/json','X-Api-Key':key},
        body:JSON.stringify({licensePlate,parkingLotId})
    });
    return {http:response.status,...await response.json()};
}
(async()=>{
    assert.equal(sql('SELECT COUNT(*) FROM Vehicles'),'4');
    assert.equal((await gate('in','invalid')).http,409);
    assert.equal(sql('SELECT COUNT(*) FROM Vehicles'),'4');
    const pair=await Promise.all([gate('in','37a-321.09'),gate('in','37 A 32109')]);
    assert.deepEqual(pair.map(r=>r.http).sort(),[200,409]);
    const first=pair.find(r=>r.http===200);
    assert.equal(first.plate,'37A32109');
    assert.match(first.vehicleCode,/^XE\d{6,}$/);
    assert.equal((await gate('out','37A32109')).openGate,true);
    const second=await gate('in','37A 321.09',3);
    assert.equal(second.http,200);
    assert.equal(second.vehicleCode,first.vehicleCode);
    assert.notEqual(second.sessionId,first.sessionId);
    assert.ok(!('ticket' in first) && !('ticket' in second));
    assert.equal((await gate('out','37a-32109',3)).openGate,true);
    assert.equal(sql("SELECT COUNT(*) FROM Vehicles WHERE Plate='37A32109'"),'1');
    assert.equal(sql("SELECT COUNT(*) FROM ParkingSessions WHERE LicensePlateNormalized='37A32109' AND Status='COMPLETED'"),'2');
    console.log('PASS invalid entry, concurrent entry, cross-lot reuse, no public tickets and exits');
})().catch(e=>{console.error(e.message);process.exitCode=1});
