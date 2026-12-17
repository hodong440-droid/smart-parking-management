// Fresh disposable SQL seed only. Never run against a working database.
const { client, sql, base, uid, adminPass } = require('../PhaseTwoThree/verify-p2-p3.cjs');
const { randomUUID } = require('node:crypto');
const assert = require('node:assert/strict');
assert.equal(base, 'http://localhost:5177');
(async () => {
  const admin = client(),
    owner = client(),
    staff = client(),
    pw = randomUUID();
  await admin.login('admin', adminPass);
  await admin.postForm(
    '/Admin/ResetOwnerPassword',
    { userId: uid('owner1'), lotId: 1, newPassword: pw },
    '/Admin/LotDetails/1',
  );
  await owner.login('owner1', pw);
  await owner.postForm(
    '/Owner/ResetStaffPassword',
    { staffId: uid('staff'), newPassword: pw + 'z' },
    '/Owner/Staff',
  );
  await staff.login('staff', pw + 'z');
  const vehicle = sql(`
 DECLARE @day datetime2='2025-10-02', @n int=1;
 INSERT INTO Vehicles (Plate) VALUES ('37A95951');
 DECLARE @v bigint=SCOPE_IDENTITY();
 WHILE @n<=101
 BEGIN
   DECLARE @entry datetime2=DATEADD(minute,(@n-61)*10+5,@day);
   DECLARE @paid datetime2=DATEADD(minute,6,@entry);
   INSERT INTO ParkingSessions (ParkingLotId,VehicleId,LicensePlateNormalized,Status,CheckInAt,PaidAt,CheckOutAt,AmountDue,AmountPaid,PricingVersion,CreatedAt,UpdatedAt,Ticket,NeedsReview)
   VALUES(1,@v,'37A95951','COMPLETED',@entry,@paid,@paid,0,10000,1,@entry,@paid,NEWID(),0);
   INSERT INTO PaymentTransactions (SessionId,Method,IsSimulated,PaymentRef,Amount,Status,CreatedAt,PaidAt)
   VALUES(SCOPE_IDENTITY(),'CASH',1,CONCAT('B02-',@n),10000,'COMPLETED',@paid,@paid);
   IF @n<=51 INSERT INTO ServiceRenewals (RequestId,ParkingLotId,PackageName,UnitPrice,Periods,Amount,PreviousExpiresAt,NewExpiresAt,Source,IsSimulated,ActorId,ActorRole,CreatedAt)
   VALUES(NEWID(),1,CONCAT('TEST-B02-',@n),20000,1,20000,@day,DATEADD(day,7,@day),'DEMO_RENEWAL',1,${uid('owner1')},'OWNER',@day);
   SET @n+=1;
 END
 SELECT @v;`);
  assert.match(vehicle, /^\d+$/);
  const query = '/Owner/Billing?lotId=1&plate=37A95951&from=2025-10-02&to=2025-10-02';
  const get = async (path) => {
    const r = await owner.get(path);
    assert.equal(r.status, 200);
    return r.body;
  };
  const pager = (html, key, range) => {
    const nav = html.match(new RegExp('<nav[^>]*data-pager="' + key + '"[^>]*>[\\s\\S]*?</nav>'))?.[0];
    assert.ok(nav?.includes(range), key + ' expected ' + range);
    return nav;
  };
  const first = await get(query);
  pager(first, 'sessionPage', '1–20 / 41');
  pager(first, 'page', '1–20 / 42');
  pager(first, 'renewalPage', '1–20 / 51');
  const middle = await get(query + '&sessionPage=2&page=2&renewalPage=2');
  for (const key of ['sessionPage', 'page', 'renewalPage']) {
    const nav = pager(middle, key, '21–40 /');
    const links = [...nav.matchAll(/href="([^"]+)"/g)].map(
      (m) => new URL(m[1].replaceAll('&amp;', '&'), base),
    );
    assert.equal(links.length, 2);
    for (const [i, url] of links.entries()) {
      for (const [k, v] of new URL(query, base).searchParams) assert.equal(url.searchParams.get(k), v);
      for (const k of ['sessionPage', 'page', 'renewalPage'])
        assert.equal(url.searchParams.get(k), k === key ? String(i * 2 + 1) : '2');
    }
  }
  console.log('PASS independent pages keep all filters');
  const last = await get(query + '&sessionPage=999&page=999&renewalPage=999');
  pager(last, 'sessionPage', '41–41 / 41');
  pager(last, 'page', '41–42 / 42');
  pager(last, 'renewalPage', '41–51 / 51');
  for (const html of [first, middle, last]) {
    assert.ok(html.includes('42 giao dịch · 420.000đ') && html.includes('1.020.000đ'));
  }
  assert.ok(last.includes('B02-60</code>') && last.includes('TEST-B02-1<'));
  assert.ok(!first.includes('B02-60</code>'));
  console.log('PASS overnight payment, tied timestamps and full totals');
  const empty = await get(query.replace('37A95951', '37A95952'));
  pager(empty, 'sessionPage', '0 / 0');
  pager(empty, 'page', '0 / 0');
  pager(empty, 'renewalPage', '1–20 / 51');
  pager(await get(query.replace('37A95951', 'XE' + vehicle)), 'sessionPage', '1–20 / 41');
  assert.equal((await owner.get(query.replace('lotId=1', 'lotId=2'))).status, 302);
  assert.equal((await owner.get(query.replace('from=2025-10-02', 'from=2025-10-03'))).status, 302);
  console.log('PASS vehicle ID, empty results, separate subscriptions, wrong lot and invalid dates');
  const staffHtml = (await staff.get('/Staff?status=COMPLETED&search=37A95951&sessionPage=6')).body;
  const staffNav = pager(staffHtml, 'sessionPage', '101–101 / 101');
  assert.ok(staffNav.includes('status=COMPLETED') && staffNav.includes('search=37A95951'));
  const plan = (await admin.get('/Admin/ServicePlans?renewalPage=4')).body;
  pager(plan, 'renewalPage', '46–');
  assert.ok(plan.includes('TEST-B02-1<'));
  console.log('PASS staff and admin can reach old records');
  const { chromium } = require('playwright');
  const browser = await chromium.launch({ channel: 'msedge', headless: true });
  try {
    const p = await browser.newPage();
    p.setDefaultTimeout(8000);
    const errors = [];
    p.on('pageerror', (e) => errors.push(e.message));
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
    await p.fill('#loginPassword', pw);
    await p.click('button[type=submit]');
    await p.waitForSelector('#deskNav', { state: 'attached' });
    for (const width of [1440, 390]) {
      await p.setViewportSize({ width, height: 844 });
      await p.goto(base + '/Owner/Billing');
      await p.selectOption('#reports select[name=lotId]', '1');
      await p.fill('#reports [name=plate]', '37A-959.51');
      for (const k of ['from', 'to']) await p.fill('#reports [name=' + k + ']', '2025-10-02');
      await Promise.all([p.waitForURL('**#reports'), p.click('#reports button[type=submit]')]);
      for (const section of ['history', 'payments', 'renewals']) {
        await Promise.all([
          p.waitForURL('**#' + section),
          p
            .locator('#' + section + ' nav')
            .getByText('Trang sau')
            .click(),
        ]);
        assert.equal(await p.inputValue('#reports [name=plate]'), '37A-959.51');
        assert.equal(await p.inputValue('#reports [name=lotId]'), '1');
        assert.ok(
          await p.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1),
          'overflow at ' + width,
        );
      }
      const url = new URL(p.url());
      for (const key of ['sessionPage', 'page', 'renewalPage'])
        assert.equal(url.searchParams.get(key), '2');
      for (const section of ['history', 'payments', 'renewals'])
        assert.equal(await p.locator('#' + section + ' tbody tr').count(), 20);
      console.log('PASS Edge form, paging, no overflow at', width);
    }
    assert.deepEqual(errors, []);
  } finally {
    await browser.close();
  }

  // Only the disposable ledger fixture is changed, after the paging checks.
  const missing = sql(`UPDATE PaymentTransactions SET PaidAt=NULL WHERE PaymentRef='B02-101';
    SELECT SessionId FROM PaymentTransactions WHERE PaymentRef='B02-101'`);
  assert.match(missing, /^\d+$/);
  const incomplete = await get(query);
  assert.ok(incomplete.includes('41 giao dịch · 410.000đ'));
  assert.ok(incomplete.includes('giao dịch đã hoàn tất thiếu ngày trả'));
  assert.ok(incomplete.includes('#' + missing + ' · 37A95951'));
  sql(`UPDATE PaymentTransactions SET PaidAt=CreatedAt WHERE PaymentRef='B02-101'`);
  const restored = await get(query);
  assert.ok(restored.includes('42 giao dịch · 420.000đ'));
  assert.ok(!restored.includes('#' + missing + ' · 37A95951'));
  console.log('PASS C01 missing payment date, discrepancy and restoration');
})().catch((e) => {
  console.error(e.stack.slice(0, 500));
  process.exitCode = 1;
});
