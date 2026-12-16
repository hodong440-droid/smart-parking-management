// Use only seed coordinates and public demonstration points. No geolocation from the device.
const assert = require('node:assert/strict');
const { base, client, sql } = require('../PhaseTwoThree/verify-p2-p3.cjs');
assert.equal(base, 'http://localhost:5177');
const c = client();
(async () => {
  const invalid = await c.postJson('/Booking/Estimate', { lotId: 1 });
  assert.equal(invalid.status, 400);
  const demo = await c.postJson('/Booking/Estimate', { lotId: 1, demo: true });
  assert.equal(demo.json.minutes, 17);
  console.log('PASS missing coordinates rejected, seed drive 12 min -> 17 min');
  if (process.env.SP_SAMPLE_ROUTING !== 'yes') return;
  assert.equal(
    sql(
      'SELECT COUNT(*) FROM ParkingLots WHERE Id=1 AND DemoLocation=1 AND ABS(GateLatitude-18.6746)<0.000001 AND ABS(GateLongitude-105.6923)<0.000001',
    ),
    '1',
  );
  const started = performance.now();
  for (const [label, lat, lng] of [
    ['near', 18.6681, 105.6805],
    ['distant', 18.765, 105.6923],
  ]) {
    const sent = performance.now();
    const r = await c.postJson('/Booking/Estimate', { lotId: 1, lat, lng });
    if (r.status === 200) {
      const { meters, seconds, minutes, demo } = r.json;
      assert.equal(demo, false);
      if (label === 'distant') assert.equal(minutes, 0);
      const expected = meters <= 5000 && seconds <= 900 ? Math.max(10, Math.ceil(seconds / 60) + 5) : 0;
      assert.equal(minutes, expected);
      console.log(
        label,
        meters,
        'm',
        seconds,
        's',
        minutes,
        'hold min',
        Math.round(performance.now() - sent),
        'ms request',
        Math.round(performance.now() - started),
        'ms elapsed',
      );
    } else {
      assert.equal(r.status, 400);
      assert.ok(!r.json.minutes);
      console.log(label, 'No route available. No hold offered.', r.json.message.slice(0, 100));
    }
    if (label === 'near') await new Promise((resolve) => setTimeout(resolve, 1300));
  }
})().catch((e) => {
  console.error(e.message.slice(0, 120));
  process.exitCode = 1;
});
