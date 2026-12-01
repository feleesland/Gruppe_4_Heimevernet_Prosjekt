// "Meld behov" / "Rediger behov" (help with AI): the lines, "Legg til ressurs" (the big window), Akutt/Planlagt,
// the circle on the map and "Legg til i ..." when the place is inside an active need.
// Moved here from the bottom of Views/ResourceNeedHandler/Create.cshtml. The page gives the data in <script type="application/json">.
// Docs: Leaflet API reference (Circle) - https://leafletjs.com/reference.html
// Docs: Bootstrap Modal events - https://getbootstrap.com/docs/5.3/components/modal/#events
// The «Meld behov» form is split in four files, loaded in this order: need-form.js, need-form-place.js,
// need-form-meeting.js and need-form-start.js (last: it starts everything, when all the functions exist)
// Plain scripts (no wrapper), so the four files share the same variables - only loaded on Create.cshtml

const form = document.getElementById('needForm');
const editing = form.dataset.editing === 'true';
const activeUrl = form.dataset.activeUrl;
const latField = document.getElementById('Latitude');
const lngField = document.getElementById('Longitude');
const existingField = document.getElementById('ExistingNeedId');
const radiusSelect = document.getElementById('RadiusKm');
const linesBox = document.getElementById('lines');
const submitButton = document.getElementById('submitButton');
const searchField = document.getElementById('typeSearch');
// In the side panel on the main map: the need is placed on the big map (tellMap at the end of this file)
const formInPanel = window.parent !== window;

function readJson(id) {
    try { return JSON.parse(document.getElementById(id).textContent) || []; } catch { return []; }
}

// ---- The types: categories with icons, and old types without a category under "Annet" ----
const categories = readJson('needCategories').map(c => ({
    name: c.name,
    icon: (c.icon || 'category').replace(/^ti-/, ''),
    types: (c.types || []).map(t => ({ name: t.name, icon: (t.icon || c.icon || 'map-pin').replace(/^ti-/, '') }))
}));
const known = new Set(categories.flatMap(c => c.types.map(t => t.name)));
const leftover = readJson('needTypes').filter(name => !known.has(name));
if (leftover.length > 0) {
    let other = categories.find(c => c.name === 'Annet');
    if (!other) { other = { name: 'Annet', icon: 'dots', types: [] }; categories.push(other); }
    leftover.forEach(name => other.types.push({ name: name, icon: 'dots' }));
}
const typeInfo = {};
categories.forEach(c => c.types.forEach(t => { typeInfo[t.name] = { icon: t.icon, category: c.name }; }));

// ---- The lines: one array, drawn in the form (with hidden inputs) and in the window ----
// itemId/accepted/hasRequests come from "Rediger": a line with requests can't be removed, and not go below "accepted"
let lines = readJson('needLines')
    .filter(l => l.type)
    .map(l => ({ itemId: l.itemId, type: l.type, quantity: Math.max(1, l.quantity || 1), accepted: l.accepted || 0, hasRequests: !!l.hasRequests }));
let lastAdded = null;
let currentCategory = 0;

// "Ofte brukt": the types used most in needs (from the server), or a fixed list while there are few needs.
// Filled up to 6 with the first types, and only types that exist
const fallback = ['Bil', 'Aggregat', 'Førstehjelp', 'Sandsekker', 'Pumpe', 'Lastebil'];
const popular = [...new Set([...readJson('needPopular'), ...fallback, ...Object.keys(typeInfo)])]
    .filter(name => typeInfo[name])
    .slice(0, 6);

function findLine(type) { return lines.find(l => l.type === type); }
function minimum(line) { return Math.max(1, line.accepted); }

function addType(type) {
    const line = findLine(type);
    if (line) line.quantity = Math.min(1000, line.quantity + 1);
    else lines.push({ type: type, quantity: 1, accepted: 0, hasRequests: false });
    lastAdded = type;
    drawAll();
}

function changeQuantity(type, delta) {
    const line = findLine(type);
    if (!line) return;
    const wanted = line.quantity + delta;
    if (wanted < minimum(line)) {
        if (!line.hasRequests) lines = lines.filter(l => l !== line); // below 1 = remove the line
    } else {
        line.quantity = Math.min(1000, wanted);
    }
    drawAll();
}

function removeLine(type) {
    lines = lines.filter(l => l.type !== type || l.hasRequests);
    drawAll();
}

function totalCount() { return lines.reduce((sum, l) => sum + l.quantity, 0); }

// Makes an element with a class and text (textContent, so a type name can't run as HTML)
function el(tag, className, text) {
    const e = document.createElement(tag);
    if (className) e.className = className;
    if (text != null) e.textContent = text;
    return e;
}

function icon(name) {
    const i = el('i', 'ti ti-' + name.replace(/[^a-z0-9-]/gi, ''));
    i.setAttribute('aria-hidden', 'true');
    return i;
}

function smallButton(text, label, onClick, disabled) {
    const b = el('button', 'btn btn-sm rf-reset need-step', text);
    b.type = 'button';
    b.setAttribute('aria-label', label);
    b.disabled = !!disabled;
    b.addEventListener('click', onClick);
    return b;
}

// − 2 + for one line
function stepper(line) {
    const box = el('span', 'need-stepper');
    box.append(
        smallButton('−', 'Færre ' + line.type, () => changeQuantity(line.type, -1), line.hasRequests && line.quantity <= minimum(line)),
        el('b', null, String(line.quantity)),
        smallButton('+', 'Flere ' + line.type, () => changeQuantity(line.type, 1)));
    return box;
}

function hidden(name, value) {
    const input = el('input');
    input.type = 'hidden';
    input.name = name;
    input.value = value;
    return input;
}

// ---- The lines in the form ----
function drawLines() {
    linesBox.replaceChildren();
    linesBox.hidden = lines.length === 0;
    lines.forEach((line, i) => {
        const info = typeInfo[line.type] || { icon: 'map-pin', category: '' };
        const row = el('div', 'need-line' + (line.type === lastAdded ? ' is-new' : ''));
        const dot = el('span', 'need-line-icon');
        dot.appendChild(icon(info.icon));
        const name = el('span', 'need-line-name');
        name.append(el('b', null, line.type));
        if (info.category) name.append(el('span', 'text-body-secondary', ' · ' + info.category));
        if (line.hasRequests) {
            name.append(el('span', 'd-block small text-body-secondary',
                '🔒 Forespørsler er sendt' + (line.accepted > 0 ? `, ${line.accepted} har sagt ja` : '')));
        }
        row.append(dot, name, stepper(line));
        if (line.hasRequests) {
            const lock = el('span', 'btn btn-sm rf-reset need-step disabled', '🔒');
            lock.title = 'Kan ikke fjernes: forespørsler er sendt';
            row.append(lock);
        } else {
            row.append(smallButton('✕', 'Fjern ' + line.type, () => removeLine(line.type)));
        }

        // What the server reads (Lines[0].Type, Lines[0].Quantity, …)
        if (line.itemId != null) {
            row.append(hidden(`Lines[${i}].ItemId`, line.itemId), hidden(`Lines[${i}].Accepted`, line.accepted),
                hidden(`Lines[${i}].HasRequests`, line.hasRequests ? 'true' : 'false'));
        }
        row.append(hidden(`Lines[${i}].Type`, line.type), hidden(`Lines[${i}].Quantity`, line.quantity));
        linesBox.appendChild(row);
    });

    // The new line is scrolled into view inside the card
    linesBox.querySelector('.is-new')?.scrollIntoView({ block: 'nearest' });

    document.getElementById('linesCount').textContent = lines.length === 0 ? ''
        : `${lines.length} ${lines.length === 1 ? 'type' : 'typer'} · ${totalCount()} stk`;
}

// ---- Under the lines: "Ofte brukt" and the categories (help with AI) ----
// Empty: big cards. Some lines: the big cards stay (chosen ones green with ✓ and the number), so nothing disappears.
// When the lines no longer fit, one jump to small chips, so the page never scrolls (the lines scroll in their card)
function drawQuick() {
    const empty = lines.length === 0;
    // Small screens: the page scrolls anyway, so keep it short with chips once something is chosen
    if (!empty && window.innerWidth < 992) {
        renderQuick('compact');
        return;
    }
    renderQuick(empty ? 'empty' : 'full');
    // The lines are squeezed (taller than their space): switch to chips
    if (!empty && linesBox.scrollHeight > linesBox.clientHeight + 1) {
        renderQuick('compact');
    }
}

// mode: 'empty' (nothing chosen), 'full' (big cards + categories) or 'compact' (one row of chips)
function renderQuick(mode) {
    const box = document.getElementById('quickBox');
    const big = mode !== 'compact';
    box.closest('.need-lines-card').classList.toggle('is-full', mode === 'full');
    box.replaceChildren();
    box.className = mode === 'empty' ? 'need-quick is-empty' : 'need-quick';

    box.append(el('div', 'need-quick-label', big ? 'Ofte brukt · ett klikk legger til' : 'Ofte brukt'));
    const grid = el('div', big ? 'need-quick-grid' : 'need-quick-chips');
    popular.forEach(name => {
        const line = findLine(name);
        const count = line ? ' · ' + line.quantity : '';
        const b = el('button', (big ? 'need-quick-card' : 'need-chip') + (line ? ' is-on' : ''));
        b.type = 'button';
        b.setAttribute('aria-label', 'Legg til ' + name + (line ? `, ${line.quantity} valgt` : ''));
        if (big) {
            const dot = el('span', 'need-type-icon');
            dot.appendChild(icon(line ? 'check' : typeInfo[name].icon));
            const plus = el('span', 'need-type-plus');
            plus.appendChild(icon('plus'));
            b.append(dot, el('span', 'flex-grow-1', name + count), plus);
        } else {
            b.append(icon(line ? 'check' : 'plus'), document.createTextNode(' ' + name + count));
        }
        b.addEventListener('click', () => addType(name));
        grid.appendChild(b);
    });
    box.appendChild(grid);

    // Shortcuts into the window, which opens on that category. Big screens: all of them
    if (big) {
        box.append(el('div', 'need-quick-label mt-2', 'Eller åpne en kategori'));
        const cats = el('div', 'need-quick-cats');
        (window.innerWidth >= 1400 ? categories : categories.slice(0, 4)).forEach((c, i) => {
            const b = el('button', 'need-cat need-cat-small');
            b.type = 'button';
            b.append(icon(c.icon), el('span', null, c.name));
            b.addEventListener('click', () => {
                currentCategory = i;
                bootstrap.Modal.getOrCreateInstance(document.getElementById('addModal')).show();
            });
            cats.appendChild(b);
        });
        box.appendChild(cats);
    }
    document.getElementById('allHint').textContent = mode === 'empty' ? `· ${categories.length} kategorier, søk` : '';
}
// ---- The window: categories, types and "Valgt" ----
function searchHits() {
    const text = searchField.value.trim().toLowerCase();
    if (!text) return null;
    return Object.keys(typeInfo).filter(name => name.toLowerCase().includes(text));
}

function drawCategories() {
    const grid = document.getElementById('catGrid');
    grid.replaceChildren();
    categories.forEach((c, i) => {
        const chosen = lines.filter(l => typeInfo[l.type]?.category === c.name).reduce((sum, l) => sum + l.quantity, 0);
        const b = el('button', 'need-cat' + (i === currentCategory && !searchField.value.trim() ? ' is-on' : ''));
        b.type = 'button';
        b.setAttribute('aria-pressed', i === currentCategory);
        b.append(icon(c.icon), el('span', null, c.name));
        if (chosen > 0) b.append(el('span', 'need-badge', String(chosen)));
        b.addEventListener('click', () => { currentCategory = i; searchField.value = ''; drawWindow(); });
        grid.appendChild(b);
    });
}

function drawTypes() {
    const hits = searchHits();
    const names = hits ?? (categories[currentCategory]?.types.map(t => t.name) || []);
    document.getElementById('typeTitle').textContent = hits
        ? (hits.length ? 'Treff' : 'Fant ingen type')
        : (categories[currentCategory]?.name || '');
    const list = document.getElementById('typeList');
    list.replaceChildren();
    names.forEach(name => {
        const line = findLine(name);
        const typeIcon = el('span', 'need-type-icon');
        typeIcon.appendChild(icon(typeInfo[name]?.icon || 'map-pin'));

        if (line) {
            // Chosen: the name and − 2 +
            const row = el('div', 'need-type is-on');
            row.append(typeIcon, el('b', 'flex-grow-1', name), stepper(line));
            list.appendChild(row);
            return;
        }

        // Not chosen: the whole card is one button (bigger to hit than a small "+ Legg til")
        const button = el('button', 'need-type need-type-add');
        button.type = 'button';
        button.setAttribute('aria-label', 'Legg til ' + name);
        const plus = el('span', 'need-type-plus');
        plus.appendChild(icon('plus'));
        button.append(typeIcon, el('span', 'flex-grow-1', name), plus);
        button.addEventListener('click', () => {
            addType(name);
            // Keep the keyboard on the same type after it is drawn again
            [...document.querySelectorAll('#typeList .need-type')]
                .find(r => r.textContent.startsWith(name))?.querySelector('button')?.focus();
        });
        list.appendChild(button);
    });
}

// "Valgt": the same list on the right (big screens) and in the bottom bar (small screens)
function drawCart() {
    ['cartSide', 'cartMobile'].forEach(id => {
        const box = document.getElementById(id);
        box.replaceChildren();
        if (lines.length === 0) box.appendChild(el('p', 'small text-body-secondary mb-0', 'Ingenting valgt ennå.'));
        lines.forEach(line => {
            const row = el('div', 'need-type is-on');
            row.append(el('span', 'flex-grow-1', line.type), stepper(line));
            box.appendChild(row);
        });
    });
    const n = totalCount();
    document.getElementById('cartCount').textContent = n ? n + ' stk' : '';
    document.getElementById('cartCountMobile').textContent = n ? `Valgt · ${n} stk` : 'Valgt';
    document.getElementById('addDone').textContent = n ? `Ferdig · ${n}` : 'Ferdig';
}

function drawWindow() {
    drawCategories();
    drawTypes();
    drawCart();
}

function drawAll() {
    drawLines();
    drawQuick();
    drawWindow();
    updateSubmit();
}

// Enter in the search field adds the first hit, and the field is emptied for the next one
searchField.addEventListener('input', drawWindow);
searchField.addEventListener('keydown', e => {
    if (e.key !== 'Enter') return;
    e.preventDefault();
    const first = (searchHits() || [])[0];
    if (first) { addType(first); searchField.value = ''; drawWindow(); }
});

const modal = document.getElementById('addModal');
modal.addEventListener('shown.bs.modal', () => searchField.focus());
modal.addEventListener('hidden.bs.modal', () => { searchField.value = ''; drawWindow(); });
