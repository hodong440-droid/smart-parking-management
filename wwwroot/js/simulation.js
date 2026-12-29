(()=>{
    const el=id=>document.getElementById(id);
    const form=el('playback'), lot=el('sample-lot'), speed=el('speed'), button=el('play');
    const fields=form.querySelector('fieldset'), error=el('play-error');
    const scenario=el('scenario');
    const feeHelp='Chọn ×10 để chuyển nhanh đến bước thu phí. Nhân viên kiểm tra xe ra, xác nhận đã thu rồi quản trị viên chọn Tiếp tục.';
    const hints={
        hour1:feeHelp,hour3:feeHelp,hour24:feeHelp,
        expired:'Giữ một suất có cọc rồi chuyển đến thời điểm quá hạn. Kiểm tra cọc và số suất được trả lại.',
        full:'Nhận xe đến khi hết chỗ. Chọn Khôi phục lần này để trả lại các suất mẫu.',
        basic:'Ba xe vào rồi lần lượt rời bãi. Cần ít nhất ba chỗ trống.',
        peak:'Tối đa 10 xe lần lượt vào và ra.',
        last:'Hai khách tranh suất cuối. Bãi cần mở thêm ít nhất 10 phút.',
        ocr:'Biển OCR lúc ra khác lúc vào. Cần xác nhận thủ công.',
        lock:'Một xe vào, bãi tạm khóa, xe ra rồi bãi mở lại. Chỉ chạy khi không có suất đang giữ.'
    };
    const help=()=>{el('scenario-help').textContent=hints[scenario.value]};
    scenario.addEventListener('change',()=>{feedback='';error.textContent='';help()});
    help();
    const labels={idle:'Sẵn sàng',running:'Đang chạy',paused:'Tạm dừng',review:'Chờ đối chiếu',done:'Hoàn tất'};
    let current, busy=false, version=0, feedback='';
    const restore=el('restore-form'), runId=el('restore-id'), result=el('restore-result');
    function changedRun(){
        restore.elements.confirmed.checked=false;
        result.textContent='';
    }
    runId.addEventListener('input',changedRun);
    el('use-current').onclick=()=>{runId.value=current?.total?current.run:'';changedRun()};
    el('restore-current').onclick=()=>{
        el('restore-box').open=true;
        el('use-current').click();
        restore.elements.confirmed.focus();
        restore.scrollIntoView({block:'center'});
    };
    restore.addEventListener('submit',async event=>{
        event.preventDefault();
        if(busy)return;
        busy=true;version++;
        const body=new FormData(restore);
        fields.disabled=true;
        const submit=restore.querySelector('[type=submit]');
        submit.disabled=true;
        result.textContent='Đang kiểm tra dữ liệu mẫu…';
        try{
            const response=await fetch(restore.action,{method:'POST',body,signal:AbortSignal.timeout(15000)});
            if(response.redirected || !response.ok){
                result.textContent=response.status===409?await response.text():'Không thể khôi phục. Kiểm tra mã và quyền quản trị.';
                return;
            }
            const data=await response.json();
            restore.reset();
            feedback='';
            result.textContent='Đã khôi phục '+data.sessions+' lượt, '+data.holds+' suất và '+data.payments+' giao dịch mẫu ('+data.amount.toLocaleString('vi-VN')+'đ).';
        }catch{result.textContent='Chưa xác nhận được kết quả. Kiểm tra nhật ký trước khi thử lại.'}
        finally{busy=false;submit.disabled=false;request()}
    });
    const active=s=>['running','paused','review'].includes(s?.state);
    function render(s){
        fields.disabled=false;
        const locked=active(s);
        lot.disabled=locked;
        scenario.disabled=locked;
        speed.disabled=s.state==='review';
        if(locked || s.run!==current?.run && s.state==='done'){
            lot.value=String(s.lotId);
            speed.value=String(s.speed);
            scenario.value=s.scenario;
            help();
        }
        button.hidden=s.state==='done' && s.scenario==='full';
        button.disabled=button.hidden || (!locked&&!lot.value);
        el('restore-current').hidden=!s.events.length || s.state==='running';
        error.classList.toggle('text-danger',!!feedback);
        button.textContent=({idle:'Bắt đầu',running:'Tạm dừng',paused:'Tiếp tục',review:'Xác nhận biển 37D97001',done:'Chạy lần mới'})[s.state];
        el('play-state').textContent=labels[s.state]+(s.total?' · '+s.events.length+'/'+s.total:'');
        el('play-progress').max=s.total||1;
        el('play-progress').value=s.events.length;
        el('run-info').textContent=s.total?'Mã lần chạy '+s.run:'Chọn bãi mẫu đang mở.';
        error.textContent=feedback||s.message||(!locked&&!lot.value?'Chưa có bãi mẫu phù hợp.':'');
        if(s.run!==current?.run || s.events.length!==current?.events.length){
            el('play-events').replaceChildren(...s.events.slice().reverse().map(e=>{
                const row=document.createElement('li');
                row.className='list-group-item d-flex gap-2 flex-wrap align-items-center';
                const badge=document.createElement('span');
                badge.className='badge '+(e.entry?'text-bg-primary':'text-bg-success');
                badge.textContent=e.action||(e.entry?'Vào':'Ra');
                const time=document.createElement('small');
                time.className='ms-auto text-secondary';
                time.textContent=e.time.substring(11,19);
                row.append(badge,e.plate+(e.sessionId?' · Lượt #'+e.sessionId:''),time);
                return row;
            }));
        }
        current=s;
    }
    async function request(command){
        if(busy)return;
        const ticket=++version;
        let url='/Simulation/State';
        const options={cache:'no-store',signal:AbortSignal.timeout(12000)};
        if(command){
            busy=true;
            feedback='';
            const body=new FormData(form);
            body.set('command',command);
            body.set('scenario',scenario.value);
            body.set('speed',speed.value);
            body.set('lotId',lot.value||'0');
            body.set('run',current.run);
            options.method='POST';options.body=body;
            url=form.action;
            fields.disabled=true;
        }
        try{
            const res=await fetch(url,options);
            if(ticket!==version)return;
            if(res.redirected || [401,403].includes(res.status)){location.replace('/Simulation');return}
            if(!res.ok){
                feedback=res.status===400?(await res.text()).slice(0,140):
                    res.status===409?'Trạng thái vừa thay đổi. Kiểm tra trước khi thao tác lại.':'Mô phỏng chưa sẵn sàng.';
                throw Error();
            }
            const state=await res.json();
            if(ticket===version)render(state);
        }catch{
            if(ticket===version){
                fields.disabled=true;
                error.textContent=feedback||'Mất kết nối. Máy chủ có thể vẫn đang chạy. Đang kiểm tra lại…';
            }
        }finally{if(command)busy=false}
    }
    form.addEventListener('submit',e=>{
        e.preventDefault();
        request(current.state==='review'?'confirm':current.state==='running'?'pause':current.state==='paused'?'resume':'start');
    });
    speed.addEventListener('change',()=>{if(active(current))request('speed')});
    lot.addEventListener('change',()=>{feedback='';error.textContent=''});
    async function poll(){
        if(!document.hidden)await request();
        setTimeout(poll,600);
    }
    poll();
    document.addEventListener('visibilitychange',()=>{if(!document.hidden)request()});
})();
