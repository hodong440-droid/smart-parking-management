(()=>{
const id=s=>document.getElementById(s);
const video=id('gate-video'),canvas=id('gate-image'),capture=id('capture'),stop=id('camera-stop'),message=id('ocr-message'),field=id('plate-confirm');
let stream,worker,busy=false;
const region=id('plate-region');
function clearReading(){
    resetInspection();
    id('snapshot').value='';
    id('keep-image').checked=false;
    id('ocr-plate').value=field.value=phone.value='';
    id('ocr-score').value='';
    id('correction').querySelector('input').value='';
    canvas.hidden=region.hidden=true;
    canvas.getContext('2d').clearRect(0,0,canvas.width,canvas.height);
    checkCorrection();
}
function reading(value){
    busy=value;
    id('plate-photo').disabled=id('camera-start').disabled=id('camera-live').disabled=field.readOnly=value;
    id('inspect').disabled=value;
    document.querySelectorAll('.use-hold,.inspect-row').forEach(b=>b.disabled=value);
}
const checkPlate=ParkingInputs.bind(field,ParkingInputs.plate);
const phone=id('walk-phone'), payment=id('gate-payment'), review=id('exit-review');
const checkPhone=ParkingInputs.bind(phone,value=>value.trim()?ParkingInputs.phone(value):'');
let revision=0;
const entry=id('entry-picture'),currentPhoto=id('exit-current'),verified=id('exit-verified');
const reason=field.form.elements.reason;
function updateVerification(){
    const blocked=!id('plate-mismatch').hidden && (!verified.checked || !reason.value.trim());
    id('allow-exit').disabled=id('collect-amount').disabled=blocked;
}
verified.onchange=reason.oninput=updateVerification;
function resetInspection(){
    revision++;
    review.hidden=payment.hidden=id('allow-exit').hidden=entry.hidden=true;
    id('exit-comparison').hidden=id('plate-mismatch').hidden=currentPhoto.hidden=true;
    currentPhoto.width=0;
    verified.checked=false;
    id('allow-entry').hidden=id('keep-image').disabled=false;
    payment.elements.sessionId.value=payment.elements.expected.value='';
    payment.elements.reason.value=payment.elements.ocrPlate.value=payment.elements.verified.value='';
    id('inspected-id').value='';
    entry.removeAttribute('src');
    id('entry-label').textContent=id('current-label').textContent=id('exit-info').textContent='';
    updateVerification();
}
id('cancel-review').onclick=clearReading;
entry.onerror=()=>{entry.hidden=true;id('no-entry-photo').hidden=false};
function compareVehicle(data){
    const read=id('ocr-plate').value;
    id('entry-label').textContent='Vào · '+data.plate;
    id('current-label').textContent=read?'Ra · OCR '+read:'Ra · Nhập tay';
    id('no-entry-photo').hidden=!!data.photo;
    if(data.photo){
        entry.src='data:image/jpeg;base64,'+data.photo;
        entry.hidden=false;
    }
    id('no-current-photo').hidden=!canvas.hidden;
    if(!canvas.hidden){
        currentPhoto.width=canvas.width;
        currentPhoto.height=canvas.height;
        currentPhoto.getContext('2d').drawImage(canvas,0,0);
        currentPhoto.hidden=false;
    }
    id('exit-comparison').hidden=false;
    id('plate-mismatch').hidden=!read || read===data.plate;
    updateVerification();
}
field.addEventListener('input',resetInspection);
field.addEventListener('keydown', e=>{ if(e.key==='Enter')e.preventDefault(); });
field.form.addEventListener('submit',event=>{
    id('snapshot').value='';
    if(busy)return event.preventDefault();
    if(!checkPlate() || !checkPhone())return event.preventDefault();
    if(event.submitter===id('allow-exit')){
        if(!id('inspected-id').value || event.submitter.disabled || !confirm('Đã đối chiếu xe thực tế với thông tin lúc vào?'))event.preventDefault();
        return;
    }
    if(!review.hidden)return event.preventDefault();
    if(id('keep-image').checked){
        if(canvas.hidden || !canvas.width){
            message.textContent='Hãy chụp ảnh hoặc bỏ chọn lưu ảnh.';
            return event.preventDefault();
        }
        const small=document.createElement('canvas');
        small.width=560;small.height=Math.round(canvas.height*560/canvas.width);
        small.getContext('2d').drawImage(canvas,0,0,small.width,small.height);
        id('snapshot').value=small.toDataURL('image/jpeg',0.76).split(',')[1];
    }
});
payment.onsubmit=()=>{
    if(payment.hidden || id('collect-amount').disabled)return false;
    payment.elements.ocrPlate.value=id('ocr-plate').value;
    payment.elements.reason.value=reason.value;
    payment.elements.verified.value=verified.checked;
    return confirm('Đã nhận đủ tiền và kiểm tra đúng xe?');
};
id('inspect').onclick=async()=>{
    resetInspection();
    if(!checkPlate()){field.focus();return}
    const current=revision;
    review.hidden=false;
    id('allow-entry').hidden=id('keep-image').disabled=true;
    id('keep-image').checked=false;
    id('snapshot').value='';
    const info=id('exit-info');
    info.textContent='Đang kiểm tra…';
    try{
        const params={licensePlate:field.value,__RequestVerificationToken:field.form.elements.__RequestVerificationToken.value};
        if(field.form.elements.expectedLotId?.value)params.expectedLotId=field.form.elements.expectedLotId.value;
        const res=await fetch('/Staff/Inspect',{method:'POST',headers:{Accept:'application/json'},
            body:new URLSearchParams(params)});
        const data=await res.json();
        if(current!==revision)return;
        if(!res.ok){info.textContent=data.message||'Không thể kiểm tra lượt gửi tại bãi này.';return}
        const fee=data.due.toLocaleString('vi-VN')+' đ';
        info.textContent=data.plate+' · Vào '+new Date(data.checkInAt).toLocaleString('vi-VN')+' · Cần thu '+fee;
        compareVehicle(data);
        if(data.due>0){
            payment.elements.sessionId.value=data.id;
            payment.elements.expected.value=data.due;
            id('collect-amount').textContent='Xác nhận đã thu '+fee;
            payment.hidden=false;
        }else{
            id('inspected-id').value=data.id;
            id('allow-exit').hidden=false;
        }
    }catch{if(current===revision)info.textContent='Chưa kiểm tra được xe. Kiểm tra kết nối và phiên đăng nhập rồi thử lại.'}
};
document.querySelectorAll('.inspect-row').forEach(b=>b.onclick=()=>{
    if(field.value.toUpperCase().replace(/[^A-Z0-9]/g,'')!==b.dataset.plate)reason.value='';
    phone.value='';checkPhone();
    field.value=b.dataset.plate;field.dispatchEvent(new Event('input'));
    id('inspect').click();id('gate').scrollIntoView();
});
function checkCorrection(){
    const read=id('ocr-plate').value;
    const corrected=!!read && field.value.toUpperCase().replace(/[^A-Z0-9]/g,'')!==read;
    id('correction').hidden=!corrected;
    id('correction').querySelector('input').required=corrected;
}
field.oninput=checkCorrection;
document.querySelectorAll('.use-hold').forEach(b=>b.onclick=()=>{field.value=b.dataset.plate;field.dispatchEvent(new Event('input'));field.focus()});
// Marking an arrival should preserve the current photo and staff corrections.
for(const form of document.querySelectorAll('.hold-arrival')){
    form.addEventListener('submit',async event=>{
        if(event.submitter?.name==='release')return;
        event.preventDefault();
        const button=event.submitter, status=id('arrival-status');
        if(!button || button.disabled)return;
        button.disabled=true;
        try{
            const response=await fetch(form.action,{method:'POST',body:new FormData(form),headers:{Accept:'application/json'}});
            const result=await response.json();
            if(!response.ok)throw Error(result.message||'Chưa ghi nhận được xe đến.');
            const row=form.parentElement;
            row.querySelector('.hold-status').textContent='Đã đến · Chờ đối chiếu';
            field.focus();
            button.name='release';button.value='true';
            button.className='btn btn-outline-danger btn-sm';
            button.textContent='Xe chưa vào · trả suất';
            button.onclick=()=>confirm('Đã kiểm tra xe chưa vào và muốn trả suất?');
            status.textContent=result.message;
        }catch(e){status.textContent=e instanceof SyntaxError?'Kiểm tra lại phiên đăng nhập.':e.message}
        finally{button.disabled=false}
    });
}
const liveButton=id('camera-live'), accept=id('accept-reading');
let session=0, live=null, pending=Promise.resolve();
function closeCamera(){
    session++;
    clearTimeout(live?.timer);
    live=null;
    accept.hidden=region.hidden=true;
    accept.textContent='';
    stream?.getTracks().forEach(track=>track.stop());
    stream=null;
    video.srcObject=null;video.hidden=true;capture.disabled=stop.disabled=true;
    id('gate-help').hidden=!canvas.hidden;
    liveButton.setAttribute('aria-pressed','false');
}
function cancelLive(){
    if(!live)return;
    closeCamera();
    message.textContent='Đã dừng đọc liên tục. Kiểm tra biển số trước khi ghi lượt.';
}
field.addEventListener('input',cancelLive);
stop.onclick=()=>{closeCamera();message.textContent='Đã tắt webcam.'};
window.addEventListener('pagehide',()=>{
    closeCamera();
    clearReading();
    worker?.terminate();worker=null;
    pending=Promise.resolve();
    reading(false);
});
async function openCamera(continuous){
    if(busy || (continuous && live))return;
    if((field.value || phone.value) && !confirm('Bắt đầu đọc xe mới và xóa thông tin đang nhập?'))return;
    closeCamera();
    const current=session;
    reading(true);clearReading();
    try{
        const opened=await navigator.mediaDevices.getUserMedia({audio:false,video:{width:{ideal:1280}}});
        if(current!==session){opened.getTracks().forEach(t=>t.stop());return}
        stream=opened;
        stream.getTracks().forEach(track=>track.addEventListener('ended',()=>{
            if(current!==session)return;
            closeCamera();reading(false);
            message.textContent='Camera vừa ngắt kết nối. Vui lòng kiểm tra thiết bị hoặc nhập biển số thủ công.';
        }));
        video.srcObject=stream;await video.play();
        if(current!==session)return;
        video.hidden=false;canvas.hidden=id('gate-help').hidden=true;
        capture.disabled=stop.disabled=false;
        if(continuous){
            live={last:'',proposal:null};
            liveButton.setAttribute('aria-pressed','true');
            message.textContent='Đang tìm biển số. Chọn kết quả khi đã đối chiếu với xe.';
            scan(current);
        }else message.textContent='Giữ một biển ô tô rõ nét trong khung rồi nhấn Chụp và đọc.';
    }catch{
        if(current!==session)return;
        closeCamera();reading(false);
        message.textContent='Chưa mở được webcam. Kiểm tra quyền camera hoặc chọn ảnh.';
    }finally{if(current===session)reading(false)}
}
id('camera-start').onclick=()=>openCamera(false);
liveButton.onclick=()=>live?cancelLive():openCamera(true);

function takeFrame(source,w,h){
    const frame=document.createElement('canvas');
    const scale=Math.min(960/w,1200/h);
    frame.width=Math.max(1,Math.round(w*scale));
    frame.height=Math.max(1,Math.round(h*scale));
    frame.getContext('2d').drawImage(source,0,0,frame.width,frame.height);
    return frame;
}
function showBox(frame,box){
    region.hidden=!box;
    if(!box)return;
    Object.assign(region.style,{
        left:100*box.x/frame.width+'%',top:100*box.y/frame.height+'%',
        width:100*box.width/frame.width+'%',height:100*box.height/frame.height+'%'
    });
}
function showFrame(frame,box){
    canvas.width=frame.width;canvas.height=frame.height;
    canvas.getContext('2d').drawImage(frame,0,0);
    canvas.hidden=false;id('gate-help').hidden=true;
    showBox(frame,box);
}
function missing(status){
    return status==='ambiguous'
        ? 'Có nhiều vùng nghi là biển số. Chụp riêng một xe hoặc nhập tay.'
        : 'Chưa tìm thấy vùng biển số rõ nét. Chụp gần hơn hoặc nhập tay.';
}
// Serialise all reads, including switching from live mode to one photo.
function readPlate(frame,area,current){
    const job=pending.then(async()=>{
        if(current!==session)return;
        if(!worker){
            const base=location.origin+'/lib/plate-ocr/';
            const created=await Tesseract.createWorker('eng',1,{workerPath:base+'worker.min.js',langPath:base,corePath:base+'tesseract-core-lstm.wasm.js',gzip:true});
            if(current!==session){created.terminate();return}
            worker=created;
        }
        await worker.setParameters({tessedit_char_whitelist:'0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ.-',tessedit_pageseg_mode:area.rows===2?'6':'7'});
        if(current!==session)return;
        const {data}=await worker.recognize(PlateRegion.crop(frame,area.box));
        const text=data.text.trim().replace(/\s+/g,' ').toUpperCase();
        const error=ParkingInputs.plate(text);
        const score=Number.isFinite(data.confidence)?'Điểm OCR '+Math.round(data.confidence)+'/100':'Chưa có điểm OCR';
        return {error,plate:error?'':text.replace(/[ .-]/g,''),score,
            confidence:Number.isFinite(data.confidence)?Math.round(data.confidence):null};
    });
    pending=job.catch(()=>{
        if(current===session){worker?.terminate();worker=null}
    });
    return job;
}
function applyReading(result){
    field.value=id('ocr-plate').value=result.plate;
    id('ocr-score').value=result.confidence??'';
    checkCorrection();checkPlate();
    message.textContent='OCR đọc được '+result.plate+' · '+result.score+'. Kiểm tra trước khi ghi lượt.';
}
async function scan(current){
    if(current!==session || !live)return;
    try{
        if(!video.videoWidth || !video.videoHeight)throw Error('Camera frame unavailable');
        const frame=takeFrame(video,video.videoWidth,video.videoHeight);
        const area=PlateRegion.detect(frame);
        showBox(frame,area.box);
        const result=area.box?await readPlate(frame,area,current):null;
        if(current!==session || !live)return;
        const value=result?.plate || '';
        if(!value || live.last!==value){
            live.proposal=null;accept.hidden=true;accept.textContent='';
            live.last=value;
            const info=!area.box?missing(area.status):value?'Đang kiểm tra lại biển số…':'Chưa đọc rõ biển. Giữ xe trong khung hoặc nhập tay.';
            if(message.textContent!==info)message.textContent=info;
        }else if(!live.proposal){
            // Two consecutive matching frames reduce flicker. Never submit a gate operation.
            live.proposal={frame,box:area.box,result};
            accept.textContent='Dùng biển '+value;
            accept.hidden=false;
            message.textContent=result.score+' · Kiểm tra biển với xe trước khi chọn.';
        }
        live.timer=setTimeout(()=>scan(current),400);
    }catch{
        if(current!==session)return;
        closeCamera();
        message.textContent='Không đọc được video. Hãy thử chụp lại hoặc nhập tay.';
    }
}
accept.onclick=()=>{
    const proposal=live?.proposal;
    if(!proposal)return;
    closeCamera();
    showFrame(proposal.frame,proposal.box);
    applyReading(proposal.result);
};
async function recognize(source,w,h){
    const current=session;
    const start=performance.now();
    message.textContent='Đang đọc ảnh trên thiết bị…';
    try{
        if(!w||!h){message.textContent='Chưa có hình từ camera.';return}
        const frame=source instanceof HTMLCanvasElement?source:takeFrame(source,w,h);
        const area=PlateRegion.detect(frame);
        showFrame(frame,area.box);
        if(!area.box){message.textContent=missing(area.status);return}
        const result=await readPlate(frame,area,current);
        if(current!==session)return;
        if(result.error)message.textContent=result.error+' Hãy chụp lại hoặc nhập tay.';
        else applyReading(result);
    }catch{
        if(current===session)message.textContent='Không đọc được ảnh. Hãy thử ảnh khác hoặc nhập tay.';
    }finally{
        if(current===session){
            message.textContent+=' · '+Math.round(performance.now()-start)+' ms';
            reading(false);
        }
    }
}
capture.onclick=()=>{
    if(busy || !video.videoWidth || !video.videoHeight)return;
    const frame=takeFrame(video,video.videoWidth,video.videoHeight);
    closeCamera();clearReading();reading(true);
    recognize(frame,frame.width,frame.height);
};
id('plate-photo').onchange=async e=>{
    const file=e.target.files[0];if(!file||busy)return;
    closeCamera();clearReading();reading(true);
    const current=session;
    let image;
    try{
        image=await createImageBitmap(file);
        if(current===session)await recognize(image,image.width,image.height);
    }catch{
        if(current===session){
            id('gate-help').hidden=false;
            message.textContent='Tệp ảnh không hợp lệ.';
        }
    }finally{
        image?.close();
        if(current===session){reading(false);e.target.value=''}
    }
};
})();
