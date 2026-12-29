(()=> {
    'use strict';
    const el=(tag,text,cls='')=>{ const node=document.createElement(tag); node.textContent=text??'';node.className=cls;return node; };
    function status(l){
        if(l.suspended)return ['suspended','Tạm đóng – không nhận xe mới'];
        if(!l.open)return ['closed','Đã đóng cửa'];
        if(!l.verified)return ['unknown','Đang xác minh'];
        if(l.free<=0)return ['err','Hết chỗ'];
        if(l.free<=3)return ['warn','Sắp đầy'];
        return ['ok','Còn nhiều chỗ'];
    }
    function icon(l){
        const [key,label]=status(l);
        const node=el('div',l.name,'sp-pin sp-pin-'+key);
        node.setAttribute('aria-label',l.name+' · '+label);
        return L.divIcon({className:'',html:node,iconSize:[0,0],iconAnchor:[0,0]});
    }
    // Leaflet keeps its desktop popup. A phone uses the same live content in a bottom sheet.
    let sheet;
    function showSheet(id,body){
        if(!sheet){
            sheet=el('dialog','','lot-sheet');
            sheet.setAttribute('aria-label','Thông tin bãi đỗ');
            const close=el('button','','btn-close');
            close.type='button';
            close.setAttribute('aria-label','Đóng');
            sheet.append(close,el('div',''));
            document.body.append(sheet);
            sheet.addEventListener('click',event=>{
                if(event.target.closest('button,a') || event.target===sheet)sheet.close();
            });
        }
        sheet.dataset.id=id;
        sheet.lastElementChild.replaceChildren(body);
        if(!sheet.open)sheet.showModal();
    }
    function mobileDetails(map){
        map.on('popupopen',event=>{
            const body=event.popup.getContent();
            if(!body?.dataset?.lotId || !matchMedia('(max-width: 700px)').matches)return;
            map.closePopup(event.popup);
            showSheet(body.dataset.lotId,body);
        });
    }
    function popup(l,actions=[]){
        const [key,label]=status(l);
        const root=el('div','','sp-lot-popup sp-map-detail');
        root.dataset.lotId=l.id;
        const title=el('div','','sp-map-detail-title');
        title.append(el('span','P','sp-map-detail-glyph sp-pin-'+key),el('h6',l.name,'fw-bold mb-0'));
        root.append(title,el('div',l.address,'sp-map-detail-address'),el('span',l.open && !l.suspended && l.verified && l.free>0?'Còn '+l.free+'/'+l.totalSlots+' suất':label,'sp-pin sp-pin-'+key+' sp-popup-status'));
        if(l.suspended)root.append(el('p','Lý do: '+(l.statusReason||'Bãi đang tạm ngừng hoạt động.'),'sp-map-detail-notice'));
        if(l.verified && !l.suspended && l.open){
            const n=Number(l.totalSlots),used=Number(l.used);
            if(n>0 && Number.isFinite(used)){
                const track=el('div','','sp-map-capacity-track');track.setAttribute('role','img');track.setAttribute('aria-label','Đã dùng '+used+'/'+n+' suất');
                const fill=el('span','','sp-map-capacity-fill sp-pin-'+key);fill.style.width=Math.max(0,Math.min(100,used/n*100))+'%';
                track.append(fill);root.append(track);
            }
        }
        if(l.suspended||!l.open)root.append(el('p','Không nhận xe mới; xe đang gửi vẫn được thanh toán và ra bãi.','sp-map-detail-notice'));
        const fee=el('div','','sp-map-fee');
        fee.append(el('span','Giá gửi xe','sp-map-fee-label'),el('strong',Number(l.price).toLocaleString('vi-VN')+' đ / '+l.unit+' phút'));
        root.append(fee);
        if(l.route && Number.isFinite(l.route.meters) && Number.isFinite(l.route.seconds)){
            root.append(el('div',(l.route.meters/1000).toLocaleString('vi-VN',{maximumFractionDigits:2})+' km · '+Math.ceil(l.route.seconds/60)+' phút lái xe','sp-map-eta'));
        }
        if(actions.length){const group=el('div','','d-grid gap-2 sp-map-actions');group.append(...actions);root.append(group);}
        if(sheet?.open && sheet.dataset.id===String(l.id))showSheet(l.id,root);
        return root;
    }
    function link(text,href){ const a=el('a',text,'btn btn-sm btn-outline-primary');a.href=href;return a; }
    function button(text,fn){ const b=el('button',text,'btn btn-sm btn-primary');b.type='button';b.onclick=fn;return b; }
    window.ParkingMapPin={status,icon,popup,link,button,mobileDetails};
})();
