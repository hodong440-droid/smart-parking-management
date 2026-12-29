(()=> {
'use strict';
const root=document.getElementById('auto-gate');if(!root)return;
const form=document.getElementById('auto-gate-token'),token=form.elements.__RequestVerificationToken.value,lot=root.dataset.lot;
const wait=(el,event,ms=12000)=>new Promise((resolve,reject)=>{let timer;const done=()=>{cleanup();resolve()},fail=()=>{cleanup();reject(Error('Không đọc được video.'))};function cleanup(){clearTimeout(timer);el.removeEventListener(event,done);el.removeEventListener('error',fail)}el.addEventListener(event,done,{once:true});el.addEventListener('error',fail,{once:true});timer=setTimeout(fail,ms)});
async function json(url,body){const r=await fetch(url,{method:'POST',headers:{Accept:'application/json',RequestVerificationToken:token},body});const d=await r.json().catch(()=>null);if(!r.ok||!d)throw Error(d?.message||'Không xử lý được yêu cầu. Kiểm tra kết nối hoặc đối chiếu thủ công.');return d;}
async function refresh(){try{const r=await fetch('/Home/Capacity',{cache:'no-store'});if(!r.ok)return;const data=await r.json(),l=data.find(x=>String(x.id)===lot);if(!l)return;for(const [id,value] of [['total',l.total],['inside',l.inside],['held',l.held],['free',l.bookableFree]])if(Number.isFinite(value))document.getElementById('auto-'+id).textContent=value;}catch{}}
for(const panel of root.querySelectorAll('.auto-gate-panel')){
 const q=s=>panel.querySelector(s),video=q('.auto-video'),file=q('.auto-file'),time=q('.auto-time'),cam=q('.auto-camera'),button=q('.auto-scan'),result=q('.auto-result'),barrier=q('.auto-barrier'),payment=q('.auto-payment'),collect=q('.auto-collect'),recheck=q('.auto-recheck');
 let url=null,busy=false,outcome=null,ticket=null;
 const say=(msg,error=false)=>{result.textContent=msg;result.classList.toggle('alert-danger',error);result.classList.toggle('alert-light',!error)};
 function closed(){barrier.textContent='Barie đóng';barrier.className='badge bg-danger auto-barrier'}
 function reset(){outcome=null;payment.hidden=true;ticket=null;closed()}
 function locks(b){busy=b;file.disabled=b;cam.disabled=b;time.disabled=b||!url;button.disabled=b||!url||!cam.value;collect.disabled=recheck.disabled=b}
 file.addEventListener('change',async()=>{reset();if(url)URL.revokeObjectURL(url);url=null;video.removeAttribute('src');video.load();
   const f=file.files[0];if(!f){locks(false);return}
   if(!['video/mp4','video/webm'].includes(f.type)||f.size>200*1024*1024){say('Chọn MP4/WebM tối đa 200 MB.',true);locks(false);return}
   locks(true);try{url=URL.createObjectURL(f);const ready=wait(video,'loadedmetadata');video.src=url;await ready;
      if(!Number.isFinite(video.duration)||video.duration<1.4||video.duration>120)throw Error('Video cần dài 1,4–120 giây.');
      time.max=(Math.floor((video.duration-.12)*10)/10).toString();time.value=time.max;say('Sẵn sàng. Chọn mốc xe đã tới cổng và bấm nhận diện.');
   }catch(e){say(e.message,true);if(url)URL.revokeObjectURL(url);url=null;video.removeAttribute('src');}
   finally{locks(false)}
 });
 cam.addEventListener('change',reset);time.addEventListener('change',reset);
 async function capture(t){const ready=wait(video,'seeked');video.currentTime=t;await ready;const c=document.createElement('canvas');const scale=Math.min(1,1280/video.videoWidth);c.width=Math.round(video.videoWidth*scale);c.height=Math.round(video.videoHeight*scale);c.getContext('2d').drawImage(video,0,0,c.width,c.height);return await new Promise((ok,err)=>c.toBlob(b=>b?ok(b):err(Error('Không đọc được ảnh.')),'image/jpeg',.92));}
 async function scan(){if(busy||!url||!cam.value)return;reset();locks(true);video.pause();try{
   const t=Number(time.value);if(!Number.isFinite(t)||t<.6||t>Number(time.max))throw Error('Mốc đọc không hợp lệ.');
   say('AI đang kiểm tra hai khung hình…');
   const frames=[await capture(t-.5),await capture(t)];const data=new FormData();data.set('expectedLotId',lot);data.set('deviceId',cam.value);data.set('requestId',crypto.randomUUID());if(q('.auto-phone')?.value.trim())data.set('phone',q('.auto-phone').value.trim());
   for(let i=0;i<2;i++)data.append('frames',frames[i],'gate-'+i+'.jpg');
   outcome=await json('/Staff/AutoGateScan',data);
   say(outcome.plate+' · '+outcome.message);
   if(outcome.barrierOpen){barrier.textContent='Barie mở (mô phỏng)';barrier.className='badge bg-success auto-barrier';setTimeout(closed,3000)}
   if(outcome.decision==='PAYMENT_REQUIRED'){q('.auto-due').textContent='Cần thanh toán '+outcome.due.toLocaleString('vi-VN')+'đ';payment.hidden=false;ticket={id:outcome.sessionId,due:outcome.due};}
   await refresh();
 }catch(e){say(e.message,true);closed()}finally{locks(false)}}
 button.addEventListener('click',scan);recheck.addEventListener('click',scan);
 collect.addEventListener('click',async()=>{if(busy||!ticket)return;const current={...ticket};if(!confirm('Đã nhận đủ tiền '+current.due.toLocaleString('vi-VN')+'đ? Đây là giao dịch mô phỏng.'))return;locks(true);
   try{await json('/Staff/AutoGateCollect',new URLSearchParams({sessionId:current.id,expected:current.due,method:q('.auto-method').value,expectedLotId:lot}));say('Đã thu đủ. Đang đối chiếu lại cổng ra…');locks(false);await scan()}
   catch(e){say(e.message,true);locks(false)}
 });
 window.addEventListener('pagehide',()=>{if(url)URL.revokeObjectURL(url)});
}
setInterval(refresh,5000);
})();
