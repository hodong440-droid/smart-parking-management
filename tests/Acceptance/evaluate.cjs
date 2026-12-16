// Offline only. Join independent reference labels and observations by event ID.
const assert=require('node:assert/strict');
const fs=require('node:fs');
function point(p){
  assert.ok(p && Number.isFinite(p.lat) && Math.abs(p.lat)<=90 &&
    Number.isFinite(p.lng) && Math.abs(p.lng)<=180,'Invalid gate coordinates');
}
function distance(a,b){
  const rad=Math.PI/180;
  const h=Math.sin((a.lat-b.lat)*rad/2)**2+
    Math.cos(a.lat*rad)*Math.cos(b.lat*rad)*Math.sin((a.lng-b.lng)*rad/2)**2;
  return 12742000*Math.asin(Math.sqrt(Math.min(1,h)));
}
function index(rows){
  assert.ok(Array.isArray(rows));
  const map=new Map();
  for(const row of rows){
    assert.ok(typeof row.id==='string' && row.id.trim() && !map.has(row.id),'Missing or duplicate event ID');
    assert.ok(['slot','gate'].includes(row.kind));
    if(row.kind==='slot')assert.equal(typeof row.value,'boolean');
    else point(row.value);
    map.set(row.id,row);
  }
  return map;
}
function evaluate(ref,obs){
  assert.ok(['synthetic','test','field'].includes(ref.source));
  assert.equal(obs.source,ref.source);
  assert.ok(typeof ref.batch==='string' && ref.batch.trim() && ref.batch===obs.batch);
  const truth=index(ref.rows),pred=index(obs.rows);
  assert.ok(truth.size);
  const slot={tp:0,tn:0,fp:0,fn:0,missingOccupied:0,missingFree:0};
  const gate={missing:0},errors=[];
  for(const [id,r] of truth){
    const o=pred.get(id);
    if(!o){
      if(r.kind==='gate')gate.missing++;
      else slot[r.value?'missingOccupied':'missingFree']++;
      continue;
    }
    assert.equal(r.kind,o.kind);
    pred.delete(id);
    if(r.kind==='gate')errors.push(distance(r.value,o.value));
    else slot[r.value?(o.value?'tp':'fn'):(o.value?'fp':'tn')]++;
  }
  assert.equal(pred.size,0,'Unmatched observations');
  const ratio=(a,b)=>b?a/b:null;
  const {tp,tn,fp,fn,missingOccupied,missingFree}=slot;
  slot.total=tp+tn+fp+fn+missingOccupied+missingFree;
  slot.accuracy=ratio(tp+tn,slot.total);
  slot.recall=ratio(tp,tp+fn+missingOccupied);
  slot.precision=ratio(tp,tp+fp);
  errors.sort((a,b)=>a-b);
  gate.total=errors.length+gate.missing;
  gate.meanMeters=ratio(errors.reduce((a,b)=>a+b,0),errors.length);
  gate.p95Meters=errors[Math.ceil(errors.length*.95)-1]??null;
  gate.maxMeters=errors.at(-1)??null;
  return {source:ref.source,slot,gate};
}
module.exports={evaluate};
if(require.main===module){
  const load=f=>JSON.parse(fs.readFileSync(f,'utf8').replace(/^\uFEFF/,''));
  console.log(JSON.stringify(evaluate(load(process.argv[2]),load(process.argv[3])),null,2));
}
