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
            if(changed){location.reload();return}
            document.dispatchEvent(new CustomEvent('capacity-updated',{detail:current}));
            for(const state of current){
                for(const badge of document.querySelectorAll('[data-live-lot="'+state.id+'"]')){
                    badge.textContent=state.label;
                    badge.classList.toggle('bg-success',state.accepting);
                    badge.classList.toggle('bg-danger',!state.accepting);
                }
            }
            document.getElementById('catalog-warning')?.remove();
        }catch{
            if(document.getElementById('catalog-warning'))return;
            const warning=document.createElement('div');
            warning.id='catalog-warning';
            warning.className='alert alert-warning';
            warning.role='status';
            warning.textContent='Mất kết nối. Thông tin bãi có thể chưa cập nhật.';
            document.querySelector('main').prepend(warning);
        }
    }
    setInterval(refresh,30000);
    document.addEventListener('visibilitychange',refresh);
})();
