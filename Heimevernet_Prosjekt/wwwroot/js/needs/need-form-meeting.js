// «Meld behov» (help with AI): the kontaktpunkt (purple flag) and «+ Info til innbyggere». Loaded after need-form-place.js

// ---- Kontaktpunkt (help with AI): one short row over the map. «Endre» opens a small menu with «Samme sted som behovet»,
// «Velg på kartet» and a name/explanation field (e.g. «inngang bak»). The flag is purple, with a dashed line to the need.
// Docs: Bootstrap Dropdowns - https://getbootstrap.com/docs/5.3/components/dropdowns/
// Docs: Leaflet DivIcon and Polyline - https://leafletjs.com/reference.html
// Docs: Kartverket Adresse-API, punktsok - https://ws.geonorge.no/adresser/v1/#/default/get_punktsok
const meetingName = document.getElementById('MeetingPointName');
const meetingLat = document.getElementById('MeetingLatitude');
const meetingLng = document.getElementById('MeetingLongitude');
const meetingToggle = document.getElementById('meetingToggle');
const meetingNoteBox = document.getElementById('meetingNoteBox');
const meetingNameInput = document.getElementById('meetingNameInput');
const pickBar = document.getElementById('meetingPickBar');
const meetingMenu = () => bootstrap.Dropdown.getOrCreateInstance(meetingToggle);
let meetingMarker = null;
let meetingLine = null;

function hasMeeting() {
    return meetingLat.value !== '' && meetingLng.value !== '';
}

// Distance in km between two points (the haversine formula)
function distanceKm(lat1, lng1, lat2, lng2) {
    const rad = d => d * Math.PI / 180;
    const a = Math.sin(rad(lat2 - lat1) / 2) ** 2
        + Math.cos(rad(lat1)) * Math.cos(rad(lat2)) * Math.sin(rad(lng2 - lng1) / 2) ** 2;
    return 6371 * 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
}

function kmText(km) {
    return km < 1 ? Math.round(km * 100) * 10 + ' m' : km.toFixed(1).replace('.', ',') + ' km';
}

function drawMeeting() {
    tellMap();
    if (meetingMarker) { pickMap.removeLayer(meetingMarker); meetingMarker = null; }
    if (meetingLine) { pickMap.removeLayer(meetingLine); meetingLine = null; }

    // The row: the name and the distance from the need. The name field only when there is an own place
    const own = hasMeeting();
    const lat = parseFloat(meetingLat.value);
    const lng = parseFloat(meetingLng.value);
    const needLat = parseFloat(latField.value);
    const needLng = parseFloat(lngField.value);
    const hasNeed = !isNaN(needLat) && !isNaN(needLng);
    document.getElementById('meetingText').textContent = own ? (meetingName.value || 'Kontaktpunkt') : 'Samme sted som behovet';
    document.getElementById('meetingDistance').textContent = own && hasNeed ? ' · ' + kmText(distanceKm(needLat, needLng, lat, lng)) : '';
    meetingNoteBox.hidden = !own;
    updateSubmit();
    if (!own) return;

    meetingMarker = L.marker([lat, lng], {
        draggable: true,
        title: meetingName.value || 'Kontaktpunkt',
        icon: L.divIcon({ className: '', html: '<div class="meeting-flag"><i class="ti ti-flag" aria-hidden="true"></i></div>', iconSize: [26, 26], iconAnchor: [13, 13] })
    }).addTo(pickMap);
    meetingMarker.bindTooltip('⚑ ' + (meetingName.value || 'Kontaktpunkt'));
    meetingMarker.on('dragend', () => setMeeting(meetingMarker.getLatLng(), true));
    if (hasNeed) {
        meetingLine = L.polyline([[needLat, needLng], [lat, lng]], { color: '#7A5AF8', weight: 2, dashArray: '6 6', interactive: false }).addTo(pickMap);
    }
}

// A click on the map: the nearest address from Kartverket becomes the name (or «Valgt punkt»), then the menu opens
// so the operator can add an explanation. keepName: the flag was only dragged
async function setMeeting(latlng, keepName) {
    meetingLat.value = latlng.lat.toFixed(6);
    meetingLng.value = latlng.lng.toFixed(6);
    if (!keepName || !meetingName.value) meetingName.value = 'Valgt punkt';
    meetingNameInput.value = meetingName.value;
    drawMeeting();
    if (keepName) return;

    try {
        const url = `https://ws.geonorge.no/adresser/v1/punktsok?lat=${latlng.lat}&lon=${latlng.lng}&radius=200&treffPerSide=1&utkoordsys=4258`;
        const a = (await (await fetch(url)).json()).adresser?.[0];
        if (a?.adressetekst && meetingName.value === 'Valgt punkt' && meetingLat.value === latlng.lat.toFixed(6)) {
            meetingName.value = a.adressetekst;
            meetingNameInput.value = a.adressetekst;
            drawMeeting();
        }
    } catch {
        // No address: «Valgt punkt» is kept
    }
    meetingMenu().show();
    meetingNameInput.focus();
    meetingNameInput.setSelectionRange(meetingNameInput.value.length, meetingNameInput.value.length);
}

// «Velg på kartet»: a purple stripe over the map, and the next click sets the flag.
// location-picker.js checks window.pickingMeeting, so the need's pin stays where it is
function stopPicking() {
    window.pickingMeeting = false;
    pickBar.hidden = true;
    pickMap.getContainer().style.cursor = '';
    tellMap();
}

document.getElementById('meetingSame').addEventListener('click', () => {
    meetingLat.value = '';
    meetingLng.value = '';
    meetingName.value = '';
    meetingNameInput.value = '';
    stopPicking();
    meetingMenu().hide();
    drawMeeting();
});

document.getElementById('meetingPick').addEventListener('click', () => {
    meetingMenu().hide();
    window.pickingMeeting = true;
    pickBar.hidden = false;
    pickMap.getContainer().style.cursor = 'crosshair';
    pickBar.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
});
document.getElementById('meetingPickCancel').addEventListener('click', stopPicking);
document.addEventListener('keydown', e => { if (e.key === 'Escape' && window.pickingMeeting) stopPicking(); });

pickMap.on('click', e => {
    if (!window.pickingMeeting) return;
    stopPicking();
    setMeeting(e.latlng, false);
});

// The name or explanation the operators and owners see, e.g. «Lund skole, inngang bak». Enter closes the menu, not the form
meetingNameInput.value = meetingName.value;
meetingNameInput.addEventListener('input', () => {
    meetingName.value = meetingNameInput.value.trim();
    drawMeeting();
});
meetingNameInput.addEventListener('keydown', e => {
    if (e.key !== 'Enter') return;
    e.preventDefault();
    meetingMenu().hide();
});

// The dashed line follows the need when its pin moves
latField.addEventListener('change', drawMeeting);

// ---- «+ Info til innbyggere» (help with AI): an optional short text, published on the front page when the need is created.
// «✕ Fjern» closes the box and empties the text, so nothing is published ----
const publicButton = document.getElementById('addPublic');
if (publicButton) {
    const publicBox = document.getElementById('publicBox');
    const publicField = document.getElementById('PublicText');
    const publicCount = document.getElementById('publicCount');
    const countPublic = () => { publicCount.textContent = `${publicField.value.length} / 300`; };
    const showPublic = open => { publicBox.hidden = !open; publicButton.hidden = open; };
    if (publicField.value) showPublic(true);
    countPublic();
    publicButton.addEventListener('click', () => { showPublic(true); publicField.focus(); });
    document.getElementById('removePublic').addEventListener('click', () => {
        publicField.value = '';
        countPublic();
        showPublic(false);
        publicButton.focus();
    });
    publicField.addEventListener('input', countPublic);
    publicBox.querySelectorAll('[data-quick]').forEach(b => b.addEventListener('click', () => {
        publicField.value = b.dataset.quick;
        countPublic();
        publicField.focus();
        publicField.setSelectionRange(publicField.value.length, publicField.value.length);
    }));
}