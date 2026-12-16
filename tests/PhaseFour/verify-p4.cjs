// Phase 4 automated integration & concurrency verification (001-T008, 006-T001/3/4, 007-T002/3/4, E01, E05)
// Runs against isolated disposable DB SmartParking_Test_P23_<8HEX> on port 5177.
const assert = require('node:assert/strict');
const { execFileSync } = require('node:child_process');
const { randomUUID } = require('node:crypto');

const db = process.env.SP_TEST_DB;
const base = process.env.SP_TEST_URL || 'http://localhost:5177';
const gateKey = process.env.Security__GateApiKey;
const adminPass = process.env.SP_TEST_PASSWORD;

if (!/^SmartParking_Test_P23_[A-F0-9]{8}$/.test(db || '') || !gateKey || !adminPass) {
  throw new Error('Requires isolated SP_TEST_DB, Security__GateApiKey, and SP_TEST_PASSWORD');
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
  async function postMultipart(path, fields, fileField, fileName, fileContent, source = '/', extraHeaders = {}) {
    const token = await tokenFrom(source);
    const fd = new FormData();
    fd.append('__RequestVerificationToken', token);
    for (const [k, v] of Object.entries(fields)) fd.append(k, String(v));
    fd.append(fileField, new Blob([fileContent], { type: 'application/json' }), fileName);
    const res = await fetch(base + path, {
      method: 'POST',
      redirect: 'manual',
      headers: { Cookie: cookieHeader(), ...extraHeaders },
      body: fd
    });
    saveCookies(res);
    return { status: res.status, body: await res.text() };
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
    assert.equal(res.status, 302);
  }
  return { get, postForm, postMultipart, postJson, login };
}

async function gateApi(direction, body) {
  const res = await fetch(`${base}/api/gate/check-${direction}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-Api-Key': gateKey },
    body: JSON.stringify(body)
  });
  return { status: res.status, json: await res.json().catch(() => null) };
}

(async () => {
  const pw = {
    admin: adminPass,
    ownerCad: 'OwnerCad_' + randomUUID().slice(0, 8),
    staffCad: 'StaffCad_' + randomUUID().slice(0, 8)
  };
  const admin = client(), ownerCad = client(), staffCad = client(), guest = client();
  await admin.login('admin', pw.admin);
  // Lot 3 (Demo CAD, 2 floors) is owned by owner@smartparking.vn and staffed by staff3@smartparking.vn
  await admin.postForm('/Admin/ResetOwnerPassword', { userId: uid('owner'), lotId: 3, newPassword: pw.ownerCad }, '/Admin/LotDetails/3');
  await ownerCad.login('owner', pw.ownerCad);
  await ownerCad.postForm('/Owner/ResetStaffPassword', { staffId: uid('staff3'), newPassword: pw.staffCad }, '/Owner/Staff');
  await staffCad.login('staff3', pw.staffCad);

  const freeAt = async lotId => {
    const list = JSON.parse((await guest.get('/Home/Capacity')).body);
    return list.find(x => x.id === lotId)?.free;
  };

  // =========================================================================
  // 1. 001-T008 & TC-007-2 · Nhập lại lưới lỗi không ghi đè, bãi thường không mở sơ đồ giả, ô cô lập bị loại
  // =========================================================================
  const cellsBefore = sql('SELECT COUNT(*) FROM ParkingMapCells WHERE ParkingLotId=3');
  const badCad = JSON.stringify({
    rows: 4,
    cols: 4,
    cells: [
      { floor: 1, row: 0, col: 0, cellType: 'ENTRANCE' },
      { floor: 1, row: 0, col: 1, cellType: 'EXIT' },
      { floor: 1, row: 3, col: 3, cellType: 'SLOT', slotCode: 'ISO1', status: 'AVAILABLE' } // isolated by missing road
    ]
  });
  const badImport = await ownerCad.postMultipart('/Owner/ImportCadMap', { parkingLotId: 3 }, 'cadFile', 'bad.json', badCad, '/Owner/Infrastructure?lotId=3', { Accept: 'application/json' });
  assert.equal(badImport.status, 409);
  assert.equal(sql('SELECT COUNT(*) FROM ParkingMapCells WHERE ParkingLotId=3'), cellsBefore);

  // Standard lot 1 refuses fake indoor map
  const stdIndoor = await guest.get('/Home/IndoorMap/1');
  assert.equal(stdIndoor.status, 302);
  assert.ok(stdIndoor.location.includes('/Home/Map'));

  // Temporarily isolate one WALL-surrounded cell on Floor 2 of Lot 3 to verify TC-007-2
  const f2AvailId = Number(sql("SELECT TOP 1 Id FROM ParkingMapCells WHERE ParkingLotId=3 AND Floor=2 AND CellType='SLOT' AND Status='AVAILABLE' ORDER BY Id DESC"));
  // Isolate by turning row=0,col=0 WALL temporarily into an unreachable SLOT, verify GetIndoorMapState projects it as MAINTENANCE (never AVAILABLE), then restore WALL
  const cornerWallId = Number(sql("SELECT Id FROM ParkingMapCells WHERE ParkingLotId=3 AND Floor=2 AND Row=0 AND Col=0"));
  const freeBeforeIso = await freeAt(3);
  sql(`UPDATE ParkingMapCells SET CellType='SLOT', SlotCode='ISO99', Status='AVAILABLE' WHERE Id=${cornerWallId}`);
  try {
    assert.equal(await freeAt(3), freeBeforeIso, 'Isolated slot does not increase capacity');
    const stateCells = JSON.parse((await guest.get('/Home/GetIndoorMapState/3')).body);
    const isoCell = stateCells.find(c => c.id === cornerWallId);
    const f2Reachable = stateCells.find(c => c.id === f2AvailId);
    assert.equal(isoCell.status, 'MAINTENANCE', 'Isolated slot is projected non-available');
    assert.equal(f2Reachable.status, 'AVAILABLE', 'Floor 2 slot connected by ramp is available');
  } finally {
    sql(`UPDATE ParkingMapCells SET CellType='WALL', SlotCode=NULL, Status='AVAILABLE' WHERE Id=${cornerWallId}`);
  }
  done('001-T008 & TC-007-2 · Lưới lỗi bị từ chối giữ nguyên dữ liệu, bãi thường chặn sơ đồ giả, ô cô lập bị loại và tầng 2 qua dốc hoạt động');

  // =========================================================================
  // 2. 006-T001, 006-T003, 006-T004 · Đồng bộ cổng API/Staff, lý do sửa OCR, sai bãi, quá hạn ra
  // =========================================================================
  // OCR mismatch without reason rejected identically on API and StaffController
  const ocrNoReasonApi = await gateApi('in', { licensePlate: '37A75001', ocrPlate: '37A75009', reason: '', parkingLotId: 3 });
  assert.equal(ocrNoReasonApi.status, 409);
  const ocrNoReasonStaff = await staffCad.postForm('/Staff/GateCheckIn', {
    licensePlate: '37A75001',
    ocrPlate: '37A75009',
    reason: '',
    expectedLotId: 3
  }, '/Staff', { Accept: 'application/json' });
  assert.equal(ocrNoReasonStaff.status, 409);

  // OCR mismatch WITH reason succeeds and logs audit
  const ocrWithReason = await gateApi('in', { licensePlate: '37A75001', ocrPlate: '37A75009', reason: 'Ảnh ngược sáng, đã kiểm tra biển thật', parkingLotId: 3 });
  assert.equal(ocrWithReason.status, 200);
  assert.ok(sql("SELECT Note FROM ParkingSessions WHERE LicensePlateNormalized='37A75001'").includes('Ảnh ngược sáng'));

  // Overdue exit window test (TC-006-4): Paid 20,000đ 25 minutes ago, CheckInAt 90 minutes ago (D01: 90-15=75m -> 2 units = 40,000đ -> owes 20,000đ more!)
  sql("UPDATE ParkingSessions SET Status='PAID', AmountPaid=20000, CheckInAt=DATEADD(minute,-90,GETDATE()), PaidAt=DATEADD(minute,-25,GETDATE()) WHERE LicensePlateNormalized='37A75001'");
  const prematureExit = await gateApi('out', { licensePlate: '37A75001', parkingLotId: 3 });
  assert.equal(prematureExit.status, 409, 'Blocked exit when exit window expired with positive supplementary fee');
  assert.equal(sql("SELECT Status FROM ParkingSessions WHERE LicensePlateNormalized='37A75001'"), 'PAID');

  // Collect remaining 20,000đ at gate -> exit succeeds, replay exit does not free twice
  const sess75001 = Number(sql("SELECT Id FROM ParkingSessions WHERE LicensePlateNormalized='37A75001'"));
  await staffCad.postForm('/Staff/Collect', { sessionId: sess75001, expected: 20000, method: 'CASH', expectedLotId: 3 }, '/Staff');
  const freeBeforeExit = await freeAt(3);
  assert.equal((await gateApi('out', { licensePlate: '37A75001', parkingLotId: 3 })).status, 200);
  assert.equal(await freeAt(3), freeBeforeExit + 1);
  assert.equal((await gateApi('out', { licensePlate: '37A75001', parkingLotId: 3 })).status, 409);
  assert.equal(await freeAt(3), freeBeforeExit + 1);
  done('006-T001, 006-T003 & TC-006-4 · Đồng bộ lý do sửa OCR giữa API và cổng, chặn xe quá hạn ra còn thiếu phí, trả đúng 1 chỗ');

  // =========================================================================
  // 3. E01, E05, TC-006-3, TC-007-1, TC-007-3, TC-007-4 · Luồng xuyên suốt bãi sơ đồ & tranh chấp đổi ô / bảo trì đồng thời
  // =========================================================================
  const n0 = await freeAt(3);
  const e01Req = { lotId: 3, plate: '37A76001', phone: '0913000101', demo: true, minutes: 10, recover: false, requestId: randomUUID() };
  const e01Otp = await guest.postJson('/Booking/Otp', e01Req);
  const e01Conf1 = await guest.postJson('/Booking/Confirm', { ...e01Req, pin: e01Otp.json.demoPin });
  // E05: Simulated lost response after commit -> replay same requestId returns identical code & frees 0 extra capacity
  const wrongRetry = await guest.postJson('/Booking/Confirm', { ...e01Req, pin: String(e01Otp.json.demoPin)==='000000'?'111111':'000000' });
  assert.equal(wrongRetry.status,400);
  assert.ok(!wrongRetry.json.code);
  const e01Conf2 = await guest.postJson('/Booking/Confirm', { ...e01Req, pin: e01Otp.json.demoPin });
  assert.equal(e01Conf1.status, 200);
  assert.equal(e01Conf2.status, 200);
  assert.equal(e01Conf1.json[0].code, e01Conf2.json[0].code);
  assert.equal(await freeAt(3), n0 - 1, 'Hold reduces capacity by 1');

  // TC-006-3: Submitting Lot 3 booking code at Lot 2 -> REJECTED, 0 sessions
  assert.equal((await gateApi('in', { licensePlate: '37A76001', bookingCode: e01Conf1.json[0].code, parkingLotId: 2 })).status, 409);

  // Arrival at Lot 3 -> capacity still n0 - 1
  await staffCad.postForm('/Staff/Arrival', { code: e01Conf1.json[0].code, expectedLotId: 3 }, '/Staff', { Accept: 'application/json' });
  assert.equal(await freeAt(3), n0 - 1);

  // Check-in at Lot 3 -> auto-matches reservation, assigns initial slot, capacity still n0 - 1!
  await staffCad.postForm('/Staff/GateCheckIn', {
    licensePlate: '37A76001',
    ocrPlate: '37A76001',
    expectedLotId: 3
  }, '/Staff');
  assert.equal(await freeAt(3), n0 - 1, 'Check-in converts hold to session without double subtraction');
  const e01SessId = Number(sql("SELECT Id FROM ParkingSessions WHERE LicensePlateNormalized='37A76001' AND Status='PARKING'"));
  const initialSlotId = Number(sql(`SELECT SlotId FROM ParkingSessions WHERE Id=${e01SessId}`));
  assert.ok(initialSlotId > 0);

  // Pick 3 distinct REACHABLE free candidate slots from GetIndoorMapState/3 (which uses Availability.For.Candidates)
  const liveMap = JSON.parse((await guest.get('/Home/GetIndoorMapState/3')).body);
  const candidates = liveMap.filter(c => c.cellType === 'SLOT' && c.status === 'AVAILABLE' && c.id !== initialSlotId).map(c => c.id);
  const targetA = candidates[0], targetB = candidates[1], targetC = candidates[2];

  // Also verify AssignSlot rejects an unreachable slot from SQL (FR-02: chỉ đổi sang ô có lối đi)
  const unreachableInSql = Number(sql(`
    SELECT TOP 1 Id FROM ParkingMapCells
    WHERE ParkingLotId=3 AND CellType='SLOT' AND Status='AVAILABLE'
      AND Id NOT IN (${liveMap.filter(c => c.cellType === 'SLOT' && c.status === 'AVAILABLE').map(c => c.id).join(',')})
  `));
  if (unreachableInSql > 0) {
    const badAssign = await staffCad.postForm('/Staff/AssignSlot', { sessionId: e01SessId, slotId: unreachableInSql, expectedLotId: 3 }, '/Staff', { Accept: 'application/json' });
    assert.equal(badAssign.status, 409, 'AssignSlot blocks unreachable slot');
  }

  const assignOk = await staffCad.postForm('/Staff/AssignSlot', { sessionId: e01SessId, slotId: targetA, expectedLotId: 3 }, '/Staff');
  assert.equal(assignOk.status, 302);
  assert.equal(Number(sql(`SELECT SlotId FROM ParkingSessions WHERE Id=${e01SessId}`)), targetA);
  assert.equal(await freeAt(3), n0 - 1, 'Reassigning slot keeps free capacity unchanged');

  // Verify 30-second OTP cooldown on 0913000101 (D05)
  const coolOtp = await guest.postJson('/api/public/otp', { plate: '37A76001', phone: '0913000101' });
  assert.ok(coolOtp.status >= 400, '30s OTP cooldown enforced');

  // TC-007-4 (007-T004):
  // (a) Two cars concurrently trying to AssignSlot to the SAME targetB -> 1 succeeds (302), 1 fails (409)!
  const car2 = await gateApi('in', { licensePlate: '37A76002', parkingLotId: 3, phone: '0913000102' });
  assert.equal(car2.status, 200);
  const [race1, race2] = await Promise.all([
    staffCad.postForm('/Staff/AssignSlot', { sessionId: e01SessId, slotId: targetB, expectedLotId: 3 }, '/Staff', { Accept: 'application/json' }),
    staffCad.postForm('/Staff/AssignSlot', { sessionId: car2.json.sessionId, slotId: targetB, expectedLotId: 3 }, '/Staff', { Accept: 'application/json' })
  ]);
  assert.deepEqual([race1.status, race2.status].sort((a, b) => a - b), [302, 409]);

  // TC-007-1: Verified OTP lookup on 37A76002 (0913000102) returns its current assigned slotId and IndoorMap?slot=... renders 200
  const car2Slot = Number(sql(`SELECT SlotId FROM ParkingSessions WHERE Id=${car2.json.sessionId}`));
  const lookOtp = await guest.postJson('/api/public/otp', { plate: '37A76002', phone: '0913000102' });
  assert.equal(lookOtp.status, 200);
  const lookVer = await guest.postJson('/api/public/verify', { plate: '37A76002', phone: '0913000102', pin: lookOtp.json.demoPin });
  const car2Grant = lookVer.json.grant;
  assert.ok(car2Grant);
  const lookData = await guest.postForm('/api/public/lookup', {}, '/', { 'X-Parking-Access': car2Grant, Accept: 'application/json' });
  assert.equal(lookData.json.slotId, car2Slot);
  assert.equal((await guest.get(`/Home/IndoorMap/3?slot=${car2Slot}`)).status, 200);

  // (b) Concurrent AssignSlot vs Owner ToggleSlotMaintenance on targetC -> 1 succeeds (302), 1 fails (409)!
  const [maintRace, assignRace] = await Promise.all([
    ownerCad.postForm('/Owner/ToggleSlotMaintenance', { cellId: targetC, lotId: 3 }, '/Owner/Infrastructure?lotId=3', { Accept: 'application/json' }),
    staffCad.postForm('/Staff/AssignSlot', { sessionId: car2.json.sessionId, slotId: targetC, expectedLotId: 3 }, '/Staff', { Accept: 'application/json' })
  ]);
  assert.deepEqual([maintRace.status, assignRace.status].sort((a, b) => a - b), [302, 409]);

  // Staff cannot arbitrarily toggle a MAINTENANCE or assigned slot to AVAILABLE via ToggleCadSlotStatus
  const assignedNow = Number(sql(`SELECT SlotId FROM ParkingSessions WHERE Id=${e01SessId}`));
  assert.equal((await staffCad.postForm('/Staff/ToggleCadSlotStatus', { cellId: assignedNow, expectedLotId: 3 }, '/Staff', { Accept: 'application/json' })).status, 409);
  if (maintRace.status === 302) {
    assert.equal((await staffCad.postForm('/Staff/ToggleCadSlotStatus', { cellId: targetC, expectedLotId: 3 }, '/Staff', { Accept: 'application/json' })).status, 409);
    // Restore targetC from maintenance so n0 comparison is clean
    await ownerCad.postForm('/Owner/ToggleSlotMaintenance', { cellId: targetC, lotId: 3 }, '/Owner/Infrastructure?lotId=3');
  }

  // Cleanup car2, then pay & exit E01 car -> capacity returns to exact n0!
  await gateApi('out', { licensePlate: '37A76002', parkingLotId: 3 });
  sql(`UPDATE ParkingSessions SET CheckInAt=DATEADD(minute,-40,GETDATE()) WHERE Id=${e01SessId}`);
  const inspBeforePay = await staffCad.postForm('/Staff/Inspect', { licensePlate: '37A76001', expectedLotId: 3 }, '/Staff', { Accept: 'application/json' });
  assert.equal(inspBeforePay.json.due, 20000);
  await staffCad.postForm('/Staff/Collect', { sessionId: e01SessId, expected: 20000, method: 'CASH', expectedLotId: 3 }, '/Staff');
  assert.equal(await freeAt(3), n0 - 1, 'Paid car still occupies capacity until exit');
  const inspE01 = await staffCad.postForm('/Staff/Inspect', { licensePlate: '37A76001', expectedLotId: 3 }, '/Staff', { Accept: 'application/json' });
  await staffCad.postForm('/Staff/GateCheckOut', { licensePlate: '37A76001', inspectedId: inspE01.json.id, expectedLotId: 3 }, '/Staff');
  assert.equal(await freeAt(3), n0, 'Capacity restored to exact N on exit');
  assert.equal(sql(`SELECT COUNT(*) FROM Reservations WHERE RequestId='${e01Req.requestId}' AND Status='USED' AND SessionId=${e01SessId}`), '1');

  done('TC-006-3, TC-007-1, TC-007-3, TC-007-4, E01 & E05 · Hoàn tất luồng xuyên suốt N → N-1 → N, tranh chấp đổi ô / bảo trì đồng thời và phục hồi mất phản hồi');
  console.log('ALL PHASE 4 CODE & CONCURRENCY CHECKS PASSED!');
})().catch(err => {
  console.error('PHASE 4 TEST FAILED:', err);
  process.exitCode = 1;
});
