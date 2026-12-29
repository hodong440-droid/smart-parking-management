(()=>{
    const initial=JSON.parse(document.getElementById('initial-capacity').textContent);
    async function refresh(){
        if(document.hidden)return;
        try{
            const response=await fetch('/Home/Capacity',{cache:'no-store'});
            if(!response.ok)throw Error();
            const current=await response.json();
            const changed=current.length!==initial.length || current.some((lot,i)=>
                lot.id!==initial[i].id || lot.revision!==initial[i].revision);
            if(changed){
                const hasDraft=Array.from(document.querySelectorAll('main input:not([type=hidden]):not([type=submit]):not([type=button]),main textarea,main select'))
                    .some(el=>{
                        if(el.disabled || el.readOnly)return false;
                        if(el.tagName==='SELECT'){
                            const hasDefault=Array.from(el.options).some(o=>o.defaultSelected);
                            return hasDefault?Array.from(el.options).some(o=>o.selected!==o.defaultSelected):el.selectedIndex>0;
                        }
                        if(el.type==='checkbox' || el.type==='radio')return el.checked!==el.defaultChecked;
                        return el.value.trim()!==el.defaultValue.trim();
                    });
                const typing=document.activeElement?.matches('input,textarea,select');
                if(hasDraft || typing){
                    let banner=document.getElementById('live-revision-notice');
                    if(!banner){
                        banner=document.createElement('div');
                        banner.id='live-revision-notice';
                        banner.className='alert alert-warning py-2 px-3 small d-flex flex-wrap align-items-center justify-content-between gap-2 m-2';
                        banner.role='status';
                        const msg=document.createElement('span');
                        msg.textContent='Thông tin bãi hoặc giá đã thay đổi. Tải lại trang để cập nhật số liệu mới.';
                        const btn=document.createElement('button');
                        btn.type='button';
                        btn.className='btn btn-sm btn-warning';
                        btn.textContent='Tải lại';
                        btn.onclick=()=>location.reload();
                        banner.append(msg,btn);
                        document.querySelector('main')?.prepend(banner);
                    }
                    return;
                }
                location.reload();
                return;
            }
            document.dispatchEvent(new CustomEvent('capacity-updated',{detail:current}));
            for(const el of document.querySelectorAll('[data-live-open-count]'))el.textContent=current.filter(x=>x.open).length;
            for(const state of current){
                for(const badge of document.querySelectorAll('[data-live-lot="'+state.id+'"]')){
                    badge.textContent=state.label;
                    if(badge.classList.contains('sp-badge')){
                        badge.classList.toggle('sp-badge-ok',state.accepting && state.free>3);
                        badge.classList.toggle('sp-badge-warn',state.accepting && state.free<=3);
                        badge.classList.toggle('sp-badge-err',!state.accepting);
                    }else{
                        badge.classList.toggle('bg-success',state.accepting);
                        badge.classList.toggle('bg-danger',!state.accepting);
                    }
                }
                for(const usedEl of document.querySelectorAll('[data-live-used="'+state.id+'"]')){
                    if(!state.verified){
                        usedEl.textContent='Đang xác minh';
                    }else if(state.suspended||!state.open){
                        const bNote=state.blocked>0?' · khóa/bận chưa gắn lượt '+state.blocked:'';
                        usedEl.textContent='Vật lý: '+state.free+' trống / '+state.used+' đã dùng / '+state.total+bNote+' · Nhận mới: 0';
                    }else{
                        const bNote=state.blocked>0?' · khóa/bận chưa gắn lượt '+state.blocked:'';
                        usedEl.textContent='Đã dùng '+state.used+'/'+state.total+bNote;
                    }
                }
                for(const route of document.querySelectorAll('[data-live-lot-route="'+state.id+'"]'))route.hidden=!state.accepting;
                for(const map of document.querySelectorAll('[data-live-lot-map="'+state.id+'"]'))map.hidden=!state.open;
                for(const cta of document.querySelectorAll('[data-live-lot-cta="'+state.id+'"]')){
                    cta.textContent=state.accepting?'Xem & giữ chỗ':'Xem bãi';
                }
            }
        }catch{
            return false;
        }
    }
    ParkingSync.watch(refresh);
})();
