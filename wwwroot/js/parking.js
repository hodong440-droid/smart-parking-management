(()=>{
'use strict';
const $=id=>document.getElementById(id);
const lots=JSON.parse($('lot-data').textContent);
const rules=$('parking').dataset;
const dev=rules.development==='true';
const entryLot=Number(new URLSearchParams(location.search).get('lotId'));
let pinnedLot=entryLot;
const token=$('parking').querySelector('input[name=__RequestVerificationToken]').value;
const panel=$('action-panel'), content=$('panel-content');
const money=n=>n.toLocaleString('vi-VN')+' đ';
const time=t=>new Date(t).toLocaleTimeString('vi-VN',{hour:'2-digit',minute:'2-digit'});
const norm=s=>s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g,'').replaceAll('đ','d');
const make=(tag,text,cls='')=>{const el=document.createElement(tag);el.className=cls;el.textContent=text;return el};
const link=(title,href)=>{const a=make('a',title);a.href=href;return a};
const btn=(title,fn,cls='btn btn-primary')=>{
    const b=make('button',title,cls);b.type='button';
    b.onclick=async()=>{b.disabled=true;$('feedback').textContent='';
        try{await fn()}catch(e){if(b.isConnected)$('feedback').textContent=e instanceof TypeError?'Mất kết nối. Kiểm tra suất hoặc phí trước khi thử lại.':e.message}finally{b.disabled=b.dataset.cooling==="true"}};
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
let mode='browse',locationFields={},generation=0,focusId=entryLot;
let map,markerGroup,userMarker,clock,routeBatch,routeSummary=null,gpsAccuracy=null;
const pins=lots.filter(l=>l.lat!=null && l.lng!=null);
const pinned=new Set(pins);
const byId=new Map(lots.map(l=>[l.id,l]));
const homeMarkers=new Map();
function fitLots(extraPoint=null){
    if(!map || (!pins.length && !extraPoint))return;
    const pts=pins.map(l=>[l.lat,l.lng]);
    if(extraPoint)pts.push(extraPoint);
    map.fitBounds(pts,{padding:[72,42],maxZoom:16,animate:false});
}
if(window.L && window.createStreetLayer){
    map=L.map('parking-map').setView([18.6746,105.688],14);
    ParkingMapPin.mobileDetails(map);
    const notice=make('div','Không tải được nền bản đồ. Bạn vẫn có thể chọn bãi trong danh sách.','map-notice');
    notice.hidden=true;
    notice.setAttribute('role','status');
    $('parking-map').after(notice);
    createStreetLayer(map, unavailable => { notice.hidden = !unavailable; }).addTo(map);
    markerGroup=L.layerGroup().addTo(map);
    fitLots();
    map.on('resize',()=>fitLots(userMarker?[userMarker.getLatLng().lat,userMarker.getLatLng().lng]:null));
    document.getElementById('map-fit').onclick=()=>fitLots(userMarker?[userMarker.getLatLng().lat,userMarker.getLatLng().lng]:null);
}
else {
    const warning=make('div','Chưa tải được bản đồ. Bạn vẫn có thể chọn bãi bên dưới.','map-notice');
    warning.setAttribute('role','status');
    $('parking-map').replaceWith(warning);
}
function selectLot(l){
    focusId=l.id;
    if(map && pinned.has(l)){
        if(!$('map-box').offsetWidth) $('view-map').click();
        if(window.matchMedia('(prefers-reduced-motion: reduce)').matches)map.setView([l.lat,l.lng],16);else map.flyTo([l.lat,l.lng],16,{duration:.55});
    }
    document.querySelectorAll('.sp-lot').forEach(el=>el.classList.toggle('active',el.id==='lot-'+l.id));
}
function depositAvailable(l){return l?.route?.depositAmount>0 && l.route.holdMinutes>0;}
let gpsError='', requestedLot=null;
function reason(l){
    if(l.suspended)return 'Tạm đóng – không nhận xe mới';
    if(!l.open)return 'Đã đóng cửa';
    if(!l.verified)return 'Đang xác minh';
    if(l.free<1)return 'Hết chỗ';
    if(!pinned.has(l))return 'Chưa có tọa độ cổng';
    if(l.sample && !$('demo'))return 'Chưa xác minh vị trí cổng để đặt chỗ.';
    if(!l.route)return l.error || gpsError || (locating?'Đang lấy vị trí xe…':'Chọn vị trí để tính thời gian');
    if(!l.route.minutes)return `Vượt ${rules.maxMeters/1000} km hoặc ${rules.maxSeconds/60} phút lái xe`;
    if(!l.route.open)return 'Sắp dừng nhận xe';
    return '';
}
function bookingNotice(l,status){
    if(!l.open || l.suspended || !l.verified || !l.free)return;
    const targeted=requestedLot===l.id;
    if(!targeted && (mode==='browse' || !status || !l.route && !l.error))return;
    const pending=locating || l.error==='Đang tính lộ trình…';
    if(pending && !targeted)return;
    const message=status || 'Đủ điều kiện đặt chỗ';
    const note=make('div',message,'alert py-2 px-3 mb-0 small '+(pending?'alert-info':status?'alert-warning':'alert-success'));
    note.setAttribute('role','status');
    return note;
}
function locationButton(l){
    if(locating || !l.open || !l.verified || l.free<1 || l.suspended || !pinned.has(l)
        || (l.sample && !$('demo')) || l.error==='Đang tính lộ trình…' || l.route?.open===false)return null;
    const ready=mode==='browse'&&!gpsError;
    const b=make('button',ready?'Đặt chỗ':'Thử lại với GPS',ready?'btn btn-success':'btn btn-outline-primary');
    b.type='button';
    b.onclick=()=>requestGps(l.id);
    return b;
}
const stay=$('stay');
let quoteTimer,quoteRequest,quoteMessage='';
function updateDialogQuote(){
    const result=$('dialog-quote');
    if(!result)return;
    const lot=byId.get(Number(result.dataset.lot));
    result.textContent=quoteMessage || (lot.total==null?'Chưa có giá dự kiến.':
        'Tạm tính '+money(lot.total)+(lot.grace?' · Miễn '+lot.grace+' phút đầu':''));
    if(!quoteMessage && lot.total!=null && lot.route?.depositCredit>0)
        result.append(make('strong','Dự kiến còn trả sau cọc: '+money(Math.max(0,lot.total-lot.route.depositCredit)),'d-block'));
}
function changeStay(){
    clearTimeout(quoteTimer);
    quoteRequest?.abort();
    for(const l of lots)l.total=null;
    const valid=stay.checkValidity();
    quoteMessage=valid?'Đang tính phí…':'Nhập số phút nguyên từ 1 đến '+Number(stay.max).toLocaleString('vi-VN')+'.';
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
    if(routeSummary===null)return {};
    const eligible=list.filter(l=>!reason(l) && l.total!=null);
    if(!eligible.length)return {};
    const fastest=Math.min(...eligible.map(l=>l.route.seconds));
    const nearest=eligible.reduce((a,b)=>a.route.meters<=b.route.meters?a:b);
    eligible.sort((a,b)=>a.total-b.total || a.route.seconds-b.route.seconds || a.route.meters-b.route.meters || a.id-b.id);
    return {nearest,cheapest:eligible[0],best:eligible.find(l=>l.route.seconds<=fastest+300)};
}
function render(){
    const order=$('order');
    for(const option of order.options){
        if(['seconds','meters'].includes(option.value))option.disabled=mode==='browse';
    }
    if(!order.selectedOptions.length || order.selectedOptions[0].disabled)order.value='free';
    const root=$('results'),key=order.value;
    const focused=document.activeElement;
    const activeLot=focused?.closest('.sp-lot')?.id;
    const position=activeLot?[...$(activeLot).querySelectorAll('button,a')].indexOf(focused):-1;
    const compare=(a,b)=>key==='free'?(b.open&&b.verified?b.free:0)-(a.open&&a.verified?a.free:0):key==='price'
        ? (a.total??Infinity)-(b.total??Infinity) || (a.route?.seconds??Infinity)-(b.route?.seconds??Infinity)
        : (a.route?.[key]??Infinity)-(b.route?.[key]??Infinity);
    const words=searchWords(search.value);
    const list=lots.filter(l=>!l.hidden && (!search.value.trim() || words.length>0) && words.every(word=>searchIndex.get(l).includes(word)))
        .sort((a,b)=>Number(a.suspended)-Number(b.suspended) ||
          Number(b.id===pinnedLot)-Number(a.id===pinnedLot) ||
          (key==='price'||key==='free'?0:Number(!!reason(a))-Number(!!reason(b))) || compare(a,b) ||
          (a.route?.meters??Infinity)-(b.route?.meters??Infinity) || b.free-a.free);
    matches=list;
    if(!suggestions.hidden)showMatches();
    const {nearest,cheapest,best}=recommendations(list);
    $('stay-status').textContent=quoteMessage;
    if($('resultCount').textContent!==String(list.length))$('resultCount').textContent=list.length;
    if(routeSummary!==null){
        const unavailable=list.length>0 && !list.some(l=>!reason(l));
        const prefix=routeSummary?routeSummary+' · ':'';
        const summary=!unavailable?routeSummary:prefix+'Chưa có bãi đủ điều kiện giữ suất.';
        if($('source').textContent!==summary)$('source').textContent=summary;
    }
    root.replaceChildren();
    const visibleIds=new Set(list.map(l=>l.id));
    for(const [id,{marker}] of homeMarkers)if(!visibleIds.has(id)){markerGroup.removeLayer(marker);homeMarkers.delete(id);}
    if(!list.length){
        const empty=make('div','','sp-empty-lots');
        empty.setAttribute('role','status');
        const filtered=search.value.trim();
        empty.append(make('strong',filtered?'Không tìm thấy bãi đỗ phù hợp.':'Hiện chưa có bãi đỗ để hiển thị.'));
        if(filtered)empty.append(btn('Xóa từ khóa tìm kiếm',()=>{
            search.value='';
            search.dispatchEvent(new Event('input'));
            search.focus();
        },'btn btn-outline-secondary btn-sm'));
        root.append(empty);
    }
    for(const l of list){
        const article=make('article','','sp-lot'+(focusId===l.id?' active':''));article.id='lot-'+l.id;
        article.dataset.state=ParkingMapPin.status(l)[0];
        const tone=l.suspended||!l.open||!l.free?' muted':l.free<=3?' warn':'';
        const statusText=l.suspended?'Tạm đóng – không nhận xe mới':(!l.open?'Đã đóng cửa':l.label);
        const facts=make('div','','facts'), heading=make('h2',''), status=l.suspended?'Tạm đóng – không nhận xe mới':reason(l);
        heading.append(btn(l.name,()=>selectLot(l),''));
        facts.append(heading,make('span',statusText,'sp-status'+tone));
        const rate=make('div','','facts sp-rate-row');
        const graceInfo=l.grace>0?'Miễn '+l.grace+' phút đầu · ':'';
        rate.append(make('strong',money(l.price)+' / '+l.unit+' phút','sp-mono'),
          make('small',graceInfo+l.hours));
        const info=make('div','','lot-info');
        info.append(facts,make('p',l.address),rate);
        article.append(info);
        if(l.total!=null){
            const quote=make('div','','stay-quote');
            if(stay.valueAsNumber!==l.unit || l.total!==l.price || stay.value!==stay.defaultValue || location.search.includes('minutes='))
                quote.append(make('span','Dự kiến '+stay.valueAsNumber+' phút'),make('strong',money(l.total),'sp-mono'));
            if(l===nearest)quote.append(make('small','Gần nhất'));
            if(l===cheapest)quote.append(make('small','Rẻ nhất'));
            if(l===best){
                const why=make('details','','recommended');
                why.append(make('summary',mode==='demo'?'Gợi ý mẫu':'Gợi ý cho bạn'),make('p','Phí thấp nhất trong nhóm bãi đến nhanh (chênh tối đa 5 phút).'));
                quote.append(why);
            }
            if(quote.childElementCount)article.append(quote);
        }
        if(l.route){
            const bar=make('div','','sp-line');
            bar.append(make('span',(l.route.meters/1000).toLocaleString('vi-VN',{maximumFractionDigits:2})+' km · '+Math.ceil(l.route.seconds/60)+' phút lái xe'),
              make('b',status?'':'Giữ '+(depositAvailable(l)?l.route.holdMinutes:l.route.minutes)+' phút'));
            article.append(bar);
        }
        const notice=dev && bookingNotice(l,status);
        if(notice)article.append(notice);
        const actions=make('div','','facts lot-actions');
        const mapHref='/Home/Map?lotId='+l.id+(mode==='gps'&&locationFields.lat!=null?`#lat=${locationFields.lat}&lng=${locationFields.lng}&accuracy=${gpsAccuracy}`:'');
        if(pinned.has(l) && !l.suspended)actions.append(link('Chỉ đường',mapHref));
        if(l.map && !l.suspended)actions.append(link('Sơ đồ 2D/3D','/Home/IndoorMap/'+l.id));
        if(dev && status){
            const choose=locationButton(l);
            if(choose)actions.append(choose);
        }else if(dev){
            const hold=make('button','Đặt chỗ','btn btn-primary');
            hold.type='button';
            hold.onclick=()=>start(l);
            actions.append(hold);
        }
        article.append(actions);root.append(article);
        if(map && pinned.has(l)){
            const signature=JSON.stringify([l.name,l.address,l.open,l.suspended,l.verified,l.free,l.used,l.totalSlots,l.statusReason,l.price,l.unit,l.route,status,requestedLot,l.map,mapHref]);
            const existing=homeMarkers.get(l.id);
            if(existing?.signature===signature)continue;
            const actions=[];
            if(notice)actions.push(notice.cloneNode(true));
            const choose=dev && status && locationButton(l);
            if(choose)actions.push(choose);
            if(l.open && l.verified && l.free>0 && !l.suspended){
                actions.push(ParkingMapPin.link('Chỉ đường',mapHref));
                if(dev && !status)actions.push(ParkingMapPin.button('Đặt chỗ',()=>start(l)));
            }
            if(l.map && l.open && !l.suspended)actions.push(ParkingMapPin.link('Sơ đồ 2D/3D','/Home/IndoorMap/'+l.id+'?view=3d'));
            if(existing){
                existing.signature=signature;
                existing.marker.setIcon(ParkingMapPin.icon(l)).setPopupContent(ParkingMapPin.popup(l,actions));
            }else{
                const marker=L.marker([l.lat,l.lng],{icon:ParkingMapPin.icon(l),title:l.name,riseOnHover:true}).addTo(markerGroup)
                    .bindPopup(ParkingMapPin.popup(l,actions),{maxWidth:280,autoPanPaddingTopLeft:L.point(15,105),autoPanPaddingBottomRight:L.point(15,25)});
                marker.on('click',()=>{
                    focusId=l.id;
                    document.querySelectorAll('.sp-lot').forEach(el=>el.classList.toggle('active',el.id==='lot-'+l.id));
                });
                homeMarkers.set(l.id,{marker,signature});
            }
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
        if(changed && !panel.open && !$('suggestion-text')?.value && !$('suggestion-email')?.value){
            try{sessionStorage.setItem('parking-search',JSON.stringify([$('search').value,$('order').value,mode,stay.value]))}catch{}
            location.reload();
            return;
        }
        if(changed && data.some(v=>byId.has(v.id) && byId.get(v.id).revision!==v.revision)){
            clearTimeout(quoteTimer);
            quoteRequest?.abort();
            quoteMessage='Thông tin bãi đã đổi. Đóng cửa sổ để xem giá mới.';
            for(const l of lots)l.total=null;
            updateDialogQuote();
        }
        const capacity=new Map(data.map(v=>[v.id,v]));
        const reopened=[];
        let needsRender=changed;
        for(const l of lots){
            const found=capacity.get(l.id);
            if(found && found.revision===l.revision){
                if(!found.accepting && (l.route || l.error)){
                    l.route=null;l.error='';needsRender=true;
                }
                if(found.accepting && !l.accepting && !l.route && pinned.has(l) && (mode==='gps'||mode==='demo'&&l.sample))reopened.push(l);
                const {total:totalSlots,...cap}=found;
                if(l.hidden || l.totalSlots!==totalSlots || Object.keys(cap).some(k=>l[k]!==cap[k])){
                    needsRender=true;
                    Object.assign(l,cap,{totalSlots,hidden:false});
                }
            }
            else Object.assign(l,{free:0,accepting:false,route:null,verified:false,hidden:true,label:'Tạm ngừng nhận xe'});
        }
        if(!needsRender && !reopened.length)return true;
        if(reopened.length && routeSummary!==null){
            const batch=generation;
            for(const lot of reopened){
                if(batch!==generation || version!==refreshVersion)break;
                try{
                    const route=await routeFor(lot,routeBatch.signal);
                    if(batch===generation && version===refreshVersion && lot.accepting){lot.route=route;lot.error=''}
                }catch{
                    if(batch===generation)lot.error='Chưa tính được lộ trình';
                }
            }
        }
    }catch{
        if(version!==refreshVersion)return false;
        for(const l of lots)Object.assign(l,{free:0,accepting:false,verified:false,label:'Đang xác minh'});
        render();return false;
    }
    render();
    return true;
}
let locating=false;
const retryLocation=make('button','Cập nhật vị trí và thử lại','btn btn-outline-primary btn-sm mb-2');
retryLocation.type='button';
retryLocation.hidden=true;
retryLocation.onclick=()=>requestGps();
$('source').after(retryLocation);
function updateModeButtons(){
    const gpsBtn=$('gps'), demoBtn=$('demo');
    if(gpsBtn){
        gpsBtn.lastChild.textContent=locating?' Hủy định vị':mode==='gps'?' Hủy vị trí xe':' Tìm bãi gần tôi';
        gpsBtn.classList.toggle('btn-primary',mode!=='demo');
        gpsBtn.classList.toggle('btn-outline-primary',mode==='demo');
    }
    if(demoBtn){
        demoBtn.lastChild.textContent=' Lộ trình mẫu';
        demoBtn.classList.toggle('btn-primary',mode==='demo');
        demoBtn.classList.toggle('btn-outline-secondary',mode!=='demo');
    }
}
function setUserPin(coords){
    if(!map)return;
    if(userMarker){map.removeLayer(userMarker);userMarker=null}
    if(!coords){
        fitLots()
        return;
    }
    const pt=[coords.latitude,coords.longitude];
    const icon=L.divIcon({className:'sp-current-position-icon',html:'<div class="sp-current-position-dot" aria-label="Vị trí xe"></div>',iconSize:[24,24],iconAnchor:[12,12]});
    userMarker=createOriginMarker(map,pt,ParkingGeo.precise(coords)?'Vị trí xe':'Vị trí ước tính',{icon,accuracy:coords.accuracy});
    fitLots(pt);
}
async function routeFor(l,signal){
    const route=await post('/Booking/Estimate',{lotId:l.id,...locationFields},true,null,signal);
    if(![route.meters,route.seconds,route.minutes].every(n=>Number.isSafeInteger(n) && n>=0)
        || typeof route.open!=='boolean' || route.demo!==locationFields.demo
        || (route.minutes && (route.minutes<10 || route.minutes>20 || route.meters>Number(rules.maxMeters) || route.seconds>Number(rules.maxSeconds))))
        throw Error('Dữ liệu tuyến không hợp lệ. Hãy thử lại.');
    return route;
}
async function estimate(demo,coords,targetId){
    requestedLot=targetId;
    gpsError='';
    routeSummary=null;
    routeBatch?.abort();
    routeBatch=new AbortController();
    $('results').setAttribute('aria-busy','true');
    const {signal}=routeBatch;
    const batch=++generation;
    mode=demo?'demo':'gps';gpsAccuracy=demo?null:coords.accuracy;
    if($('order').value==='free')$('order').value='meters';
    updateModeButtons();
    setUserPin(demo?null:coords);
    locationFields=demo?{demo:true}:{demo:false,lat:coords.latitude,lng:coords.longitude};
    const guide=document.getElementById('choose-origin');
    const precise=demo || ParkingGeo.precise(coords);
    guide.hidden=precise;
    guide.href=demo?'/Home/Map':'/Home/Map#lat='+coords.latitude+'&lng='+coords.longitude+(Number.isFinite(coords.accuracy)?'&accuracy='+coords.accuracy:'');
    $('source').textContent=demo?'':precise?`GPS ±${Math.ceil(coords.accuracy)} m`:ParkingGeo.warning(coords);
    for(const l of lots){l.route=null;l.error='Đang tính lộ trình…'}
    const queue=pins.filter(l=>!l.hidden && !l.suspended && l.open && l.verified && l.free>0 && (!l.sample || $('demo')));
    // Straight-line distance is only a priority hint, never a basis for a hold.
    if(!demo){
        const cos=Math.cos(coords.latitude*Math.PI/180);
        const distance=l=>Math.hypot(l.lat-coords.latitude,(l.lng-coords.longitude)*cos);
        queue.sort((a,b)=>distance(a)-distance(b));
        if(targetId)queue.sort((a,b)=>Number(b.id===targetId)-Number(a.id===targetId));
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
            l.route=route;l.error='';
        }catch(e){
            if(signal.aborted)return;
            l.error=e instanceof TypeError?'Mất kết nối. Kiểm tra mạng và thử lại.':e.message;
        }
        render();
        if(dev && l.id===targetId && !panel.open && !reason(l))start(l);
    }
    if(batch!==generation)return;
    $('results').setAttribute('aria-busy','false');
    routeSummary=source;
    retryLocation.hidden=demo;
    render();
    if(targetId && !panel.open)$('lot-'+targetId)?.querySelector('.alert')?.scrollIntoView({block:'center'});
}
function requestVehicleLocation(onSuccess,onError,requestId){
    if(!navigator.geolocation){onError({code:0});return}
    navigator.geolocation.getCurrentPosition(onSuccess,err=>{
        if(requestId!==generation)return;
        if(locating && mode==='browse' && err && (err.code===2 || err.code===3)){
            navigator.geolocation.getCurrentPosition(onSuccess,onError,{enableHighAccuracy:false,timeout:12000,maximumAge:0});
            return;
        }
        onError(err);
    },{enableHighAccuracy:true,timeout:8000,maximumAge:0});
}
function clearLocation(){
    $('results').setAttribute('aria-busy','false');
    requestedLot=null;
    gpsError='';
    locating=false;
    retryLocation.hidden=true;
    $('source').textContent='';
    routeSummary=null;
    routeBatch?.abort();
    ++generation;
    mode='browse';locationFields={};gpsAccuracy=null;document.getElementById('choose-origin').hidden=true;
    updateModeButtons();
    setUserPin(null);
    for(const l of lots){l.route=null;l.error=''}
    render();
}
$('gps').onclick=()=>{
    if(locating || mode==='gps')clearLocation();
    else requestGps();
};
function requestGps(targetId){
    clearLocation();
    requestedLot=targetId;
    pinnedLot=targetId;
    const reqBatch=generation;
    const fail=err=>{
        if(reqBatch!==generation)return;
        retryLocation.hidden=false;
        locating=false;updateModeButtons();const guide=document.getElementById("choose-origin");guide.hidden=false;guide.href="/Home/Map";
        if(err?.code===1){
            $('source').textContent='Đã chặn vị trí. Cho phép truy cập vị trí rồi thử lại.';
        }else if(err?.code===2){
            $('source').textContent='Chưa xác định được vị trí. Kiểm tra GPS và kết nối mạng.';
        }else if(err?.code===3){
            $('source').textContent='Quá thời gian chờ định vị. Vui lòng thử lại.';
        }else{
            $('source').textContent='Trình duyệt không hỗ trợ GPS.';
        }
        gpsError=$('source').textContent;
        render();
        if(targetId)$('lot-'+targetId)?.querySelector('.alert')?.scrollIntoView({block:'center'});
    };
    locating=true;updateModeButtons();
    render();
    $('source').textContent='Đang lấy vị trí xe để tính đường đến bãi…';
    requestVehicleLocation(p=>{
        if(reqBatch!==generation)return;
        locating=false;updateModeButtons();
        if(!Number.isFinite(p.coords?.latitude)||!Number.isFinite(p.coords?.longitude)||Math.abs(p.coords.latitude)>90||Math.abs(p.coords.longitude)>180){
            fail({code:2});return;
        }

        estimate(false,p.coords,targetId);
    },fail,reqBatch);
};
if($('demo'))$('demo').onclick=()=>{
    locating=false;
    estimate(true);
};
const search=$('search'),suggestions=$('lot-suggestions'),options=$('lot-options');
const searchWords=value=>norm(value).split(/[^a-z0-9]+/).filter(Boolean);
const searchIndex=new Map(lots.map(l=>[l,searchWords(l.name+' '+l.address).join(' ')]));
let matches=[],highlighted=-1;
function closeMatches(){
    suggestions.hidden=true;
    search.setAttribute('aria-expanded','false');
    search.removeAttribute('aria-activedescendant');
    highlighted=-1;
}
function highlight(index){
    highlighted=index;
    for(const [i,item] of Array.from(options.children).entries())
        item.setAttribute('aria-selected',String(i===index));
    const item=options.children[index];
    if(item){
        search.setAttribute('aria-activedescendant',item.id);
        item.scrollIntoView({block:'nearest'});
    }else search.removeAttribute('aria-activedescendant');
}
function chooseLot(lot){
    closeMatches();
    search.value=lot.name;
    render();
    selectLot(lot);
    $('lot-'+lot.id)?.querySelector('h2 button')?.focus({preventScroll:true});
    $('lot-'+lot.id)?.scrollIntoView({block:'nearest'});
}
function showMatches(){
    if(!matches.length || !search.value.trim() || document.activeElement!==search)return closeMatches();
    const active=options.children[highlighted]?.id;
    options.replaceChildren();
    for(const lot of matches){
        const item=make('div','');
        item.id='suggestion-'+lot.id;
        item.setAttribute('role','option');
        item.append(make('strong',lot.name),make('span',lot.address));
        item.onclick=()=>chooseLot(lot);
        options.append(item);
    }
    suggestions.hidden=false;
    search.setAttribute('aria-expanded','true');
    highlight(active?matches.findIndex(l=>'suggestion-'+l.id===active):-1);
}
search.oninput=()=>{pinnedLot=null;closeMatches();focusId=0;render();showMatches()};
search.onfocus=showMatches;
search.onclick=showMatches;
search.onblur=closeMatches;
options.onmousedown=e=>e.preventDefault();
search.onkeydown=e=>{
    if(e.key==='Escape' && !suggestions.hidden){e.preventDefault();closeMatches();return}
    if(e.key==='Enter' && highlighted>=0){e.preventDefault();chooseLot(matches[highlighted]);return}
    if(!['ArrowDown','ArrowUp'].includes(e.key)||!search.value.trim())return;
    e.preventDefault();
    if(suggestions.hidden)showMatches();
    if(matches.length)highlight(e.key==='ArrowDown'?(highlighted+1)%matches.length:
        highlighted<=0?matches.length-1:highlighted-1);
};
$('tim-bai').onsubmit=e=>{
    closeMatches();
    e.preventDefault();render();$('bai-do').focus();
};
const viewMap=$('view-map');
viewMap.onclick=()=>{
    const visible=$('map-box').classList.toggle('show-map');
    viewMap.textContent=visible?'Ẩn bản đồ':'Xem bản đồ';
    viewMap.setAttribute('aria-expanded',String(visible));
    if(visible && map){map.invalidateSize();fitLots(userMarker?.getLatLng())}
};
if(map)new ResizeObserver(()=>map.invalidateSize()).observe($('parking-map'));
$('order').onchange=()=>{pinnedLot=null;render()};
const cooldowns=new Map();
let otpTimer,paymentTimer;
function open(title){
    clearTimeout(paymentTimer);
    clearInterval(otpTimer);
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
    clearTimeout(paymentTimer);
    forget();clearInterval(clock);clearInterval(otpTimer);content.replaceChildren();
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
    const candidates=lots.filter(l=>l!==original && !l.hidden && l.accepting && pinned.has(l) && (!request.demo || l.sample))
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
    status.textContent='Chưa giữ suất mới. Chọn bãi rồi nhận OTP mới. Hai lần gửi mã cách nhau ít nhất '+rules.resendSeconds+' giây.';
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
    open(fees?'Tra phí và thanh toán':l?'Đặt chỗ':'Tìm suất đã đặt');
    if(fees)content.append(make('p','Dùng số điện thoại của lượt gửi. Nếu chưa đăng ký số, thanh toán tại cổng.'));
    if(l)content.append(make('strong',l.name));
    const deposit=depositAvailable(l)?money(l.route.depositAmount):null;
    if(l){
        const minutes=field('Thời gian dự kiến (phút)','60','number');
        minutes.min=stay.min;minutes.max=stay.max;minutes.value=stay.value;
        const result=make('p','');
        result.id='dialog-quote';result.dataset.lot=l.id;result.role='status';
        minutes.oninput=()=>{stay.value=minutes.value;changeStay()};
        content.append(result);updateDialogQuote();
    }
    const plate=(l||fees)?field('Biển số ô tô','37A12345'):null;
    if(plate)plate.addEventListener('blur',()=>{
        if(!ParkingInputs.plate(plate.value))plate.value=plate.value.toUpperCase().replace(/[ .-]/g,'').replace(/^(...)(...)(..)$/, '$1-$2.$3');
    });
    const phone=field('Số điện thoại','Số di động 10 chữ số','tel');
    phone.autocomplete='tel';
    if(details){plate.value=details.plate;phone.value=details.phone}
    const checkPlate=plate ? ParkingInputs.bind(plate,ParkingInputs.plate) : ()=>true;
    const checkPhone=ParkingInputs.bind(phone,ParkingInputs.phone);
    function validDetails(){
        if(l && !stay.checkValidity()){content.querySelector('input[type="number"]').reportValidity();return false}
        if(!checkPlate()){plate.focus();return false}
        if(!checkPhone()){phone.focus();return false}
        return true;
    }
    (plate||phone).focus();
    const id=crypto.randomUUID();
    const values=()=>({requestId:id,recover:!l,phone:phone.value.trim(),plate:plate?.value.trim(),lotId:l?.id||0,revision:l?.revision,minutes:l?.route?.minutes||0,depositConfirmed:depositAvailable(l),...locationFields});
    const hint=make('p','','alert alert-info mb-0');hint.hidden=true;
    const phoneKey=()=>phone.value.replace(/[ .-]/g,'').replace(/^\+84/,'0');
    function updateResend(){
        const remaining=Math.ceil(((cooldowns.get(phoneKey())||0)-Date.now())/1000);
        send.dataset.cooling=String(remaining>0);
        send.disabled=remaining>0;
        send.textContent=remaining>0?'Gửi lại sau '+remaining+' giây':hint.hidden?'Nhận OTP':'Gửi lại OTP';
        if(remaining<=0)clearInterval(otpTimer);
    }
    function resetCooldown(){
        clearInterval(otpTimer);
        updateResend();
        if(send.disabled)otpTimer=setInterval(updateResend,1000);
    }
    const send=btn('Nhận OTP',async()=>{
        if(!validDetails())return;
        const request=values();
        const data=await post(fees?'/api/public/otp':'/Booking/Otp',request,true);
        if(!send.isConnected || phone.value.trim()!==request.phone || plate?.value.trim()!==request.plate)return;
        hint.hidden=false;
        pin.value='';
        pin.parentElement.hidden=action.hidden=false;
        if(terms)terms.hidden=false;
        const key=phoneKey();
        setTimeout(()=>cooldowns.delete(key),rules.resendSeconds*1000);
        cooldowns.set(key,Date.now()+rules.resendSeconds*1000);
        resetCooldown();
        hint.textContent=data.demoPin?'OTP mô phỏng · '+data.demoPin+' · Không gửi SMS':'Đã gửi OTP.';
        action.disabled=false;pin.focus();
    },'btn btn-outline-primary');
    content.append(send,hint);
    resetCooldown();
    const pin=field('OTP · hiệu lực '+rules.otpMinutes+' phút','6 chữ số');
    pin.inputMode='numeric';pin.autocomplete='one-time-code';pin.parentElement.hidden=true;
    const terms=deposit?make('p','Cọc mô phỏng '+deposit+' · Giữ '+l.route.holdMinutes+' phút. Cọc được trừ vào phí, hoàn khi hủy trước hạn hoặc bãi tạm đóng. Quá hạn không đến sẽ mất cọc.','small mb-0'):null;
    if(terms){terms.hidden=true;content.append(terms)}
    const checkPin=ParkingInputs.bind(pin,ParkingInputs.otp);
    const action=btn(fees?'Xác minh và xem phí':l?(deposit?'Xác nhận giữ chỗ và cọc '+deposit:'Xác nhận giữ chỗ'):'Xem suất của tôi',async()=>{
        if(!validDetails())return;
        if(!checkPin()){pin.focus();return}
        if(fees){
            const data=await post('/api/public/verify',{...values(),pin:pin.value.trim()},true);
            if(!panel.open||!action.isConnected)return;
            activeGrant=data.grant;grantDeadline=Date.now()+rules.viewMinutes*60000;
            await lookup(activeGrant);
            return;
        }
        const request={...values(),pin:pin.value.trim()};
        const controls=[phone,plate,pin,send].filter(el=>el && !el.disabled);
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
    action.hidden=action.disabled=true;content.append(action);
    for(const input of [phone,plate].filter(Boolean)){
        input.addEventListener('input',()=>{
            action.disabled=true;hint.hidden=true;pin.value='';
            pin.parentElement.hidden=action.hidden=true;
            if(terms)terms.hidden=true;
            resetCooldown();
        });
    }
}
function receipts(rows){
    open('Thông tin đặt chỗ');
    const tickers=[];
    for(const r of rows){
        const box=make('div','','sp-ticket');
        if(r.depositAmount>0){
            const states={HELD:'Đã cọc mô phỏng',APPLIED:'Đã trừ vào phí gửi',REFUNDED:'Đã hoàn cọc mô phỏng',FORFEITED:'Quá hạn · mất cọc mô phỏng'};
            const info=make('p',(states[r.depositStatus]||'Tiền cọc')+' · '+money(r.depositAmount));
            box.append(info);
            if(r.depositCredit>0)box.append(make('p','Đã trừ '+money(r.depositCredit)));
            if(r.depositRefund>0)box.append(make('p','Đã hoàn '+money(r.depositRefund)));
        }
        if(!['HELD','ARRIVED'].includes(r.status)){
            box.prepend(make('strong',r.lot),make('p',r.plate+' · '+(r.status==='USED'?'Đã vào bãi':r.status==='CANCELLED'?'Đã hủy':'Đã hết hạn')));
            content.append(box);
            continue;
        }
        const qr=make('img','');qr.src=r.qr;qr.width=150;qr.alt='QR đặt chỗ';
        const save=link('Lưu QR',r.qr);save.download='smartparking.png';
        box.append(make('strong',r.lot),make('p',r.plate+' · Mã đặt chỗ'),qr,make('code',r.code),save);
        if(r.suspended)box.append(make('p','Bãi đang tạm ngừng nhận xe mới'+(r.lotReason?' ('+r.lotReason+')':'')+(r.status==='ARRIVED'?'. Liên hệ nhân viên tại cổng.':'. Bạn có thể hủy suất hoặc liên hệ nhân viên tại cổng.'),'alert alert-warning py-2 px-3 small mb-0'));
        if(r.status==='ARRIVED')box.append(make('p','Đã đến cổng · Chờ nhân viên xác nhận'));
        else{
            const remaining=make('strong','');
            const cancel=btn('Hủy suất',async()=>{
                if(!confirm(r.depositAmount>0?'Hủy suất đang giữ? Nếu còn hạn, hệ thống hoàn cọc mô phỏng.':'Trả lại suất đang giữ?'))return;
                const result=await post('/Booking/Cancel',{code:r.code});
                box.replaceChildren(make('p',result.message));refresh();
            },'btn btn-outline-danger');
            box.append(remaining,cancel);
            tickers.push(()=>{
                const s=Math.max(0,Math.ceil((Date.parse(r.expires)-Date.now())/1000));
                remaining.textContent=s?'Đến trước '+time(r.expires)+' · Còn '+Math.floor(s/60)+' phút '+s%60+' giây':'Đã hết thời gian giữ';
                cancel.hidden=!s;
                if(!s && r.depositStatus==='HELD')remaining.textContent+=' · Quá hạn không đến, cọc không hoàn';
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
        make('small',money(d.pricePerUnit)+' / '+d.unitMinutes+' phút'+
            (d.graceMinutes>0?(d.pricingVersion>=1?' · Miễn ':' · Tính từ lúc vào nếu quá ')+d.graceMinutes+' phút':'')+
            (d.maxDailyPrice?' · Trần '+money(d.maxDailyPrice)+'/24h':'')));
    const line=(label,amount)=>{
        const row=make('div','','d-flex justify-content-between gap-2');
        row.append(make('span',label),make('strong',money(amount)));
        output.append(row);
    };
    line('Tổng phí gửi xe',d.amountPaid+d.amountDue);
    if(d.depositCredit>0)line('Đã trừ từ tiền cọc',d.depositCredit);
    if(d.amountPaid>d.depositCredit)line('Đã trả ngoài cọc',d.amountPaid-d.depositCredit);
    output.append(make('h2','Cần thanh toán '+money(d.amountDue),'sp-h2 border-top pt-2'));
    if(d.slotId && d.lotSuspended)output.append(make('p','Ô '+d.slot+(d.outdoorSingleLevel?'':' · Tầng '+d.floor)));
    if(d.slotId && !d.lotSuspended)output.append(link((d.outdoorSingleLevel?'Ô đã xác nhận ':'Đường đến ô ')+d.slot+(d.outdoorSingleLevel?'':' · Tầng '+d.floor),'/Home/IndoorMap/'+d.parkingLotId+'?slot='+d.slotId));
    if(d.amountDue>0 && dev)output.append(btn('Lấy báo giá '+rules.quoteMinutes+' phút',async()=>{
        const q=await post('/api/payments/quote',{},false,grant);
        if(!panel.open || activeGrant!==grant || !output.isConnected)return;
        if(q.amount!==d.amountDue){
            await lookup(grant);
            if(activeGrant===grant)$('feedback').textContent='Phí đã thay đổi. Vui lòng kiểm tra lại số tiền.';
            return;
        }
        const pay=btn('Thanh toán mô phỏng '+money(q.amount)+' trước '+time(q.until),async()=>{
            await post('/api/payments/demo',{paymentRef:q.paymentRef},false,grant);
            await lookup(grant);
        });
        output.querySelector('button').replaceWith(pay);
        paymentTimer=setTimeout(()=>{
            if(!pay.isConnected || activeGrant!==grant)return;
            pay.replaceWith(btn('Báo giá hết hạn · Cập nhật phí',()=>lookup(grant),'btn btn-outline-primary'));
        },Math.max(0,new Date(q.until).getTime()-Date.now()));
    },'btn btn-outline-primary'));
    if(!d.amountDue)output.append(make('p',d.exitUntil?
        'Ra cổng trước '+new Date(d.exitUntil).toLocaleString('vi-VN')+' để tránh phát sinh thêm phí.':
        'Hãy tới cổng để nhân viên đối chiếu xe trước khi ra.','alert alert-success mb-0'));
    content.append(output);
    clearTimeout(clock);
    clock=setTimeout(()=>{if(activeGrant===grant)panel.close()},Math.max(0,grantDeadline-Date.now()));
}
window.addEventListener('pagehide',()=>{if(activeGrant){forget();panel.close();content.replaceChildren()}});
$('find-code').onclick=()=>start(null);$('pay').onclick=()=>start(null,true);


try{
    const saved=sessionStorage.getItem('parking-search');
    if(saved){
        sessionStorage.removeItem('parking-search');
        const filters=JSON.parse(saved);
        [$('search').value,$('order').value]=filters;
        stay.value=filters[3]??'60';
    }
}catch{}
if(stay.value!==stay.defaultValue)changeStay();
render();
if(focusId && map && $('map-box').offsetWidth){
    const selected=pins.find(l=>l.id===focusId);
    if(selected)map.setView([selected.lat,selected.lng],16);
}
const initPanel=new URLSearchParams(location.search).get('panel');
if(initPanel==='lookup')start(null);
else if(initPanel==='pay')start(null,true);
ParkingSync.watch(refresh);
})();
