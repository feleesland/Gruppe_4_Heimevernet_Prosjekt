// Runs last, when all the map-*.js files are loaded (help with AI): loads what is shown from the start,
// and opens a resource or a need from the address (?focus=12, ?resource=12, ?need=5)
// Docs: https://developer.mozilla.org/docs/Web/API/URLSearchParams

loadActors();

if (canNeeds) {
	loadNeeds();
} else {
	loadPublicCrises(); // guests and users: only crises with "Info til innbyggere"
}

// ?focus=12 / ?resource=12 (from "Vis på hovedkartet" and Oversikt): zoom to that resource and open it in the panel.
// ?need=5 (the map button on Oversikt): the need opens in the panel, with its whole circle next to the panel (help with AI)
// Docs: Leaflet LatLng toBounds - https://leafletjs.com/reference.html#latlng-tobounds
var startParams = Object.fromEntries(new URLSearchParams(window.location.search));
var focusId = startParams.focus || startParams.resource;
var startNeedId = startParams.need;
delete startParams.focus; delete startParams.resource; delete startParams.need;

window.onResourceSearch(startParams).then(function () {
	// "I området" on a phone: the Filter tab opens at Liten, with the whole circle above it
	if (isPhone() && radiusCircle && !focusId && !startNeedId) {
		showView('filter');
		setSheet('small');
		map.fitBounds(radiusCircle.getBounds(), mapPadding());
	}
	if (!focusId) return;
	if (markersById[focusId]) zoomToResource(focusId); else openResource(focusId);
});

if (startNeedId && canNeeds) {
	fetch(mapConfig.mapNeedsUrl)
		.then(r => r.ok ? r.json() : [])
		.then(function (needs) {
			var need = needs.find(n => String(n.id) === String(startNeedId));
			if (!need) { openNeedPanel(needDetailUrl + startNeedId); return; }
			var center = [parseFloat(need.latitude), parseFloat(need.longitude)];
			openNeedPanel(needDetailUrl + need.id, center);
			map.fitBounds(L.latLng(center).toBounds(need.radiusKm * 2000), mapPadding());
		})
		.catch(function () { openNeedPanel(needDetailUrl + startNeedId); });
}