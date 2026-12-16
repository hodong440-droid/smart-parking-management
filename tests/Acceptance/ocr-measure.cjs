// Benchmark the same local worker as the staff gate. No screenshots, no uploads.
const {chromium}=require('playwright');
const {client,base,uid,adminPass}=require('../PhaseTwoThree/verify-p2-p3.cjs');
const assert=require('node:assert/strict');
const {randomUUID}=require('node:crypto');
const fs=require('node:fs'),path=require('node:path');
assert.equal(base,'http://localhost:5177');
function samples(){
 const manifest=process.env.SP_OCR_MANIFEST;
 if(manifest){
   const folder=path.dirname(path.resolve(manifest));
   const dataset=JSON.parse(fs.readFileSync(manifest,'utf8').replace(/^\uFEFF/,''));
   const {source,items}=dataset;
   assert.ok(['test','field','synthetic'].includes(source));
   console.log('Dataset source',source);
   assert.ok(Array.isArray(items)&&items.length>0);
   return items.map(({file,expected,group})=>{
      assert.ok(typeof file==='string' && typeof expected==='string' && /^[\w-]+\.(jpg|jpeg|png|webp)$/i.test(file));
      assert.ok(['single','double','dim','blur','negative'].includes(group));
      assert.ok(group==='negative'?expected==='':/^\d{2}[A-Z]\d{5}$/.test(expected));
      const target=path.join(folder,file);
      assert.ok(fs.lstatSync(target).isFile());
      return {group,expected,target};
   });
 }
 const entries=[];
 for(const group of ['single','double','dim','blur','negative']){
    const count=group==='negative'?10:group==='single'||group==='double'?10:5;
    for(let i=0;i<count;i++){
       const expected=group==='negative'?'':(36+i)+'A'+(12345+i*4127);
       entries.push({group,expected,i});
    }
 }
 return entries;
}
async function draw(p,sample){
 await p.evaluate(async ({group,expected,i})=>{
    const canvas=document.createElement('canvas');
    const two=group==='double';
    canvas.width=960;canvas.height=two?640:240;
    const ctx=canvas.getContext('2d');
    ctx.fillStyle=group==='dim'?'#777':'white';ctx.fillRect(0,0,960,canvas.height);
    ctx.fillStyle=group==='dim'?'#303030':'#161616';
    ctx.font='bold '+(two?195:143)+'px Arial';ctx.textAlign='center';
    if(group==='blur')ctx.filter='blur('+(3+i)+'px)';
    if(two){
      ctx.fillText(expected.slice(0,3),480,250);
      ctx.fillText(expected.slice(3,6)+'.'+expected.slice(6),480,512);
    }else if(group==='negative'){
      ctx.fillText(['','P','EXIT','BAI XE','12345','37A','PARKING','A12','12345678','ABC DEF'][i],480,175);
    }else ctx.fillText(expected.slice(0,3)+'-'+expected.slice(3,6)+'.'+expected.slice(6),480,175);
    const input=document.querySelector('#plate-photo'),data=new DataTransfer();
    data.items.add(new File([await new Promise(ok=>canvas.toBlob(ok))],'sample.png',{type:'image/png'}));
    input.files=data.files;input.dispatchEvent(new Event('change'));
 },sample);
}
(async()=>{
 const items=samples();
 const admin=client(),owner=client(),pass=randomUUID(),staffPass=randomUUID();
 await admin.login('admin',adminPass);
 await admin.postForm('/Admin/ResetOwnerPassword',{userId:uid('owner1'),lotId:1,newPassword:pass},'/Admin/LotDetails/1');
 await owner.login('owner1',pass);
 await owner.postForm('/Owner/ResetStaffPassword',{staffId:uid('staff'),newPassword:staffPass},'/Owner/Staff');
 const b=await chromium.launch({channel:'msedge',headless:true});
 try{
   const p=await b.newPage({serviceWorkers:'block'});
   await p.route('**/*',r=>r.request().url().startsWith(base+'/')?r.continue():r.abort());
   await p.goto(base+'/Account/Login');
   await p.fill('#loginEmail','staff@smartparking.vn');await p.fill('#loginPassword',staffPass);
   await p.click('button[type=submit]');await p.waitForSelector('#plate-photo');
   await p.route('**/*',r=>r.request().method()==='GET'&&r.request().url().startsWith(base+'/lib/')?r.continue():r.abort());
   const stats={};
   console.log(process.env.SP_OCR_MANIFEST?'Labeled files':'Synthetic fixtures');
   for(const sample of items){
     if(sample.target)await p.setInputFiles('#plate-photo',sample.target);
     else await draw(p,sample);
     await p.waitForFunction(()=>!document.querySelector('#plate-photo').files.length,null,{timeout:30000});
     const read=await p.inputValue('#ocr-plate');
     const duration=(await p.innerText('#ocr-message')).match(/(\d+) ms$/);
     if(!duration)throw Error('OCR did not finish');
     const row=stats[sample.group]??={exact:0,wrong:0,miss:0,falsePositive:0,negative:0,times:[]};
     if(!sample.expected)row[read?'falsePositive':'negative']++;
     else row[!read?'miss':read===sample.expected?'exact':'wrong']++;
     if(sample===items[0])console.log('Cold start ms',Number(duration[1]));
     else row.times.push(Number(duration[1]));
   }
   for(const [group,{times,...counts}] of Object.entries(stats)){
     times.sort((a,b)=>a-b);
     const m=times.length/2;
     const median=times.length?(times[Math.floor(m)]+times[Math.ceil(m)-1])/2:null;
     console.log(group,JSON.stringify({...counts,medianMs:median}));
   }
 }finally{await b.close()}
})().catch(()=>{console.error('Cannot finish OCR measurement. Check sample format and local dependencies.');process.exitCode=1});