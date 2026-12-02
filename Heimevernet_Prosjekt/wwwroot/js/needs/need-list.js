// Behov (Views/ResourceNeed/List.cshtml). Moved here from a <script> block in the view
// The filter on Behov (help with AI): search, urgency and status hide rows right away (the place is the area at the top).
// The choices are kept in the URL,
// so a link or "Tilbake" shows the same - Docs: URLSearchParams (MDN) - https://developer.mozilla.org/docs/Web/API/URLSearchParams
(function () {
    var search = document.getElementById('needSearch');
    if (!search) return; // no needs at all
    var boxes = Array.from(document.querySelectorAll('.need-filter'));
    var rows = Array.from(document.querySelectorAll('.need-row'));
    var chips = document.getElementById('needChips');

    // A click anywhere on a row opens the need, like on Ressursoversikt. Not on the links, the ⋯ menu or its buttons
    rows.forEach(function (row) {
        row.addEventListener('click', function (e) {
            if (!e.target.closest('a, button, form, .dropdown-menu')) window.location.href = row.dataset.href;
        });
    });

    function chosen(group) {
        return boxes.filter(function (b) { return b.dataset.group === group && b.checked; }).map(function (b) { return b.value; });
    }

    function reset() {
        search.value = '';
        boxes.forEach(function (b) { b.checked = false; });
    }

    // One chip; a click removes that one choice (textContent, so a name can't run as HTML)
    function addChip(label, remove, isReset) {
        var button = document.createElement('button');
        button.type = 'button';
        button.className = 'rf-chip' + (isReset ? ' rf-chip-reset' : '');
        button.textContent = isReset ? label : label + ' ✕';
        button.addEventListener('click', function () { remove(); apply(); });
        chips.appendChild(button);
    }

    function apply() {
        var text = search.value.trim().toLowerCase();
        var urgency = chosen('urgency');
        var status = chosen('status');
        var choices = (text !== '' ? 1 : 0) + urgency.length + status.length;
        var active = choices > 0;
        var total = 0;

        document.querySelectorAll('details[data-group]').forEach(function (group) {
            var shown = 0;
            group.querySelectorAll('.need-row').forEach(function (row) {
                var ok = (text === '' || row.dataset.text.includes(text))
                    && (urgency.length === 0 || urgency.includes(row.dataset.urgency))
                    && (status.length === 0 || status.includes(row.dataset.status));
                row.hidden = !ok;
                if (ok) shown++;
            });
            group.querySelector('[data-group-count]').textContent = shown;
            group.hidden = active && shown === 0; // boxes without hits are hidden while filtering
            if (active && shown > 0 && group.dataset.group === 'lost') group.open = true; // e.g. a search that only finds solved needs
            total += shown;
        });

        // A chosen row: bold name and a green number (the tick shows it too)
        boxes.forEach(function (b) { b.closest('.form-check').classList.toggle('is-picked', b.checked); });

        document.getElementById('needCount').textContent = active ? 'Viser ' + total + ' av ' + rows.length : rows.length + ' behov';
        document.getElementById('needBar').classList.toggle('is-filtered', active);
        document.getElementById('needNone').hidden = total > 0;
        document.getElementById('needResetTop').disabled = !active;
        var badge = document.getElementById('needFilterCount');
        badge.textContent = choices;
        badge.hidden = !active;

        chips.replaceChildren();
        if (text !== '') addChip('«' + search.value.trim() + '»', function () { search.value = ''; });
        boxes.filter(function (b) { return b.checked; }).forEach(function (b) {
            addChip(b.dataset.label, function () { b.checked = false; });
        });
        if (chips.children.length > 1) addChip('Nullstill alt', reset, true);
        chips.hidden = chips.children.length === 0;

        var params = new URLSearchParams();
        var region = new URLSearchParams(location.search).get('region');
        if (region) params.set('region', region); // the area stays in the address
        if (text !== '') params.set('q', search.value.trim());
        if (urgency.length > 0) params.set('haste', urgency.join(','));
        if (status.length > 0) params.set('status', status.join(','));
        history.replaceState(null, '', location.pathname + (params.toString() === '' ? '' : '?' + params));
    }

    // Start: the choices from the URL
    var start = new URLSearchParams(location.search);
    search.value = start.get('q') || '';
    var startChoices = {
        urgency: (start.get('haste') || '').split(','),
        status: (start.get('status') || '').split(',')
    };
    boxes.forEach(function (b) { b.checked = startChoices[b.dataset.group].includes(b.value); });

    search.addEventListener('input', apply);
    boxes.forEach(function (b) { b.addEventListener('change', apply); });
    ['needReset', 'needResetTop'].forEach(function (id) {
        document.getElementById(id).addEventListener('click', function () { reset(); apply(); });
    });
    apply();
})();

// Eksporter on Behov (help with AI): only the rows the filter shows, also in closed boxes (Løst)
document.querySelectorAll('[data-need-list-export]').forEach(function (button) {
    button.addEventListener('click', function () {
        var shownRows = Array.from(document.querySelectorAll('.need-row'))
            .filter(function (row) { return !row.hidden && !row.closest('[data-group]').hidden; });

        // Skriv ut / PDF: a line with what is filtered and when, every box opened (Løst too), then the print window
        if (button.dataset.needListExport === 'print') {
            var chipsList = Array.from(document.querySelectorAll('#needChips .rf-chip:not(.rf-chip-reset)'))
                .map(function (c) { return c.textContent.replace(' ✕', ''); });
            var area = new URLSearchParams(location.search).get('region');
            if (area && area !== 'alle') chipsList.unshift(area); // the area first on paper
            var chipsText = chipsList.join(' · ');
            document.getElementById('needPrintInfo').textContent = shownRows.length + ' behov'
                + (chipsText ? ' · ' + chipsText : '')
                + ' · Skrevet ut ' + new Date().toLocaleString('nb-NO', { dateStyle: 'short', timeStyle: 'short' });
            document.querySelectorAll('details[data-group]').forEach(function (g) { g.open = true; });
            window.print();
            return;
        }

        var data = shownRows.map(function (row) {
            var d = row.dataset;
            return {
                Navn: d.name, Status: d.statusLabel, Hastegrad: d.urgency, Sted: d.place,
                'Hva trengs': d.items, Meldt: d.created, 'Trengs fra': d.needed, Avsluttet: d.closed,
                Lenke: location.origin + d.href
            };
        });
        ResourceExport.download(data, 'behov', button.dataset.needListExport);
    });
});