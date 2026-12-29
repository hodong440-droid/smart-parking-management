// Keep the media and CSV in this tab. Only plate.js can populate the gate form.
window.PlateFiles=gate=>{
'use strict';
const el=name=>document.getElementById('demo-'+name);
const video=el('video'),status=el('status'),input=document.getElementById('plate-photo');
let task=new AbortController(),url,step,rows=[],kind='';
function busy(on){
    gate.lock(on);
    video.controls=!on;
    el('scan').disabled=el('frame').disabled=on;
    el('save').disabled=on||!rows.length;
    el('stop').hidden=!on || el('controls').hidden;
    el('rows').querySelectorAll('button').forEach(button=>button.disabled=on);
}
function cancel(){
    task.abort();
    task=new AbortController();
    video.pause();
    busy(false);
}
function clearRows(){
    rows=[];
    el('rows').replaceChildren();
    el('table').hidden=true;
    el('save').disabled=true;
    status.textContent='';
}
function reset(keepInput=false){
    cancel();clearRows();
    if(url){
        video.removeAttribute('src');video.load();
        URL.revokeObjectURL(url);url=null;
    }
    el('controls').hidden=true;
    if(!keepInput)input.value='';
}
el('clear').onclick=()=>{reset();gate.start()};
function mediaEvent(name,signal){
    return new Promise((resolve,reject)=>{
        const timeout=setTimeout(failed,15000);
        function done(){
            clearTimeout(timeout);
            video.removeEventListener(name,ready);
            video.removeEventListener('error',failed);
            signal.removeEventListener('abort',failed);
        }
        function ready(){done();resolve()}
        function failed(){done();reject(Error('media'))}
        video.addEventListener(name,ready);
        video.addEventListener('error',failed);
        signal.addEventListener('abort',failed);
    });
}

function record(source,time,result,area,ms){
    kind=source;
    const stamp=time===null?source:time.toFixed(2)+' s';
    const engineTag=result?.engineLabel||area?.engineLabel||'';
    const note=result?.plate?'Đọc được':result?'Sai định dạng':area.status==='ambiguous'?'Nhiều vùng nghi là biển số':'Chưa tìm thấy biển số';
    rows.push([stamp,result?.plate||'',result?.confidence??'',ms,note,engineTag]);
    const tr=el('rows').insertRow(0);
    tr.insertCell().textContent=stamp;
    tr.insertCell().textContent=result?.plate||note;
    const action=tr.insertCell();
    if(time!==null && result?.plate){
        const button=document.createElement('button');
        button.type='button';button.className='btn btn-sm btn-outline-primary';
        button.textContent='Dùng biển';
        button.setAttribute('aria-label','Dùng biển '+result.plate+' tại '+stamp);
        button.disabled=el('scan').disabled;
        button.onclick=()=>scan('select',time,result.plate);
        action.append(button);
    }else action.textContent='—';
    const scoreText=result?.confidence==null?'—':result.confidence+'/100';
    tr.insertCell().textContent=engineTag && scoreText!=='—'?scoreText+' · '+engineTag:scoreText;
    tr.insertCell().textContent=ms+' ms';
    el('table').hidden=time===null;
    el('count').textContent=rows.filter(r=>r[1]).length+'/'+rows.length+' khung đọc được biển số';
    el('save').disabled=el('scan').disabled;
}
el('sample').onclick=()=>{
    reset();gate.start();
    const c=document.createElement('canvas');c.width=1280;c.height=720;
    const ctx=c.getContext('2d');
    ctx.fillStyle='#172b43';ctx.fillRect(0,0,1280,720);
    ctx.fillStyle='#fafafa';ctx.fillRect(400,300,480,120);
    ctx.fillStyle='#101010';ctx.textAlign='center';ctx.font='bold 72px Arial';
    ctx.fillText('37A-123.45',640,388);
    gate.image(c,'Ảnh mẫu giả lập');
};
input.onchange=async()=>{
    const file=input.files[0];if(!file)return;
    reset(true);gate.start();
    const movie=['video/mp4','video/webm'].includes(file.type);
    if(!movie&&!['image/jpeg','image/png','image/webp'].includes(file.type)){
        status.textContent='Định dạng chưa hỗ trợ. Chọn JPG, PNG, WebP, MP4 hoặc WebM.';return;
    }
    if(!file.size||file.size>(movie?200:15)*1024*1024){
        status.textContent='Tệp trống hoặc vượt giới hạn dung lượng.';return;
    }
    if(!movie){
        await gate.image(file,'Ảnh');
        return;
    }
    status.textContent='Đang mở video…';
    const signal=task.signal;
    try{
        url=URL.createObjectURL(file);
        const ready=mediaEvent('loadeddata',signal);
        video.src=url;await ready;
        if(signal.aborted)return;
        if(!video.videoWidth||!Number.isFinite(video.duration)||video.duration<=0)throw Error('media');
        step=Math.max(1,Math.ceil(video.duration/60));
        el('controls').hidden=false;
        el('step').textContent='Mỗi '+step+' giây một khung · Tối đa 60 khung';
        status.textContent='';
    }catch{
        if(signal.aborted)return;
        reset();status.textContent='Không mở được video. Thử MP4 mã hóa H.264 hoặc WebM có thời lượng xác định.';
    }
};
async function scan(mode,time,expected){
    video.pause();
    const signal=task.signal;
    const all=mode==='all';
    if(all)clearRows();
    gate.start();
    busy(true);
    const total=all?Math.min(60,Math.ceil(video.duration/step)):1;
    try{
        for(let i=0;i<total;i++){
            status.textContent='Đang đọc khung '+(i+1)+'/'+total+'…';
            const target=all?i*step:time;
            // Even at t=0 the player may still be painting its first decoded frame.
            const ready=mediaEvent('seeked',signal);
            video.currentTime=target;
            await ready;
            await new Promise(resolve=>requestAnimationFrame(resolve));
            if(signal.aborted)return;
            const start=performance.now();
            const frame=PlateReader.takeFrame(video,video.videoWidth,video.videoHeight);
            const inspected=await PlateReader.inspectFrame(frame,()=>!signal.aborted);
            if(signal.aborted || !inspected)return;
            const {area,result}=inspected;
            if(mode!=='select')record('Video',video.currentTime,result,area,Math.round(performance.now()-start));
            if(!all){
                if(expected && result?.plate!==expected){
                    status.textContent='Khung đọc lại không khớp. Hãy kiểm tra và chọn lại.';return;
                }
                gate.use(frame,area,result);
                status.textContent='Khung đã chọn · '+video.currentTime.toFixed(2)+' s';
            }
        }
        if(all)status.textContent=rows.some(r=>r[1])?'':'Chưa đọc được biển. Thử khung khác.';
    }catch{if(!signal.aborted)status.textContent='Không đọc được khung hình. Thử tua đến vị trí khác hoặc chọn video khác.'}
    finally{if(!signal.aborted)busy(false)}
}
el('scan').onclick=()=>scan('all');
el('frame').onclick=()=>scan('frame',video.currentTime);
el('stop').onclick=()=>{cancel();status.textContent='Đã dừng quét.'};
el('save').onclick=()=>{
    if(!rows.length)return;
    const lines=[['Nguồn','Mốc','Biển số','Điểm OCR /100','Thời gian xử lý (ms)','Trạng thái','Bộ nhận diện'],...rows.map(row=>[kind,...row])];
    const csv=lines.map(line=>line.join(',')).join('\r\n');
    const link=document.createElement('a');
    link.href=URL.createObjectURL(new Blob(['\uFEFF',csv],{type:'text/csv;charset=utf-8'}));
    link.download='SmartParking-OCR.csv';link.click();
    setTimeout(()=>URL.revokeObjectURL(link.href),1000);
};
return {reset,record,scanning:()=>el('scan').disabled};
};
