// What is drawn on the map (help with AI): resources with popup and search, needs (circles for operators),
// "Kriser" for guests and users, and the offentlige aktører (police, fire station, hospital)
// onResourceSearch and onResourceSelected are called by resource-filter.js and the search in the top bar
// Docs: Leaflet - https://leafletjs.com/reference.html

// Text from users is escaped before it goes into the popup, so HTML in a name can't run as code (XSS)
function escapeHtml(text) {
	var div = document.createElement('div');
	div.textContent = text || '';
	return div.innerHTML;
}

//Ressurser hentes fra databasen og legges til på kartet som markører.
// params can contain search, type, lat, lng and radius (sent to MapResources in ResourceController)
function loadResources(params) {
	return fetch(mapConfig.mapResourcesUrl + '?' + new URLSearchParams(params))
		.then(response => response.json())
		.then(resources => {

			console.log("Ressurser hentet:", resources);
			markerLayer.clearLayers();
			returnLayer.clearLayers();
			markersById = {};
			var markers = [];
			// The filter: type and status are chosen here; search and distance are done by the server
			if (window.ResourceFilter) ResourceFilter.render(resources, params);
			resources = resources.filter(function (r) { return !window.ResourceFilter || ResourceFilter.matches(r, params); });
			lastHits = resources; // for "Liste" in the side panel
			renderHits(params);

			for (const resource of resources) {

				var lat = parseFloat(resource.latitude);
				var lng = parseFloat(resource.longitude);

				// Kontroller at koordinatene er gyldige
				if (isNaN(lat) || isNaN(lng)) {
					console.warn("Ugyldige koordinater:", resource);
					continue;
				}

				var icon = resourcePin(resource);

				var marker = L.marker([lat, lng], { icon: icon }).addTo(resource.status === 'Lever tilbake' ? returnLayer : markerLayer);

				// Hover: the name and the status ("Ledig fra 16:00", "I bruk: Flom Vennesla"). Click: the resource in the panel on the left
				var statusText = resource.freeFrom || (resource.usedByNeedName ? resource.status + ': ' + resource.usedByNeedName : resource.status || 'Ledig');
				marker.bindTooltip('<strong>' + escapeHtml(resource.name) + '</strong><br>' + escapeHtml(statusText), { direction: 'top', offset: [0, -40] });
				marker.on('click', function () { openResource(resource.id); });
				markers.push(marker);
				markersById[resource.id] = marker;
				marker.resource = resource;
			}
			updateReturnChip();
			if (needMode) showNeedMode();
			return markers;
		})
		.catch(error => {
			console.error("Feil ved henting av ressurser:", error);
			return [];
		});
}

window.onResourceSearch = async function (params) {
	var statusText = document.getElementById('globalSearchStatus');
	applyLayerChoices(params);

	// The circle: the chosen place in the middle, with the radius in km
	if (radiusCircle) {
		map.removeLayer(radiusCircle);
		radiusCircle = null;
	}
	if (params.lat && params.lng && params.radius) {
		radiusCircle = L.circle([parseFloat(params.lat), parseFloat(params.lng)], { radius: params.radius * 1000 }).addTo(map);
	}

	var markers = await loadResources(params);
	document.getElementById('rfResourcesCount').textContent = markers.length;
	updateRadiusBar(params, markers.length);

	// Only type/status chosen (no search or place): the map stays where it is, so it doesn't jump on every tick
	if (!params.search && !params.lat) {
		if (statusText) statusText.textContent = '';
		return;
	}

	if (statusText) {
		var found = markers.length === 1 ? '1 ressurs' : markers.length + ' ressurser';
		var radiusText = parseFloat(params.radius) < 1 ? (params.radius * 1000) + ' m' : params.radius + ' km';
		statusText.textContent = params.lat ? found + ' innen ' + radiusText : found + ' funnet';
	}

	// Move the map: to the circle, so all results fit, or to the only result
	if (radiusCircle) {
		map.fitBounds(radiusCircle.getBounds(), mapPadding());
	} else if (markers.length > 1) {
		map.fitBounds(L.featureGroup(markers).getBounds(), { padding: [40, 40] });
	} else if (markers.length === 1) {
		map.setView(markers[0].getLatLng(), 16);
	}
	if (params.search && markers.length === 1) openResource(markers[0].resource.id); // not while you tick in the filter
};

window.onResourceSelected = async function (resource) {
	if (resource.latitude == null || resource.longitude == null) {
		window.location.href = detailUrl + resource.id;
		return;
	}
	if (radiusCircle) {
		map.removeLayer(radiusCircle);
		radiusCircle = null;
	}
	updateRadiusBar({}, 0);
	await loadResources({});
	map.setView([resource.latitude, resource.longitude], 16);
	openResource(resource.id);
};

var canNeeds = mapConfig.canNeeds;
var needLayer = L.layerGroup();
var needDetailUrl = mapConfig.needDetailUrl;
var needCreateUrl = mapConfig.needCreateUrl;

function shortDate(utc) {
	if (!utc) return '';
	var date = new Date(utc.endsWith('Z') ? utc : utc + 'Z');
	return date.toLocaleDateString('nb-NO', { day: '2-digit', month: '2-digit', timeZone: 'Europe/Oslo' });
}

function loadNeeds() {
	if (!canNeeds) return Promise.resolve();
	return fetch(mapConfig.mapNeedsUrl)
		.then(response => response.ok ? response.json() : [])
		.then(needs => {
			needLayer.clearLayers();
			if (document.getElementById('rfNeedsCount')) document.getElementById('rfNeedsCount').textContent = needs.length;
			needs.forEach(need => {
				var lat = parseFloat(need.latitude);
				var lng = parseFloat(need.longitude);
				if (isNaN(lat) || isNaN(lng)) return;

				var planned = need.urgency === 'Planlagt';
				var colour = planned ? '#E69500' : '#E24B4A';
				var label = planned ? 'Planlagt ' + shortDate(need.neededFrom) : 'AKUTT';

				// The circle; bubblingMouseEvents: false so a click on it doesn't open the click menu as well
				L.circle([lat, lng], {
					radius: need.radiusKm * 1000,
					color: colour,
					weight: planned ? 3.5 : 3,
					dashArray: planned ? '4 6' : '8 6',
					fillOpacity: planned ? 0.12 : 0.08,
					bubblingMouseEvents: false
				}).addTo(needLayer);

				// Name and AKUTT/Planlagt as text above the square - Docs: Leaflet DivIcon
				L.marker([lat, lng], {
					icon: L.divIcon({
						className: 'need-label ' + (planned ? 'planlagt' : 'akutt'),
						html: '<span style="display:inline-block;transform:translateX(-50%);background:rgba(255,255,255,.85);padding:0 4px;border-radius:4px;">'
							+ escapeHtml(need.name) + ' · ' + escapeHtml(label) + '</span>',
						iconSize: null,
						iconAnchor: [0, 38]
					}),
					interactive: false
				}).addTo(needLayer);

				// Hover: the name and what is needed. Click: the need opens in the side panel, like a resource
				var items = need.items.map(i => `${i.quantity} × ${escapeHtml(i.type)}`).join('<br>');
				L.marker([lat, lng], {
					icon: L.divIcon({
						className: '',
						html: `<div class="need-marker ${planned ? 'need-planlagt' : 'need-akutt'}" aria-label="${escapeHtml(need.name)}: ${need.count} trengs">${need.count}</div>`,
						iconSize: [26, 26],
						iconAnchor: [13, 13]
					}),
					keyboard: true
				})
					.bindTooltip(`<strong>${escapeHtml(need.name)}</strong> · ${escapeHtml(label)}<br>${items}`, { direction: 'top', offset: [0, -14] })
					.on('click', function () { openNeedPanel(needDetailUrl + need.id, [lat, lng]); })
					.addTo(needLayer);
			});
		})
		.catch(error => console.error("Feil ved henting av behov:", error));
}

// Kriser for guests and users who don't see the needs: only needs with "Info til innbyggere",
// with the same info as on the front page. A click opens a small card (help with AI)
// Docs: Leaflet Popup - https://leafletjs.com/reference.html#popup
function osloTime(utc) {
	var date = new Date(utc.endsWith('Z') ? utc : utc + 'Z');
	var day = date.toLocaleDateString('nb-NO', { timeZone: 'Europe/Oslo' });
	var time = date.toLocaleTimeString('nb-NO', { hour: '2-digit', minute: '2-digit', timeZone: 'Europe/Oslo' });
	return day === new Date().toLocaleDateString('nb-NO', { timeZone: 'Europe/Oslo' }) ? time : shortDate(utc) + ' ' + time;
}

function loadPublicCrises() {
	return fetch(mapConfig.publicCrisesUrl)
		.then(response => response.ok ? response.json() : [])
		.then(crises => {
			needLayer.clearLayers();
			needLayer.addTo(map);
			crises.forEach(crisis => {
				var lat = parseFloat(crisis.latitude);
				var lng = parseFloat(crisis.longitude);
				if (isNaN(lat) || isNaN(lng)) return;
				var planned = crisis.urgency === 'Planlagt';
				var icon = planned ? 'ti-calendar' : 'ti-alarm';
				var when = planned ? 'Planlagt ' + shortDate(crisis.neededFrom) : 'Akutt · siden ' + osloTime(crisis.createdAt);
				var place = (crisis.place || '').toLowerCase().replace(/(^|[\s-])\p{L}/gu, function (c) { return c.toUpperCase(); });

				var card = '<div class="crisis-pop">'
					+ '<div class="crisis-pop-head ' + (planned ? 'is-planned' : 'is-acute') + '"><i class="ti ' + icon + '" aria-hidden="true"></i> ' + escapeHtml(when) + '</div>'
					+ '<strong class="crisis-pop-name">' + escapeHtml(crisis.name) + '</strong>'
					+ '<div class="crisis-pop-meta">' + (place ? '<i class="ti ti-map-pin" aria-hidden="true"></i> ' + escapeHtml(place) + ' · ' : '')
					+ 'Oppdatert ' + escapeHtml(osloTime(crisis.latestAt)) + '</div>'
					+ '<div><i class="ti ti-info-circle" aria-hidden="true"></i> ' + escapeHtml(crisis.latestText) + '</div>'
					+ '</div>';

				// Bigger and clearer than the operators' markers, with the name always shown under it (no circle for guests)
				L.marker([lat, lng], {
					icon: L.divIcon({
						className: '',
						html: `<div class="crisis-marker ${planned ? 'is-planned' : 'is-acute'}" aria-label="${escapeHtml(crisis.name)}"><i class="ti ${icon}" aria-hidden="true"></i></div>`,
						iconSize: [40, 40],
						iconAnchor: [20, 20]
					}),
					keyboard: true
				})
					.bindTooltip(escapeHtml(crisis.name), { permanent: true, direction: 'bottom', offset: [0, 18], className: 'crisis-name-tag' })
					.bindPopup(card, { maxWidth: 280 })
					.addTo(needLayer);
			});
		})
		.catch(error => console.error("Feil ved henting av kriser:", error));
}

// Offentlige aktører (police, fire station, hospital) from the group's PermanentMapMarkers - shown to everyone, also guests.
// Blue in the case = public actor; the group's own icons are used (getPermanentIcon) (help with AI)
var actorLayer = L.layerGroup().addTo(map);
function loadActors() {
	return fetch(mapConfig.actorsUrl)
		.then(response => response.ok ? response.json() : [])
		.then(actors => {
			actorLayer.clearLayers();
			document.getElementById('rfActorsCount').textContent = actors.length;
			actors.forEach(actor => {
				L.marker([actor.latitude, actor.longitude], { icon: getPermanentIcon(actor.iconType) })
					.bindTooltip('<strong>' + escapeHtml(actor.name) + '</strong><br>' + escapeHtml(actor.type), { direction: 'top', offset: [0, -38] })
					.bindPopup('<strong>' + escapeHtml(actor.name) + '</strong><br>' + escapeHtml(actor.description || actor.type))
					.addTo(actorLayer);
			});
		})
		.catch(error => console.error("Feil ved henting av offentlige aktører:", error));
}