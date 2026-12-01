// «Meld behov» (help with AI): Akutt/Planlagt, the circle and radius, the bar at the bottom, «Legg til i …»,
// the description and the height on big screens. Loaded after need-form.js

// ---- Akutt / Planlagt, and "+ Frist" ----
function isPlanned() {
    return document.getElementById('urgencyPlanlagt').checked;
}

function applyUrgency() {
    const planned = isPlanned();
    const toValue = document.getElementById('NeededTo').value;
    document.getElementById('fromCol').hidden = !planned;
    document.getElementById('toCol').hidden = !planned && !toValue && !deadlineOpen;
    document.getElementById('toLabel').textContent = planned ? 'Til (valgfritt)' : 'Innen';
    document.getElementById('addDeadline').hidden = planned || !!toValue || deadlineOpen;
    drawRadius();
    updateSubmit();
}
let deadlineOpen = false;
document.getElementById('addDeadline').addEventListener('click', () => {
    deadlineOpen = true;
    applyUrgency();
    document.getElementById('NeededTo').focus();
});
document.querySelectorAll('input[name="Urgency"]').forEach(r => r.addEventListener('change', applyUrgency));

// ---- The circle for the need (pickMap comes from location-picker.js) ----
let radiusCircle = null;
function drawRadius() {
    if (typeof pickMap === 'undefined') return;
    tellMap();
    if (radiusCircle) {
        pickMap.removeLayer(radiusCircle);
        radiusCircle = null;
    }
    const lat = parseFloat(latField.value);
    const lng = parseFloat(lngField.value);
    const km = parseFloat(radiusSelect.value);
    if (chosen || isNaN(lat) || isNaN(lng) || !(km > 0)) return; // nothing typed yet: no circle
    radiusCircle = L.circle([lat, lng], {
        radius: Math.min(km, 50) * 1000,
        color: isPlanned() ? '#E69500' : '#E24B4A',
        dashArray: '8 6',
        fillOpacity: 0.08
    }).addTo(pickMap);
    fitCircle();
}

// ---- The whole circle on the small map (help with AI): when it doesn't fit (a bigger radius, or «Rediger» opens
// zoomed in), the map flies out so all of it is seen. It waits 300 ms, so typing 7,5 is one move, not three.
// In the side panel the big map does this instead (drawNeedPlace in Views/Home/Map.cshtml)
// Docs: Leaflet flyToBounds - https://leafletjs.com/reference.html#map-flytobounds
let fitTimer = null;
function fitCircle() {
    if (formInPanel) return;
    clearTimeout(fitTimer);
    fitTimer = setTimeout(() => {
        if (!radiusCircle) return;
        const bounds = radiusCircle.getBounds();
        if (!pickMap.getBounds().contains(bounds)) pickMap.flyToBounds(bounds, { padding: [20, 20], duration: 0.5 });
    }, 300);
}

// ---- The radius (help with AI): the list has the usual sizes and «Annen …». A size fills the km box (RadiusKm, the one
// that is sent); «Annen …» shows the box so the operator types the size, e.g. 7,5. The circle follows while typing ----
const radiusChoice = document.getElementById('radiusChoice');
const radiusOtherBox = document.getElementById('radiusOtherBox');
radiusChoice.addEventListener('change', () => {
    const other = radiusChoice.value === 'other';
    radiusOtherBox.hidden = !other;
    if (other) {
        radiusSelect.focus();
        radiusSelect.select();
    } else {
        radiusSelect.value = radiusChoice.value;
    }
    drawRadius();
});
radiusSelect.addEventListener('input', drawRadius);
radiusSelect.addEventListener('change', drawRadius);

// ---- The bar at the bottom: summary and the button ----
function updateSubmit() {
    const n = lines.length;
    submitButton.textContent = editing ? 'Lagre endringer'
        : chosen ? `Legg til ${n} behov i ${chosen.name}`
            : `Meld ${n} behov`;
    const where = document.getElementById('Address').value.trim() || (latField.value ? 'Valgt punkt' : 'Velg sted');
    const parts = [chosen ? 'Legges til i ' + chosen.name : (isPlanned() ? '📅 Planlagt' : '⏰ Akutt'), '📍 ' + where];
    if (hasMeeting()) parts.push('⚑ ' + (meetingName.value || 'Kontaktpunkt'));
    parts.push(totalCount() + ' stk');
    document.getElementById('needSummary').textContent = parts.join(' · ');
}
document.getElementById('Address').addEventListener('input', updateSubmit);

// ---- "Legg til i ..." or "Nytt behov" ----
let activeNeeds = [];
let chosen = null;            // the active need we add to, or null = new need
let userChoseNew = false;     // the user clicked "Nytt behov": don't pick for them again

function applyMode() {
    existingField.value = chosen ? chosen.id : '';
    document.getElementById('newNeedFields').hidden = !!chosen;
    document.getElementById('radiusWrap').hidden = !!chosen;
    const info = document.getElementById('addingInfo');
    info.hidden = !chosen;
    info.textContent = chosen
        ? `Behovene legges til i «${chosen.name}» (${chosen.urgency.toLowerCase()}). Navn og tid hentes derfra.`
        : '';
    document.getElementById('linesLegend').textContent = chosen ? 'Hva trengs i tillegg?' : 'Hva trengs?';
    drawRadius();
    updateSubmit();
}

function renderBox() {
    const box = document.getElementById('activeBox');
    const list = document.getElementById('activeList');
    list.replaceChildren();
    box.hidden = activeNeeds.length === 0;

    // One button per active need, with the distance on it, and "Nytt behov" (textContent: names from users can't run as code)
    const buttons = el('div', 'd-flex flex-wrap gap-2');
    activeNeeds.forEach(need => {
        const button = el('button', 'btn btn-sm ' + (chosen && chosen.id === need.id ? 'btn-warning' : 'btn-outline-warning'),
            (chosen && chosen.id === need.id ? '✓ ' : '') + `Legg til i ${need.name} · ${String(need.distanceKm).replace('.', ',')} km`);
        button.type = 'button';
        button.addEventListener('click', () => { chosen = need; userChoseNew = false; renderBox(); applyMode(); });
        buttons.appendChild(button);
    });
    const newButton = el('button', 'btn btn-sm ' + (chosen ? 'btn-outline-warning' : 'btn-warning'), (chosen ? '' : '✓ ') + 'Nytt behov');
    newButton.type = 'button';
    newButton.addEventListener('click', () => { chosen = null; userChoseNew = true; renderBox(); applyMode(); });
    buttons.appendChild(newButton);
    list.appendChild(buttons);

    document.getElementById('alreadyReported').textContent = chosen && chosen.items.length
        ? 'Allerede meldt: ' + chosen.items.map(i => `${i.quantity} × ${i.type}`).join(' · ')
        : '';
}

// Ask the server: is the chosen place inside an active need? (not when editing: the need would find itself)
async function checkPlace() {
    updateSubmit();
    if (editing) {
        drawRadius();
        return;
    }
    const lat = parseFloat(latField.value);
    const lng = parseFloat(lngField.value);
    if (isNaN(lat) || isNaN(lng)) return;

    try {
        const response = await fetch(`${activeUrl}?lat=${lat}&lng=${lng}`);
        activeNeeds = response.ok ? await response.json() : [];
    } catch {
        activeNeeds = [];
    }

    // Keep the choice if it is still here; after a failed submit, keep the need from the server
    const fromServer = parseInt(existingField.value);
    if (chosen && !activeNeeds.some(n => n.id === chosen.id)) chosen = null;
    if (!chosen && !isNaN(fromServer)) chosen = activeNeeds.find(n => n.id === fromServer) || null;

    renderBox();
    applyMode();
}

latField.addEventListener('change', checkPlace);

// ---- The description: one line that grows while you write (up to about 5 lines) ----
const description = document.getElementById('Description');
function grow() {
    description.style.height = 'auto';
    description.style.height = Math.min(description.scrollHeight + 2, 140) + 'px';
}
description.addEventListener('input', grow);

// ---- Big screens: the form fills the screen exactly, so the page doesn't scroll (the lines scroll in their card) ----
// Docs: Element.getBoundingClientRect (MDN) - https://developer.mozilla.org/docs/Web/API/Element/getBoundingClientRect
const layout = document.getElementById('needLayout');
function fitToScreen() {
    if (window.innerWidth < 992) {
        layout.style.height = '';
    } else {
        const top = layout.getBoundingClientRect().top + window.scrollY;
        const footer = document.querySelector('footer');
        const below = (footer ? footer.offsetHeight : 0) + 24;
        layout.style.height = Math.max(520, window.innerHeight - top - below) + 'px';
    }
    if (typeof pickMap !== 'undefined') pickMap.invalidateSize(); // Leaflet must know the map changed size
}
window.addEventListener('resize', fitToScreen);
window.addEventListener('resize', drawQuick); // big screens show all the categories