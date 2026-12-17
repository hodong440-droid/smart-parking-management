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
  sql('UPDATE ParkingLots SET OwnerId=' + uid('owner1') + ' WHERE Id=2');
  sql(
    'UPDATE ParkingLots SET ServicePackageId=(SELECT TOP 1 PackageId FROM ServicePackages WHERE IsActive=1 ORDER BY Price DESC),ServicePlanName=(SELECT TOP 1 PackageName FROM ServicePackages WHERE IsActive=1 ORDER BY Price DESC) WHERE Id=1',
  );
  const id = Number(sql('SELECT TOP 1 PackageId FROM ServicePackages WHERE IsActive=1 ORDER BY Price'));
  assert.ok(id > 0);
  sql('UPDATE ServicePackages SET MaxParkingLots=1, MaxSlotsPerLot=1 WHERE PackageId=' + id);
  const inventory = () =>
    ['ParkingLots', 'ParkingMapCells', 'Users', 'ParkingDevices', 'ParkingSessions'].map((table) =>
      sql('SELECT COUNT(*) FROM ' + table),
    );
  const before = inventory();
  const b = await chromium.launch({ channel: 'msedge', headless: true });
  try {
    async function login(user, password) {
      const p = await b.newPage();
      p.setDefaultTimeout(7000);
      await p.route('**/*', (r) =>
        r
          .request()
          .url()
          .startsWith(base + '/')
          ? r.continue()
          : r.abort(),
      );
      await p.goto(base + '/Account/Login');
      await p.fill('#loginEmail', user + '@smartparking.vn');
      await p.fill('#loginPassword', password);
      await p.click('button[type=submit]');
      await p.waitForSelector('#deskNav', { state: 'attached' });
      return p;
    }
    const a = await login('admin', adminPass);
    await a.goto(base + '/Admin/LotDetails/1');
    await a.click('[data-bs-target="#tab-owner"]');
    await a.selectOption('select[name=packageId]', String(id));
    const msg = await a.innerText('[data-plan-warning]');
    check('B03 admin details', msg.includes('2/1 bãi') && msg.includes('10/1 ô'));
    await a.goto(base + '/Admin/ServicePlans');
    await a.locator('button[onclick*="openPlanModal(1,"]').first().click();
    await a.selectOption('#spPackageId', String(id));
    check('B03 admin picker', (await a.innerText('[data-plan-warning]')) === msg);
    const p = await login('owner1', pass);
    await p.goto(base + '/Owner/Billing');
    await p.selectOption('#renewLot', '1');
    await p.click('[data-renew-plan="' + id + '"]');
    await p.waitForSelector('#rpConfirm:enabled');
    check(
      'B03 owner preview',
      (await p.isVisible('#rpWarning')) &&
        (await p.innerText('#rpWarning')) === msg &&
        msg.includes('dự kiến'),
    );
    assert.deepEqual(failures, []);
    await Promise.all([p.waitForNavigation(), p.click('#rpConfirm')]);
    assert.equal(sql('SELECT ServicePackageId FROM ParkingLots WHERE Id=1'), String(id));
    assert.deepEqual(inventory(), before);
    check(
      'B03 current plan and inventory',
      (await p.locator('[data-current-warning]').allTextContents()).includes(msg),
    );
    assert.deepEqual(failures, []);
  } finally {
    await b.close();
  }
})().catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
