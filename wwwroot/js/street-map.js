// Browser location can be an IP/Wi-Fi estimate rather than true GPS. Do not use
// an uncertain fix as exact: mark the estimate and allow the user to correct it.
window.ParkingGeo={
    maxAccuracy:200,
    valid(c){return !!c && Number.isFinite(c.latitude) && Number.isFinite(c.longitude) && Math.abs(c.latitude)<=90 && Math.abs(c.longitude)<=180;},
    precise(c){return this.valid(c) && Number.isFinite(c.accuracy) && c.accuracy>=0 && c.accuracy<=this.maxAccuracy;},
    warning(c){const n=Number.isFinite(c?.accuracy)?' (sai số ±'+Math.ceil(c.accuracy)+' m)':'';return 'Vị trí ước tính'+n+'. Có thể lệch; hãy kiểm tra hoặc chọn điểm đi trên bản đồ.';}
};
// Keep the same Leaflet layer so the layer switcher and parking markers survive a provider change.
window.createStreetLayer = function (map, onUnavailable) {
    const providers = [
        {
            url: 'https://server.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{z}/{y}/{x}',
            credit: '© Esri, HERE, Garmin, USGS, OpenStreetMap contributors'
        },
        {
            url: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
            credit: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
        }
    ];
    let current = 0;
    let failed = false;
    const layer = L.tileLayer(providers[0].url, { attribution: providers[0].credit, maxZoom: 19, className: "sp-street-tiles" });
    layer.on('loading', () => { failed = false; });
    layer.on('tileerror', () => { failed = true; });
    layer.on('load', () => {
        if (!map.hasLayer(layer)) return;
        if (!failed || current === providers.length - 1) {
            onUnavailable?.(failed && !layer.getContainer().querySelector('.leaflet-tile-loaded'));
            return;
        }
        const next = providers[++current];
        map.attributionControl?.removeAttribution(layer.options.attribution);
        layer.options.attribution = next.credit;
        map.attributionControl?.addAttribution(next.credit);
        layer.setUrl(next.url);
    });
    return layer;
};

window.createOriginMarker=function(map,pt,title,options={}){
    const coords=L.latLng(pt); const {accuracy,...markerOptions}=options;
    const make=(tag,text)=>{const el=document.createElement(tag);el.textContent=text;return el};
    const lat=coords.lat.toFixed(4),lng=coords.lng.toFixed(4);
    const credit=make('a','© OpenStreetMap');
    credit.href='https://www.openstreetmap.org/copyright';
    credit.target='_blank';
    credit.rel='noopener noreferrer';
    const popup=make('div','');
    const address=make('div','Đang tìm địa chỉ…');
    popup.append(make('strong',title+' · Địa chỉ gần đúng'),address,
        make('small',lat+', '+lng+' · '),credit);
    if(Number.isFinite(accuracy))popup.append(make("div","Sai số định vị ±"+Math.ceil(accuracy)+" m")); let pending=false,found=false;
    const marker=L.marker(pt,{...markerOptions,zIndexOffset:1000,title:'Bấm để tra địa chỉ qua OpenStreetMap'})
        .addTo(map).bindPopup(popup,{maxWidth:235,autoPanPaddingTopLeft:L.point(15,70)});

    if(Number.isFinite(accuracy)&&accuracy>0){const ring=L.circle(pt,{radius:Math.min(accuracy,50000),weight:1,color:'#2563eb',fillOpacity:.1,interactive:false}).addTo(map);marker.once('remove',()=>ring.remove());}
    marker.on('popupopen',async()=>{
        if(found || pending)return;
        pending=true;
        address.textContent='Đang tìm địa chỉ…';
        const controller=new AbortController();
        const cancel=()=>controller.abort();
        marker.once('remove',cancel);
        const timeout=setTimeout(cancel,8000);
        try{
            const query=new URLSearchParams({lat,lon:lng,format:'jsonv2','accept-language':'vi'});
            const response=await fetch('https://nominatim.openstreetmap.org/reverse?'+query,
                {signal:controller.signal,credentials:'omit'});
            if(!response.ok)throw new Error();
            const data=await response.json();
            address.textContent=data.display_name || 'Chưa tìm thấy địa chỉ tại đây.';
            found=true;
        }catch{
            address.textContent='Chưa tra được địa chỉ. Bấm lại ghim để thử lại.';
        }finally{
            clearTimeout(timeout);
            marker.off('remove',cancel);
            if(marker.isPopupOpen())marker.getPopup().update();
            setTimeout(()=>{pending=false},1100);
        }
    });
    return marker;
};
