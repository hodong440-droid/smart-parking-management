// Tilted city overview of the actual Leaflet tiles and SQL gate coordinates.
// This is a 2.5D geographic view, not fabricated building heights or a terrain mesh.
window.createCityOverview=function({map,lots,onSelect,onRoute,selectedId}){
    const host=document.getElementById('city3d');
    const floor=host.querySelector('.city3d-floor');
    const surface=host.querySelector('.city3d-surface');
    const pins=host.querySelector('.city3d-pins');
    const info=host.querySelector('.city3d-info');
    const detail=host.querySelector('.city3d-detail');
    const notice=host.querySelector('.city3d-tile-note');
    const credit=host.querySelector('.city3d-credit');
    const mode3d=document.getElementById('city-mode3d'), mode2d=document.getElementById('city-mode2d');
    const mapEl=map.getContainer();
    let active=false,bearing=0,frame=0,selection=null;
    const selected=()=>lots.find(l=>l.id===selection);
    function drawDetails(){
        const l=selected();
        info.hidden=!l;
        if(!l){detail.replaceChildren();return;}
        const actions=[];
        if(l.availableSlots>0){
            actions.push(ParkingMapPin.button('Chỉ đường (2D)',()=>onRoute(l.id)));
            actions.push(ParkingMapPin.link('Xem và giữ chỗ','/?lotId='+l.id));
        }
        if(l.hasCadMap && l.open && !l.suspended)actions.unshift(ParkingMapPin.link('Xem mô hình bãi 3D','/Home/IndoorMap/'+l.id+'?view=3d'));
        const popup=ParkingMapPin.popup({...l,name:l.displayName,price:l.pricePerUnit,unit:l.unitMinutes},actions);
        detail.replaceChildren(popup);
    }
    function draw(){
        frame=0;if(!active)return;
        const rect=mapEl.getBoundingClientRect();
        if(rect.width<1||rect.height<1)return;
        floor.style.width=rect.width+'px';floor.style.height=rect.height+'px';
        surface.replaceChildren();
        for(const tile of mapEl.querySelectorAll('img.leaflet-tile-loaded')){
            const box=tile.getBoundingClientRect();
            if(!tile.complete||tile.naturalWidth===0||box.right<=rect.left||box.left>=rect.right||box.bottom<=rect.top||box.top>=rect.bottom)continue;
            const img=document.createElement('img');img.alt='';img.src=tile.currentSrc||tile.src;img.draggable=false;
            Object.assign(img.style,{left:(box.left-rect.left)+'px',top:(box.top-rect.top)+'px',width:box.width+'px',height:box.height+'px'});
            surface.append(img);
        }
        notice.hidden=surface.childElementCount>0;
        const focused=document.activeElement?.dataset?.cityLot;
        pins.replaceChildren();
        for(const lot of lots){
            const p=map.latLngToContainerPoint([lot.lat,lot.lng]);
            if(p.x<0||p.y<0||p.x>rect.width||p.y>rect.height)continue;
            const [state,label]=ParkingMapPin.status({ ...lot, name:lot.displayName });
            const button=document.createElement('button');button.type='button';button.className='city3d-pin sp-pin-'+state;
            button.dataset.cityLot=String(lot.id);
            button.setAttribute('aria-label',lot.displayName+' · '+label);
            button.setAttribute('aria-pressed',String(lot.id===selection));
            const title=document.createElement('span');title.textContent=lot.displayName;
            const pole=document.createElement('span');pole.className='city3d-stem';pole.setAttribute('aria-hidden','true');
            button.append(title,pole);button.style.left=p.x+'px';button.style.top=p.y+'px';
            button.addEventListener('click',()=>{selection=lot.id;onSelect(lot);drawDetails();schedule();});
            pins.append(button);
        }
        if(focused)pins.querySelector('[data-city-lot="'+focused+'"]')?.focus({preventScroll:true});
        const attribution=mapEl.querySelector('.leaflet-control-attribution');
        credit.replaceChildren();
        if(attribution)for(const node of attribution.childNodes)credit.append(node.cloneNode(true));
    }
    function schedule(){if(active&&!frame)frame=requestAnimationFrame(draw);}
    function setMode(mode){
        active=mode==='3D';
        host.hidden=!active;
        mapEl.inert=active;
        if(active)mapEl.setAttribute('aria-hidden','true');else mapEl.removeAttribute('aria-hidden');
        mode3d.setAttribute('aria-pressed',String(active));mode2d.setAttribute('aria-pressed',String(!active));
        mode3d.classList.toggle('active',active);mode2d.classList.toggle('active',!active);
        if(active){selection=selectedId()||selection;drawDetails();schedule();}
        else {if(frame)cancelAnimationFrame(frame);frame=0;map.invalidateSize({pan:false});}
    }
    function rotate(step){bearing=Math.max(-30,Math.min(30,bearing+step));floor.style.setProperty('--city-bearing',bearing+'deg');}
    mode2d.onclick=()=>setMode('2D');mode3d.onclick=()=>setMode('3D');
    host.querySelector('[data-city-turn="left"]').onclick=()=>rotate(-15);
    host.querySelector('[data-city-turn="right"]').onclick=()=>rotate(15);
    host.querySelector('[data-city-reset]').onclick=()=>{bearing=0;floor.style.setProperty('--city-bearing','0deg');map.setView([18.6746,105.6880],14,{animate:false});};
    host.querySelector('[data-city-zoom="in"]').onclick=()=>map.zoomIn(1,{animate:false});
    host.querySelector('[data-city-zoom="out"]').onclick=()=>map.zoomOut(1,{animate:false});
    for(const el of host.querySelectorAll('[data-city-pan]'))el.onclick=()=>map.panBy(el.dataset.cityPan.split(',').map(Number),{animate:false});
    host.querySelector('[data-city-close]').onclick=()=>{selection=null;drawDetails();schedule();};
    map.on('moveend zoomend resize layeradd layerremove',schedule);
    mapEl.addEventListener('load',schedule,true);
    new ResizeObserver(schedule).observe(mapEl);
    return {setMode,active:()=>active,refresh(){if(active){drawDetails();schedule();}}};
};
