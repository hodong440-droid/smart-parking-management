// Fresh unbalanced demo only. Shared helpers validate the disposable database name.
const { chromium } = require('playwright'),
  { sql, uid, client, base, adminPass } = require('../PhaseTwoThree/verify-p2-p3.cjs');
const assert = require('node:assert/strict');
const failures = [];
function check(name, ok) {
  console.log(ok ? 'PASS' : 'FAIL', name);
  if (!ok) failures.push(name);
}
(async () => {
  assert.equal(base, 'http://localhost:5177');
  const admin = client(),
    pass = require('node:crypto').randomUUID();
  await admin.login('admin', adminPass);
  await admin.postForm(
    '/Admin/ResetOwnerPassword',
    { userId: uid('owner1'), lotId: 1, newPassword: pass },
    '/Admin/LotDetails/1',
  );
  sql('UPDATE ParkingLots SET OwnerId=' + uid('owner2') + ' WHERE Id=2');
  // Hạn lưu theo giờ Việt Nam. Dựng mốc còn 12 giờ độc lập múi giờ máy chạy SQL.
  const setExpiry = (minutes) =>
    sql(
      `UPDATE ParkingLots SET ServicePlanExpiresAt=DATEADD(minute,${minutes},DATEADD(hour,7,SYSUTCDATETIME())) WHERE Id=1`,
    );
  setExpiry(720);
  check('A03 admin +12h', (await admin.get('/Admin/LotDetails/1')).body.includes('Còn 11 giờ'));
  const b = await chromium.launch({ channel: 'msedge', headless: true });
  try {
    const p = await b.newPage();
    p.setDefaultTimeout(5000);
    await p.route('**/*', (r) =>
      r
        .request()
        .url()
        .startsWith(base + '/')
        ? r.continue()
        : r.abort(),
    );
    await p.goto(base + '/Account/Login');
    await p.fill('#loginEmail', 'owner1@smartparking.vn');
    await p.fill('#loginPassword', pass);
    await p.click('button[type=submit]');
    await p.waitForSelector('#deskNav', { state: 'attached' });
    await p.goto(base + '/Owner/Billing');
    check('A02 one lot', (await p.inputValue('#renewLot')) === '1');
    sql('UPDATE ParkingLots SET OwnerId=' + uid('owner1') + ' WHERE Id=2');
    await p.goto(base + '/Owner/Billing?lotId=2');
    check(
      'A02 outside portfolio',
      (await p.request.get(base + '/Owner/RenewalPreview?lotId=3&packageId=1&periods=1')).status() ===
        400,
    );
    check(
      'A03 expiry +12h',
      (await p.locator('main .card-body .badge').first().innerText()).includes('giờ'),
    );
    const picker = p.locator('#renewLot');
    check(
      'A02 require choice',
      (await picker.inputValue()) === '' && (await p.locator('[data-renew-plan]').first().isDisabled()),
    );
    await picker.selectOption('1');
    await p.locator('[data-renew-plan]').first().click();
    await p.waitForSelector('#rpConfirm:enabled');
    await p.locator('#renewPlanModal .btn-close').click();
    await p.waitForSelector('#renewPlanModal', { state: 'hidden' });
    await picker.evaluate((el) => el.prepend(el.querySelector('option[value="2"]')));
    await picker.selectOption('2');
    await p
      .getByRole('button', { name: /gói này/i })
      .first()
      .click();
    await p.waitForSelector('#rpLotId', { state: 'attached' });
    check('A02 lot 2', (await p.inputValue('#rpLotId')) === '2');
    await p.waitForSelector('#rpConfirm:enabled');
    await p.selectOption('#rpMonths', '3');
    await p.waitForSelector('#rpConfirm:enabled');
    check(
      'A02 quote',
      (await p.innerText('#rpPreview')).includes('Hạn dự kiến') &&
        (await p.innerText('#rpTotalAmount')).includes('đ'),
    );
    const id = await p.inputValue('#rpRequestId');
    assert.match(id, /^[a-f0-9-]{36}$/i);
    const old = sql('SELECT CONVERT(varchar,ServicePlanExpiresAt,126) FROM ParkingLots WHERE Id=1');
    await Promise.all([p.waitForNavigation(), p.click('#rpConfirm')]);
    check(
      'A02 receipt',
      sql(
        "SELECT ParkingLotId FROM ServiceRenewals WHERE Periods=3 AND Amount=UnitPrice*3 AND RequestId='" +
          id +
          "'",
      ) === '2' &&
        old === sql('SELECT CONVERT(varchar,ServicePlanExpiresAt,126) FROM ParkingLots WHERE Id=1'),
    );
  } finally {
    await b.close();
  }
  sql("UPDATE ParkingLots SET OpenHours='24/7' WHERE Id=1");
  const { gateApi } = require('../PhaseTwoThree/verify-p2-p3.cjs');
  const c = client(),
    req = {
      lotId: 1,
      plate: '37A94285',
      phone: '0918009428',
      demo: true,
      minutes: 17,
      requestId: require('node:crypto').randomUUID(),
    };
  const otp = await c.postJson('/Booking/Otp', req);
  assert.equal((await c.postJson('/Booking/Confirm', { ...req, pin: otp.json.demoPin })).status, 200);
  sql(
    "UPDATE Reservations SET CreatedUtc=DATEADD(minute,-25,SYSUTCDATETIME()), Status='ARRIVED',ArrivedUtc=DATEADD(minute,-10,SYSUTCDATETIME()),ExpiresUtc=DATEADD(minute,-8,SYSUTCDATETIME()) WHERE Plate='37A94285'",
  );
  const o = client(),
    staff = client();
  await o.login('owner1', pass);
  await o.postForm(
    '/Owner/ResetStaffPassword',
    { staffId: uid('staff'), newPassword: pass + 'z' },
    '/Owner/Staff',
  );
  await staff.login('staff', pass + 'z');
  const code = sql("SELECT Code FROM Reservations WHERE Plate='37A94285'");
  const gate = () => gateApi('in', { licensePlate: req.plate, parkingLotId: 1 });
  check('A01 overdue', (await gate()).status === 409);
  await staff.postForm(
    '/Staff/ResolveHold',
    { code, decision: 'ESCALATE', reason: 'Test delay', expectedLotId: 1 },
    '/Staff',
  );
  const r = await gate();
  check(
    'A01 overdue + escalated',
    r.status === 409 &&
      sql("SELECT Status FROM Reservations WHERE Plate='37A94285'") === 'ARRIVED' &&
      sql("SELECT COUNT(*) FROM ParkingSessions WHERE LicensePlateNormalized='37A94285'") === '0',
  );
  const [incidentId, version] = sql(
    "SELECT CONCAT(i.Id,'|',i.Version) FROM Incidents i JOIN Reservations r ON i.TargetId=r.Id WHERE r.Plate='37A94285' AND i.TargetType='Reservation'",
  ).split('|');
  assert.match(incidentId, /^\d+$/);
  const fields = {
    lotId: 1,
    incidentId,
    version,
    resolution: 'CONFIRM_ENTERED',
    conclusion: 'Test verified by owner',
  };
  const hdr = { Accept: 'application/json' };
  const review = (changes) =>
    o.postForm('/Owner/ReviewArrival', { ...fields, ...changes }, '/Owner', hdr);
  const release = await staff.postForm(
    '/Staff/ResolveHold',
    { code, decision: 'RELEASE', reason: 'Test delay', expectedLotId: 1 },
    '/Staff',
    hdr,
  );
  check('A01 staff cannot release', release.status === 409);
  check('A01 wrong lot', (await review({ lotId: 2 })).status === 409);
  check('A01 dashboard', (await o.get('/Owner')).body.includes('37A94285'));
  check(
    'A01 staff incident blocked',
    (
      await staff.postForm(
        '/Staff/ResolveIncident',
        { ...fields, resolution: 'CONFIRM_NOT_ENTERED', expectedLotId: 1 },
        '/Staff',
        hdr,
      )
    ).status === 409,
  );
  sql("UPDATE ParkingLots SET Status='SUSPENDED' WHERE Id=1");
  check('A01 suspended', (await review({})).status === 409);
  sql("UPDATE ParkingLots SET Status='APPROVED' WHERE Id=1");
  check('A01 reopened', (await gate()).status === 409);
  const results = await Promise.all([review({}), review({})]);
  check(
    'A01 concurrent',
    results
      .map((x) => x.status)
      .sort()
      .join(',') === '302,409',
  );
  check(
    'A01 owner',
    sql("SELECT COUNT(*) FROM ParkingSessions WHERE LicensePlateNormalized='37A94285'") === '1' &&
      sql('SELECT Status FROM Incidents WHERE Id=' + incidentId) === 'RESOLVED' &&
      sql("SELECT Status FROM Reservations WHERE Plate='37A94285'") === 'USED',
  );
  const req2 = {
    ...req,
    phone: '0918009429',
    plate: '37A94286',
    requestId: require('node:crypto').randomUUID(),
  };
  const otp2 = await c.postJson('/Booking/Otp', req2);
  assert.equal((await c.postJson('/Booking/Confirm', { ...req2, pin: otp2.json.demoPin })).status, 200);
  sql("UPDATE Reservations SET Status='ARRIVED',ArrivedUtc=SYSUTCDATETIME() WHERE Plate='37A94286'");
  const secondCode = sql("SELECT Code FROM Reservations WHERE Plate='37A94286'");
  await staff.postForm(
    '/Staff/ResolveHold',
    { code: secondCode, decision: 'ESCALATE', reason: 'Second review', expectedLotId: 1 },
    '/Staff',
  );
  check(
    'A01 escalated before deadline',
    (await gateApi('in', { licensePlate: req2.plate, parkingLotId: 1 })).status === 409,
  );
  const [secondId, secondVersion] = sql(
    "SELECT CONCAT(i.Id,'|',i.Version) FROM Incidents i JOIN Reservations r ON i.TargetId=r.Id WHERE r.Plate='37A94286' AND i.TargetType='Reservation'",
  ).split('|');
  const cancel = { incidentId: secondId, version: secondVersion, resolution: 'CONFIRM_NOT_ENTERED' };
  check(
    'A01 return once',
    (await review(cancel)).status === 302 &&
      (await review(cancel)).status === 409 &&
      sql("SELECT Status FROM Reservations WHERE Plate='37A94286'") === 'CANCELLED',
  );
  setExpiry(-1);
  for (const [name, user, path] of [
    ['admin', admin, '/Admin/LotDetails/1'],
    ['owner', o, '/Owner/Billing'],
  ]) {
    const page = await user.get(path);
    check('A03 expired ' + name, page.status === 200 && page.body.includes('Hết hạn'));
  }
  const exit = await gateApi('out', { licensePlate: req.plate, parkingLotId: 1 });
  check('A03 expired plan allows exit', exit.status === 200 && exit.json.openGate === true);
  sql('UPDATE Users SET IsActive=0 WHERE Id=' + uid('owner1'));
  check('A01 locked owner', (await o.get('/Owner')).location.includes('/Account/Login'));
  assert.deepEqual(failures, []);
})().catch((e) => {
  console.error(e.stack.slice(0, 450));
  process.exitCode = 1;
});
