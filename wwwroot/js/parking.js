(()=>{
'use strict';
const $=id=>document.getElementById(id);
const lots=JSON.parse($('lot-data').textContent);
const dev=$('parking').dataset.development==='true';
const token=$('parking').querySelector('input[name=__RequestVerificationToken]').value;
const panel=$('action-panel'), content=$('panel-content');
const money=n=>n.toLocaleString('vi-VN')+' đ';
const time=t=>new Date(t).toLocaleTimeString('vi-VN');
const norm=s=>s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g,'').replaceAll('đ','d');
const make=(tag,text,cls='')=>{const el=document.createElement(tag);el.className=cls;el.textContent=text;return el};
const link=(title,href)=>{const a=make('a',title);a.href=href;return a};
const btn=(title,fn,cls='btn btn-primary')=>{
    const b=make('button',title,cls);b.type='button';
    b.onclick=async()=>{b.disabled=true;$('feedback').textContent='';
        try{await fn()}catch(e){if(b.isConnected)$('feedback').textContent=e instanceof TypeError?'Mất kết nối. Kiểm tra suất hoặc phí trước khi thử lại.':e.message}finally{b.disabled=false}};
    return b;
};
async function post(path,fields,json=false,grant=null,signal){
    const headers={RequestVerificationToken:token};
    if(grant)headers['X-Parking-Access']=grant;
    if(json) headers['Content-Type']='application/json';
    const response=await fetch(path,{method:'POST',headers,signal,body:json?JSON.stringify(fields):new URLSearchParams(fields)});
    const result=await response.json().catch(()=>null);
    if(!response.ok || !result){
        const error=new Error(result?.message || (response.status===429?'Thao tác quá nhanh. Vui lòng chờ một phút.':'Kiểm tra thông tin hoặc tải lại trang.'));
        error.code=result?.code;
        error.uncertain=response.status>=500 || response.status===408 || response.ok;
        throw error;
    }
    return result;
}
let mode='browse',locationFields={},generation=0,focusId=Number(new URLSearchParams(location.search).get('lotId'));
let map,markerGroup,userMarker,clock,routeBatch,routeSummary;
const pins=lots.filter(l=>l.lat!=null && l.lng!=null);
function fitLots(extraPoint=null){
    if(!map || !pins.length)return;
    const pts=pins.map(l=>[l.lat,l.lng]);
    if(extraPoint)pts.push(extraPoint);
    map.fitBounds(pts,{padding:[72,42],maxZoom:16,animate:false});
}
if(window.L && window.createStreetLayer){
    map=L.map('parking-map').setView([18.6746,105.688],14);
    const notice=make('div','Không tải được nền bản đồ. Bạn vẫn có thể chọn bãi trong danh sách.','map-notice');
    notice.hidden=true;
    notice.setAttribute('role','status');
    $('parking-map').after(notice);
    createStreetLayer(map, unavailable => { notice.hidden = !unavailable; }).addTo(map);
    markerGroup=L.layerGroup().addTo(map);
    fitLots();
    map.on('resize',()=>fitLots(userMarker?[userMarker.getLatLng().lat,userMarker.getLatLng().lng]:null));
}
else {
    const warning=make('div','Chưa tải được bản đồ. Bạn vẫn có thể chọn bãi bên dưới.','map-notice');
    warning.setAttribute('role','status');
    $('parking-map').replaceWith(warning);
}
function selectLot(l){
    focusId=l.id;
    if(map && pins.includes(l)){
        if(!$('map-box').offsetWidth) $('view-map').click();
        map.setView([l.lat,l.lng],16);
    }
    document.querySelectorAll('.sp-lot').forEach(el=>el.classList.toggle('active',el.id==='lot-'+l.id));
}
function reason(l){
    if(!l.open)return 'Đã đóng cửa';
    if(!l.verified)return 'Đang xác minh';
    if(l.free<1)return 'Hết chỗ';
    if(!pins.includes(l))return 'Chưa có tọa độ cổng';
    if(!l.route)return l.error || 'Chọn vị trí để tính thời gian';
    if(!l.route.minutes)return 'Vượt 5 km hoặc 15 phút lái xe';
    if(!l.route.open)return 'Sắp dừng nhận xe';
    return '';
}
const stay=$('stay');
let quoteTimer,quoteRequest,quoteMessage='';
function updateDialogQuote(){
    const result=$('dialog-quote');
    if(!result)return;
    const lot=lots.find(l=>l.id===Number(result.dataset.lot));
    result.textContent=quoteMessage || (lot.total==null?'Chưa có giá dự kiến.':
        'Tạm tính '+money(lot.total)+' · '+money(lot.price)+' / '+lot.unit+' phút, miễn '+lot.grace+' phút đầu. Giá được chốt khi xe vào.');
}
function changeStay(){
    clearTimeout(quoteTimer);
    quoteRequest?.abort();
    for(const l of lots)l.total=null;
    const valid=stay.checkValidity();
    quoteMessage=valid?'Đang tính phí…':'Nhập số phút nguyên từ 1 đến 1.440.';
    render();updateDialogQuote();
    if(!valid)return;
    const minutes=stay.valueAsNumber;
    quoteTimer=setTimeout(async()=>{
        quoteRequest=new AbortController();
        const {signal}=quoteRequest;
        try{
            const response=await fetch('/Home/Quotes?minutes='+minutes,{signal,cache:'no-store'});
            if(!response.ok)throw Error();
            const prices=await response.json();
            if(signal.aborted)return;
            if(prices.length!==lots.length || lots.some((l,i)=>prices[i]?.id!==l.id || prices[i].revision!==l.revision)){
                quoteMessage='Thông tin bãi đã đổi. Đóng cửa sổ giữ chỗ để xem giá mới.';
                if(!panel.open)refresh();
            }else{
                if(!prices.every(p=>Number.isFinite(p.total) && p.total>=0))throw Error();
                lots.forEach((l,i)=>l.total=prices[i].total);
                quoteMessage='';
            }
        }catch{
            if(signal.aborted)return;
            quoteMessage='Chưa tải được phí. Kiểm tra kết nối và nhập lại thời gian.';
        }
        render();updateDialogQuote();
    },250);
}
stay.oninput=changeStay;
function recommendations(list){
    if(!routeSummary)return {};
    const eligible=list.filter(l=>!reason(l) && l.total!=null);
    if(!eligible.length)return {};
    const fastest=Math.min(...eligible.map(l=>l.route.seconds));
    const nearest=eligible.reduce((a,b)=>a.route.meters<=b.route.meters?a:b);
    eligible.sort((a,b)=>a.total-b.total || a.route.seconds-b.route.seconds || a.route.meters-b.route.meters || a.id-b.id);
    return {nearest,cheapest:eligible[0],best:eligible.find(l=>l.route.seconds<=fastest+300)};
}
function render(){
    const root=$('results'),key=$('order').value;
    const focused=document.activeElement;
    const activeLot=focused?.closest('.sp-lot')?.id;
    const position=activeLot?[...$(activeLot).querySelectorAll('button,a')].indexOf(focused):-1;
    const compare=(a,b)=>key==='price'
        ? (a.total??Infinity)-(b.total??Infinity) || (a.route?.seconds??Infinity)-(b.route?.seconds??Infinity)
        : (a.route?.[key]??Infinity)-(b.route?.[key]??Infinity);
    const list=lots.filter(l=>!l.hidden && norm(l.name+' '+l.address).includes(norm($('search').value.trim())))
        .sort((a,b)=>(key==='price'?0:Number(!!reason(a))-Number(!!reason(b))) || compare(a,b) ||
          (a.route?.meters??Infinity)-(b.route?.meters??Infinity) || b.free-a.free);
    const {nearest,cheapest,best}=recommendations(list);
    $('stay-status').textContent=quoteMessage;
    if($('resultCount').textContent!==String(list.length))$('resultCount').textContent=list.length;
    if(routeSummary){
        const count=list.filter(l=>!reason(l)).length;
        const summary=routeSummary+(count?' Có thể giữ tại '+count+' bãi.':' Chưa có bãi đủ điều kiện giữ suất.');
        if($('source').textContent!==summary)$('source').textContent=summary;
    }
    root.replaceChildren();markerGroup?.clearLayers();
    if(!list.length)root.append(make('p','Không tìm thấy bãi phù hợp.'));
    for(const l of list){
        const article=make('article','','sp-lot'+(focusId===l.id?' active':''));article.id='lot-'+l.id;
        const facts=make('div','','facts'), heading=make('h2',''), status=reason(l);
        facts.append(make('span',!l.open?'Đã đóng cửa':l.label,'sp-status'+(!l.open||!l.free?' muted':'')),
          make('small',(l.map?'Có sơ đồ':'Bãi thường')+(l.sample?' · Vị trí mẫu':'')));
        heading.append(btn(l.name,()=>selectLot(l),''));
        const rate=make('div','','facts');
        rate.append(make('strong',money(l.price)+' / '+l.unit+' phút'),make('small',l.hours+' · Miễn '+l.grace+' phút đầu'));
        const photo=make('figure','','lot-photo'), img=make('img');
        img.alt='';img.loading='lazy';
        img.src='/images/'+(l.map?(l.id%2?'garage-entry':'garage'):'parking-open')+'.jpg';
        photo.append(img,make('figcaption','Minh họa'));
        const info=make('div','','lot-info');
        info.append(facts,heading,make('p',l.address));
        article.append(photo,info,rate);
        if(l.total!=null){
            const quote=make('div','','stay-quote');
            quote.append(make('span','Dự kiến '+stay.valueAsNumber+' phút'),make('strong',money(l.total)));
            if(l===nearest)quote.append(make('small','Gần nhất'));
            if(l===cheapest)quote.append(make('small','Rẻ nhất'));
            if(l===best){
                const why=make('details','','recommended');
                why.append(make('summary','Gợi ý cho bạn'),make('p','Trong các bãi có thể giữ, đây là bãi có phí thấp nhất trong nhóm đến chậm hơn bãi nhanh nhất tối đa 5 phút. Nếu bằng giá, ưu tiên nơi đến sớm hơn.'));
                quote.append(why);
            }
            article.append(quote);
        }
        if(l.route){
            const bar=make('div','','sp-line');
            bar.append(make('span',(l.route.meters/1000).toLocaleString('vi-VN',{maximumFractionDigits:2})+' km · '+Math.ceil(l.route.seconds/60)+' phút lái xe'),
              make('b',status||'Giữ '+l.route.minutes+' phút'));
            article.append(bar);
        }else article.append(make('p',status));
        const actions=make('div','','facts');
        const mapHref='/Home/Map?lotId='+l.id+(mode==='gps'&&locationFields.lat!=null?`#lat=${locationFields.lat}&lng=${locationFields.lng}`:'');
        if(pins.includes(l))actions.append(link('Chỉ đường ↗',mapHref));
        if(l.map)actions.append(link('Sơ đồ 2D/3D','/Home/IndoorMap/'+l.id));
        if(!status){
            const hold=make('button','Giữ một suất','btn btn-primary');
            hold.type='button';
            hold.onclick=()=>start(l);
            actions.append(hold);
        }
        article.append(actions);root.append(article);
        if(map && pins.includes(l)){
            const icon=L.divIcon({className:'',html:'<div class="sp-pin">'+l.label+'</div>',iconSize:[90,34]});
            L.marker([l.lat,l.lng],{icon,title:l.name}).addTo(markerGroup).bindTooltip(make('span',l.name)).on('click',()=>{
                selectLot(l);article.scrollIntoView({behavior:'smooth',block:'center'});
            });
        }
    }
    if(activeLot && position>=0 && !panel.open){
        const node=$(activeLot)?.querySelectorAll('button,a')[position];
        (node?.textContent===focused.textContent?node:$('search')).focus({preventScroll:true});
    }
}
let refreshVersion=0;
async function refresh(){
    const version=++refreshVersion;
    try{
        const res=await fetch('/Home/Capacity',{cache:'no-store'});
        if(!res.ok)throw Error();
        const data=await res.json();
        if(version!==refreshVersion)return false;
        const changed=data.length!==lots.length || data.some((v,i)=>v.id!==lots[i].id || v.revision!==lots[i].revision);
        if(changed && !panel.open){
            try{sessionStorage.setItem('parking-search',JSON.stringify([$('search').value,$('order').value,mode,stay.value]))}catch{}
            location.reload();
            return;
        }
        if(changed && data.some(v=>lots.some(l=>l.id===v.id && l.revision!==v.revision))){
            clearTimeout(quoteTimer);
            quoteRequest?.abort();
            quoteMessage='Thông tin bãi đã đổi. Đóng cửa sổ để xem giá mới.';
            for(const l of lots)l.total=null;
            updateDialogQuote();
        }
        for(const l of lots){
            const found=data.find(v=>v.id===l.id);
            if(found && found.revision===l.revision)Object.assign(l,found,{hidden:false});
            else Object.assign(l,{free:0,verified:false,hidden:true,label:'Tạm ngừng nhận xe'});
        }
    }catch{
        if(version!==refreshVersion)return false;
        for(const l of lots)Object.assign(l,{free:0,verified:false,label:'Đang xác minh'});
        render();return false;
    }
    render();
    return true;
}
function updateModeButtons(){
    const gpsBtn=$('gps'), demoBtn=$('demo');
    if(gpsBtn){
        gpsBtn.classList.toggle('btn-primary',mode!=='demo');
        gpsBtn.classList.toggle('btn-outline-primary',mode==='demo');
    }
    if(demoBtn){
        demoBtn.classList.toggle('btn-primary',mode==='demo');
        demoBtn.classList.toggle('btn-outline-primary',mode!=='demo');
    }
}
function setUserPin(coords){
    if(!map)return;
    if(!coords){
        if(userMarker){map.removeLayer(userMarker);userMarker=null;fitLots()}
        return;
    }
    const pt=[coords.latitude,coords.longitude];
    const icon=L.divIcon({className:'',html:'<div class="sp-pin sp-user-pin">Vị trí xe</div>',iconSize:[90,34]});
    if(userMarker)userMarker.setLatLng(pt);
    else userMarker=L.marker(pt,{icon,title:'Vị trí xe của bạn'}).addTo(map);
    userMarker.unbindTooltip().bindTooltip(make('span',`Vị trí xe (${coords.latitude.toFixed(5)}, ${coords.longitude.toFixed(5)})`));
    fitLots(pt);
}
async function routeFor(l,signal){
    const route=await post('/Booking/Estimate',{lotId:l.id,...locationFields},true,null,signal);
    if(![route.meters,route.seconds,route.minutes].every(n=>Number.isSafeInteger(n) && n>=0)
        || typeof route.open!=='boolean' || route.demo!==locationFields.demo
        || (route.minutes && (route.minutes<10 || route.minutes>20 || route.meters>5000 || route.seconds>900)))
        throw Error('Dữ liệu tuyến không hợp lệ. Hãy thử lại.');
    return route;
}
async function estimate(demo,coords){
    routeSummary=null;
    routeBatch?.abort();
    routeBatch=new AbortController();
    const {signal}=routeBatch;
    const batch=++generation;
    mode=demo?'demo':'gps';
    updateModeButtons();
    setUserPin(demo?null:coords);
    locationFields=demo?{demo:true}:{demo:false,lat:coords.latitude,lng:coords.longitude};
    const hasSample=pins.some(l=>l.sample);
    $('source').textContent=demo
        ? 'Mô phỏng · Quãng đường và thời gian mẫu, không lấy GPS.'
        : `GPS ${Number.isFinite(coords.accuracy)?'±'+Math.ceil(coords.accuracy)+' m · ':''}Lộ trình OSRM ước tính đến cổng`+(hasSample?' (bãi gắn nhãn Vị trí mẫu dùng tọa độ cổng mẫu).':'.');
    for(const l of lots){l.route=null;l.error='Đang tính lộ trình…'}
    const queue=pins.filter(l=>!l.hidden && l.open && l.verified && l.free>0);
    // Straight-line distance is only a priority hint, never a basis for a hold.
    if(!demo){
        const cos=Math.cos(coords.latitude*Math.PI/180);
        const distance=l=>Math.hypot(l.lat-coords.latitude,(l.lng-coords.longitude)*cos);
        queue.sort((a,b)=>distance(a)-distance(b));
    }
    const queued=new Set(queue);
    for(const l of lots)if(!queued.has(l))l.error='';
    render();
    const source=$('source').textContent;
    for(const l of queue){
        if(signal.aborted)return;
        if(demo && !l.sample){l.error='Cổng thật · Dùng vị trí xe để tính đường';continue}
        try{
            const route=await routeFor(l,signal);
            if(signal.aborted)return;
            l.route=route;
        }catch(e){
            if(signal.aborted)return;
            l.error=e instanceof TypeError?'Mất kết nối. Kiểm tra mạng và thử lại.':e.message;
        }
        render();
    }
    if(batch!==generation)return;
    routeSummary=source;
    render();
}
function requestVehicleLocation(onSuccess,onError){
    if(!navigator.geolocation){onError({code:0});return}
    navigator.geolocation.getCurrentPosition(onSuccess,err=>{
        if(mode==='browse' && err && (err.code===2 || err.code===3)){
            navigator.geolocation.getCurrentPosition(onSuccess,onError,{enableHighAccuracy:false,timeout:12000,maximumAge:0});
            return;
        }
        onError(err);
    },{enableHighAccuracy:true,timeout:8000,maximumAge:0});
}
$('gps').onclick=()=>{
    const gpsBtn=$('gps');
    routeSummary=null;
    routeBatch?.abort();
    const reqBatch=++generation;
    mode='browse';locationFields={};
    updateModeButtons();
    setUserPin(null);
    for(const l of lots){l.route=null;l.error=''}
    render();
    const fail=err=>{
        if(reqBatch!==generation)return;
        gpsBtn.disabled=false;
        if(err?.code===1){
            $('source').textContent='Đã chặn quyền Vị trí. Hãy cho phép quyền Vị trí trên trình duyệt (biểu tượng cạnh thanh địa chỉ) và bật Location của Windows rồi thử lại.';
        }else if(err?.code===2){
            $('source').textContent='Thiết bị chưa xác định được vị trí (kiểm tra Wi-Fi / dịch vụ Location trên Windows). Bạn vẫn có thể tìm bãi và xem giá.';
        }else if(err?.code===3){
            $('source').textContent='Lấy vị trí quá thời gian chờ. Hãy kiểm tra mạng / dịch vụ Location rồi bấm Dùng vị trí xe lại.';
        }else{
            $('source').textContent='Trình duyệt không hỗ trợ lấy GPS. Bạn vẫn có thể tìm kiếm và xem giá.';
        }
    };
    gpsBtn.disabled=true;
    $('source').textContent='Đang lấy vị trí xe. Tọa độ được gửi tới OSRM để tính đường lái xe.';
    requestVehicleLocation(p=>{
        if(reqBatch!==generation)return;
        gpsBtn.disabled=false;
        if(!Number.isFinite(p.coords?.latitude)||!Number.isFinite(p.coords?.longitude)){
            fail({code:2});return;
        }
        estimate(false,p.coords);
    },fail);
};
if(dev)$('demo').onclick=()=>{ $('gps').disabled=false;estimate(true); };
$('tim-bai').onsubmit=e=>{
    e.preventDefault();render();$('bai-do').focus();
};
const viewMap=$('view-map');
viewMap.onclick=()=>{
    const visible=$('map-box').classList.toggle('show-map');
    viewMap.textContent=visible?'Ẩn bản đồ':'Xem bản đồ';
    viewMap.setAttribute('aria-expanded',String(visible));
    if(visible && map){map.invalidateSize();fitLots()}
};
if(map)new ResizeObserver(()=>map.invalidateSize()).observe($('parking-map'));
$('order').onchange=render;$('search').oninput=render;
function open(title){
    clearInterval(clock);content.replaceChildren();$('feedback').textContent='';$('panel-title').textContent=title;
    if(!panel.open)panel.showModal();
    $('panel-title').focus();
}
$('close-panel').onclick=()=>panel.close();
let activeGrant=null,grantDeadline=0;
function forget(){
    const old=activeGrant;
    activeGrant=null;
    if(old)post('/api/public/close',{},false,old).catch(()=>{});
}
let previousFocus,previousLot;
panel.onclose=()=>{
    forget();clearInterval(clock);content.replaceChildren();
    if(previousFocus?.isConnected && previousFocus!==document.body)previousFocus.focus();
    else if(previousLot)($(previousLot)?.querySelector('.btn-primary') || $('search')).focus({preventScroll:true});
    refresh();
};
function field(label,placeholder,type='text'){
    const wrap=make('label',label,'form-label mb-0');const el=make('input','','form-control');
    el.placeholder=placeholder;el.type=type;wrap.append(el);content.append(wrap);return el;
}
function checkBooking(request){
    open('Kiểm tra yêu cầu vừa gửi');
    $('feedback').textContent='Mất kết nối hoặc chưa nhận được xác nhận. Kiểm tra kết quả trước khi đặt tiếp.';
    const check=btn('Kiểm tra kết quả',async()=>{
        const rows=await post('/Booking/Confirm',{...request,checkOnly:true},true);
        if(panel.open && check.isConnected)receipts(rows);
    });
    content.append(check,btn('Tìm suất bằng OTP mới',()=>start(null),'btn btn-outline-primary'));
}
async function alternatives(original,request,message){
    open('Chọn bãi khác');
    const status=make('p','Đang kiểm tra chỗ trống và lộ trình…');
    status.role='status';
    content.append(make('strong',message),status);
    const active=()=>panel.open && status.isConnected;
    const retry=()=>content.append(btn('Kiểm tra lại các bãi',()=>alternatives(original,request,message),'btn btn-outline-primary'));
    const updated=await refresh();
    if(!active())return;
    if(!updated){
        status.textContent='Chưa cập nhật được số chỗ. Kiểm tra kết nối rồi thử lại.';
        retry();return;
    }
    const candidates=lots.filter(l=>l!==original && !l.hidden && l.accepting && pins.includes(l) && (!request.demo || l.sample))
        .sort((a,b)=>(a.route?.seconds??Infinity)-(b.route?.seconds??Infinity));
    const choices=[];
    for(const lot of candidates){
        if(!active())return;
        try{
            const route=await routeFor(lot);
            if(!active())return;
            lot.route=route;
            lot.error='';
            if(!reason(lot))choices.push(lot);
            if(choices.length===3)break;
        }catch{
            if(!active())return;
            lot.route=null;lot.error='Chưa tính được lộ trình';
        }
    }
    render();
    if(!choices.length){
        status.textContent='Chưa có bãi khác đủ điều kiện. Đóng cửa sổ để xem lại bản đồ hoặc thử lại.';
        retry();return;
    }
    status.textContent='Chưa giữ suất mới. Chọn bãi rồi nhận OTP mới. Hai lần gửi mã cách nhau ít nhất 30 giây.';
    for(const lot of choices){
        const option=btn('Chọn '+lot.name,async()=>{
            if(!await refresh() || !active() || lot.hidden || reason(lot)){
                if(active())await alternatives(original,request,'Số chỗ vừa thay đổi.');
                return;
            }
            start(lot,false,request);
        },'btn btn-outline-primary text-start');
        const fee=lot.total==null?'':' · '+money(lot.total)+' / '+stay.valueAsNumber+' phút gửi';
        option.append(make('small',lot.label+' · '+Math.ceil(lot.route.seconds/60)+' phút lái xe'+fee,'d-block'));
        content.append(option);
    }
}
function start(l,fees=false,details=null){
    if(!panel.open)previousFocus=document.activeElement;
    previousLot=l?'lot-'+l.id:null;
    open(fees?'Tra phí và thanh toán':l?'Giữ một suất':'Tìm suất đã đặt');
    if(fees)content.append(make('p','Dùng số điện thoại đã đăng ký cho lần gửi này. Nếu không đăng ký số, vui lòng thanh toán tại cổng.'));
    if(l)content.append(make('strong',l.name),make('p',(mode==='demo'?'Mô phỏng · ':l.sample?'Cổng vị trí mẫu · ':'')+'Giữ '+l.route.minutes+' phút sau khi xác nhận. Chưa trừ suất trong lúc chờ OTP.'));
    if(l){
        const minutes=field('Thời gian dự kiến (phút)','60','number');
        minutes.min=stay.min;minutes.max=stay.max;minutes.value=stay.value;
        const result=make('p','');
        result.id='dialog-quote';result.dataset.lot=l.id;result.role='status';
        minutes.oninput=()=>{stay.value=minutes.value;changeStay()};
        content.append(result);updateDialogQuote();
    }
    const plate=(l||fees)?field('Biển ô tô · 2 số, 1 chữ, 5 số','37A12345'):null;
    const phone=field('Số điện thoại',dev?'Số thử gồm 10 chữ số':'Số di động','tel');
    if(details){plate.value=details.plate;phone.value=details.phone}
    const checkPlate=plate ? ParkingInputs.bind(plate,ParkingInputs.plate) : ()=>true;
    const checkPhone=ParkingInputs.bind(phone,ParkingInputs.phone);
    function validDetails(){
        if(!checkPlate()){plate.focus();return false}
        if(!checkPhone()){phone.focus();return false}
        return true;
    }
    (plate||phone).focus();
    const id=crypto.randomUUID();
    const values=()=>({requestId:id,recover:!l,phone:phone.value.trim(),plate:plate?.value.trim(),lotId:l?.id||0,revision:l?.revision,minutes:l?.route?.minutes||0,...locationFields});
    const hint=make('p','','alert alert-info');hint.hidden=true;
    const send=btn('Nhận OTP',async()=>{
        if(!validDetails())return;
        const request=values();
        const data=await post(fees?'/api/public/otp':'/Booking/Otp',request,true);
        if(!send.isConnected || phone.value.trim()!==request.phone || plate?.value.trim()!==request.plate)return;
        send.textContent='Gửi lại OTP';hint.hidden=false;
        hint.textContent=data.demoPin?'OTP mô phỏng · '+data.demoPin+' · Không gửi SMS':'Đã gửi OTP.';
        action.disabled=false;pin.focus();
    },'btn btn-outline-primary');
    content.append(send,hint);
    const pin=field('OTP · hiệu lực 3 phút','6 chữ số');pin.inputMode='numeric';
    const checkPin=ParkingInputs.bind(pin,ParkingInputs.otp);
    const action=btn(fees?'Xác minh và xem phí':l?'Xác nhận giữ chỗ':'Xem suất của tôi',async()=>{
        if(!validDetails())return;
        if(!checkPin()){pin.focus();return}
        if(fees){
            const data=await post('/api/public/verify',{...values(),pin:pin.value.trim()},true);
            if(!panel.open||!action.isConnected)return;
            activeGrant=data.grant;grantDeadline=Date.now()+600000;
            await lookup(activeGrant);
            return;
        }
        const request={...values(),pin:pin.value.trim()};
        const controls=[phone,plate,pin,send].filter(Boolean);
        controls.forEach(el=>el.disabled=true);
        let rows;
        try{
            rows=await post('/Booking/Confirm',request,true);
        }catch(e){
            if(!panel.open || !action.isConnected)return;
            if(l && e.code==='LOT_UNAVAILABLE')return alternatives(l,{plate:request.plate,phone:request.phone,demo:request.demo},e.message);
            if(l && (e instanceof TypeError || e.uncertain))return checkBooking(request);
            throw e;
        }finally{
            controls.forEach(el=>el.disabled=false);
        }
        if(panel.open && action.isConnected)receipts(rows);
    });
    action.disabled=true;content.append(action);
    for(const input of [phone,plate].filter(Boolean)){
        input.addEventListener('input',()=>{
            action.disabled=true;hint.hidden=true;pin.value='';
            send.textContent='Nhận OTP';
        });
    }
}
function receipts(rows){
    open('Thông tin đặt chỗ');
    const tickers=[];
    for(const r of rows){
        const box=make('div','','sp-ticket');
        const qr=make('img','');qr.src=r.qr;qr.width=150;qr.alt='QR đặt chỗ';
        const save=link('Lưu QR',r.qr);save.download='smartparking.png';
        box.append(make('strong',r.lot),make('p',r.plate+' · Mã đặt chỗ'),qr,make('code',r.code),save);
        if(r.suspended)box.append(make('p','Bãi đang tạm ngừng nhận xe mới'+(r.lotReason?' ('+r.lotReason+')':'')+'. Bạn có thể hủy suất hoặc liên hệ nhân viên tại cổng.','alert alert-warning py-2 px-3 small mb-0'));
        if(r.status==='ARRIVED')box.append(make('p','Đã đến cổng · Chờ nhân viên xác nhận'));
        else{
            const remaining=make('strong','');
            const cancel=btn('Hủy suất',async()=>{
                if(!confirm('Trả lại suất đang giữ?'))return;
                const result=await post('/Booking/Cancel',{code:r.code});
                box.replaceChildren(make('p',result.message));refresh();
            },'btn btn-outline-danger');
            box.append(remaining,cancel);
            tickers.push(()=>{
                const s=Math.max(0,Math.ceil((Date.parse(r.expires)-Date.now())/1000));
                remaining.textContent=s?'Đến trước '+time(r.expires)+' · Còn '+Math.floor(s/60)+' phút '+s%60+' giây':'Đã hết thời gian giữ';
                cancel.hidden=!s;
            });
        }
        content.append(box);
    }
    const tick=()=>tickers.forEach(fn=>fn());tick();clock=setInterval(tick,1000);
}
async function lookup(grant){
    const d=await post('/api/public/lookup',{},false,grant);
    if(!panel.open || activeGrant!==grant)return;
    open('Phí gửi xe');
    const output=make('div','','d-grid gap-2');
    if(d.lotSuspended)output.append(make('p','Bãi đang tạm ngừng nhận xe mới. Xe đang trong bãi vẫn thanh toán và ra bình thường.','alert alert-warning py-2 px-3 small mb-0'));
    output.append(make('strong',d.lotName),make('p',d.address),
        make('p',d.plate+' · '+(d.status==='PAID'?(d.amountDue>0?'Cần trả bổ sung':'Đã thanh toán, chờ ra cổng'):'Đang gửi')),
        make('p','Vào '+new Date(d.checkInAt).toLocaleString('vi-VN')+' · '+d.minutes+' phút'),
        ...(d.pricePerUnit!=null?[make('small',`${d.pricingVersion>=1?'Giá lúc vào · trừ '+d.graceMinutes+' phút đầu trước khi làm tròn':'Giá lượt cũ · quá '+d.graceMinutes+' phút tính từ lúc vào'} · ${money(d.pricePerUnit)} / ${d.unitMinutes} phút`+(d.maxDailyPrice?` · trần ${money(d.maxDailyPrice)}/24h`:''))]:[]),
        make('p','Đã trả '+money(d.amountPaid)),make('h2','Cần thanh toán '+money(d.amountDue)));
    if(d.slotId)output.append(link('Đường đến ô '+d.slot+' · Tầng '+d.floor,'/Home/IndoorMap/'+d.parkingLotId+'?slot='+d.slotId));
    if(d.amountDue>0 && dev)output.append(btn('Lấy báo giá 5 phút',async()=>{
        const q=await post('/api/payments/quote',{},false,grant);
        const pay=btn('Thanh toán mô phỏng '+money(q.amount)+' trước '+time(q.until),async()=>{
            await post('/api/payments/demo',{paymentRef:q.paymentRef},false,grant);
            await lookup(grant);
        });
        output.querySelector('button').replaceWith(pay);
    },'btn btn-outline-primary'));
    if(!d.amountDue)output.append(make('p','Hãy tới cổng để nhân viên đối chiếu xe trước khi ra.'));
    output.append(make('p','Quyền xem tối đa 10 phút. Đóng cửa sổ để kết thúc.'));
    content.append(output);
    clearTimeout(clock);
    clock=setTimeout(()=>{if(activeGrant===grant)panel.close()},Math.max(0,grantDeadline-Date.now()));
}
window.addEventListener('pagehide',()=>{if(activeGrant){forget();panel.close();content.replaceChildren()}});
$('find-code').onclick=()=>start(null);$('pay').onclick=()=>start(null,true);
$('source').textContent='Chọn vị trí xe để so sánh các bãi. Chỉ giữ khi còn suất, trong 5 km và 15 phút lái xe.';
let restoreMode;
try{
    const saved=sessionStorage.getItem('parking-search');
    if(saved){
        sessionStorage.removeItem('parking-search');
        const filters=JSON.parse(saved);
        [$('search').value,$('order').value,restoreMode]=filters;
        stay.value=filters[3]??'60';
    }
}catch{}
if(stay.value!=='60')changeStay();
render();if(dev && (!restoreMode || restoreMode==='demo') && pins.some(l=>l.sample))estimate(true);
if(focusId){const lot=lots.find(l=>l.id===focusId);if(lot)selectLot(lot)}
ParkingSync.watch(refresh);
})();
