// Fresh disposable database only, created with --seed-demo --exceptions.
const assert=require('node:assert/strict');
const {sql}=require('../PhaseTwoThree/verify-p2-p3.cjs');
assert.equal(sql("SELECT COUNT(*) FROM ParkingSessions WHERE Status='EXPIRED' AND CheckOutAt IS NULL"),'1');
assert.equal(sql("SELECT COUNT(*) FROM ParkingSessions WHERE AmountPaid=50000 AND Status='COMPLETED'"),'1');
assert.equal(sql('SELECT COUNT(*) FROM PaymentTransactions'),'0');
assert.ok(Number(sql("SELECT COUNT(*) FROM ParkingMapCells c JOIN ParkingLots l ON c.ParkingLotId=l.Id WHERE l.UsesMap=1 AND c.Status='OCCUPIED' AND NOT EXISTS (SELECT 1 FROM ParkingSessions s WHERE s.SlotId=c.Id AND s.Status IN ('PARKING','PAID'))"))>0);
console.log('PASS A4 missing receipt, historic expiry and independent occupied slots');
