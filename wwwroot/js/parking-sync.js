// SignalR sends invalidations only. Fetch the authorized snapshot even after reconnecting.
window.ParkingSync=(()=>{
    'use strict';
    function watch(refresh,interval=30000){
        let status=document.getElementById('sync-status');
        if(!status){
            status=document.createElement('div');
            status.id='sync-status';
            status.className='small text-secondary px-3 py-1';
            status.role='status';
            document.querySelector('main').prepend(status);
        }
        const internal=!!status.dataset.dashboard || status.hasAttribute('data-alerts');
        let connection,connected=false,busy=false,queued=false,failed=false,stopped=false;
        let debounce,retry;
        function show(){
            status.hidden=!failed;
            status.textContent=failed?'Chưa cập nhật được dữ liệu.':'';
            status.dataset.mode=failed?'stale':connected?'live':'poll';
        }
        async function load(){
            if(stopped || document.hidden)return;
            if(busy){queued=true;return}
            busy=true;
            try{
                failed=await refresh()===false;
            }catch{failed=true}
            finally{
                show();busy=false;
                if(queued){queued=false;schedule()}
            }
        }
        function schedule(){
            if(!debounce)debounce=setTimeout(()=>{debounce=null;load()},180);
        }
        function disconnected(){
            connected=false;show();
            if(!stopped){schedule();clearTimeout(retry);retry=setTimeout(connect,5000)}
        }
        async function connect(){
            if(stopped || !connection || connection.state!=='Disconnected')return;
            try{
                await connection.start();
                connected=true;show();schedule();
            }catch{disconnected()}
        }
        show();
        if(window.signalR){
            connection=new signalR.HubConnectionBuilder()
                .withUrl(internal?'/live/dashboard':'/live/capacity',{
                    transport:signalR.HttpTransportType.WebSockets,skipNegotiation:true
                }).configureLogging(signalR.LogLevel.None).build();
            connection.on('Changed',schedule);
            connection.onclose(disconnected);
            connect();
        }else load();
        setInterval(load,interval);
        document.addEventListener('visibilitychange',()=>{if(!document.hidden){connect();load()}});
        window.addEventListener('online',()=>{connect();schedule()});
        window.addEventListener('pagehide',()=>{stopped=true;clearTimeout(retry);connection?.stop()});
        window.addEventListener('pageshow',e=>{if(e.persisted){stopped=false;connect();load()}});
    }

    async function dashboard(){
        const {dashboard:role,lot}=document.getElementById('sync-status').dataset;
        const args=new URLSearchParams({role});
        if(lot)args.set('lotId',lot);
        const res=await fetch('/Live/Snapshot?'+args,{cache:'no-store',signal:AbortSignal.timeout(12000)});
        if(res.redirected || [400,401,403,404].includes(res.status)){
            location.replace(location.pathname);
            return false;
        }
        if(!res.ok)return false;
        const data=await res.json();
        const badge=document.getElementById('alert-count');
        if(badge && data.unread!=null){
            badge.textContent=data.unread;
            badge.hidden=!data.unread;
        }
        const money=n=>n.toLocaleString('vi-VN')+'đ';
        const values={...data,parking:data.parking+' xe',paid:data.paid+' xe',inside:data.inside+' xe',
            count:'Tổng lượt: '+data.total,total:data.total+' lượt',
            breakdown:'Đang gửi: '+data.parking+' · Đã trả phí, chờ ra: '+data.paid};
        for(const key of Object.keys(data)){
            if(key.endsWith('Revenue'))values[key]=money(data[key]);
        }
        if(role==='ADMIN'){
            values.adminRevenue='Hôm nay: '+values.todayRevenue+' · Gói (mô phỏng, sổ riêng): '+values.planRevenue;
            if(data.totalBookable!=null)values.adminBookable='Nhận mới: '+data.totalBookable+' suất';
            if(data.totalCap!=null){
                const bNote=data.totalBlocked>0?' · khóa/bận chưa gắn lượt '+data.totalBlocked:'';
                const hNote=data.totalHeld>0?' · giữ '+data.totalHeld:'';
                values.adminCapacity=(data.totalBookable!=null?'Vật lý · Đã dùng ':'Bãi đã duyệt (không gồm tạm đóng) · Đã dùng ')+data.totalUsed+'/'+data.totalCap+' · Còn '+data.totalFree+'/'+data.totalCap+' suất ('+data.totalInside+' xe'+hNote+bNote+')';
            }
        }
        if(role==='OWNER'){
            const states=data.states.filter(s=>!lot || Number(lot)===s.id);
            const cap=states.reduce((n,s)=>n+s.total,0),used=states.reduce((n,s)=>n+s.used,0);
            values.ownerCapacity='Công suất: '+(cap>0?Math.round(100*used/cap):0)+'% ('+used+'/'+cap+' suất)';
        }
        if(role==='STAFF'){
            const state=data.states[0];
            values.held=state.held+' suất';
            const blockedNote = state.blocked > 0 ? ' · khóa/bận chưa gắn lượt ' + state.blocked : '';
            values.occupancy='Đã dùng '+state.used+'/'+state.total+' · '+data.parking+' · '+data.paid+' · giữ '+state.held+blockedNote;
            values.label=state.label;
            document.getElementById('allow-entry').disabled=!state.approved;
            document.getElementById('gate-suspended').hidden=state.approved;
            const gateReason=document.getElementById('gate-suspended-reason');if(gateReason && state.statusReason!=null)gateReason.textContent=state.statusReason;
        }
        for(const el of document.querySelectorAll('[data-stat]')){
            const value=values[el.dataset.stat];
            if(value!=null && el.textContent!==String(value)){
                el.textContent=value;
                // Emphasize real incoming value changes only; no invented count or layout shift.
                if(el.animate && window.matchMedia('(prefers-reduced-motion: no-preference)').matches){
                    el.animate([{backgroundColor:'rgba(67,222,196,0.26)'},{backgroundColor:'rgba(67,222,196,0)'}],{duration:650,easing:'ease-out'});
                }
            }
        }
        for(const state of data.states){
            const card=document.querySelector('[data-live-card="'+state.id+'"]');
            if(!card)continue;
            const badge=card.querySelector('.badge');
            badge.textContent=state.status;
            badge.className='badge '+(state.approved?'bg-success':'bg-warning text-dark');
            const label=document.createElement('strong');
            label.textContent=state.label;
            const blockedNote = state.blocked > 0 ? ' · khóa/bận chưa gắn lượt ' + state.blocked : '';
            const unreachNote = state.unreachable > 0 ? ' · ngoài tuyến ' + state.unreachable : '';
            card.querySelector('[data-capacity]').replaceChildren(label,' · Đã dùng '+state.used+'/'+state.total+' · '+state.inside+' xe · giữ '+state.held+blockedNote+unreachNote);
            card.querySelector('[data-percent]').textContent=state.percent+'%';
            card.querySelector('.progress-bar').style.width=state.percent+'%';
            const map=card.querySelector('a[target="_blank"]');
            if(map)map.hidden=!state.approved;
        }
        const chart=window.Chart?.getChart(role==='ADMIN'?'adminRevenueChart':'revenueChart');
        if(chart && data.chartValues){
            chart.data.labels=data.chartLabels;
            chart.data.datasets[0].data=data.chartValues;
            if(data.chartCounts)chart.data.datasets[1].data=data.chartCounts;
            chart.update('none');
        }
    }
    if(document.querySelector('#sync-status[data-dashboard]'))watch(dashboard);
    return {watch};
})();
