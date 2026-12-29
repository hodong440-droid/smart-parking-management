// One serial OCR queue per page. Ignore results from replaced media.
// Supports remote Python ANPR via same-origin C# proxy (/Staff/RecognizePlate) when feature flag is enabled,
// with automatic, clearly-labeled fallback to local Tesseract.js when remote service is disabled or unavailable.
window.PlateReader=(()=>{
let worker,generation=0,pending=Promise.resolve(),activeAbort=null;

function remoteEnabled(){
    return document.getElementById('gate')?.dataset.anprEnabled==='true';
}

function formatEngineLabel(engine){
    if(!engine)return 'PaddleOCR';
    const lower=String(engine).toLowerCase();
    if(lower.includes('yolo') && lower.includes('paddle'))return 'YOLO+PaddleOCR';
    if(lower.includes('paddle'))return 'PaddleOCR';
    return String(engine);
}

function takeFrame(source,w,h){
    const frame=document.createElement('canvas');
    const scale=Math.min(960/w,1200/h);
    frame.width=Math.max(1,Math.round(w*scale));
    frame.height=Math.max(1,Math.round(h*scale));
    frame.getContext('2d').drawImage(source,0,0,frame.width,frame.height);
    return frame;
}

async function runLocalTesseract(frame,area,active,isFallback){
    const engineLabel=isFallback?'Tesseract.js (dự phòng)':'Tesseract.js';
    const engine=isFallback?'tesseract-fallback':'tesseract';
    if(!area.box){
        return {area:{...area,engineLabel,fallback:isFallback},result:null};
    }
    if(!worker){
        const base=location.origin+'/lib/plate-ocr/';
        const created=await Tesseract.createWorker('eng',1,{workerPath:base+'worker.min.js',langPath:base,corePath:base+'tesseract-core-lstm.wasm.js',gzip:true});
        if(!active()){created.terminate();return null}
        worker=created;
    }
    await worker.setParameters({tessedit_char_whitelist:'0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ.-',tessedit_pageseg_mode:area.rows===2?'6':'7'});
    if(!active())return null;
    const {data}=await worker.recognize(PlateRegion.crop(frame,area.box));
    const raw=data.text.trim().toUpperCase();
    const rows=raw.split(/\r?\n/).map(t=>t.replace(/[^A-Z0-9]/g,'')).filter(Boolean);
    const words=raw.split(/\s+/).map(t=>t.replace(/[^A-Z0-9]/g,'')).filter(Boolean);
    const ambiguousMotorcycle=words.length===2&&words[0].length===4&&words[1].length===4;
    const invalidStack=rows.length===2&&(rows[0].length!==3||rows[1].length!==5);
    const text=raw.replace(/\s+/g,' ');
    const error=ambiguousMotorcycle||invalidStack?'Biển đọc được không đúng bố cục ô tô. Hãy đối chiếu lại.':ParkingInputs.plate(text);
    const conf=Number.isFinite(data.confidence)?Math.round(data.confidence):null;
    const score=(conf!==null?'Điểm OCR '+conf+'/100':'Chưa có điểm OCR')+' · '+engineLabel;
    return {
        area:{...area,engineLabel,fallback:isFallback},
        result:{
            error,
            plate:error?'':text.replace(/[ .-]/g,''),
            score,
            confidence:conf,
            engine,
            engineLabel,
            fallback:isFallback
        }
    };
}

function canvasToBlob(canvas){
    return new Promise((resolve,reject)=>{
        canvas.toBlob(b=>b?resolve(b):reject(Error('blob')),'image/png');
    });
}

async function tryRemoteAnpr(frame,active){
    const gateForm=document.querySelector('#gate form');
    const token=gateForm?.elements?.__RequestVerificationToken?.value;
    if(!token)return {fallback:true};
    const expectedLotId=gateForm?.elements?.expectedLotId?.value;
    const blob=await canvasToBlob(frame);
    if(!active())return null;

    const url=expectedLotId
        ?'/Staff/RecognizePlate?expectedLotId='+encodeURIComponent(expectedLotId)
        :'/Staff/RecognizePlate';

    const ctrl=new AbortController();
    activeAbort=ctrl;
    try{
        const res=await fetch(url,{
            method:'POST',
            headers:{
                Accept:'application/json',
                'Content-Type':blob.type||'image/png',
                RequestVerificationToken:token
            },
            body:blob,
            signal:ctrl.signal
        });
        const data=await res.json().catch(()=>null);
        if(!active())return null;
        if(!res.ok){
            if(data?.fallback || res.status>=500 || res.status===429)return {fallback:true};
            return {
                area:{status:'none',box:null},
                result:{
                    error:data?.message||'Không thể nhận diện khung hình.',
                    plate:'',
                    score:'',
                    confidence:null,
                    engine:'error',
                    engineLabel:'',
                    fallback:false
                }
            };
        }
        const engineLabel=formatEngineLabel(data.engine);
        const firstBox=Array.isArray(data.boxes) && data.boxes.length>0?data.boxes[0]:null;
        if(data.status==='multiple'){
            return {area:{status:'ambiguous',box:null,engineLabel,fallback:false},result:null};
        }
        if(data.status==='none'){
            return {area:{status:'none',box:null,engineLabel,fallback:false},result:null};
        }
        if(data.status==='low_confidence'){
            const conf=Number.isFinite(data.confidence)?Math.round(data.confidence):null;
            return {
                area:{status:'found',box:firstBox,engineLabel,fallback:false},
                result:{
                    error:'Độ tin cậy nhận diện thấp'+(conf!==null?' ('+conf+'/100 · '+engineLabel+')':' ('+engineLabel+')')+'.',
                    plate:'',
                    score:(conf!==null?'Điểm OCR '+conf+'/100':'Chưa có điểm OCR')+' · '+engineLabel,
                    confidence:conf,
                    detectConfidence:data.detectConfidence??null,
                    ocrConfidence:data.ocrConfidence??null,
                    engine:data.engine,
                    engineLabel,
                    fallback:false
                }
            };
        }
        const plateRaw=String(data.plate||'').trim().toUpperCase();
        const error=ParkingInputs.plate(plateRaw);
        const conf=Number.isFinite(data.confidence)?Math.round(data.confidence):null;
        const score=(conf!==null?'Điểm OCR '+conf+'/100':'Chưa có điểm OCR')+' · '+engineLabel;
        return {
            area:{status:'found',box:firstBox,engineLabel,fallback:false},
            result:{
                error,
                plate:error?'':plateRaw.replace(/[ .-]/g,''),
                score,
                confidence:conf,
                detectConfidence:data.detectConfidence??null,
                ocrConfidence:data.ocrConfidence??null,
                engine:data.engine,
                engineLabel,
                fallback:false
            }
        };
    }catch{
        if(!active())return null;
        return {fallback:true};
    }finally{
        if(activeAbort===ctrl)activeAbort=null;
    }
}

function inspectFrame(frame,current){
    const epoch=generation;
    const active=()=>epoch===generation && current();
    const job=pending.then(async()=>{
        if(!active())return null;
        if(remoteEnabled()){
            const remote=await tryRemoteAnpr(frame,active);
            if(!active() || !remote)return null;
            if(!remote.fallback)return remote;
            const localArea=PlateRegion.detect(frame);
            return runLocalTesseract(frame,localArea,active,true);
        }
        const localArea=PlateRegion.detect(frame);
        return runLocalTesseract(frame,localArea,active,false);
    });
    pending=job.catch(()=>{
        if(active()){worker?.terminate();worker=null}
    });
    return job;
}

function readPlate(frame,area,current){
    const epoch=generation;
    const active=()=>epoch===generation && current();
    const job=pending.then(async()=>{
        if(!active())return;
        const out=await runLocalTesseract(frame,area,active,false);
        return out?.result;
    });
    pending=job.catch(()=>{
        if(active()){worker?.terminate();worker=null}
    });
    return job;
}

function reset(){
    generation++;
    activeAbort?.abort();
    activeAbort=null;
    worker?.terminate();worker=null;
    pending=Promise.resolve();
}

return {takeFrame,inspectFrame,readPlate,remoteEnabled,reset};
})();
