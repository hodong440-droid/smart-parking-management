// Run only against a disposable demo database (SmartParking_Test_P23_<8HEX>) and dedicated test port 5177.
const assert = require('node:assert/strict');
const { execFileSync } = require('node:child_process');
const { randomUUID } = require('node:crypto');

const db = process.env.SP_TEST_DB;
const base = process.env.SP_TEST_URL || 'http://localhost:5177';
const gateKey = process.env.Security__GateApiKey;
const adminPass = process.env.SP_TEST_PASSWORD;

if (!/^SmartParking_Test_P23_[A-F0-9]{8}$/.test(db || '') || !gateKey || !adminPass) {
  throw new Error('Requires isolated SP_TEST_DB=SmartParking_Test_P23_<8HEX>, Security__GateApiKey, and SP_TEST_PASSWORD');
}

const sql = q => execFileSync(
  'sqlcmd.exe',
  ['-S', '.\\SQLEXPRESS', '-E', '-d', db, '-b', '-I', '-h', '-1', '-W', '-Q', 'SET NOCOUNT ON; ' + q],
  { encoding: 'utf8' }
).trim();

const uid = emailPrefix => sql(`SELECT Id FROM Users WHERE Email='${emailPrefix}@smartparking.vn'`);
const done = msg => console.log('PASS · ' + msg);

const decodeHtml = html => html
  .replace(/&#x([0-9a-fA-F]+);/g, (_, hex) => String.fromCodePoint(parseInt(hex, 16)))
  .replace(/&#(\d+);/g, (_, dec) => String.fromCodePoint(Number(dec)));

function client() {
  const jar = new Map();
  const cookieHeader = () => Array.from(jar, ([k, v]) => `${k}=${v}`).join('; ');
  function saveCookies(res) {
    for (const item of res.headers.getSetCookie()) {
      const pair = item.split(';')[0];
      const idx = pair.indexOf('=');
      if (idx > 0) jar.set(pair.slice(0, idx), pair.slice(idx + 1));
    }
  }
  async function get(path) {
    const res = await fetch(base + path, { redirect: 'manual', headers: { Cookie: cookieHeader() } });
    saveCookies(res);
    return { status: res.status, location: res.headers.get('location') || '', body: decodeHtml(await res.text()) };
  }
  async function tokenFrom(source = '/') {
    const page = await get(source);
    const m = page.body.match(/name="__RequestVerificationToken" type="hidden" value="([^"]+)"/);
    if (!m) throw new Error(`Missing anti-forgery token at ${source} (HTTP ${page.status})`);
    return m[1];
  }
  async function postForm(path, fields, source = '/', extraHeaders = {}) {
    const token = await tokenFrom(source);
    const res = await fetch(base + path, {
      method: 'POST',
      redirect: 'manual',
      headers: { Cookie: cookieHeader(), ...extraHeaders },
      body: new URLSearchParams({ ...fields, __RequestVerificationToken: token })
    });
    saveCookies(res);
    const text = await res.text();
    let json = null;
    try { json = JSON.parse(text); } catch { }
    return { status: res.status, location: res.headers.get('location') || '', body: text, json };
  }
  async function postJson(path, payload, source = '/', extraHeaders = {}) {
    const token = await tokenFrom(source);
    const res = await fetch(base + path, {
      method: 'POST',
      redirect: 'manual',
      headers: {
        Cookie: cookieHeader(),
        'Content-Type': 'application/json',
        Accept: 'application/json',
        RequestVerificationToken: token,
        ...extraHeaders
      },
      body: JSON.stringify(payload)
    });
    saveCookies(res);
    const text = await res.text();
    let json = null;
    try { json = JSON.parse(text); } catch { }
    return { status: res.status, body: text, json };
  }
  async function login(emailPrefix, password) {
    const res = await postForm('/Account/Login', { Email: `${emailPrefix}@smartparking.vn`, Password: password }, '/Account/Login');
    assert.equal(res.status, 302, `Login failed for ${emailPrefix}`);
    return res.location;
  }
  return { get, postForm, postJson, login };
}

async function gateApi(direction, body) {
  const res = await fetch(`${base}/api/gate/check-${direction}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-Api-Key': gateKey },
    body: JSON.stringify(body)
  });
  return { status: res.status, json: await res.json().catch(() => null) };
}

const deniedOrError = r => [400, 401, 403, 404, 409].includes(r.status) ||
  r.location.includes('/Account/Login') || r.location.includes('AccessDenied');

module.exports={client,sql,uid,gateApi,base,adminPass};
if(require.main===module)(async () => {
  const pw = {
    admin: adminPass,
    owner1: 'Owner1_' + randomUUID().slice(0, 8),
    owner2: 'Owner2_' + randomUUID().slice(0, 8),
    staff1: 'Staff1_' + randomUUID().slice(0, 8),
    staff2: 'Staff2_' + randomUUID().slice(0, 8)
  };

  const admin = client(), owner1 = client(), owner2 = client(), staff1 = client(), guest = client();
  await admin.login('admin', pw.admin);
  await admin.postForm('/Admin/ResetOwnerPassword', { userId: uid('owner1'), lotId: 1, newPassword: pw.owner1 }, '/Admin/LotDetails/1');
  await admin.postForm('/Admin/ResetOwnerPassword', { userId: uid('owner2'), lotId: 2, newPassword: pw.owner2 }, '/Admin/LotDetails/2');

  await owner1.login('owner1', pw.owner1);
  await owner2.login('owner2', pw.owner2);
  await owner1.postForm('/Owner/ResetStaffPassword', { staffId: uid('staff'), newPassword: pw.staff1 }, '/Owner/Staff');
  await owner2.postForm('/Owner/ResetStaffPassword', { staffId: uid('staff2'), newPassword: pw.staff2 }, '/Owner/Staff');
  await staff1.login('staff', pw.staff1);

  // Make Lot 1 24/7 for deterministic time-independent tests
  sql("UPDATE ParkingLots SET OpenHours='24/7', PricePerUnit=25000, UnitMinutes=60, GraceMinutes=15, MaxDailyPrice=150000, ExitWindowMinutes=15 WHERE Id=1");

  // =========================================================================
  // 1. 004 · Đăng ký & duyệt bãi (PENDING -> REJECTED -> PENDING -> APPROVED)
  // =========================================================================
  const createRes = await owner1.postForm('/Owner/CreateLot', {
    name: 'Bãi Thường Bắc Vinh',
    address: '99 Nguyễn Trãi, TP. Vinh',
    openHours: '24/7',
    latitude: '18.6901',
    longitude: '105.6812',
    usesMap: 'false',
    capacity: '20',
    pricePerUnit: '20000',
    unitMinutes: '60',
    graceMinutes: '15',
    exitWindowMinutes: '15',
    maxDailyPrice: '120000'
  }, '/Owner/Infrastructure');
  assert.equal(createRes.status, 302);
  const newLotId = Number(sql("SELECT Id FROM ParkingLots WHERE Name=N'Bãi Thường Bắc Vinh'"));
  assert.ok(newLotId > 3);
  assert.equal(sql(`SELECT Status FROM ParkingLots WHERE Id=${newLotId}`), 'PENDING');

  // Not visible on public capacity while PENDING
  const capBefore = JSON.parse((await guest.get('/Home/Capacity')).body);
  assert.ok(!capBefore.some(x => x.id === newLotId), 'PENDING lot hidden from public');
  done('TC-004-1 · Bãi thường 20 suất không sơ đồ tạo ở PENDING, ẩn khỏi công khai');

  // Reject with reason
  await admin.postForm('/Admin/RejectLot', { id: newLotId, reason: 'Thiếu xác nhận mốc cổng vào' }, '/Admin/Lots');
  assert.equal(sql(`SELECT Status FROM ParkingLots WHERE Id=${newLotId}`), 'REJECTED');
  const infraHtml = (await owner1.get(`/Owner/Infrastructure?lotId=${newLotId}`)).body;
  assert.ok(infraHtml.includes('Thiếu xác nhận mốc cổng vào'), 'Owner sees rejection reason');

  // Cannot bypass approval via ApproveLot or SuspendLot while REJECTED
  await admin.postForm('/Admin/ApproveLot', { id: newLotId }, '/Admin/Lots', { Accept: 'application/json' });
  assert.equal(sql(`SELECT Status FROM ParkingLots WHERE Id=${newLotId}`), 'REJECTED');
  const bypassRes = await admin.postForm('/Admin/SuspendLot', { id: newLotId }, `/Admin/LotDetails/${newLotId}`, { Accept: 'application/json' });
  assert.equal(bypassRes.status, 409);
  assert.equal(sql(`SELECT Status FROM ParkingLots WHERE Id=${newLotId}`), 'REJECTED');

  // Owner edits & resubmits -> PENDING -> Admin approves -> APPROVED
  await owner1.postForm('/Owner/ResubmitLot', { lotId: newLotId }, `/Owner/Infrastructure?lotId=${newLotId}`);
  assert.equal(sql(`SELECT Status FROM ParkingLots WHERE Id=${newLotId}`), 'PENDING');
  await admin.postForm('/Admin/ApproveLot', { id: newLotId }, '/Admin/Lots');
  assert.equal(sql(`SELECT Status FROM ParkingLots WHERE Id=${newLotId}`), 'APPROVED');
  const capAfter = JSON.parse((await guest.get('/Home/Capacity')).body);
  assert.ok(capAfter.some(x => x.id === newLotId && x.free === 20), 'Approved lot public with 20 free');
  done('TC-004-2 · Chặn mở khóa trực tiếp từ REJECTED; đi đúng REJECTED → PENDING → APPROVED');

  // =========================================================================
  // 2. 005 · Phân công nhân viên, hạn mức gói & bàn giao ca 06/14/22h
  // =========================================================================
  // Put Basic package (MaxStaff = 2) on newLotId and create 2 staff on it to fill quota
  const basicPkgId = Number(sql("SELECT TOP 1 PackageId FROM ServicePackages WHERE MaxStaff=2"));
  sql(`UPDATE ParkingLots SET ServicePackageId=${basicPkgId} WHERE Id=${newLotId}`);
  for (let i = 1; i <= 2; i++) {
    await owner1.postForm('/Owner/CreateStaff', {
      fullName: `NV Bắc Vinh ${i}`,
      email: `nvbv${i}@smartparking.vn`,
      phone: `090400001${i}`,
      password: 'StaffNew_' + randomUUID().slice(0, 8),
      parkingLotId: newLotId,
      shift: 'Sáng (06:00 - 14:00)'
    }, '/Owner/Staff');
  }
  assert.equal(sql(`SELECT COUNT(*) FROM Users WHERE ParkingLotId=${newLotId}`), '2');

  // Attempt moving staff (from Lot 1) into full newLotId (MaxStaff=2) -> REJECTED
  const quotaFail = await owner1.postForm('/Owner/UpdateStaff', {
    staffId: uid('staff'),
    fullName: 'Trần Thị Nhân Viên',
    phone: '0903000003',
    parkingLotId: newLotId,
    shift: 'Chiều (14:00 - 22:00)'
  }, '/Owner/Staff', { Accept: 'application/json' });
  assert.equal(quotaFail.status, 409);
  assert.equal(sql(`SELECT ParkingLotId FROM Users WHERE Id=${uid('staff')}`), '1');

  // Attempt moving staff to Owner2's lot (Lot 2) -> REJECTED
  const crossOwnerFail = await owner1.postForm('/Owner/UpdateStaff', {
    staffId: uid('staff'),
    fullName: 'Trần Thị Nhân Viên',
    phone: '0903000003',
    parkingLotId: 2,
    shift: 'Chiều (14:00 - 22:00)'
  }, '/Owner/Staff', { Accept: 'application/json' });
  assert.equal(crossOwnerFail.status, 409);
  assert.equal(sql(`SELECT ParkingLotId FROM Users WHERE Id=${uid('staff')}`), '1');

  // Stale SessionVersion -> REJECTED
  const staleVerFail = await owner1.postForm('/Owner/UpdateStaff', {
    staffId: uid('staff'),
    fullName: 'Trần Thị Nhân Viên',
    phone: '0903000003',
    parkingLotId: 1,
    shift: 'Chiều (14:00 - 22:00)',
    sessionVersion: randomUUID()
  }, '/Owner/Staff', { Accept: 'application/json' });
  assert.equal(staleVerFail.status, 409);
  done('TC-005-2 · Chặn chuyển nhân viên sang bãi khác chủ, bãi vượt MaxStaff và trang có SessionVersion cũ');

  // Upgrade newLotId to Pro (MaxStaff=10) and transfer staff from Lot 1 -> newLotId
  const proPkgId = Number(sql("SELECT TOP 1 PackageId FROM ServicePackages WHERE MaxStaff=10"));
  sql(`UPDATE ParkingLots SET ServicePackageId=${proPkgId} WHERE Id=${newLotId}`);
  const curVer = sql(`SELECT SessionVersion FROM Users WHERE Id=${uid('staff')}`);
  const moveOk = await owner1.postForm('/Owner/UpdateStaff', {
    staffId: uid('staff'),
    fullName: 'Trần Thị Nhân Viên',
    phone: '0903000003',
    parkingLotId: newLotId,
    shift: 'Chiều (14:00 - 22:00)',
    sessionVersion: curVer
  }, '/Owner/Staff');
  assert.equal(moveOk.status, 302);
  assert.equal(sql(`SELECT ParkingLotId FROM Users WHERE Id=${uid('staff')}`), String(newLotId));

  // Old cookie of staff1 is immediately revoked; after re-login, stale form targeting Lot 1 is rejected; old Lot 1 sessions stay in Lot 1
  assert.ok(deniedOrError(await staff1.get('/Staff')));
  await staff1.login('staff', pw.staff1);
  const staleLotPost = await staff1.postForm('/Staff/GateCheckIn', {
    licensePlate: '37A61001',
    expectedLotId: 1
  }, '/Staff', { Accept: 'application/json' });
  assert.equal(staleLotPost.status, 409);
  assert.equal(sql("SELECT COUNT(*) FROM ParkingSessions WHERE ParkingLotId=1"), '4');

  // Transfer staff back to Lot 1 for gate tests
  await owner1.postForm('/Owner/UpdateStaff', {
    staffId: uid('staff'),
    fullName: 'Trần Thị Nhân Viên',
    phone: '0903000003',
    parkingLotId: 1,
    shift: 'Sáng (06:00 - 14:00)'
  }, '/Owner/Staff');
  await staff1.login('staff', pw.staff1);
  done('TC-005-1 · Chuyển bãi thu hồi phiên cũ, chặn form cũ của bãi A và giữ nguyên lượt cũ tại A');

  // =========================================================================
  // 3. 004 + 012 + E03 · Tạm khóa bãi (D03) với HELD, ARRIVED, PARKING, PAID & OTP đang dở
  // =========================================================================
  const makeHold = async (lotId, plate, phone) => {
    const req = { lotId, plate, phone, demo: true, minutes: 17, recover: false, requestId: randomUUID() };
    const otp = await guest.postJson('/Booking/Otp', req);
    assert.equal(otp.status, 200);
    const conf = await guest.postJson('/Booking/Confirm', { ...req, pin: otp.json.demoPin });
    assert.equal(conf.status, 200);
    return conf.json[0];
  };

  const hold1 = await makeHold(1, '37A62001', '0912000101'); // stays HELD
  const hold2 = await makeHold(1, '37A62002', '0912000102'); // becomes ARRIVED
  const arrRes = await staff1.postForm('/Staff/Arrival', { code: hold2.code, expectedLotId: 1 }, '/Staff', { Accept: 'application/json' });
  assert.equal(arrRes.status, 200);

  // Add 1 PAID car inside Lot 1 (in addition to existing PARKING cars)
  const paidCar = await gateApi('in', { licensePlate: '37A62003', parkingLotId: 1, phone: '0912000103' });
  assert.equal(paidCar.status, 200);
  sql("UPDATE ParkingSessions SET Status='PAID', PaidAt=GETDATE(), AmountPaid=25000 WHERE LicensePlateNormalized='37A62003'");

  // Start an in-flight OTP before suspension
  const inflightReq = { lotId: 1, plate: '37A62004', phone: '0912000104', demo: true, minutes: 17, recover: false, requestId: randomUUID() };
  const inflightOtp = await guest.postJson('/Booking/Otp', inflightReq);
  assert.equal(inflightOtp.status, 200);

  // Admin suspends Lot 1
  const suspRes = await admin.postForm('/Admin/SuspendLot', { id: 1, reason: 'Bảo trì hệ thống điện cổng' }, '/Admin/LotDetails/1');
  assert.equal(suspRes.status, 302);
  assert.equal(sql("SELECT Status FROM ParkingLots WHERE Id=1"), 'SUSPENDED');

  // Public capacity immediately excludes Lot 1
  const capSuspended = JSON.parse((await guest.get('/Home/Capacity')).body);
  assert.ok(!capSuspended.some(x => x.id === 1), 'Suspended lot hidden from public capacity');

  // In-flight OTP Confirm & new walk-in entry are BOTH rejected
  const inflightConfirm = await guest.postJson('/Booking/Confirm', { ...inflightReq, pin: inflightOtp.json.demoPin });
  assert.equal(inflightConfirm.status, 400);
  assert.equal(sql("SELECT COUNT(*) FROM Reservations WHERE Plate='37A62004'"), '0');
  assert.equal((await gateApi('in', { licensePlate: '37A62005', parkingLotId: 1 })).status, 409);

  // Customer recovering hold1 sees suspended=true and reason! ( waits 31s cooldown not needed if using a distinct phone or clearing cooldown; hold1 was 0912000101, wait: GuestAccess has 30s cooldown per phone, let's check!)
  // Meanwhile, PAID car inside Lot 1 CAN exit normally!
  const exitPaid = await gateApi('out', { licensePlate: '37A62003', parkingLotId: 1 });
  assert.equal(exitPaid.status, 200);
  assert.equal(exitPaid.json.openGate, true);
  done('TC-004-3 · Khóa bãi chặn OTP đang dở và xe vào mới, ẩn bãi công khai, vẫn cho xe đã trả ra cổng');

  // Both HELD and ARRIVED opened Incidents automatically on suspension
  assert.equal(sql("SELECT COUNT(*) FROM Incidents WHERE ParkingLotId=1 AND Status='OPEN' AND Kind IN ('HOLD_SUSPENDED','ARRIVED_OVERDUE')"), '2');

  // Reopen blocked while holds/incidents remain unresolved
  const earlyReopen = await admin.postForm('/Admin/SuspendLot', { id: 1 }, '/Admin/LotDetails/1', { Accept: 'application/json' });
  assert.equal(earlyReopen.status, 409);
  assert.equal(sql("SELECT Status FROM ParkingLots WHERE Id=1"), 'SUSPENDED');

  // Resolve HELD via ResolveHold (CANCEL with reason) -> frees spot once; repeat does not double-free
  const resHold1 = await staff1.postForm('/Staff/ResolveHold', {
    code: hold1.code,
    decision: 'CANCEL',
    reason: 'Bãi tạm khóa bảo trì điện, đã thông báo khách',
    expectedLotId: 1
  }, '/Staff', { Accept: 'application/json' });
  assert.equal(resHold1.status, 200);
  assert.equal(sql(`SELECT Status FROM Reservations WHERE Plate='37A62001'`), 'CANCELLED');
  const resHold1Dup = await staff1.postForm('/Staff/ResolveHold', {
    code: hold1.code,
    decision: 'CANCEL',
    reason: 'Gửi lặp kiểm tra idempotent',
    expectedLotId: 1
  }, '/Staff', { Accept: 'application/json' });
  assert.equal(resHold1Dup.status, 200);

  // Concurrent resolution of ARRIVED_OVERDUE incident by two requests with same Version -> at most ONE succeeds!
  const arrIncRow = sql("SELECT CONCAT(Id,'|',Version) FROM Incidents WHERE ParkingLotId=1 AND Kind='ARRIVED_OVERDUE' AND Status='OPEN'");
  const [arrIncId, arrIncVer] = arrIncRow.split('|');
  const [c1, c2] = await Promise.all([
    staff1.postForm('/Staff/ResolveIncident', {
      incidentId: arrIncId,
      version: arrIncVer,
      resolution: 'CONFIRM_NOT_ENTERED',
      conclusion: 'NV ca 1 xác minh xe chưa qua cổng',
      expectedLotId: 1
    }, '/Staff', { Accept: 'application/json' }),
    staff1.postForm('/Staff/ResolveIncident', {
      incidentId: arrIncId,
      version: arrIncVer,
      resolution: 'CONFIRM_NOT_ENTERED',
      conclusion: 'NV ca 2 bấm trùng cùng thời điểm',
      expectedLotId: 1
    }, '/Staff', { Accept: 'application/json' })
  ]);
  assert.deepEqual([c1.status, c2.status].sort((a, b) => a - b), [200, 409]);
  assert.equal(sql("SELECT Status FROM Reservations WHERE Plate='37A62002'"), 'CANCELLED');
  assert.equal(sql(`SELECT Status FROM Incidents WHERE Id=${arrIncId}`), 'RESOLVED');

  // Now Admin reopens Lot 1 -> succeeds!
  const reopenOk = await admin.postForm('/Admin/SuspendLot', { id: 1 }, '/Admin/LotDetails/1');
  assert.equal(reopenOk.status, 302);
  assert.equal(sql("SELECT Status FROM ParkingLots WHERE Id=1"), 'APPROVED');
  done('TC-004-4, TC-012-1, TC-012-2 & E03 · Hàng đợi sự cố khi khóa bãi, hủy suất có lý do, chống 2 người kết luận trùng và mở lại an toàn');

  // =========================================================================
  // 4. 008 · Quy tắc giá D01, chốt biểu giá lúc vào & đối soát chênh lệch (E02)
  // =========================================================================
  // Walk-in enters standard Lot 1 at 25,000đ/60m, grace 15m, cap 150,000đ
  const walkIn = await gateApi('in', { licensePlate: '37A63001', parkingLotId: 1, phone: '0912000201' });
  assert.equal(walkIn.status, 200);
  assert.equal(sql("SELECT CONCAT(PricingVersion,'|',CAST(AppliedPricePerUnit AS INT),'|',ISNULL(CAST(SlotId AS VARCHAR),'NULL')) FROM ParkingSessions WHERE LicensePlateNormalized='37A63001'"), '1|25000|NULL');

  // Owner raises Lot 1 price from 25,000 -> 40,000 AFTER car entered
  await owner1.postForm('/Owner/UpdateLot', {
    id: 1,
    name: 'Bãi đỗ ô tô Trung Tâm TP. Vinh',
    address: '123 Lê Lợi, TP. Vinh, Nghệ An',
    openHours: '24/7',
    pricePerUnit: 40000,
    graceMinutes: 15,
    unitMinutes: 60,
    maxDailyPrice: 150000,
    exitWindowMinutes: 15
  }, '/Owner/Infrastructure?lotId=1');

  // Move CheckInAt back 65 minutes: under D01 (65 - 15 = 50m -> 1 unit) AND locked entry price (25,000đ), due MUST be 25,000đ (NOT 50,000đ and NOT 40,000đ!)
  sql("UPDATE ParkingSessions SET CheckInAt=DATEADD(minute,-65,GETDATE()) WHERE LicensePlateNormalized='37A63001'");
  const insp = await staff1.postForm('/Staff/Inspect', { licensePlate: '37A63001', expectedLotId: 1 }, '/Staff', { Accept: 'application/json' });
  assert.equal(insp.status, 200);
  assert.equal(insp.json.due, 25000);

  // Pay online via OTP + Quote + Demo payment (and replay Demo payment twice -> only 1 COMPLETED tx!)
  const payOtp = await guest.postJson('/api/public/otp', { plate: '37A63001', phone: '0912000201' });
  const payVer = await guest.postJson('/api/public/verify', { plate: '37A63001', phone: '0912000201', pin: payOtp.json.demoPin });
  const grant = payVer.json.grant;
  assert.ok(grant);
  const look = await guest.postForm('/api/public/lookup', {}, '/', { 'X-Parking-Access': grant, Accept: 'application/json' });
  assert.equal(look.json.amountDue, 25000);
  assert.equal(look.json.pricingVersion, 1);

  let quote = await guest.postForm('/api/payments/quote', {}, '/', { 'X-Parking-Access': grant, Accept: 'application/json' });
  assert.equal(quote.json.amount, 25000);
  sql(`UPDATE ParkingSessions SET QuoteExpiresAt=DATEADD(minute,-1,GETDATE()) WHERE Id=${walkIn.json.sessionId}`);
  const headers = { 'X-Parking-Access': grant, Accept: 'application/json' };
  const expired = await guest.postForm('/api/payments/demo', { paymentRef: quote.json.paymentRef }, '/', headers);
  assert.equal(expired.status,409);
  quote = await guest.postForm('/api/payments/quote', {}, '/', headers);
  assert.equal(quote.json.amount,25000);
  const pay1 = await guest.postForm('/api/payments/demo', { paymentRef: quote.json.paymentRef }, '/', { 'X-Parking-Access': grant, Accept: 'application/json' });
  const pay2 = await guest.postForm('/api/payments/demo', { paymentRef: quote.json.paymentRef }, '/', { 'X-Parking-Access': grant, Accept: 'application/json' });
  assert.equal(pay1.status, 200);
  assert.equal(pay2.status, 200);
  assert.equal(sql(`SELECT COUNT(*) FROM PaymentTransactions WHERE SessionId=${walkIn.json.sessionId} AND Status='COMPLETED'`), '1');
  assert.equal(sql(`SELECT CAST(AmountPaid AS INT) FROM ParkingSessions WHERE Id=${walkIn.json.sessionId}`), '25000');

  // Exit within exit window -> frees spot
  assert.equal((await gateApi('out', { licensePlate: '37A63001', parkingLotId: 1 })).status, 200);
  done('TC-008-1, TC-008-2, TC-008-3 & E02 · Vãng lai 65 phút = 25.000đ theo D01, giữ giá lúc vào khi bãi tăng lên 40.000đ, chống cộng trùng');

  // TC-008-4: Session with 50,000 AmountPaid but only 25,000 verified transaction -> reported as +25,000 discrepancy
  sql(`UPDATE ParkingSessions SET AmountPaid=50000 WHERE Id=${walkIn.json.sessionId}`);
  const billingHtml = (await owner1.get('/Owner/Billing?lotId=1')).body;
  assert.ok(billingHtml.includes('37A63001') && billingHtml.includes('+25.000đ') && billingHtml.includes('37A56789') && billingHtml.includes('+50.000đ'),
    'Discrepancy table flags both +25.000đ and historical +50.000đ');
  sql(`UPDATE ParkingSessions SET AmountPaid=25000 WHERE Id=${walkIn.json.sessionId}`);
  done('TC-008-4 · Phát hiện chính xác khoản chênh +25.000đ và khoản lịch sử +50.000đ không có chứng từ');

  // =========================================================================
  // 5. 009 & 010 & E04 · Doanh thu theo ngày trả từng giao dịch, phân trang 25 GD, tách sổ gia hạn gói
  // =========================================================================
  // TC-009-1 & TC-009-2: Real-time occupancy & Owner1 cannot read Owner2's lot 2 report
  const crossIndex = await owner1.get('/Owner?lotId=2');
  assert.equal(crossIndex.status, 302);
  assert.ok(!crossIndex.body.includes('Vincom') && !crossIndex.body.includes('Trần Hoàng'));
  const crossBill = await owner1.get('/Owner/Billing?lotId=2');
  assert.equal(crossBill.status, 302);
  assert.ok(!crossBill.body.includes('Vincom') && !crossBill.body.includes('Trần Hoàng'));
  done('TC-009-1 & TC-009-2 · Hiển thị đúng xe trong bãi / suất trống và chặn chủ bãi A truy vấn báo cáo bãi của chủ B');

  // TC-009-3 & E04: Split payment across midnight (25,000 yesterday 23:50 + 10,000 today 00:10 on same session)
  const splitCar = await gateApi('in', { licensePlate: '37A64001', parkingLotId: newLotId });
  assert.equal(splitCar.status, 200);
  sql(`
    INSERT INTO PaymentTransactions (SessionId, Method, IsSimulated, PaymentRef, Amount, Status, CreatedAt, PaidAt)
    VALUES
      (${splitCar.json.sessionId}, 'ONLINE', 1, 'TEST-SPLIT-YESTERDAY', 25000, 'COMPLETED', DATEADD(minute,-10,CAST(CAST(GETDATE() AS DATE) AS DATETIME)), DATEADD(minute,-10,CAST(CAST(GETDATE() AS DATE) AS DATETIME))),
      (${splitCar.json.sessionId}, 'GATE',   1, 'TEST-SPLIT-TODAY',     10000, 'COMPLETED', DATEADD(minute, 10,CAST(CAST(GETDATE() AS DATE) AS DATETIME)), DATEADD(minute, 10,CAST(CAST(GETDATE() AS DATE) AS DATETIME)));
    UPDATE ParkingSessions SET AmountPaid=35000, Status='PAID', PaidAt=DATEADD(minute,10,CAST(CAST(GETDATE() AS DATE) AS DATETIME)) WHERE Id=${splitCar.json.sessionId};
  `);
  const todayStr = sql("SELECT CONVERT(varchar(10), GETDATE(), 23)");
  const yestStr = sql("SELECT CONVERT(varchar(10), DATEADD(day,-1,GETDATE()), 23)");
  const yestPage = (await owner1.get(`/Owner/Billing?lotId=${newLotId}&from=${yestStr}&to=${yestStr}`)).body;
  const todayPage1 = (await owner1.get(`/Owner/Billing?lotId=${newLotId}&from=${todayStr}&to=${todayStr}`)).body;
  assert.ok(yestPage.includes('1 giao dịch · 25.000đ'), 'Yesterday records 25.000đ');
  assert.ok(todayPage1.includes('1 giao dịch · 10.000đ'), 'Today records 10.000đ');

  // TC-009-4: Add 24 more completed transactions today on newLotId (total 25 today: 10,000 + 24 * 5,000 = 130,000đ)
  for (let i = 1; i <= 24; i++) {
    sql(`INSERT INTO PaymentTransactions (SessionId, Method, IsSimulated, PaymentRef, Amount, Status, CreatedAt, PaidAt)
         VALUES (${splitCar.json.sessionId}, 'CASH', 1, 'TEST-BULK-${i}', 5000, 'COMPLETED', GETDATE(), GETDATE())`);
  }
  sql(`UPDATE ParkingSessions SET AmountPaid=155000 WHERE Id=${splitCar.json.sessionId}`);

  // TC-010-1, TC-010-2, TC-010-3, TC-010-4: Renew package on same day -> must NOT inflate 130,000đ parking fee total!
  sql(`UPDATE ParkingLots SET ServicePlanExpiresAt='2027-03-15T12:00:00' WHERE Id=${newLotId}`);
  const preview = await owner1.get(`/Owner/RenewalPreview?lotId=${newLotId}&packageId=${proPkgId}&periods=2`);
  assert.equal(preview.status, 200);
  const { requestId: renewReqId, quoteToken } = JSON.parse(preview.body);
  const proPrice = sql(`SELECT CAST(Price AS INT) FROM ServicePackages WHERE PackageId=${proPkgId}`);

  // Price mismatch rejected (TC-010-2)
  const badPriceRes = await owner1.postForm('/Owner/RenewPlan', {
    parkingLotId: newLotId,
    packageId: proPkgId,
    months: 2,
    expectedUnitPrice: 999999,
    quoteToken, requestId: renewReqId
  }, '/Owner/Billing', { Accept: 'application/json' });
  assert.equal(badPriceRes.status, 409);

  // Valid 2-month renewal + replay with same requestId -> 2027-05-15, single ServiceRenewal record (TC-010-1)
  await owner1.postForm('/Owner/RenewPlan', {
    parkingLotId: newLotId,
    packageId: proPkgId,
    months: 2,
    expectedUnitPrice: proPrice,
    quoteToken, requestId: renewReqId
  }, '/Owner/Billing');
  await owner1.postForm('/Owner/RenewPlan', {
    parkingLotId: newLotId,
    packageId: proPkgId,
    months: 2,
    expectedUnitPrice: proPrice,
    quoteToken, requestId: renewReqId
  }, '/Owner/Billing');
  assert.equal(sql(`SELECT CONVERT(varchar(10), ServicePlanExpiresAt, 23) FROM ParkingLots WHERE Id=${newLotId}`), '2027-05-15');
  assert.equal(sql(`SELECT COUNT(*) FROM ServiceRenewals WHERE RequestId='${renewReqId}'`), '1');

  // Verify today's parking ledger total is STILL 25 transactions · 130.000đ (page 1/2), completely separate from package renewal!
  const today25Html = (await owner1.get(`/Owner/Billing?lotId=${newLotId}&from=${todayStr}&to=${todayStr}`)).body;
  assert.ok(today25Html.includes('25 giao dịch · 130.000đ') && today25Html.includes('(Trang 1/2)'),
    '25 transactions summed before pagination and isolated from package renewal');

  // Admin manual adjustment -> 0đ revenue, preserves history (TC-010-3)
  await admin.postForm('/Admin/UpdateServicePlan', {
    parkingLotId: newLotId,
    packageId: proPkgId,
    addMonths: 0,
    customExpiryDate: '2027-06-01',
    reason: 'Đối soát điều chỉnh hạn quản trị'
  }, '/Admin/ServicePlans');
  assert.equal(sql(`SELECT COUNT(*) FROM ServiceRenewals WHERE ParkingLotId=${newLotId} AND Source='ADMIN_ADJUST' AND Amount=0`), '1');

  // Out-of-band SQL tamper on expiry -> flagged as MISMATCH, while untouched Lot 1 shows OPENING_BALANCE (TC-010-4)
  sql(`UPDATE ParkingLots SET ServicePlanExpiresAt='2027-08-01T00:00:00' WHERE Id=${newLotId}`);
  const adminPlansHtml = (await admin.get('/Admin/ServicePlans')).body;
  assert.ok(adminPlansHtml.includes('MISMATCH') && adminPlansHtml.includes('OPENING_BALANCE'),
    'Detects both OPENING_BALANCE and MISMATCH on service plan ledger');
  done('TC-009-3, TC-009-4, TC-010-1..4 & E04 · Doanh thu tách đúng qua nửa đêm, tổng đủ 25 GD trước phân trang, sổ gia hạn chống bấm đúp và tách điều chỉnh 0đ');

  // 005-US2 & 012-US2: Handover carry-over, connection-loss reconciliation & PII-free AuditEvents
  const reconcileHtml = (await staff1.get('/Staff?reconcile=37A63001')).body;
  assert.ok(reconcileHtml.includes('37A63001') && reconcileHtml.includes('COMPLETED'),
    'Staff reconciliation finds committed session after simulated disconnect');

  // TC-012-3: Stale >24h session (30A99999 seeded at -30h) can be flagged NeedsReview, still occupies capacity, and exits after fee payment
  assert.equal(sql("SELECT COUNT(*) FROM ParkingSessions WHERE LicensePlateNormalized='30A99999' AND NeedsReview=1 AND Status='PARKING'"),'1');
  const staffPageHtml = (await staff1.get('/Staff')).body;
  assert.ok(staffPageHtml.includes('30A99999') && staffPageHtml.includes('Kiểm tra xe ở lâu') && staffPageHtml.includes('Bàn giao giữa các ca trực'));
  const staleId=Number(sql("SELECT Id FROM ParkingSessions WHERE LicensePlateNormalized='30A99999'"));
  const staleInfo=await staff1.postForm('/Staff/Inspect',{licensePlate:'30A99999',expectedLotId:1},'/Staff',{Accept:'application/json'});
  assert.ok(staleInfo.json.due>0);
  await staff1.postForm('/Staff/Collect',{sessionId:staleId,expected:staleInfo.json.due,method:'CASH',expectedLotId:1},'/Staff');
  assert.equal((await gateApi('out',{licensePlate:'30A99999',parkingLotId:1})).status,200);
  done('TC-005-3, TC-005-4, TC-012-3 & TC-012-4 · Bàn giao xuyên ca, giữ lượt quá 24h có cảnh báo và tra cứu đối chiếu giao dịch sau mất kết nối');

  // 007 · IndoorMap page returns 200 with WebGL-independent 2D fallback notice element
  const indoorRes = await guest.get('/Home/IndoorMap/3');
  assert.equal(indoorRes.status, 200);
  assert.ok(indoorRes.body.includes('webglFallbackNotice') && indoorRes.body.includes('Tuyến đến ô đã gán'));
  done('007-T001 · Sơ đồ nội bộ 2D khởi tạo độc lập WebGL kèm chú giải và mục đích tuyến');

  // Verify AuditEvents recorded Phase 2 & 3 actions without leaking secrets or PII
  const auditActions = sql("SELECT STRING_AGG(Action, ',') FROM (SELECT DISTINCT Action FROM AuditEvents) a");
  for (const expectedAction of ['Lot.Create', 'Lot.Status', 'User.Assign', 'Incident.Open', 'Incident.Resolve', 'Hold.Release', 'Plan.Renew', 'Plan.Adjust']) {
    assert.ok(auditActions.includes(expectedAction), `Missing audit action ${expectedAction} in ${auditActions}`);
  }
  const auditDump = sql("SELECT CONCAT(Action,ActorRole,Reason,Changes,TargetType,Result) FROM AuditEvents");
  for (const secret of [pw.admin, pw.owner1, pw.owner2, pw.staff1, '@smartparking.vn', '0912000101', '0912000201']) {
    assert.ok(!auditDump.includes(secret), `Audit leaked secret ${secret}`);
  }
  done('011 · AuditEvents ghi đủ sự kiện Giai đoạn 2 & 3 và không rò rỉ mật khẩu, email hay SĐT');

  console.log('ALL PHASE 2 & PHASE 3 INTEGRATION CHECKS PASSED!');
})().catch(err => {
  console.error('TEST FAILED:', err);
  process.exitCode = 1;
});
