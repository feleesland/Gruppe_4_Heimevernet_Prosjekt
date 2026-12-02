// Small helpers used by several scripts (help with AI). Loaded on every page by _Layout and _EmbedLayout
// Docs: Haversine formula - https://en.wikipedia.org/wiki/Haversine_formula

// Text from users is escaped before it goes into HTML, so a name can't run as code (XSS)
function escapeHtml(text) {
    const div = document.createElement('div');
    div.textContent = text || '';
    return div.innerHTML;
}

// Distance in km between two points (the haversine formula), the same as GeoDistance.DistanceInKm in C#
function distanceKm(lat1, lng1, lat2, lng2) {
    const rad = d => d * Math.PI / 180;
    const a = Math.sin(rad(lat2 - lat1) / 2) ** 2
        + Math.cos(rad(lat1)) * Math.cos(rad(lat2)) * Math.sin(rad(lng2 - lng1) / 2) ** 2;
    return 6371 * 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
}