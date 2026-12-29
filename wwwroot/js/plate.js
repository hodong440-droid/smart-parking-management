(()=>{
const id=s=>document.getElementById(s);
const video=id('gate-video'),canvas=id('gate-image'),capture=id('capture'),stop=id('camera-stop'),message=id('ocr-message'),field=id('plate-confirm');
let stream,busy=false;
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
    showEntryFields(true);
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
id('cancel-review').onclick=()=>{files.reset();startMedia()};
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
function showEntryFields(show){
    id('entry-contact').hidden=!show;
    id('entry-consent').classList.toggle('d-none',!show);
    id('entry-consent').classList.toggle('d-flex',show);
    phone.disabled=!show;
    id('inspect').disabled=busy;
}
field.addEventListener('input',resetInspection);
field.addEventListener('keydown', e=>{ if(e.key==='Enter')e.preventDefault(); });
field.form.addEventListener('submit',event=>{
    id('snapshot').value='';
    if(busy)return event.preventDefault();
    if(!checkPlate() || (!phone.disabled && !checkPhone()))return event.preventDefault();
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
    showEntryFields(false);
    id('inspect').disabled=true;
    review.scrollIntoView({block:'nearest'});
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
    finally{
        if(current===revision){
            id('inspect').disabled=busy;
            (payment.hidden?review:payment).scrollIntoView({block:'nearest'});
        }
    }
};
document.querySelectorAll('.inspect-row,.use-hold').forEach(b=>b.onclick=()=>{
    const exit=b.classList.contains('inspect-row');
    const changed=field.value.toUpperCase().replace(/[^A-Z0-9]/g,'')!==b.dataset.plate;
    if(changed){
        reason.value='';
        id('keep-image').checked=false;
    }
    if(exit || changed){phone.value='';checkPhone()}
    field.value=b.dataset.plate;field.dispatchEvent(new Event('input'));
    if(exit)id('inspect').click();
    else field.focus();
});
function checkCorrection(){
    const read=id('ocr-plate').value;
    const corrected=!!read && field.value.toUpperCase().replace(/[^A-Z0-9]/g,'')!==read;
    id('correction').hidden=!corrected;
    id('correction').querySelector('input').required=corrected;
}
field.oninput=checkCorrection;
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
let session=0, live=null;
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
    message.textContent='Đã dừng đọc liên tục.';
}
field.addEventListener('input',cancelLive);
stop.onclick=()=>{closeCamera();message.textContent='Đã tắt webcam.'};
window.addEventListener('pagehide',()=>{
    files.reset();
    closeCamera();
    clearReading();
    PlateReader.reset();
    reading(false);
});
async function openCamera(continuous){
    if((busy && !files.scanning()) || (continuous && live))return;
    if((field.value || phone.value) && !confirm('Bắt đầu đọc xe mới và xóa thông tin đang nhập?'))return;
    files.reset();closeCamera();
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
            message.textContent='Đang tìm biển số…';
            scan(current);
        }else message.textContent='';
    }catch{
        if(current!==session)return;
        closeCamera();reading(false);
        message.textContent='Chưa mở được webcam. Kiểm tra quyền camera hoặc chọn ảnh.';
    }finally{if(current===session)reading(false)}
}
id('camera-start').onclick=()=>openCamera(false);
liveButton.onclick=()=>live?cancelLive():openCamera(true);

const {takeFrame}=PlateReader;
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
function missing(status,engineLabel){
    const suffix=engineLabel?' · '+engineLabel:'';
    return (status==='ambiguous'
        ? 'Có nhiều vùng nghi là biển số. Chụp riêng một xe hoặc nhập tay.'
        : 'Chưa tìm thấy vùng biển số rõ nét. Chụp gần hơn hoặc nhập tay.')+suffix;
}
// Serialise all reads, including switching from live mode to one photo.
function inspectFrame(frame,current){
    return PlateReader.inspectFrame(frame,()=>current===session);
}
function applyReading(result){
    field.value=id('ocr-plate').value=result.plate;
    id('ocr-score').value=result.confidence??'';
    checkCorrection();checkPlate();
    message.textContent=result.plate+' · '+result.score;
}
async function scan(current){
    if(current!==session || !live)return;
    try{
        if(!video.videoWidth || !video.videoHeight)throw Error('Camera frame unavailable');
        const start=performance.now();
        const frame=takeFrame(video,video.videoWidth,video.videoHeight);
        const inspected=await inspectFrame(frame,current);
        if(current!==session || !live || !inspected)return;
        const {area,result}=inspected;
        showBox(frame,area.box);
        const value=result?.plate || '';
        if(!value || live.last!==value){
            live.proposal=null;accept.hidden=true;accept.textContent='';
            live.last=value;
            const info=!area.box?missing(area.status,area.engineLabel):value?'Đang kiểm tra lại biển số…':(result?.error||'Chưa đọc rõ biển. Giữ xe trong khung hoặc nhập tay.');
            if(message.textContent!==info)message.textContent=info;
        }else if(!live.proposal){
            // Two consecutive matching frames reduce flicker. Never submit a gate operation.
            live.proposal={frame,box:area.box,result,ms:Math.round(performance.now()-start)};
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
    files.record('Webcam',null,proposal.result,{box:proposal.box},proposal.ms);
};
async function recognize(source,w,h,kind='Webcam'){
    const current=session;
    const start=performance.now();
    message.textContent=PlateReader.remoteEnabled()?'Đang nhận diện biển số…':'Đang đọc ảnh trên thiết bị…';
    try{
        if(!w||!h){message.textContent='Chưa có hình từ camera.';return}
        const frame=source instanceof HTMLCanvasElement?source:takeFrame(source,w,h);
        const inspected=await inspectFrame(frame,current);
        if(current!==session || !inspected)return;
        const {area,result}=inspected;
        showFrame(frame,area.box);
        files.record(kind,null,result,area,Math.round(performance.now()-start));
        if(!area.box){message.textContent=missing(area.status,area.engineLabel);return}
        if(!result || result.error)message.textContent=(result?.error||'Chưa đọc được biển số.')+' Hãy chụp lại hoặc nhập tay.';
        else applyReading(result);
    }catch{
        if(current===session)message.textContent='Không đọc được ảnh. Hãy thử ảnh khác hoặc nhập tay.';
    }finally{
        if(current===session){
            if(message.textContent)message.textContent+=' · '+Math.round(performance.now()-start)+' ms';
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
function startMedia(){
    closeCamera();clearReading();reading(false);
    id('gate-help').hidden=false;
    message.textContent='';
}
const files=PlateFiles({
    start:startMedia,
    lock(value){
        // A different file or webcam may cancel a scan. Don't let late frames replace a manual edit.
        busy=value;
        field.readOnly=id('inspect').disabled=value;
        document.querySelectorAll('.use-hold,.inspect-row').forEach(b=>b.disabled=value);
    },
    use(frame,area,result){
        showFrame(frame,area.box);
        if(result?.plate)applyReading(result);
        else message.textContent=result?.error||missing(area.status,area.engineLabel);
        field.scrollIntoView({block:'nearest'});
    },
    async image(source,kind){
        const current=session;
        reading(true);
        let image;
        try{
            image=source instanceof File?await createImageBitmap(source):source;
            if(current===session)await recognize(image,image.width,image.height,kind);
        }catch{
            if(current===session)message.textContent='Tệp ảnh không hợp lệ.';
        }finally{
            image?.close?.();
            if(current===session){reading(false);id('plate-photo').value=''}
        }
    }
});
})();
