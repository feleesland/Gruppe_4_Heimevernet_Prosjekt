// "Liste" in the side panel and the controls on the map (help with AI): the resources that match the filter, Eksporter,
// the short message at the bottom, the panel width, the Filter button, the chips, "Lever tilbake",
// "Vis på kartet" (resources, needs, actors) and the Tegnforklaring
// Docs: Leaflet - https://leafletjs.com/reference.html

// "Vis i lista" on a box: "Liste" shows only the resources in the box, with a chip «8 på samme sted ✕» (help with AI)
function showClusterList() {
	if (!lastCluster) return;
	hitsOnly = lastCluster.getAllChildMarkers().map(function (m) { return m.resource.id; });
	map.closePopup();
	showView('hits');
}

// "Liste" in the side panel (help with AI): the resources that match the filter, in boxes by status like Ressursoversikt,
// the nearest first when a point is chosen. A click shows it on the map and opens it in the panel (‹ goes back to the list).
// Over the list: chips for the box or the distance, so you see what the list is limited to and can remove it with ✕
var lastHits = [];     // the resources on the map now (after the filter)
var fromHits = false;  // the open resource was chosen in "Liste"
var hitGroups = [['Ledig', 'Ledig nå', 'ti-circle-check', 'status-ok'], ['Ledig senere', 'Ledig senere', 'ti-clock', 'status-grey'],
['I bruk', 'I bruk', 'ti-hourglass', 'status-grey'], ['Lever tilbake', 'Lever tilbake', 'ti-arrow-back-up', 'status-return'],
['Ikke tilgjengelig', 'Ikke tilgjengelig', 'ti-ban', 'status-grey'], ['Ugyldig', 'Ugyldig', 'ti-alert-triangle', 'status-bad']];

function hitDistance(r, params) {
	return params.lat && params.lng ? ResourceFilter.distanceKm(+params.lat, +params.lng, +r.latitude, +r.longitude) : null;
}

function renderHits(params) {
	var shown = hitsOnly ? lastHits.filter(function (r) { return hitsOnly.includes(r.id); }) : lastHits;
	document.getElementById('tabHitsCount').textContent = shown.length;
	document.getElementById('hitsOpenList').href = document.getElementById('hitsOpenList').dataset.url + '?' + new URLSearchParams(params);
	if (panelView !== 'hits') return;
	var hits = shown.slice().sort(function (a, b) {
		return params.lat ? hitDistance(a, params) - hitDistance(b, params) : (a.name || '').localeCompare(b.name || '', 'nb');
	});
	document.getElementById('hitsSummary').innerHTML = '<i class="ti ti-filter" aria-hidden="true"></i> ' + hits.length + (hits.length === 1 ? ' ressurs' : ' ressurser')
		+ (params.lat ? ' <span class="fw-normal text-body-secondary">· nærmest først</span>' : '');

	var chips = '';
	if (hitsOnly) chips += `<button type="button" class="hits-chip" data-clear="box"><i class="ti ti-stack-2" aria-hidden="true"></i> ${hitsOnly.length} på samme sted <i class="ti ti-x" aria-hidden="true"></i><span class="visually-hidden">Fjern</span></button>`;
	if (params.lat && params.radius) chips += `<button type="button" class="hits-chip" data-clear="radius"><i class="ti ti-map-pin" aria-hidden="true"></i> Innen ${kmText(roundKm(parseFloat(params.radius)))} <i class="ti ti-x" aria-hidden="true"></i><span class="visually-hidden">Fjern</span></button>`;

	var html = chips ? `<div class="hits-chips">${chips}</div>` : '';
	hitGroups.forEach(function (g) {
		var inGroup = hits.filter(function (r) { return (r.status || 'Ledig') === g[0]; });
		if (inGroup.length === 0) return;
		html += `<div class="hit-group"><i class="ti ${g[2]}" aria-hidden="true"></i> ${g[1]} · ${inGroup.length}</div>`;
		inGroup.forEach(function (r) {
			var km = hitDistance(r, params);
			var icon = (r.icon || 'map-pin').replace(/^ti-/, '').replace(/[^a-z0-9-]/gi, ''); // only letters, numbers and - in the class
			var iconCss = g[0] === 'Ledig' ? '' : g[0] === 'Lever tilbake' ? 'list-icon-return' : 'list-icon-busy';
			html += `<button type="button" class="hit-row" data-id="${r.id}">`
				+ `<span class="list-icon ${iconCss}"><i class="ti ti-${icon}" aria-hidden="true"></i></span>`
				+ `<span class="hit-text"><span class="hit-name">${escapeHtml(r.name)}${r.reports > 0 ? ' <span class="res-flag">⚑ ' + r.reports + '</span>' : ''}</span>`
				+ `<span class="hit-sub">${escapeHtml(r.type)}${km == null ? '' : ' · ' + km.toFixed(1).replace('.', ',') + ' km'}</span></span>`
				+ `<span class="status-badge ${g[3]}"><i class="ti ${g[2]}" aria-hidden="true"></i> ${escapeHtml(r.freeFrom || g[0])}</span></button>`;
		});
	});
	if (hits.length === 0) html += '<p class="small text-body-secondary mt-3">Ingen ressurser passer filteret.</p>';
	var box = document.getElementById('hitsList');
	box.innerHTML = html;
	box.querySelectorAll('.hits-chip').forEach(function (chip) {
		chip.addEventListener('click', function () {
			if (chip.dataset.clear === 'box') { hitsOnly = null; renderHits(window.getResourceParams()); }
			else document.getElementById('radiusRemove').click(); // the same as "Fjern" in "Ressurser i området"
		});
	});
	box.querySelectorAll('.hit-row').forEach(function (row) {
		row.addEventListener('click', function () {
			var id = parseInt(row.dataset.id, 10);
			if (markersById[id]) map.setView(markersById[id].getLatLng(), Math.max(map.getZoom(), 15), { animate: false });
			openResource(id, true);
		});
	});
}

// Eksporter in "Liste": the same resources as CSV or JSON (resource-export.js)
document.querySelectorAll('[data-map-export]').forEach(function (button) {
	button.addEventListener('click', function () {
		var params = window.getResourceParams();
		var rows = lastHits.map(function (r) {
			var km = hitDistance(r, params);
			return {
				Navn: r.name, Type: r.type, Status: r.freeFrom || r.status || 'Ledig',
				Kommune: (r.municipality || '').toLowerCase().replace(/(^|[\s-])\p{L}/gu, function (c) { return c.toUpperCase(); }),
				Breddegrad: r.latitude, Lengdegrad: r.longitude, 'Avstand (km)': km == null ? '' : Math.round(km * 10) / 10
			};
		});
		ResourceExport.download(rows, 'ressurser-kart', button.dataset.mapExport);
	});
});

// ✕ or Esc: close the panel, and the need if one is open
function closeSidePanel() {
	exitNeedMode();
	panelView = null;
	needUrl = null;
	needLatLng = null;
	hitsOnly = null;
	fromHits = false;
	openResourceId = null;
	document.getElementById('sidePanel').hidden = true;
	document.body.classList.remove('map-panel-open');
	placeRadiusBar(null); // phones: "Ressurser i området" floats over the map again
	moveMapControls();
	document.getElementById('resourcePanelFrame').src = 'about:blank';
	document.getElementById('needPanelFrame').src = 'about:blank';
}

// Need mode: the open resource can be chosen for the need that is open
function renderPick() {
	var box = document.getElementById('resourcePanelPick');
	if (panelView !== 'resource' || !needMode || openResourceId == null || !needMode.suggestions.includes(openResourceId)) { box.hidden = true; return; }
	var picked = needMode.picked.includes(openResourceId);
	box.hidden = false;
	box.innerHTML = '';
	var button = document.createElement('button');
	button.type = 'button';
	button.className = 'btn w-100 ' + (picked ? 'btn-outline-secondary' : 'btn-success');
	button.textContent = (picked ? '✕ Fjern fra ' : '✓ Velg til ') + needMode.name;
	button.addEventListener('click', function () {
		document.getElementById('needPanelFrame').contentWindow.postMessage(
			{ type: 'need-pick', resourceId: openResourceId }, window.location.origin);
		var name = markersById[openResourceId] ? markersById[openResourceId].resource.name : 'Ressursen';
		showToast((picked ? '✕ ' + name + ' er fjernet fra ' : '✓ ' + name + ' er valgt til ') + needMode.name);
		showView('need'); // back to the need, so you see it ticked
	});
	box.appendChild(button);
}

// A short message at the bottom for 3 seconds (help with AI)
var toastTimer = null;
function showToast(text) {
	var toast = document.getElementById('mapToast');
	toast.textContent = text;
	toast.hidden = false;
	clearTimeout(toastTimer);
	toastTimer = setTimeout(function () { toast.hidden = true; }, 3000);
}

// Esc closes the side panel
document.addEventListener('keydown', function (e) {
	if (e.key === 'Escape' && panelView) closeSidePanel();
});

// The side panel's width: drag the right edge (or ← → on the keyboard).
// The width is remembered (help with AI) - Docs: Pointer events (MDN) - https://developer.mozilla.org/docs/Web/API/Pointer_events
function setPanelWidth(px) {
	var max = Math.max(320, window.innerWidth * 0.8);
	px = Math.min(Math.max(px, 320), max);
	document.getElementById('sidePanel').style.width = px + 'px';
	moveMapControls();
	try { localStorage.setItem('panelWidth', px); } catch (e) { }
}

function makeResizable(panel, handle) {
	handle.addEventListener('pointerdown', function (e) {
		e.preventDefault();
		panel.classList.add('resizing');
		function move(ev) { setPanelWidth(ev.clientX); }
		function up() {
			panel.classList.remove('resizing');
			window.removeEventListener('pointermove', move);
			window.removeEventListener('pointerup', up);
		}
		window.addEventListener('pointermove', move);
		window.addEventListener('pointerup', up);
	});
	// Keyboard: → makes it wider, ← narrower
	handle.addEventListener('keydown', function (e) {
		if (e.key === 'ArrowRight') { setPanelWidth(panel.offsetWidth + 40); e.preventDefault(); }
		if (e.key === 'ArrowLeft') { setPanelWidth(panel.offsetWidth - 40); e.preventDefault(); }
	});
}

makeResizable(document.getElementById('sidePanel'), document.getElementById('sidePanelResize'));
try { var savedWidth = parseInt(localStorage.getItem('panelWidth'), 10); if (savedWidth) setPanelWidth(savedWidth); } catch (e) { }

// The Filter button on the map, under + and −. It opens the filter in the side panel (help with AI)
// Docs: Leaflet Control - https://leafletjs.com/reference.html#control
var FilterControl = L.Control.extend({
	options: { position: 'topleft' },
	onAdd: function () {
		var button = L.DomUtil.create('button', 'btn btn-success shadow-sm d-flex align-items-center gap-2');
		button.type = 'button';
		button.innerHTML = '<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16" fill="currentColor" viewBox="0 0 16 16" aria-hidden="true"><path d="M1.5 1.5A.5.5 0 0 1 2 1h12a.5.5 0 0 1 .5.5v2a.5.5 0 0 1-.128.334L10 8.692V13.5a.5.5 0 0 1-.342.474l-3 1A.5.5 0 0 1 6 14.5V8.692L1.628 3.834A.5.5 0 0 1 1.5 3.5z" /></svg>'
			+ '<span>Filter</span><span id="rfCount" class="badge text-bg-light" hidden></span>';
		L.DomEvent.disableClickPropagation(button);
		L.DomEvent.on(button, 'click', function () {
			if (panelView === 'filter' || panelView === 'hits') closeSidePanel(); else showView('filter');
		});
		return button;
	}
});
new FilterControl().addTo(map);

// The chips with what is chosen, under the Filter button (filled by resource-filter.js)
var ChipsControl = L.Control.extend({
	options: { position: 'topleft' },
	onAdd: function () {
		var box = L.DomUtil.create('div', 'rf-chips');
		box.id = 'rfChips';
		box.hidden = true;
		L.DomEvent.disableClickPropagation(box);
		return box;
	}
});
new ChipsControl().addTo(map);

// "↩︎ 2 skal leveres tilbake" at the top, next to Filter: a click zooms to them (help with AI)
var ReturnControl = L.Control.extend({
	options: { position: 'topleft' },
	onAdd: function () {
		var button = L.DomUtil.create('button', 'return-chip');
		button.type = 'button';
		button.id = 'returnChip';
		button.hidden = true;
		L.DomEvent.disableClickPropagation(button);
		L.DomEvent.on(button, 'click', function () {
			var markers = returnLayer.getLayers();
			if (markers.length === 1) zoomToResource(markers[0].resource.id);
			else if (markers.length > 1) map.fitBounds(L.featureGroup(markers).getBounds(), { padding: [60, 60] });
		});
		return button;
	}
});
new ReturnControl().addTo(map);

function updateReturnChip() {
	var chip = document.getElementById('returnChip');
	var count = returnLayer.getLayers().length;
	chip.hidden = count === 0;
	chip.innerHTML = '<i class="ti ti-arrow-back-up" aria-hidden="true"></i> ' + count + ' skal leveres tilbake';
}

// + − and Filter move to the right of the side panel while it is open, so they are never hidden under it.
// Phones: the sheet is at the bottom, so nothing moves sideways
function moveMapControls() {
	var panel = document.getElementById('sidePanel');
	var side = !panel.hidden && !isPhone();
	document.querySelector('.leaflet-left').style.left = side ? panel.offsetWidth + 'px' : '';
	// "Ressurser i området" stays in the middle of the part of the map you can see
	var left = side ? panel.offsetWidth : 0;
	['radiusBar', 'radiusBarSmall'].forEach(function (id) { document.getElementById(id).style.left = 'calc(' + left + 'px + (100% - ' + left + 'px) / 2)'; });
}

// "Vis på kartet" in the filter (only on Kart): turn resources and needs on and off.
// Kept in the URL as hide=resources / hide=needs, like the rest of the filter (help with AI)
function applyLayerChoices(params) {
	var hide = (params.hide || '').split(',');
	if (hide.includes('resources')) map.removeLayer(markerLayer); else map.addLayer(markerLayer);
	if (hide.includes('resources')) map.removeLayer(returnLayer); else map.addLayer(returnLayer);
	if (hide.includes('actors')) map.removeLayer(actorLayer); else map.addLayer(actorLayer);
	document.getElementById('rfShowActors').checked = !hide.includes('actors');
	if (canNeeds) {
		if (hide.includes('needs')) map.removeLayer(needLayer); else map.addLayer(needLayer);
	}
	document.getElementById('rfShowResources').checked = !hide.includes('resources');
	var needsBox = document.getElementById('rfShowNeeds');
	if (needsBox) needsBox.checked = !hide.includes('needs');
	// Type and status only matter for resources: greyed out while resources are hidden
	document.getElementById('rfPanel').classList.toggle('rf-resources-off', hide.includes('resources'));
}

function changeLayerChoice() {
	var hide = [];
	if (!document.getElementById('rfShowResources').checked) hide.push('resources');
	var needsBox = document.getElementById('rfShowNeeds');
	if (needsBox && !needsBox.checked) hide.push('needs');
	if (!document.getElementById('rfShowActors').checked) hide.push('actors');
	var params = window.getResourceParams();
	params.hide = hide.join(',');
	window.applyResourceParams(params);
}

document.getElementById('rfShowResources').addEventListener('change', changeLayerChoice);
document.getElementById('rfShowActors').addEventListener('change', changeLayerChoice);
if (document.getElementById('rfShowNeeds')) document.getElementById('rfShowNeeds').addEventListener('change', changeLayerChoice);

// Tegnforklaring nede til høyre: what the colours and signs on the map mean. Open/closed is remembered (help with AI)
// Docs: <details> (MDN) - https://developer.mozilla.org/docs/Web/HTML/Element/details
var LegendControl = L.Control.extend({
	options: { position: 'bottomright' },
	onAdd: function () {
		var box = L.DomUtil.create('details', 'map-legend');
		// The pins and colours on the map (help with AI): icon + text in every row, so nothing relies on colour alone
		var pin = function (colour) { return '<svg class="legend-pin" viewBox="0 0 36 46" width="14" height="18" aria-hidden="true"><path fill="' + colour + '" d="M18 45 C6 30 2 24 2 17 A16 16 0 0 1 34 17 C34 24 30 30 18 45Z"/></svg>'; };
		// What each group sees (help with AI): admin/operator = resources, actors and needs.
		// Guests and users = Kriser first (the most important for them), then actors; resources only when signed in
		var resources = '<div class="map-legend-title">Ressurser</div>'
			+ '<div>' + pin('#2f8a3a') + 'Ledig nå (ikonet viser typen)</div>'
			+ '<div>' + pin('#888780') + 'I bruk, ledig senere eller ikke tilgjengelig</div>'
			+ '<div><span class="legend-return">↩︎</span>Skal leveres tilbake</div>'
			+ '<div><span class="legend-cluster">2</span>Flere ressurser på samme sted</div>';
		var actors = '<div class="map-legend-title">Offentlige aktører</div>'
			+ '<div><img src="/images/permanent-map-icons/police.png" width="16" height="16" alt="" class="legend-img" />Politi, brann og sykehus</div>';
		var needs = '<div class="map-legend-title">Behov</div>'
			+ '<div><span class="legend-square need-akutt"></span>Akutt</div>'
			+ '<div><span class="legend-square need-planlagt"></span>Planlagt</div>'
			+ '<div><span class="legend-circle"></span>Området behovet gjelder</div>'
			+ '<div class="map-legend-title">Når du jobber med et behov</div>'
			+ '<div><span class="ring-dot"></span>Kan velges</div>'
			+ '<div><span class="ring-dot ring-picked">✓</span>Valgt</div>'
			+ '<div><span class="legend-line"></span>Valgt til behovet</div>'
			+ '<div><span class="meeting-flag meeting-flag-xs"><i class="ti ti-flag" aria-hidden="true"></i></span>Kontaktpunkt</div>';
		var crises = '<div class="map-legend-title">Kriser</div>'
			+ '<div><span class="legend-crisis is-acute"><i class="ti ti-alarm" aria-hidden="true"></i></span>Akutt – skjer nå</div>'
			+ '<div><span class="legend-crisis is-planned"><i class="ti ti-calendar" aria-hidden="true"></i></span>Planlagt – f.eks. en øvelse</div>'
			+ '<div class="legend-note">Klikk for mer info</div>';
		box.innerHTML = '<summary>ⓘ Tegnforklaring</summary>'
			+ (canNeeds
				? resources + actors + needs
				: crises + actors + (signedIn ? resources : '<div class="map-legend-title legend-note">Ressurser (bare innlogget)</div>'));

		try { box.open = localStorage.getItem('legendOpen') !== '0'; } catch (e) { } // open the first time, closed only if the user closed it
		box.addEventListener('toggle', function () {
			try { localStorage.setItem('legendOpen', box.open ? '1' : '0'); } catch (e) { }
		});
		L.DomEvent.disableClickPropagation(box);
		L.DomEvent.disableScrollPropagation(box);
		return box;
	}
});
new LegendControl().addTo(map);