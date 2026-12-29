(()=>{
    const modal=document.getElementById('suggestion-modal');
    const form=document.getElementById('suggestion-form');
    const text=form.elements.message;
    const status=document.getElementById('suggestion-status');
    const success=document.getElementById('suggestion-success');
    const options=document.getElementById('suggestion-options');
    const send=document.getElementById('suggestion-send');
    const {recipient,subject}=form.dataset;
    modal.addEventListener('shown.bs.modal',()=>{if(!form.hidden)text.focus()});
    modal.addEventListener('hidden.bs.modal',()=>{
        if(!success.hidden){
            success.hidden=true;
            form.hidden=false;
            options.hidden=!!send;
        }
    });
    form.addEventListener('submit',async event=>{
        event.preventDefault();
        if(send?.disabled)return;
        status.textContent='';
        const body=text.value.trim();
        if(!body){status.textContent='Vui lòng nhập nội dung góp ý.';text.focus();return}
        const action=event.submitter?.value;
        if(action==='mail'){
            location.href='mailto:'+recipient+'?subject='+encodeURIComponent(subject)+'&body='+encodeURIComponent(body);
            return;
        }
        if(action==='gmail'||!send){
            const url=new URL('https://mail.google.com/mail/');
            url.search=new URLSearchParams({view:'cm',fs:'1',to:recipient,su:subject,body});
            window.open(url.href,'_blank','noopener,noreferrer');
            return;
        }
        const data=new FormData(form);
        send.disabled=true;
        send.textContent='Đang gửi…';
        text.readOnly=form.elements.replyTo.readOnly=true;
        options.hidden=true;
        try{
            const response=await fetch(form.action,{method:'POST',body:data});
            const result=await response.json().catch(()=>null);
            if(response.ok && result?.sent){
                form.reset();
                form.hidden=true;
                success.hidden=false;
            }else if(response.status===400){
                status.textContent=result?.message||'Phiên đã hết hạn. Hãy sao chép góp ý trước khi tải lại trang.';
            }else if(response.status===429){
                status.textContent='Bạn đã gửi nhiều lần. Vui lòng thử lại sau.';
            }else throw new Error();
        }catch{
            status.textContent='Chưa xác nhận được kết quả gửi. Bạn có thể dùng email bên dưới.';
            options.hidden=false;
        }finally{
            text.readOnly=form.elements.replyTo.readOnly=false;
            send.disabled=false;
            send.textContent='Gửi góp ý';
        }
    });
})();
