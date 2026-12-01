// Click on the map and "Ressurser i området" (help with AI): choose a point, change the distance with the slider,
// the number, the quick buttons or the white dot on the circle, and the click menu (Meld behov, Ny ressurs, I området)
// On PC a popup at the point, on phones a sheet from the bottom
// Docs: Leaflet - https://leafletjs.com/reference.html

// "Velg punkt på kartet" i filter
var pickingCenter = false;
window.startPickCenter = function (callback) {
	pickingCenter = true;
	map.getContainer().style.cursor = 'crosshair';
	map.once('click', function (e) {
		map.getContainer().style.cursor = '';
		callback(e.latlng.lat, e.latlng.lng);
		pickingCenter = false;
	});
};

// "Ressurser i området" (help with AI): change the distance right on the map - the slider, the number,
// the quick buttons or the white dot on the edge of the circle. It uses the same radius in the URL as the filter
// Docs: Leaflet Marker (draggable) - https://leafletjs.com/reference.html#marker
var radiusQuick = [1, 2, 5, 10]; // 50 km was removed to make room for "Vis liste"; other distances can be typed in
var radiusHandle = null;
var radiusBarSmall = false; // true after "Ferdig", until a new point is chosen
var radiusPointKey = '';

// The slider goes from 0.1 to 500 km, with most of it for short distances (middle = about 7 km)
function sliderToKm(value) { return roundKm(0.1 * Math.pow(5000, value / 1000)); }
function kmToSlider(km) { return Math.round(1000 * Math.log(km / 0.1) / Math.log(5000)); }
function roundKm(km) { return km < 10 ? Math.round(km * 10) / 10 : Math.round(km); }
function kmText(km) { return km < 1 ? Math.round(km * 1000) + ' m' : String(km).replace('.', ',') + ' km'; }

// Use a new radius: the filter, the chips and the circle are updated, and the resources counted again
function applyRadius(km) {
	var params = window.getResourceParams();
	if (!params.lat) return;
	params.radius = String(Math.min(Math.max(roundKm(km), 0.1), 500));
	window.applyResourceParams(params);
}

// While dragging: only the circle and the numbers change; the resources are counted when you let go
function previewRadius(km, dragging) {
	if (!radiusCircle) return;
	radiusCircle.setRadius(km * 1000);
	showRadiusNumbers(km, dragging);
}

function showRadiusNumbers(km, dragging) {
	var slider = document.getElementById('radiusSlider');
	slider.value = kmToSlider(km);
	slider.setAttribute('aria-valuetext', kmText(km));
	document.getElementById('radiusNumber').value = km;
	if (radiusHandle) {
		if (!dragging) radiusHandle.setLatLng(edgePoint(km));
		radiusHandle.setTooltipContent(kmText(km));
	}
	document.querySelectorAll('.radius-chip').forEach(function (chip) {
		var on = parseFloat(chip.dataset.km) === km;
		chip.classList.toggle('active', on);
		chip.setAttribute('aria-pressed', on);
		chip.textContent = (on ? '✓ ' : '') + chip.dataset.km + ' km';
	});
}

// The point on the right edge of the circle (1 degree of latitude is about 111.32 km)
function edgePoint(km) {
	var center = radiusCircle.getLatLng();
	return L.latLng(center.lat, center.lng + km / (111.32 * Math.cos(center.lat * Math.PI / 180)));
}

// Called after every search or filter change: show, update or hide the bar, the small button and the dot
function updateRadiusBar(params, count) {
	var bar = document.getElementById('radiusBar');
	var small = document.getElementById('radiusBarSmall');
	if (radiusHandle) { map.removeLayer(radiusHandle); radiusHandle = null; }
	if (!radiusCircle) {
		bar.hidden = true;
		small.hidden = true;
		radiusPointKey = '';
		return;
	}
	var key = params.lat + ',' + params.lng;
	if (key !== radiusPointKey) radiusBarSmall = false; // a new point: show the whole bar again
	radiusPointKey = key;
	var km = roundKm(parseFloat(params.radius));
	var hits = count === 1 ? '1 treff' : count + ' treff';

	radiusHandle = L.marker(edgePoint(km), {
		draggable: true,
		keyboard: false, // the slider and the number field are the keyboard way
		icon: L.divIcon({ className: '', html: '<div class="radius-handle"></div>', iconSize: [22, 22], iconAnchor: [11, 11] })
	}).bindTooltip(kmText(km), { permanent: true, direction: 'top', offset: [0, -12] }).addTo(map);
	radiusHandle.on('drag', function (e) {
		previewRadius(roundKm(Math.max(map.distance(radiusCircle.getLatLng(), e.target.getLatLng()) / 1000, 0.1)), true);
	});
	radiusHandle.on('dragend', function (e) {
		applyRadius(map.distance(radiusCircle.getLatLng(), e.target.getLatLng()) / 1000);
	});

	document.getElementById('radiusBarCount').textContent = hits;
	small.textContent = '⟷ Innen ' + kmText(km) + ' · ' + hits + ' · Endre';
	bar.hidden = radiusBarSmall;
	small.hidden = !radiusBarSmall;
	showRadiusNumbers(km);
}

// The quick buttons and the other controls in the bar (set up once)
radiusQuick.forEach(function (km) {
	var chip = document.createElement('button');
	chip.type = 'button';
	chip.className = 'radius-chip';
	chip.dataset.km = km;
	chip.textContent = km + ' km';
	chip.addEventListener('click', function () { applyRadius(km); });
	document.getElementById('radiusChips').appendChild(chip);
});
document.getElementById('radiusSlider').addEventListener('input', function () { previewRadius(sliderToKm(this.value)); });
document.getElementById('radiusSlider').addEventListener('change', function () { applyRadius(sliderToKm(this.value)); });
document.getElementById('radiusNumber').addEventListener('change', function () {
	var km = parseFloat(this.value);
	if (!isNaN(km)) applyRadius(km);
});
document.getElementById('radiusRemove').addEventListener('click', function () {
	var params = window.getResourceParams();
	delete params.lat; delete params.lng; delete params.where; delete params.radius;
	window.applyResourceParams(params);
});
document.getElementById('radiusDone').addEventListener('click', function () {
	radiusBarSmall = true;
	document.getElementById('radiusBar').hidden = true;
	document.getElementById('radiusBarSmall').hidden = false;
});
document.getElementById('radiusBarSmall').addEventListener('click', function () {
	radiusBarSmall = false;
	document.getElementById('radiusBarSmall').hidden = true;
	document.getElementById('radiusBar').hidden = false;
	document.getElementById('radiusSlider').focus();
});

var resourceCreateUrl = mapConfig.resourceCreateUrl;
var mapUrl = mapConfig.mapUrl;
var signedIn = mapConfig.signedIn;

// Click on the map (help with AI): like Google Maps and Apple Kart - the address, three round buttons with text under,
// and what is near. On PC a popup at the point, on phones a sheet from the bottom. A pin shows the point
// Docs: Leaflet Popup - https://leafletjs.com/reference.html#popup
// Docs: Kartverket Adresse-API, punktsok - https://ws.geonorge.no/adresser/v1/#/default/get_punktsok
var pointPin = null;
var mapSheet = document.getElementById('mapSheet');

function roundButton(href, icon, text, css, onclick) {
	return `<a class="point-btn ${css}" href="${href}"${onclick ? ` onclick="${onclick}"` : ''}>`
		+ `<span class="point-icon"><i class="ti ti-${icon}" aria-hidden="true"></i></span>${text}</a>`;
}

function closePointMenu() {
	if (pointPin) { map.removeLayer(pointPin); pointPin = null; }
	mapSheet.hidden = true;
}

function pointMenu(latlng) {
	var lat = latlng.lat.toFixed(6);
	var lng = latlng.lng.toFixed(6);
	var radius = radiusCircle ? (radiusCircle.getRadius() / 1000) : 2;

	var buttons = '';
	if (canNeeds) {
		buttons += roundButton(`${needCreateUrl}?lat=${lat}&lng=${lng}&radius=${radius}`, 'alert-triangle', 'Meld behov', 'is-need', 'closePointMenu(); return openNeedPanel(this.href);');
	}
	buttons += roundButton(`${resourceCreateUrl}?lat=${lat}&lng=${lng}`, 'plus', 'Ny ressurs', 'is-resource');
	buttons += roundButton(`${mapUrl}?lat=${lat}&lng=${lng}&radius=${radius}`, 'radar', 'I området', 'is-area');

	// What is near: resources on the map within the radius, and active needs whose circle covers the point
	var resources = Object.values(markersById).filter(m => map.distance(m.getLatLng(), latlng) <= radius * 1000).length;
	var needs = 0;
	needLayer.eachLayer(l => { if (l instanceof L.Circle && map.distance(l.getLatLng(), latlng) <= l.getRadius()) needs++; });
	var near = [(resources === 1 ? '1 ressurs' : resources + ' ressurser') + ' innen ' + kmText(radius)];
	if (canNeeds && needs > 0) near.push(needs === 1 ? 'inne i 1 aktivt behov' : `inne i ${needs} aktive behov`);

	var box = document.createElement('div');
	box.className = 'point-menu';
	box.innerHTML = '<div class="point-addr">Henter adresse …</div><div class="point-sub"></div>'
		+ `<div class="point-buttons">${buttons}</div><div class="point-near">${near.join(' · ')}</div>`;

	// The nearest address within 1 km. More than 150 m away: «Nær …», like Google Maps (help with AI)
	fetch(`https://ws.geonorge.no/adresser/v1/punktsok?lat=${lat}&lon=${lng}&radius=1000&treffPerSide=1&utkoordsys=4258`)
		.then(response => response.json())
		.then(result => {
			var a = result.adresser && result.adresser[0];
			var far = a && a.meterDistanseTilPunkt > 150;
			box.querySelector('.point-addr').textContent = a ? (far ? 'Nær ' : '') + a.adressetekst : 'Valgt punkt';
			box.querySelector('.point-sub').textContent = a ? a.postnummer + ' ' + a.poststed + (far ? ' · ' + Math.round(a.meterDistanseTilPunkt) + ' m unna' : '')
				: lat.replace('.', ',') + ', ' + lng.replace('.', ',');
		})
		.catch(() => { box.querySelector('.point-addr').textContent = 'Valgt punkt'; });
	return box;
}

map.on('click', function (e) {
	// Not while "Velg punkt på kartet" is choosing the centre of the filter
	if (pickingCenter || placeMode || needPlaceOn || !signedIn) return;

	closePointMenu();
	var pin = L.marker(e.latlng, { interactive: false, keyboard: false }).addTo(map);
	pointPin = pin;
	var menu = pointMenu(e.latlng);

	if (window.innerWidth < 768) {
		document.getElementById('mapSheetBody').replaceChildren(menu);
		mapSheet.hidden = false;
	} else {
		// The pin goes away with its own popup (not a newer one)
		L.popup({ offset: [0, -30], maxWidth: 300 })
			.setLatLng(e.latlng)
			.setContent(menu)
			.on('remove', function () {
				map.removeLayer(pin);
				if (pointPin === pin) pointPin = null;
			})
			.openOn(map);
	}
});
document.getElementById('mapSheetClose').addEventListener('click', closePointMenu);