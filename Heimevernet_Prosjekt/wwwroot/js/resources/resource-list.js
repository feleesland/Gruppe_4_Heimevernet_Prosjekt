// Ressursoversikt (Views/Resource/List.cshtml). Moved here from a <script> block in the view
// Ressursoversikt: the filter hides rows right away, without reloading.
// Search and "Mine" are done by the server, so the page reloads when they change (help with AI)
(function () {
    var resources = Array.from(document.querySelectorAll('.res-row')).map(function (row) {
        return { type: row.dataset.type, status: row.dataset.status, municipality: row.dataset.municipality, latitude: row.dataset.lat, longitude: row.dataset.lng, reports: +(row.dataset.reports || 0), row: row };
    });
    var start = Object.fromEntries(new URLSearchParams(window.location.search));
    var serverKeys = ['search', 'type'];
    var page = document.getElementById('resourceListPage'); // the values only Razor knows (in List.cshtml)
    var regionKommune = page.dataset.regionKommune; // the area, e.g. "Kristiansand" ("" = Hele Norge)
    var current = start;

    function show(params) {
        current = params;
        var shown = 0;
        resources.forEach(function (r) {
            var ok = ResourceFilter.matches(r, params);
            r.row.hidden = !ok;
            if (ok) shown++;
            // The distance under the kommune, when a point is chosen
            var km = params.lat && r.latitude ? ResourceFilter.distanceKm(+params.lat, +params.lng, +r.latitude, +r.longitude) : null;
            r.distance = km;
            r.row.querySelector('[data-distance]').textContent = km == null ? '' : (regionKommune ? '' : ' · ') + km.toFixed(1).replace('.', ',') + ' km';
        });
        // Each box: the number shown, and the box is hidden when nothing in it matches the filter
        document.querySelectorAll('[data-group]').forEach(function (box) {
            var count = Array.from(box.querySelectorAll('.res-row')).filter(function (row) { return !row.hidden; }).length;
            box.querySelector('[data-group-count]').textContent = count;
            box.hidden = count === 0;
        });
        var filtered = shown < resources.length;
        document.getElementById('listCount').textContent = filtered
            ? 'Viser ' + shown + ' av ' + resources.length
            : (shown === 1 ? '1 ressurs' : shown + ' ressurser');
        document.getElementById('listBar').classList.toggle('is-filtered', filtered);
        // Vis på kart: the same filter, and the area as a kommune (a chip on the map that can be removed)
        var mapParams = Object.assign({}, params);
        delete mapParams.region;
        if (regionKommune) mapParams.kommune = regionKommune;
        document.getElementById('listMapLink').href = page.dataset.mapUrl + '?' + new URLSearchParams(mapParams);
        var empty = document.getElementById('listEmpty');
        if (empty) empty.hidden = shown > 0;
        ResourceFilter.render(resources, params);
    }

    // Called by site.js when something in the filter changes
    window.onResourceSearch = function (params) {
        if (serverKeys.some(function (k) { return (params[k] || '') !== (start[k] || ''); })) {
            if (start.mine) params.mine = start.mine;
            if (start.region) params.region = start.region; // the area stays when the search changes
            window.location.href = window.location.pathname + '?' + new URLSearchParams(params);
            return;
        }
        show(params);
    };

    // A click anywhere on a row opens the resource (not when the click is on a link or a button)
    resources.forEach(function (r) {
        r.row.addEventListener('click', function (e) {
            if (!e.target.closest('a, button')) window.location.href = r.row.dataset.href;
        });
    });

    // Eksporter: only the rows that are shown now, with the same filter as on the screen
    function visibleRows() {
        return resources.filter(function (r) { return !r.row.hidden; }).map(function (r) {
            var d = r.row.dataset;
            var row = {
                Navn: d.name, Type: d.type, Kategori: d.category || '', Status: d.statusText, Kommune: d.place || '',
                Breddegrad: d.lat || '', Lengdegrad: d.lng || '', 'Avstand (km)': r.distance == null ? '' : +r.distance.toFixed(1)
            };
            if (d.owner !== undefined) { row.Eier = d.owner || ''; row.Telefon = d.phone || ''; }
            return row;
        });
    }
    // On paper: the area first, then the chips
    function filterText() {
        var chips = Array.from(document.querySelectorAll('#rfChips .rf-chip:not(.rf-chip-reset)'))
            .map(function (c) { return c.textContent.replace(' ✕', ''); });
        if (regionKommune) chips.unshift(regionKommune);
        return chips.join(' · ');
    }
    document.querySelectorAll('[data-export]').forEach(function (button) {
        button.addEventListener('click', function () {
            var kind = button.dataset.export;
            if (kind === 'print') {
                var count = visibleRows().length;
                document.getElementById('printInfo').textContent = count + ' av ' + resources.length
                    + (filterText() ? ' · ' + filterText() : '')
                    + ' · Skrevet ut ' + new Date().toLocaleString('nb-NO', { dateStyle: 'short', timeStyle: 'short' });
                document.querySelectorAll('[data-group]').forEach(function (box) { box.open = true; }); // closed boxes are printed too
                window.print();
            } else {
                ResourceExport.download(visibleRows(), 'ressurser', kind);
            }
        });
    });

    show(start);
})();s