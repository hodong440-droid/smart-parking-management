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
        }catch{
            return false;
        }
    }
    ParkingSync.watch(refresh);
})();
