// D16: local-only video sampling for the existing authenticated slot-frame POST.
// No raw video upload, no camera access, no synthetic frame/digest manipulation.
(()=>{
'use strict';
const id=x=>document.getElementById(x), input=id('slotVideoInput');
if(!input)return;
const video=id('slotVideoPlayer'),preview=id('slotVideoPreview'),svg=id('slotVideoRois');
const end=id('slotVideoEnd'),count=id('slotVideoCount'),useTime=id('slotVideoUseTime'),extract=id('slotVideoExtract'),clear=id('slotVideoClear');
const frames=id('slotFramesInput'),camera=id('slotCameraSelect'),status=id('slotVideoStatus'),thumbs=id('slotVideoThumbs'),form=frames.form;
const submit=form.querySelector('button[type="submit"]'),initiallyDisabled=submit.disabled;
const maxVideo=200*1024*1024,maxDuration=120,maxBatch=9*1024*1024,interval=.5;
let url=null,thumbUrls=[],epoch=0,ready=false,busy=false,videoFrames=false,preparedCamera='',preparedEnd=0,preparedCount=0;
function say(message,error=false){status.textContent=message;status.dataset.error=String(error);}
function controls(){end.disabled=count.disabled=useTime.disabled=extract.disabled=!ready||busy;clear.hidden=!url&&!input.files.length;submit.disabled=initiallyDisabled||busy;}
function discardThumbs(){for(const u of thumbUrls)URL.revokeObjectURL(u);thumbUrls=[];thumbs.replaceChildren();}
function clearExtracted(){if(videoFrames)frames.value='';videoFrames=false;preparedCamera='';preparedEnd=0;preparedCount=0;discardThumbs();}
function abortVideo(){epoch++;busy=false;ready=false;video.pause();video.removeAttribute('src');video.load();if(url)URL.revokeObjectURL(url);url=null;preview.hidden=true;clearExtracted();controls();}
function drawRois(){svg.replaceChildren();const ns='http://www.w3.org/2000/svg';for(const row of document.querySelectorAll('tr[data-roi-camera]')){if(row.dataset.roiCamera!==camera.value)continue;const {roiX,roiY,roiW,roiH,roiSlot}=row.dataset;const [x,y,w,h]=[roiX,roiY,roiW,roiH].map(Number);if(![x,y,w,h].every(Number.isFinite)||x<0||y<0||w<=0||h<=0||x+w>1.001||y+h>1.001)continue;const rect=document.createElementNS(ns,'rect');for(const [k,v] of Object.entries({x:x*1000,y:y*1000,width:w*1000,height:h*1000}))rect.setAttribute(k,String(v));const text=document.createElementNS(ns,'text');text.setAttribute('x',String(x*1000+8));text.setAttribute('y',String(y*1000+34));text.textContent=roiSlot;svg.append(rect,text);}}
function waitFor(event,ms=12000){return new Promise((resolve,reject)=>{let timer;const done=()=>{cleanup();resolve();},fail=()=>{cleanup();reject(new Error('Trình duyệt không đọc được video.'));};function cleanup(){clearTimeout(timer);video.removeEventListener(event,done);video.removeEventListener('error',fail);}video.addEventListener(event,done,{once:true});video.addEventListener('error',fail,{once:true});timer=setTimeout(()=>{cleanup();reject(new Error('Quá thời gian đọc khung hình.'));},ms);});}
function maxEnd(){return Math.max(0,Math.floor((video.duration-.08)*10)/10);}
input.addEventListener('change',async()=>{abortVideo();const f=input.files[0];if(!f){say('Chưa chọn video. Có thể chọn ảnh riêng bên dưới.');return;}frames.value='';clearExtracted();const my=epoch;clear.hidden=false;
 if(!/\.(mp4|webm)$/i.test(f.name)||f.size<=0||f.size>maxVideo){say('Chỉ chọn MP4 hoặc WebM không quá 200 MB.',true);input.value='';controls();return;}
 if(f.type&&!['video/mp4','video/webm','application/octet-stream'].includes(f.type)){say('Định dạng video không được hỗ trợ.',true);input.value='';controls();return;}
 try{url=URL.createObjectURL(f);const metadata=waitFor('loadedmetadata');video.src=url;video.load();await metadata;if(my!==epoch)return;if(!Number.isFinite(video.duration)||video.duration<1.3||video.duration>maxDuration||!video.videoWidth||!video.videoHeight)throw new Error('Video phải dài từ 1,3 đến 120 giây và có hình ảnh.');ready=true;preview.hidden=false;end.max=String(maxEnd());end.value=String(maxEnd());drawRois();controls();say('Đã mở video tại trình duyệt. Kiểm tra vùng ROI, chọn đoạn xe đã dừng rồi bấm Tách khung hình.');}catch(e){if(my!==epoch)return;abortVideo();input.value='';controls();say(e.message,true);}
});
clear.addEventListener('click',()=>{input.value='';abortVideo();say('Đã bỏ video. Có thể chọn ảnh riêng.');});
useTime.addEventListener('click',()=>{if(!ready)return;end.value=String(Math.min(maxEnd(),Math.max(0,Math.floor(video.currentTime*10)/10)));clearExtracted();say('Đã chọn mốc đang xem; hãy tách khung hình.');});
for(const el of [end,count])el.addEventListener('change',()=>{if(videoFrames){clearExtracted();say('Mốc lấy mẫu đã thay đổi; hãy tách lại khung hình.');}});
camera.addEventListener('change',()=>{drawRois();if(videoFrames){clearExtracted();say('Camera đã đổi, hãy kiểm tra ROI và tách lại khung hình.');}});
frames.addEventListener('change',()=>{if(busy)return;videoFrames=false;preparedCamera='';discardThumbs();if(frames.files.length)say(`Đã chọn ${frames.files.length} ảnh riêng. Bấm phân tích khi sẵn sàng.`);});
async function seek(t){if(video.readyState>=2&&Math.abs(video.currentTime-t)<.015)return;const seeking=waitFor('seeked');video.currentTime=t;await seeking;if(video.readyState<2)await waitFor('loadeddata');}
function imageBlob(canvas,quality){return new Promise((resolve,reject)=>canvas.toBlob(b=>b?resolve(b):reject(new Error('Không tách được ảnh.')),'image/jpeg',quality));}
extract.addEventListener('click',async()=>{if(!ready||busy||!camera.value)return;const my=epoch,n=Number(count.value),t=Number(end.value),first=t-(n-1)*interval,selectedCamera=camera.value;if(![3,5].includes(n)||!Number.isFinite(t)||first<0||t>maxEnd()+.0001){say('Mốc kết thúc quá sớm hoặc vượt video. Hãy chọn đoạn có đủ số khung, cách nhau 0,5 giây.',true);return;}
 clearExtracted();frames.value='';busy=true;controls();video.pause();say('Đang tách khung hình tại trình duyệt…');
 try{if(typeof DataTransfer!=='function')throw new Error('Trình duyệt chưa hỗ trợ tách trực tiếp; hãy dùng ảnh riêng.');const canvas=document.createElement('canvas');const scale=Math.min(1,1600/Math.max(video.videoWidth,video.videoHeight));canvas.width=Math.max(1,Math.round(video.videoWidth*scale));canvas.height=Math.max(1,Math.round(video.videoHeight*scale));const ctx=canvas.getContext('2d',{alpha:false});if(!ctx)throw new Error('Không tạo được khung hình.');const data=new DataTransfer();let total=0;
 for(let i=0;i<n;i++){const at=first+i*interval;await seek(at);if(my!==epoch)return;if(camera.value!==selectedCamera)throw new Error('Camera đã thay đổi; hãy tách lại.');ctx.drawImage(video,0,0,canvas.width,canvas.height);let blob=await imageBlob(canvas,.92);if(blob.size>2*1024*1024)blob=await imageBlob(canvas,.82);if(my!==epoch)return;if(blob.size>2*1024*1024)throw new Error('Khung hình quá lớn. Hãy chọn video độ phân giải thấp hơn.');total+=blob.size;if(total>maxBatch)throw new Error('Tổng ảnh quá lớn. Hãy giảm số khung.');const stamp=at.toFixed(1),name=`video-frame-${String(i+1).padStart(2,'0')}-${stamp}s.jpg`;const file=new File([blob],name,{type:'image/jpeg'});data.items.add(file);const fig=document.createElement('figure'),img=document.createElement('img'),cap=document.createElement('figcaption');const thumb=URL.createObjectURL(blob);thumbUrls.push(thumb);img.src=thumb;img.alt=`Khung ${i+1} tại ${stamp} giây`;cap.textContent=`${stamp} s`;fig.append(img,cap);thumbs.append(fig);say(`Đã tách ${i+1}/${n} khung hình…`);}
 if(my!==epoch)return;if(camera.value!==selectedCamera||Number(end.value)!==t||Number(count.value)!==n)throw new Error('Thông số lấy mẫu đã thay đổi; hãy tách lại.');frames.files=data.files;videoFrames=true;preparedCamera=selectedCamera;preparedEnd=t;preparedCount=n;say(`Đã tách ${n} ảnh (${(total/1024).toFixed(0)} KB), từ ${first.toFixed(1)} đến ${t.toFixed(1)} giây. Kiểm tra khung cuối rồi bấm Phân tích khung hình & gán ô.`);
 }catch(e){if(my===epoch){frames.value='';clearExtracted();say(e.message,true);}}finally{if(my===epoch){busy=false;controls();}}
});
form.addEventListener('submit',e=>{if(busy||(videoFrames&&(preparedCamera!==camera.value||preparedEnd!==Number(end.value)||preparedCount!==Number(count.value)))){e.preventDefault();say('Chưa có bộ ảnh đúng camera/mốc thời gian. Vui lòng tách lại.',true);return;}submit.disabled=true;submit.textContent='Đang phân tích AI…';form.setAttribute('aria-busy','true');say('Đã gửi khung hình để đối chiếu. Phân tích nhiều vùng có thể mất vài chục giây; vui lòng không gửi lại.');});
window.addEventListener('pagehide',()=>{if(url)URL.revokeObjectURL(url);discardThumbs();},{once:true});
controls();
})();
