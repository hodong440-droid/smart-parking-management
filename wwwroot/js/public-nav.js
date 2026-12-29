(()=>{
    const menu=document.getElementById('menu-toggle'), links=document.getElementById('site-links');
    function show(open){
        links.classList.toggle('expanded',open);
        menu.setAttribute('aria-expanded',String(open));
    }
    menu.onclick=()=>show(!links.classList.contains('expanded'));
    document.addEventListener('click',e=>{if(!menu.contains(e.target))show(false)});
    document.addEventListener('keydown',e=>{
        if(e.key==='Escape'&&links.classList.contains('expanded')){show(false);menu.focus()}
    });
    document.querySelectorAll('.customer-dock [data-panel]').forEach(link=>{
        link.onclick=event=>{
            const button=document.getElementById(link.dataset.panel);
            if(!button || event.ctrlKey || event.metaKey || event.shiftKey)return;
            event.preventDefault();
            button.click();
        };
    });
    const toggle=document.getElementById('phone-view');
    if(!toggle)return;
    function phone(enable){
        document.body.classList.toggle('phone-preview',enable);
        toggle.setAttribute('aria-pressed',String(enable));
        toggle.title=enable?'Trở lại giao diện máy tính':'Giao diện điện thoại';
        toggle.setAttribute('aria-label',toggle.title);
        toggle.querySelector('i').className=enable?'bi bi-display':'bi bi-phone';
        toggle.querySelector('span').textContent=enable?'Máy tính':'Điện thoại';
        try{sessionStorage.setItem('sp-phone',enable?'1':'0')}catch{}
        requestAnimationFrame(()=>window.dispatchEvent(new Event('resize')));
    }
    toggle.onclick=()=>phone(!document.body.classList.contains('phone-preview'));
    try{phone(sessionStorage.getItem('sp-phone')==='1')}catch{phone(false)}
})();
