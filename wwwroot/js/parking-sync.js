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
        let connection,connected=false,last='',busy=false,queued=false,failed=false,stopped=false;
        let debounce,retry;
        function show(){
            const mode=failed?'Chưa cập nhật được dữ liệu':connected?'Trực tuyến':'Đang kiểm tra định kỳ';
            status.textContent=mode+(last?' · Đồng bộ gần nhất '+last:'');
            status.dataset.mode=failed?'stale':connected?'live':'poll';
        }
        async function load(){
            if(stopped || document.hidden)return;
            if(busy){queued=true;return}
            busy=true;
            try{
                failed=await refresh()===false;
                if(!failed)last=new Date().toLocaleTimeString('vi-VN');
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
            breakdown:'Đang gửi: '+data.parking+' · PAID chờ ra: '+data.paid};
        for(const key of Object.keys(data)){
            if(key.endsWith('Revenue'))values[key]=money(data[key]);
        }
        if(role==='ADMIN')values.adminRevenue='Hôm nay: '+values.todayRevenue+' · Gói (sổ riêng): '+values.planRevenue;
        if(role==='STAFF'){
            const state=data.states[0];
            values.held=state.held+' suất';
            values.occupancy=state.inside+' xe trong bãi · '+values.held+' giữ';
            values.label=state.label;
            document.getElementById('allow-entry').disabled=!state.approved;
            document.getElementById('gate-suspended').hidden=state.approved;
        }
        for(const el of document.querySelectorAll('[data-stat]')){
            const value=values[el.dataset.stat];
            if(value!=null)el.textContent=value;
        }
        for(const state of data.states){
            const card=document.querySelector('[data-live-card="'+state.id+'"]');
            if(!card)continue;
            const badge=card.querySelector('.badge');
            badge.textContent=state.status;
            badge.className='badge '+(state.approved?'bg-success':'bg-warning text-dark');
            const label=document.createElement('strong');
            label.textContent=state.label;
            card.querySelector('[data-capacity]').replaceChildren(label,' · '+state.inside+' xe · giữ '+state.held+' · ngoài tuyến '+state.unreachable);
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
