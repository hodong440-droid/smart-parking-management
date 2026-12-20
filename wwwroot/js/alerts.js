(()=>{
    const byId=id=>document.getElementById(id);
    const form=byId('alert-list'), rows=byId('alert-rows'), filter=byId('only-unread');
    const error=byId('alert-error');
    let alerts=[], generation=0, loaded=false;
    function render(){
        const unread=alerts.filter(a=>!a.isRead).length;
        byId('alert-summary').textContent=unread+' chưa đọc · '+alerts.length+' cảnh báo';
        byId('alert-count').textContent=unread;
        byId('alert-count').hidden=!unread;
        rows.replaceChildren();
        for(const a of alerts){
            if(filter.checked && a.isRead)continue;
            const card=byId('alert-row').content.firstElementChild.cloneNode(true);
            card.dataset.kind=a.kind;
            const title=card.querySelector('strong');
            title.textContent=a.title;
            title.classList.add(a.kind==='low'?'text-bg-warning':'text-bg-danger');
            card.querySelector('span').textContent=a.isRead?'Đã đọc':'Chưa đọc';
            card.querySelector('h2').textContent=a.lot;
            card.querySelector('p').textContent=a.detail;
            const link=form.dataset.target;
            card.querySelector('a').href=link==='/Staff'?link:link+a.lotId;
            const button=card.querySelector('button');
            button.hidden=a.isRead;
            button.addEventListener('click',()=>mark(a,button));
            rows.append(card);
        }
        if(!rows.childElementCount)rows.textContent=alerts.length?'Bạn đã đọc tất cả cảnh báo.':'Các bãi hiện không có cảnh báo.';
    }
    function expired(res){
        if(res.redirected || [401,403].includes(res.status)){
            location.replace('/Alerts');
            return true;
        }
        return false;
    }
    async function load(){
        const ticket=++generation;
        const res=await fetch('/Alerts/Current',{cache:'no-store',signal:AbortSignal.timeout(12000)});
        if(expired(res)||!res.ok)return false;
        const data=await res.json();
        if(ticket!==generation)return;
        if(!loaded || JSON.stringify(data)!==JSON.stringify(alerts)){
            alerts=data;loaded=true;render();
        }
    }
    async function mark(a,button){
        button.disabled=true;
        error.textContent='';
        const body=new FormData(form);
        for(const k of ['kind','lotId','revision'])body.set(k,a[k]);
        try{
            const res=await fetch(form.action,{method:'POST',body,signal:AbortSignal.timeout(12000)});
            if(expired(res))return;
            if([404,409].includes(res.status))error.textContent='Cảnh báo đã thay đổi. Vui lòng kiểm tra lại.';
            else if(!res.ok)throw Error();
            if(await load()===false)throw Error();
        }catch{error.textContent='Chưa xác nhận được trạng thái đã đọc. Vui lòng thử lại.'}
        finally{button.disabled=false}
    }
    filter.addEventListener('change',()=>{if(loaded)render()});
    ParkingSync.watch(load);
})();
