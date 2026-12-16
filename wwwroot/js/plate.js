(()=>{
const id=s=>document.getElementById(s);
const video=id('gate-video'),canvas=id('gate-image'),capture=id('capture'),stop=id('camera-stop'),message=id('ocr-message'),field=id('plate-confirm');
let stream,worker,busy=false;
function clearReading(){
    resetInspection();
    id('keep-image').checked=false;
    id('ocr-plate').value=field.value=phone.value='';
    id('correction').querySelector('input').value='';
    canvas.hidden=true;
    canvas.getContext('2d').clearRect(0,0,canvas.width,canvas.height);
    checkCorrection();
}
function reading(value){
    busy=value;
    id('plate-photo').disabled=id('camera-start').disabled=field.readOnly=value;
    id('inspect').disabled=value;
    document.querySelectorAll('.use-hold,.inspect-row').forEach(b=>b.disabled=value);
}
const checkPlate=ParkingInputs.bind(field,ParkingInputs.plate);
const phone=id('walk-phone'), payment=id('gate-payment'), review=id('exit-review');
const checkPhone=ParkingInputs.bind(phone,value=>value.trim()?ParkingInputs.phone(value):'');
let revision=0;
function resetInspection(){
    revision++;
    review.hidden=payment.hidden=id('allow-exit').hidden=id('entry-picture').hidden=true;
    id('inspected-id').value='';
    id('entry-picture').removeAttribute('src');
}
field.addEventListener('input',resetInspection);
field.addEventListener('keydown', e=>{ if(e.key==='Enter')e.preventDefault(); });
field.form.addEventListener('submit',event=>{
    id('snapshot').value='';
    if(busy)return event.preventDefault();
    if(!checkPlate() || !checkPhone())return event.preventDefault();
    if(event.submitter===id('allow-exit')){
        if(!id('inspected-id').value || !confirm('Đã đối chiếu xe thực tế với thông tin lúc vào?'))event.preventDefault();
        return;
    }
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
payment.onsubmit=()=>confirm('Đã nhận đủ tiền và kiểm tra đúng xe?');
id('inspect').onclick=async()=>{
    resetInspection();
    if(!checkPlate()){field.focus();return}
    const current=revision;
    review.hidden=false;
    const info=id('exit-info');
    info.textContent='Đang kiểm tra…';
    try{
        const params={licensePlate:field.value,__RequestVerificationToken:field.form.elements.__RequestVerificationToken.value};
        if(field.form.elements.expectedLotId?.value)params.expectedLotId=field.form.elements.expectedLotId.value;
        const res=await fetch('/Staff/Inspect',{method:'POST',headers:{Accept:'application/json'},
            body:new URLSearchParams(params)});
        const data=await res.json();
        if(current!==revision)return;
        if(!res.ok)throw Error(data.message);
        const fee=data.due.toLocaleString('vi-VN')+' đ';
        info.textContent=data.plate+' · Vào '+new Date(data.checkInAt).toLocaleString('vi-VN')+' · Cần thu '+fee+
            (data.photo?' · Ảnh lúc vào':' · Không có ảnh vào. Cần kiểm tra xe trực tiếp.');
        if(data.photo){
            id('entry-picture').src='data:image/jpeg;base64,'+data.photo;
            id('entry-picture').hidden=false;
        }
        if(data.due>0){
            payment.elements.sessionId.value=data.id;
            payment.elements.expected.value=data.due;
            id('collect-amount').textContent='Xác nhận đã thu '+fee;
            payment.hidden=false;
        }else{
            id('inspected-id').value=data.id;
            id('allow-exit').hidden=false;
        }
    }catch(e){if(current===revision)info.textContent=e.message||'Chưa kiểm tra được xe.'}
};
document.querySelectorAll('.inspect-row').forEach(b=>b.onclick=()=>{
    if(field.value.toUpperCase().replace(/[^A-Z0-9]/g,'')!==b.dataset.plate){
        canvas.hidden=true;id('ocr-plate').value='';id('keep-image').checked=false;
    }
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
function closeCamera(){
    stream?.getTracks().forEach(track=>track.stop());
    video.srcObject=null;video.hidden=true;capture.disabled=stop.disabled=true;
    id('gate-help').hidden=!canvas.hidden;
}
stop.onclick=closeCamera;
window.addEventListener('pagehide',()=>{closeCamera();worker?.terminate()});
id('camera-start').onclick=async()=>{
    if(busy)return;
    reading(true);
    clearReading();
    try{
        closeCamera();
        stream=await navigator.mediaDevices.getUserMedia({audio:false,video:{width:{ideal:1280}}});
        stream.getTracks().forEach(track=>track.addEventListener('ended',()=>{
            closeCamera();
            message.textContent='Camera vừa ngắt kết nối. Vui lòng kiểm tra thiết bị hoặc nhập biển số thủ công.';
        }));
        video.srcObject=stream;await video.play();video.hidden=false;canvas.hidden=id('gate-help').hidden=true;
        capture.disabled=stop.disabled=false;message.textContent='Đặt biển số ở giữa, chiếm phần lớn chiều rộng ảnh.';
    }catch{closeCamera();message.textContent='Chưa mở được webcam. Kiểm tra quyền camera hoặc chọn ảnh.'}
    finally{reading(false)}
};
async function recognize(source,w,h){
    clearReading();
    if(!w||!h){message.textContent='Chưa có hình từ camera.';return}
    reading(true);capture.disabled=true;
    const start=performance.now();
    message.textContent='Đang đọc ảnh trên thiết bị…';
    try{
        canvas.width=960;canvas.height=Math.min(1200,Math.round(960*h/w));
        const ctx=canvas.getContext('2d');
        ctx.filter='grayscale(100%) contrast(160%)';
        ctx.drawImage(source,0,0,canvas.width,canvas.height);
        canvas.hidden=false;id('gate-help').hidden=true;video.hidden=true;
        if(!worker){
            const base=location.origin+'/lib/plate-ocr/';
            worker=await Tesseract.createWorker('eng',1,{workerPath:base+'worker.min.js',langPath:base,corePath:base+'tesseract-core-lstm.wasm.js',gzip:true});
        }
        await worker.setParameters({tessedit_char_whitelist:'0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ.-',tessedit_pageseg_mode:canvas.height>460?'6':'7'});
        const result=await worker.recognize(canvas);
        const text=result.data.text.trim().replace(/\s+/g,' ').toUpperCase();
        const error=ParkingInputs.plate(text);
        if(!error)field.value=id('ocr-plate').value=text.replace(/[ .-]/g,'');
        checkCorrection();
        if(!error)checkPlate();
        message.textContent=error ? error+' Hãy chụp lại hoặc nhập tay.' :
            'OCR đọc được '+field.value+'. Kiểm tra trước khi ghi lượt.';
        message.textContent+=' · '+Math.round(performance.now()-start)+' ms';
    }catch{message.textContent='Không đọc được ảnh. Hãy thử ảnh khác hoặc nhập tay.'}
    finally{closeCamera();reading(false)}
}
capture.onclick=()=>recognize(video,video.videoWidth,video.videoHeight);
id('plate-photo').onchange=async e=>{
    const file=e.target.files[0];if(!file)return;
    if(busy)return;
    closeCamera();clearReading();reading(true);
    let image;
    try{
        image=await createImageBitmap(file);
        await recognize(image,image.width,image.height);
    }catch{
        id('gate-help').hidden=false;
        message.textContent='Tệp ảnh không hợp lệ.';
    }finally{
        image?.close();reading(false);e.target.value='';
    }
};
})();
