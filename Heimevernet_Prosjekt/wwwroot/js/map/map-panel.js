// The side panel on the left, or a sheet at the bottom on phones (help with AI): a need or a resource in the panel,
// need mode (the rings on the resources it can use), clusters, the three heights on phones,
// "Endre ressurs" and "Meld behov" placed on the big map
// Docs: Leaflet - https://leafletjs.com/reference.html

// Open a need ("Meld behov" or an existing need) in the side panel (help with AI) - Docs: Window.postMessage (MDN)
// https://developer.mozilla.org/docs/Web/API/Window/postMessage
function openNeedPanel(url, latlng) {
	needLatLng = latlng || null; // where the need is, for the lines to the chosen resources
	exitNeedMode();
	needUrl = url;
	needTitle = '';
	hitsOnly = null;
	openResourceId = null;
	document.getElementById('needPanelFrame').src = url + (url.includes('?') ? '&' : '?') + 'embed=1';
	document.getElementById('sidePanelFull').href = url;
	showView('need');
	map.closePopup();
	return false; // don't follow the link, the panel shows the form instead
}

// The form in the panel tells us when it is saved or cancelled. Only messages from our own site are trusted
window.addEventListener('message', function (e) {
	if (e.origin !== window.location.origin || !e.data) return;
	if (e.data.type === 'need-open') {
		needMode = { name: e.data.name, suggestions: e.data.suggestions || [], picked: e.data.picked || [], meeting: e.data.meeting || null };
		needTitle = 'Du jobber med: ' + e.data.name;
		if (panelView === 'need') document.getElementById('sidePanelTitle').textContent = needTitle;
		showNeedMode();
		renderPick();
	}
	if (e.data.type === 'need-close') {
		closeSidePanel();
	}
	if (e.data.type === 'need-created') {
		// The new need opens in the panel, so you can start finding resources right away (help with AI)
		var where = (e.data.lat != null && e.data.lng != null) ? L.latLng(e.data.lat, e.data.lng) : null;
		openNeedPanel(e.data.url, where);
		loadNeeds(); // the new circle shows up right away
	}
});

// "Behovsmodus": while a need is open in the panel, the resources it can use get a ring,
// the others are hidden, and the resource panel can choose them for the need (help with AI)
// Docs: Leaflet CircleMarker - https://leafletjs.com/reference.html
var needMode = null;
var needModeLayer = L.layerGroup().addTo(map);

function showNeedMode() {
	needModeLayer.clearLayers();
	Object.keys(markersById).forEach(function (id) {
		var marker = markersById[id];
		var rid = parseInt(id, 10);
		// Not in need mode: every resource is shown, as normal
		if (!needMode) { layerFor(marker).addLayer(marker); return; }
		var suggested = needMode.suggestions.includes(rid);
		var picked = needMode.picked.includes(rid);
		// In need mode: only the resources this need can use are shown, like a filter
		if (suggested) layerFor(marker).addLayer(marker); else layerFor(marker).removeLayer(marker);
		if (suggested) {
			// Green ring = can be chosen, blue filled = chosen (the side panel says it in text too)
			L.circleMarker(marker.getLatLng(), {
				radius: 20, weight: 3, interactive: false,
				color: picked ? '#378ADD' : '#639922',
				fillColor: '#378ADD', fillOpacity: picked ? 0.35 : 0
			}).addTo(needModeLayer);
			// Chosen: a ✓ on the resource too, so it doesn't rely on colour alone
			if (picked) {
				L.marker(marker.getLatLng(), {
					icon: L.divIcon({ className: '', html: '<div class="picked-check" aria-hidden="true">✓</div>', iconSize: [20, 20], iconAnchor: [-6, 46] }),
					interactive: false
				}).addTo(needModeLayer);
				if (needLatLng) L.polyline([marker.getLatLng(), needLatLng], { color: '#378ADD', weight: 2, dashArray: '6 6', interactive: false }).addTo(needModeLayer);
			}
		}
	});

	// The kontaktpunkt: the purple flag with a dashed line to the need (help with AI)
	if (needMode && needMode.meeting) {
		var m = needMode.meeting;
		L.marker([m.lat, m.lng], {
			icon: L.divIcon({ className: '', html: '<div class="meeting-flag"><i class="ti ti-flag" aria-hidden="true"></i></div>', iconSize: [26, 26], iconAnchor: [13, 13] }),
			keyboard: false
		}).bindTooltip('⚑ Kontaktpunkt: ' + escapeHtml(m.name), { direction: 'top', offset: [0, -14] }).addTo(needModeLayer);
		if (needLatLng) {
			L.polyline([needLatLng, [m.lat, m.lng]], { color: '#7A5AF8', weight: 2, dashArray: '6 6', interactive: false }).addTo(needModeLayer);
		}
	}

	// Need mode is easy to see: the yellow top of the panel, and the info box with what the rings mean
	var info = document.getElementById('needModeInfo');
	info.hidden = !needMode;
	if (needMode) document.getElementById('needModeName').textContent = needMode.name;
	document.getElementById('sidePanel').classList.toggle('need-mode', !!needMode);
}

function exitNeedMode() {
	needMode = null;
	showNeedMode();
}

// Click on a box: a list of the resources in it, and "Zoom inn"
var lastCluster = null;
markerLayer.on('clusterclick', function (e) {
	lastCluster = e.layer;
	var count = e.layer.getChildCount();
	// Short and simple: the number and what you can do. The list comes in the side panel
	L.popup()
		.setLatLng(e.latlng)
		.setContent(`<strong>${count} ressurser her</strong>`
			+ `<div class="d-flex gap-2 mt-2">`
			+ `<button type="button" class="btn btn-sm btn-success" onclick="zoomToCluster();">🔍 Zoom inn</button>`
			+ `<button type="button" class="btn btn-sm btn-outline-secondary" onclick="showClusterList();">☰ Vis i lista</button>`
			+ `</div>`)
		.openOn(map);
});

// Zoom to the box: stop the popup's small pan first, then jump straight there.
// Two animations at the same time made Leaflet skip loading map pictures (grey squares) (help with AI)
// Docs: Leaflet Map stop / fitBounds - https://leafletjs.com/reference.html#map-stop
function zoomToCluster() {
	if (!lastCluster) return;
	map.closePopup();
	map.stop();
	map.fitBounds(lastCluster.getBounds(), { padding: [40, 40], animate: false });
}

// Go to one resource, even if it is inside a box
function zoomToResource(id) {
	var marker = markersById[id];
	if (!marker) return;
	map.closePopup();
	if (returnLayer.hasLayer(marker)) { map.setView(marker.getLatLng(), 16); openResource(id); return; }
	markerLayer.zoomToShowLayer(marker, function () { openResource(id); });
}

// The side panel on the left (help with AI): shows one view at a time - 'hits' (Liste), 'filter', 'resource' or 'need'.
// The resource is its own page with ?embed=1, so it looks the same everywhere.
// The need stays loaded in the background while you look at a resource, so "✓ Velg til …" still works
var hitsOnly = null;        // the resources in a box on the map ("Vis i lista"); null = all in "Liste"
var openResourceId = null;
var panelView = null;       // what the panel shows now (null = closed)
var needUrl = null;         // the need that is open (null = none)
var needLatLng = null;      // where the open need is on the map
var needTitle = '';         // "Du jobber med: …"

// The same limit as Bootstrap's md: under 768 px the panel is a sheet at the bottom
function isPhone() { return window.innerWidth < 768; }

function showView(view) {
	panelView = view;
	var panel = document.getElementById('sidePanel');
	var headerHeight = document.querySelector('header').offsetHeight;
	panel.style.top = headerHeight + 'px';
	panel.style.setProperty('--map-top', headerHeight + 'px'); // the full height of the sheet on phones
	if (panel.hidden) setSheet('half'); // phones: a new sheet starts at Halv
	panel.hidden = false;
	document.body.classList.add('map-panel-open');
	document.getElementById('resourcePanelFrame').hidden = view !== 'resource';
	document.getElementById('needPanelFrame').hidden = view !== 'need';
	document.getElementById('sidePanelFull').hidden = view !== 'need' && view !== 'resource';
	document.getElementById('filterPanelBody').hidden = view !== 'filter';
	document.getElementById('hitsPanelBody').hidden = view !== 'hits';
	// Liste | Filter: the tabs instead of a title
	document.getElementById('panelTabs').hidden = view !== 'filter' && view !== 'hits';
	document.querySelector('.side-panel-head').classList.toggle('tabbed', view === 'filter' || view === 'hits');
	document.getElementById('tabHits').classList.toggle('active', view === 'hits');
	document.getElementById('tabFilter').classList.toggle('active', view === 'filter');
	document.getElementById('tabHits').setAttribute('aria-selected', view === 'hits');
	document.getElementById('tabFilter').setAttribute('aria-selected', view === 'filter');
	if (view === 'filter' || view === 'hits') document.getElementById('sidePanelTitle').textContent = '';
	if (view === 'hits') renderHits(window.getResourceParams());
	if (view === 'need') document.getElementById('sidePanelTitle').textContent = needTitle;
	placeRadiusBar(view);

	// ‹ back: from a resource to the list, or to the need you are working on
	var backTo = null;
	if (view === 'resource' && fromHits) backTo = 'lista';
	else if (view !== 'need' && needUrl) backTo = 'behovet';
	var back = document.getElementById('sidePanelBack');
	back.hidden = !backTo;
	back.textContent = backTo ? '‹ Tilbake til ' + backTo : '';
	moveMapControls();
	renderPick();
}

function sidePanelBack() {
	if (panelView === 'resource' && fromHits) showView('hits');
	else showView('need');
}

// Phones: "Ressurser i området" is at the top of the Filter tab while the sheet shows Filter,
// and floats over the map when the sheet is closed. On PC it always floats over the map (help with AI)
function placeRadiusBar(view) {
	var bar = document.getElementById('radiusBar');
	var inPanel = isPhone() && view === 'filter';
	bar.classList.toggle('in-panel', inPanel);
	if (inPanel && bar.parentElement.id !== 'filterPanelBody') document.getElementById('filterPanelBody').prepend(bar);
	if (!inPanel && bar.parentElement.id === 'filterPanelBody') document.getElementById('radiusBarSmall').before(bar);
	if (inPanel && radiusCircle) {
		radiusBarSmall = false;
		bar.hidden = false;
		document.getElementById('radiusBarSmall').hidden = true;
	}
}

// Phones (help with AI): the sheet has three heights, like Google Maps: Liten, Halv and Full.
// It follows the finger while you drag the grip, and stops at the next height when you let go.
// Dragging never closes it; only ✕ (or Esc) does. A tap on the grip goes one height up (from Full: back to Halv)
// Docs: Pointer events (MDN) - https://developer.mozilla.org/docs/Web/API/Pointer_events
var sheetSizes = ['small', 'half', 'full'];
var sheetSize = 'half';

// Liten: the head, "Ressurser i området" (in Filter) and about 90 px of what is under it
function smallSheetHeight() {
	var panel = document.getElementById('sidePanel');
	var height = document.getElementById('sidePanelGrip').offsetHeight + panel.querySelector('.side-panel-head').offsetHeight + 8;
	var info = document.getElementById('needModeInfo');
	if (!info.hidden) height += info.offsetHeight;
	var bar = document.getElementById('radiusBar');
	if (bar.classList.contains('in-panel') && !bar.hidden) height += bar.offsetHeight + 12;
	return Math.min(height + 90, window.innerHeight * 0.5);
}

function setSheet(size) {
	var panel = document.getElementById('sidePanel');
	var grip = document.getElementById('sidePanelGrip');
	sheetSize = size;
	if (size === 'small') panel.style.setProperty('--sheet-small', smallSheetHeight() + 'px');
	panel.classList.toggle('is-small', size === 'small');
	panel.classList.toggle('is-full', size === 'full');
	grip.setAttribute('aria-expanded', size === 'full');
	grip.setAttribute('aria-label', size === 'full' ? 'Gjør panelet mindre' : 'Gjør panelet større');
}

(function () {
	var panel = document.getElementById('sidePanel');
	var grip = document.getElementById('sidePanelGrip');
	var startY = null, startHeight = 0, dragged = false;
	grip.addEventListener('pointerdown', function (e) {
		startY = e.clientY;
		startHeight = panel.offsetHeight;
		dragged = false;
		grip.setPointerCapture(e.pointerId);
		panel.classList.add('dragging');
	});
	grip.addEventListener('pointermove', function (e) {
		if (startY === null) return;
		if (Math.abs(e.clientY - startY) > 6) dragged = true;
		if (dragged) panel.style.height = Math.max(80, startHeight - (e.clientY - startY)) + 'px';
	});
	function dragEnd(e) {
		if (startY === null) return;
		var moved = e.clientY - startY;
		startY = null;
		panel.classList.remove('dragging');
		panel.style.height = '';
		if (!dragged) return; // a tap: the click below does it
		var i = sheetSizes.indexOf(sheetSize);
		if (moved < -40) i = Math.min(i + 1, 2);
		if (moved > 40) i = Math.max(i - 1, 0);
		setSheet(sheetSizes[i]);
	}
	grip.addEventListener('pointerup', dragEnd);
	grip.addEventListener('pointercancel', dragEnd);
	// A tap (or Enter with the keyboard): one height up, and from Full back to Halv
	grip.addEventListener('click', function () {
		if (dragged) { dragged = false; return; }
		setSheet(sheetSize === 'full' ? 'half' : sheetSizes[sheetSizes.indexOf(sheetSize) + 1]);
	});
})();

// How much of the map the panel covers: on PC the left side, on phones the bottom.
// Used by fitBounds, so a circle is placed where you can see it (help with AI)
// Docs: Leaflet fitBounds options - https://leafletjs.com/reference.html#fitbounds-options
function mapPadding() {
	var panel = document.getElementById('sidePanel');
	var open = !panel.hidden;
	if (isPhone()) return { paddingTopLeft: [20, 60], paddingBottomRight: [20, (open ? panel.offsetHeight : 0) + 20] };
	return { paddingTopLeft: [(open ? panel.offsetWidth : 0) + 20, 20], paddingBottomRight: [20, 20] };
}

// Phones: move the map so the point is in the middle of the part you can see, above the sheet
function showAbovePanel(latlng) {
	var panel = document.getElementById('sidePanel');
	if (!isPhone() || panel.hidden) return;
	var visible = map.getSize().y - panel.offsetHeight;
	var point = map.latLngToContainerPoint(latlng);
	map.panBy([0, point.y - visible / 2], { animate: false });
}

function openResource(id, fromList) {
	openResourceId = id;
	fromHits = !!fromList; // ‹ goes back to "Liste"
	if (!fromList) hitsOnly = null;
	document.getElementById('resourcePanelFrame').src = detailUrl + id + '?embed=1';
	document.getElementById('sidePanelTitle').textContent = '';
	showView('resource');
	if (markersById[id]) showAbovePanel(markersById[id].getLatLng());
}

// "Åpne på egen side ↗" in the panel head follows the page in the panel (the resource, or "Endre ressurs"), without ?embed=1
document.getElementById('resourcePanelFrame').addEventListener('load', function () {
	try {
		var url = new URL(this.contentWindow.location.href);
		url.searchParams.delete('embed');
		document.getElementById('sidePanelFull').href = url.pathname + url.search;
		// Saved after moving it: draw the resources again, so the green pin stands in the new place
		if (placeMoved && url.pathname.toLowerCase().startsWith('/resource/index')) { placeMoved = false; loadResources(window.getResourceParams()); }
	} catch (e) { }
});

// Moving from the panel to the big form: what is typed and the step you are on come along (sessionStorage, help with AI)
document.getElementById('sidePanelFull').addEventListener('click', function () {
	try {
		var doc = document.getElementById('resourcePanelFrame').contentDocument;
		var form = doc && doc.getElementById('resourceWizard');
		if (panelView !== 'resource' || !form) return;
		var fields = [];
		new FormData(form).forEach(function (value, name) { if (typeof value === 'string' && name !== '__RequestVerificationToken') fields.push([name, value]); });
		var step = Array.from(form.querySelectorAll('.wizard-step')).findIndex(function (s) { return !s.hidden; });
		sessionStorage.setItem('wizardHandover', JSON.stringify({ path: new URL(this.href, location.href).pathname, fields: fields, step: step }));
	} catch (e) { }
});

// "Endre ressurs" in the side panel, step 3: the resource is moved on the big map instead of the small one.
// Tap the map or drag the blue pin; ↶ Angre in the message at the bottom. Nothing is saved before "Lagre" (help with AI)
// Docs: Window.postMessage (MDN) - https://developer.mozilla.org/docs/Web/API/Window/postMessage
var placeMode = false, placePin = null, placeStart = null, placeLine = null, placeBar = null, placeHidden = null, placeMoved = false;

function sendPlace(latlng) {
	document.getElementById('resourcePanelFrame').contentWindow.postMessage(
		{ type: 'place-picked', lat: latlng.lat, lng: latlng.lng }, window.location.origin);
}

// Move the pin (and the dotted line from where it stood). send: tell the form in the panel, and offer ↶ Angre
function movePlace(latlng, send, before) {
	before = before || placePin.getLatLng();
	placePin.setLatLng(latlng);
	placeLine.setLatLngs([placeStart, latlng]);
	if (!send) return;
	placeMoved = true;
	sendPlace(placePin.getLatLng());
	var toast = document.getElementById('mapToast');
	var undo = document.createElement('button');
	undo.type = 'button';
	undo.className = 'btn btn-link btn-sm p-0 ms-2 text-info';
	undo.textContent = '↶ Angre';
	undo.addEventListener('click', function () { movePlace(before, false); sendPlace(before); toast.hidden = true; });
	toast.replaceChildren(document.createTextNode('Ressursen er flyttet.'), undo);
	toast.hidden = false;
	clearTimeout(toastTimer);
	toastTimer = setTimeout(function () { toast.hidden = true; }, 6000);
}

function placeOn(lat, lng) {
	placeOff();
	placeMode = true;
	placeStart = lat && lng ? L.latLng(lat, lng) : map.getCenter();
	map.getContainer().classList.add('place-mode');
	placeHidden = markersById[openResourceId] || null; // the resource's own green pin is hidden; the blue one takes its place
	if (placeHidden) layerFor(placeHidden).removeLayer(placeHidden);
	placeLine = L.polyline([placeStart, placeStart], { color: '#378ADD', weight: 2, dashArray: '6 6', interactive: false }).addTo(map);
	placePin = L.marker(placeStart, { draggable: true, zIndexOffset: 1000, icon: new L.Icon.Default({ className: 'place-pin' }) }).addTo(map);
	var dragFrom = null;
	placePin.on('dragstart', function () { dragFrom = placePin.getLatLng(); });
	placePin.on('drag', function () { placeLine.setLatLngs([placeStart, placePin.getLatLng()]); });
	placePin.on('dragend', function () { movePlace(placePin.getLatLng(), true, dragFrom); });
	placeBar = L.DomUtil.create('div', 'place-bar', map.getContainer());
	placeBar.innerHTML = '<i class="ti ti-map-pin" aria-hidden="true"></i> Trykk på kartet eller dra den blå nålen for å flytte ressursen';
	map.setView(placeStart, Math.max(map.getZoom(), 15));
}

function placeOff() {
	placeMode = false;
	map.getContainer().classList.remove('place-mode');
	[placePin, placeLine, placeBar].forEach(function (item) { if (item) item.remove(); });
	placePin = placeLine = placeBar = null;
	if (placeHidden) layerFor(placeHidden).addLayer(placeHidden);
	placeHidden = null;
}

// A tap on the map moves the resource while step 3 is open (the normal click menu is off then)
map.on('click', function (e) { if (placeMode) movePlace(e.latlng, true); });

window.addEventListener('message', function (e) {
	if (e.origin !== window.location.origin || !e.data) return;
	if (e.data.type === 'place-mode') { if (e.data.on) placeOn(e.data.lat, e.data.lng); else placeOff(); }
	if (e.data.type === 'place-pin' && placeMode) { movePlace(L.latLng(e.data.lat, e.data.lng), false); map.panTo([e.data.lat, e.data.lng]); }
});

// "Meld behov" in the side panel (help with AI): the need is placed on the big map. The form sends where it is,
// the radius and the kontaktpunkt; a click on the map, or dragging the pin or the flag, sends the place back
var needPlaceLayer = L.layerGroup().addTo(map), needPlaceOn = false, needPlaceBar = null;

function sendToNeedForm(type, latlng) {
	document.getElementById('needPanelFrame').contentWindow.postMessage(
		{ type: type, lat: latlng.lat, lng: latlng.lng }, window.location.origin);
}

function drawNeedPlace(d) {
	needPlaceLayer.clearLayers();
	if (needPlaceBar) { needPlaceBar.remove(); needPlaceBar = null; }
	needPlaceOn = !d.off;
	map.getContainer().classList.toggle('place-mode', needPlaceOn);
	if (!needPlaceOn) return;

	// The stripe at the top says what a click does: purple while the kontaktpunkt is chosen
	needPlaceBar = L.DomUtil.create('div', 'place-bar' + (d.pickingMeeting ? ' is-meeting' : ''), map.getContainer());
	needPlaceBar.innerHTML = d.pickingMeeting
		? '<i class="ti ti-flag" aria-hidden="true"></i> Klikk der kontaktpunktet er'
		: '<i class="ti ti-map-pin" aria-hidden="true"></i> Klikk på kartet eller dra nålen for å velge hvor behovet er';
	if (d.lat == null || d.lng == null) return;

	var pos = L.latLng(d.lat, d.lng);
	var km = Math.min(d.radiusKm || 0, 50); // the same limit as the form (0,1–50 km)
	if (km > 0) {
		L.circle(pos, { radius: km * 1000, color: d.planned ? '#E69500' : '#E24B4A', dashArray: '8 6', fillOpacity: 0.08, interactive: false }).addTo(needPlaceLayer);
	}
	var pin = L.marker(pos, { draggable: true, zIndexOffset: 1000, icon: new L.Icon.Default({ className: 'place-pin' }) }).addTo(needPlaceLayer);
	pin.on('dragend', function () { sendToNeedForm('need-place-picked', pin.getLatLng()); });

	if (d.meeting) {
		var flag = L.marker([d.meeting.lat, d.meeting.lng], {
			draggable: true, zIndexOffset: 1000,
			icon: L.divIcon({ className: 'place-pin', html: '<div class="meeting-flag"><i class="ti ti-flag" aria-hidden="true"></i></div>', iconSize: [26, 26], iconAnchor: [13, 13] })
		}).bindTooltip('⚑ ' + escapeHtml(d.meeting.name || 'Kontaktpunkt')).addTo(needPlaceLayer);
		flag.on('dragend', function () { sendToNeedForm('need-meeting-moved', flag.getLatLng()); });
		L.polyline([pos, [d.meeting.lat, d.meeting.lng]], { color: '#7A5AF8', weight: 2, dashArray: '6 6', interactive: false }).addTo(needPlaceLayer);
	}
	fitNeedPlace(km > 0 ? pos.toBounds(km * 2000) : L.latLngBounds(pos, pos));
}

// The whole circle where you can see it, next to the panel (or above the sheet on phones). The map only moves when
// the circle doesn't fit, and waits 300 ms, so typing 7,5 in «Annen …» is one move. Small: fly out; one point: pan to it
// Docs: Leaflet flyToBounds - https://leafletjs.com/reference.html#map-flytobounds
var needFitTimer = null;
function visibleBounds() {
	var pad = mapPadding();
	var size = map.getSize();
	return L.latLngBounds(map.containerPointToLatLng(pad.paddingTopLeft),
		map.containerPointToLatLng([size.x - pad.paddingBottomRight[0], size.y - pad.paddingBottomRight[1]]));
}

function fitNeedPlace(bounds) {
	clearTimeout(needFitTimer);
	needFitTimer = setTimeout(function () {
		if (visibleBounds().contains(bounds)) return;
		var options = Object.assign(mapPadding(), { duration: 0.5 });
		if (bounds.getNorthEast().equals(bounds.getSouthWest())) map.panInside(bounds.getCenter(), mapPadding());
		else map.flyToBounds(bounds, options);
	}, 300);
}

// A click on the map while "Meld behov" is open: the form decides if it is the need or the kontaktpunkt
map.on('click', function (e) { if (needPlaceOn) sendToNeedForm('need-map-click', e.latlng); });

window.addEventListener('message', function (e) {
	if (e.origin !== window.location.origin || !e.data || e.data.type !== 'need-place') return;
	drawNeedPlace(e.data);
});