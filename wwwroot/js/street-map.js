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
    const layer = L.tileLayer(providers[0].url, { attribution: providers[0].credit, maxZoom: 19 });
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
