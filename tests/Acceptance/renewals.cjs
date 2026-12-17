// Requires a fresh disposable SQL demo, checked by the shared client.
const assert = require('node:assert/strict');
const { randomUUID } = require('node:crypto');
const { sql, uid, client, base, adminPass } = require('../PhaseTwoThree/verify-p2-p3.cjs');
assert.equal(base, 'http://localhost:5177');
(async () => {
  const admin = client(),
    owner = client(),
    pass = randomUUID();
  await admin.login('admin', adminPass);
  await admin.postForm(
    '/Admin/ResetOwnerPassword',
    { userId: uid('owner1'), lotId: 1, newPassword: pass },
    '/Admin/LotDetails/1',
  );
  await owner.login('owner1', pass);
  const id = Number(
    sql('SELECT TOP 1 PackageId FROM ServicePackages WHERE IsActive=1 ORDER BY PackageId'),
  );
  const set = (change) => sql(`UPDATE ServicePackages SET ${change} WHERE PackageId=${id}`);
  const lot = (change) => sql('UPDATE ParkingLots SET ' + change + ' WHERE Id=1');
  const state = () =>
    sql(
      "SELECT CONCAT(CONVERT(varchar,ServicePlanExpiresAt,126),'/',(SELECT COUNT(*) FROM ServiceRenewals WHERE ParkingLotId=1)) FROM ParkingLots WHERE Id=1",
    );
  const post = (fields) =>
    owner.postForm('/Owner/RenewPlan', fields, '/Owner/Billing', { Accept: 'application/json' });
  const quote = async (months = 1) => {
    const r = await owner.get(`/Owner/RenewalPreview?lotId=1&packageId=${id}&periods=${months}`);
    assert.equal(r.status, 200);
    const q = JSON.parse(r.body);
    return {
      parkingLotId: 1,
      packageId: id,
      months,
      expectedUnitPrice: q.price,
      requestId: q.requestId,
      quoteToken: q.quoteToken,
    };
  };
  set('DurationDays=7, Price=123000');
  lot("ServicePlanExpiresAt='2028-01-31T12:00:00'");
  const original = state(),
    first = await quote();
  const missing = { ...first };
  delete missing.requestId;
  assert.equal((await post(missing)).status, 409, 'missing request id');
  for (const change of [
    { quoteToken: '' },
    { quoteToken: first.quoteToken + 'x' },
    { months: 0 },
    { months: 25 },
    { expectedUnitPrice: '' },
    { requestId: randomUUID() },
  ])
    assert.equal((await post({ ...first, ...change })).status, 409);
  assert.equal(state(), original);
  console.log('PASS missing or invalid fields');
  for (const [alter, restore] of [
    ['DurationDays=90', 'DurationDays=7'],
    ['Price=900', 'Price=123000'],
    ['IsActive=0', 'IsActive=1'],
  ]) {
    set(alter);
    assert.equal((await post(first)).status, 409, alter);
    set(restore);
    assert.equal(state(), original);
  }
  lot('ServicePlanExpiresAt=DATEADD(day,1,ServicePlanExpiresAt)');
  const shifted = state();
  assert.equal((await post(first)).status, 409);
  assert.equal(state(), shifted);
  console.log('PASS changed price, period, visibility and expiry');
  const valid = await quote(2),
    other = await quote(2);
  const result = await Promise.all([post(valid), post(valid)]);
  assert.deepEqual(
    result.map((r) => r.status),
    [302, 302],
  );
  const saved = state();
  assert.match(saved, /^2028-02-15T12:00:00/);
  assert.equal(
    sql(
      `SELECT COUNT(*) FROM ServiceRenewals WHERE RequestId='${valid.requestId}' AND Periods=2 AND Amount=246000`,
    ),
    '1',
  );
  assert.equal((await post(other)).status, 409);
  for (const change of [
    { months: 1 },
    { expectedUnitPrice: 900 },
    { packageId: id + 1 },
    { parkingLotId: 2 },
    { quoteToken: other.quoteToken },
  ])
    assert.equal((await post({ ...valid, ...change })).status, 409);
  set('IsActive=0');
  assert.equal((await post(valid)).status, 302);
  assert.equal(state(), saved);
  console.log('PASS concurrent retries, stale second tab, changed payload, replay after hiding');
  set('IsActive=1,DurationDays=30');
  lot("ServicePlanExpiresAt='2028-01-31T12:00:00'");
  assert.equal((await post(await quote())).status, 302);
  assert.match(state(), /^2028-02-29T12:00:00/);
  set('DurationDays=90');
  assert.equal((await post(await quote())).status, 302);
  assert.match(state(), /^2028-05-29T12:00:00/);
  const html = (await owner.get('/Owner/Billing')).body;
  assert.ok(
    html.includes('2 kỳ × 7 ngày') && html.includes('1 tháng lịch') && html.includes('1 kỳ × 90 ngày'),
  );
  console.log('PASS 7/30/90 days, leap month and receipt history');
  const stale = await owner.postForm('/Owner/RenewPlan', other, '/Owner/Billing');
  assert.equal(stale.location, '/Owner/Billing');
  const expired = await owner.get('/Owner/Billing');
  assert.ok(expired.body.includes('báo giá mới'));
  set('DurationDays=7');
  const adj = await admin.postForm(
    '/Admin/UpdateServicePlan',
    {
      parkingLotId: 1,
      packageId: id,
      addMonths: 2,
      reason: 'Test two weekly periods',
    },
    '/Admin/ServicePlans',
    { Accept: 'application/json' },
  );
  assert.equal(adj.status, 302);
  assert.match(state(), /^2028-06-12T12:00:00/);
  assert.equal(
    sql(
      "SELECT COUNT(*) FROM ServiceRenewals WHERE ParkingLotId=1 AND Source='ADMIN_ADJUST' AND Amount=0 AND Periods=2 AND NewExpiresAt='2028-06-12T12:00:00'",
    ),
    '1',
  );
  console.log('PASS retry from billing, admin adjustment without revenue');
})().catch((e) => {
  console.error(e.stack.slice(0, 390));
  process.exitCode = 1;
});
