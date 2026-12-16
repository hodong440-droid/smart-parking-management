function setLotHours(form, hours) {
    const [from,to] = hours.split('-').map(v=>v.trim());
    const allDay = hours === '24/7';
    form.querySelector('.all-day').checked = allDay;
    form.querySelector('.from').value = allDay ? '06:00' : from;
    form.querySelector('.to').value = allDay ? '23:00' : to || '';
    form.elements.confirmFree.checked = false;
}
for (const block of document.querySelectorAll('.lot-hours')) {
    const form=block.closest('form'), fields=form.elements;
    const allDay=block.querySelector('.all-day'), from=block.querySelector('.from'), to=block.querySelector('.to');
    const message=block.querySelector('[role=alert]');
    const free=fields.confirmFree;
    function validate() {
        from.disabled=to.disabled=allDay.checked;
        to.setCustomValidity(!allDay.checked && from.value===to.value ? 'Giờ đóng phải khác giờ mở. Nếu mở cả ngày hãy chọn 24/7.' : '');
        fields.openHours.value=allDay.checked?'24/7':from.value+' - '+to.value;
        const zero=fields.pricePerUnit.valueAsNumber===0;
        free.parentElement.hidden=!zero;
        free.required=zero;
        if(!zero)free.checked=false;
        const bad=form.querySelector('input:invalid');
        message.textContent=bad===free?'Cần xác nhận miễn phí.':bad?.validationMessage||'';
    }
    form.addEventListener('input',validate);
    form.addEventListener('change',validate);
    form.closest('.modal').addEventListener('show.bs.modal',()=>{
        validate();
        message.textContent='';
    });
    form.addEventListener('submit',async e=>{
        e.preventDefault();
        validate();
        if(!form.reportValidity())return;
        const submit=form.querySelector('[type=submit]')||e.submitter;
        if(submit?.disabled)return;
        if(submit)submit.disabled=true;
        try{
            const response=await fetch(form.action,{method:'POST',body:new FormData(form),headers:{Accept:'application/json','X-Lot-Form':'1'}});
            if(response.redirected){location.assign(response.url);return}
            const data=await response.json();
            if(response.ok && data.redirect)location.assign(data.redirect);
            else message.textContent=data.message||'Kiểm tra lại thông tin bãi.';
        }catch{message.textContent='Chưa nhận được phản hồi. Hãy kiểm tra danh sách bãi trước khi gửi lại.'}
        finally{if(submit)submit.disabled=false}
    });
}
