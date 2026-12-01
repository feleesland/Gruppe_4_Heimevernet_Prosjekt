// «Meld behov» (help with AI): talks to the big map when the form is in the side panel, and starts everything.
// Loaded last, when the functions in the other need-form files exist

// ---- In the side panel on the main map (help with AI): the small map is hidden, and the need is placed on the big map.
// The form tells the big map where the need is (pin, circle, kontaktpunkt); a click or a drag there sends the place back
// Docs: Window.postMessage (MDN) - https://developer.mozilla.org/docs/Web/API/Window/postMessage
function tellMap() {
    if (!formInPanel) return;
    const lat = parseFloat(latField.value);
    const lng = parseFloat(lngField.value);
    parent.postMessage({
        type: 'need-place',
        lat: isNaN(lat) ? null : lat,
        lng: isNaN(lng) ? null : lng,
        radiusKm: chosen ? 0 : parseFloat(radiusSelect.value),
        planned: isPlanned(),
        meeting: hasMeeting() ? { lat: parseFloat(meetingLat.value), lng: parseFloat(meetingLng.value), name: meetingName.value } : null,
        pickingMeeting: !!window.pickingMeeting
    }, location.origin);
}

if (formInPanel) {
    window.addEventListener('message', e => {
        if (e.origin !== location.origin || !e.data) return;
        if (!['need-map-click', 'need-place-picked', 'need-meeting-moved'].includes(e.data.type)) return;
        const latlng = L.latLng(e.data.lat, e.data.lng);
        if (e.data.type === 'need-map-click' && window.pickingMeeting) {
            // «Velg på kartet» for the kontaktpunkt: the click sets the flag
            stopPicking();
            setMeeting(latlng, false);
        } else if (e.data.type === 'need-meeting-moved') {
            setMeeting(latlng, true);
        } else {
            // The need's place: the same as a click on the small map (location-picker.js)
            setPosition(latlng.lat, latlng.lng);
            fillAddress(latlng.lat, latlng.lng);
            document.getElementById('geoStatus').textContent = 'Plassering valgt på kartet.';
        }
    });
    // «Velg på kartet» for the kontaktpunkt: the big map shows the purple stripe
    document.getElementById('meetingPick').addEventListener('click', tellMap);
    // The form is closed or saved: the big map removes the pin and the circle
    window.addEventListener('pagehide', () => parent.postMessage({ type: 'need-place', off: true }, location.origin));
}

drawMeeting();
drawAll();
applyUrgency();
grow();
fitToScreen();
checkPlace();   // e.g. when the form opens with a place from the main map
drawQuick();    // measure again now that the card has its height