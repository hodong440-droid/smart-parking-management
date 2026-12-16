const assert=require('node:assert/strict');
const {evaluate}=require('./evaluate.cjs');
const batch=rows=>({source:'synthetic',batch:'fixture',rows});
const slots=values=>values.map((value,i)=>({kind:'slot',id:'s'+i,value}));
const gate=(id,lat,lng)=>({kind:'gate',id,value:{lat,lng}});
const ref=batch([...slots([true,false,true,false,true,false]),gate('in',0,0),gate('out',0,1),gate('extra',1,1)]);
const obs=batch([...slots([true,false,false,true]),gate('out',0,1),gate('in',0,0.001)]);
const result=evaluate(ref,obs);
assert.deepEqual(result.slot,{tp:1,tn:1,fp:1,fn:1,missingOccupied:1,missingFree:1,total:6,accuracy:1/3,precision:.5,recall:1/3});
assert.equal(result.gate.total,3);
assert.equal(result.gate.missing,1);
assert.ok(Math.abs(result.gate.p95Meters-111.195)<.001);
assert.ok(Math.abs(result.gate.meanMeters-55.5975)<.001);
assert.equal(evaluate(ref,batch([])).gate.meanMeters,null);
assert.equal(evaluate(ref,batch([])).slot.precision,null);
for(const invalid of [{...obs,source:'field'},{...obs,batch:'different'},batch([...obs.rows,...obs.rows]),
  batch([gate('in',91,0)]),batch([gate('in',0,181)]),batch([gate('other',0,0)]),
  batch([gate('s0',0,0)]),batch(slots(['false']))])assert.throws(()=>evaluate(ref,invalid));
console.log('PASS evaluator with intentional errors, omissions and invalid inputs',result);
