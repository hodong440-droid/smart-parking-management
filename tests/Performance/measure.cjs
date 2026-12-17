const { sql, uid, client, adminPass, gateApi, base } = require('../PhaseTwoThree/verify-p2-p3.cjs');
const assert = require('node:assert/strict');
const { randomUUID } = require('node:crypto');
const fs = require('node:fs'),
  path = require('node:path'),
  os = require('node:os');
const n = Number(process.argv[2]);
assert.ok([3, 30, 100].includes(n));
assert.equal(base, 'http://localhost:5177');
const file = path.join(os.tmpdir(), process.env.SP_TEST_DB + '.jsonl');
const read = () =>
  fs
    .readFileSync(file, 'utf8')
    .trim()
    .split(/\r?\n/)
    .map((x) => JSON.parse(x));
const owner = client(),
  admin = client(),
  staff = client(),
  guest = client();
async function page(c, url) {
  const res = await c.get(url);
  assert.equal(res.status, 200, url);
  return res.body;
}
async function main() {
  assert.equal(sql('SELECT COUNT(*) FROM ParkingLots'), '3');
  const pass = randomUUID();
  await admin.login('admin', adminPass);
  await admin.postForm(
    '/Admin/ResetOwnerPassword',
    { userId: uid('owner1'), lotId: 1, newPassword: pass },
    '/Admin/LotDetails/1',
  );
  await owner.login('owner1', pass);
  await owner.postForm(
    '/Owner/ResetStaffPassword',
    { staffId: uid('staff'), newPassword: pass + 'z' },
    '/Owner/Staff',
  );
  await staff.login('staff', pass + 'z');
  sql(`UPDATE ParkingLots SET OwnerId=${uid('owner1')},OpenHours='24/7';
 UPDATE ParkingLots SET Capacity=100 WHERE Id=1;
 DECLARE @cols nvarchar(max)=(SELECT STRING_AGG(QUOTENAME(name),',') FROM sys.columns WHERE object_id=OBJECT_ID('ParkingLots') AND is_identity=0 AND is_computed=0 AND system_type_id<>189);
 DECLARE @i int=3;
 WHILE @i<${n} BEGIN
 EXEC('INSERT INTO ParkingLots ('+@cols+') SELECT '+@cols+' FROM ParkingLots WHERE Id=1');
 SET @i+=1;
 END
 UPDATE ParkingLots SET Name=CONCAT('C01-',Id) WHERE Id>3;
 INSERT Vehicles(Plate) SELECT CONCAT('37A',80000+Id) FROM ParkingLots;
 ;WITH numbers AS (SELECT TOP(300) ROW_NUMBER() OVER(ORDER BY object_id)-1 i FROM sys.all_objects)
 INSERT ParkingSessions(ParkingLotId,VehicleId,LicensePlateNormalized,Status,CheckInAt,PaidAt,CheckOutAt,AmountDue,AmountPaid,PricingVersion,CreatedAt,UpdatedAt,Ticket,NeedsReview)
 SELECT l.Id,v.Id,v.Plate,'COMPLETED',dt,t,t,0,10000,1,dt,t,NEWID(),0 FROM ParkingLots l JOIN Vehicles v ON v.Plate=CONCAT('37A',80000+l.Id) CROSS JOIN numbers
 CROSS APPLY(SELECT DATEADD(hour,8+i%10,DATEADD(day,-1-i/10,CONVERT(datetime2,CONVERT(date,GETDATE())))) dt)a
 CROSS APPLY(SELECT DATEADD(minute,40,dt)t)b;
 INSERT PaymentTransactions(SessionId,Method,IsSimulated,PaymentRef,Amount,Status,CreatedAt,PaidAt)
 SELECT Id,'CASH',1,CONCAT('C01-',Id),10000,'COMPLETED',PaidAt,PaidAt FROM ParkingSessions WHERE LicensePlateNormalized LIKE '37A80%';`);
  const totals = () =>
    sql(
      "SELECT CONCAT(COUNT(*),'/',CAST(SUM(Amount) AS bigint)) FROM PaymentTransactions WHERE Status='COMPLETED'",
    );
  const revenue = totals();
  const free = async () => JSON.parse(await page(guest, '/Home/Capacity')).find((l) => l.id === 1).free;
  const initial = await free();
  const routes = [
    '/',
    '/Owner',
    '/Home/GetIndoorMapState',
    '/Owner/Infrastructure',
    '/Owner/Billing',
    '/Booking/Confirm',
    '/api/gate/check-in',
  ];
  const samples = Object.fromEntries(routes.map((k) => [k, []]));
  let snapshot;
  for (let i = 0; i < 14; i++) {
    const offset = read().length;
    await page(guest, '/');
    const html = await page(owner, '/Owner');
    if (i === 0) {
      const total = sql('SELECT COUNT(*) FROM ParkingSessions');
      assert.ok(html.includes('>' + total + ' lượt'));
      const chart = JSON.parse(html.match(/Lượt xe vào', data: (\[[^\]]+\])/)[1]);
      const expected = sql(
        'SELECT COUNT(*) FROM ParkingSessions WHERE CheckInAt>=DATEADD(day,-6,CONVERT(date,GETDATE())) GROUP BY CONVERT(date,CheckInAt) ORDER BY CONVERT(date,CheckInAt)',
      )
        .split(/\s+/)
        .map(Number);
      assert.deepEqual(chart, expected);
      const amounts = JSON.parse(html.match(/Doanh thu \(VNĐ\)', data: (\[[^\]]+\])/)[1]);
      const daily = sql(
        "SELECT CAST(SUM(Amount) AS bigint) FROM PaymentTransactions WHERE Status='COMPLETED' AND PaidAt>=DATEADD(day,-6,CONVERT(date,GETDATE())) GROUP BY CONVERT(date,PaidAt) ORDER BY CONVERT(date,PaidAt)",
      )
        .split(/\s+/)
        .map(Number);
      while (daily.length < 7) daily.push(0);
      assert.deepEqual(amounts, daily);
      snapshot = { total, chart, initial, revenue };
    }
    await page(guest, '/Home/GetIndoorMapState?id=3');
    await page(owner, '/Owner/Infrastructure?lotId=3');
    await page(owner, '/Owner/Billing');
    const req = {
      lotId: 1,
      plate: '37A' + (70000 + i),
      phone: String(912345600 + i).padStart(10, '0'),
      demo: true,
      minutes: 17,
      recover: false,
      requestId: randomUUID(),
    };
    const otp = await guest.postJson('/Booking/Otp', req);
    assert.equal(otp.status, 200);
    const hold = await guest.postJson('/Booking/Confirm', { ...req, pin: otp.json.demoPin });
    assert.equal(hold.status, 200, hold.json?.message);
    const gate = await gateApi('in', { licensePlate: '37A' + (71000 + i), parkingLotId: 1 });
    assert.equal(gate.status, 200, gate.json?.message);
    await new Promise((r) => setTimeout(r, 40));
    const entries = read().slice(offset);
    for (const key of routes) {
      const item = entries.find((e) => e.path === key);
      assert.ok(
        item?.Commands > 0 && item.rows >= 0,
        JSON.stringify(item || entries.map((e) => e.path)),
      );
      if (i >= 2) samples[key].push(item);
    }
  }
  assert.equal(await free(), initial - 28);
  assert.equal(totals(), revenue);
  console.log('snapshot', n, JSON.stringify(snapshot));
  for (const [key, items] of Object.entries(samples)) {
    const q = (k, p = 0.5) =>
      items.map((i) => i[k]).sort((a, b) => a - b)[Math.ceil(items.length * p) - 1];
    console.log(
      [
        n,
        key,
        q('Commands'),
        q('rows'),
        Math.round(q('allocated') / 1024),
        q('ms').toFixed(2),
        q('ms', 0.95).toFixed(2),
        q('LockUs', 0.95) ?? '-',
      ].join(' '),
    );
  }
}
main().catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
