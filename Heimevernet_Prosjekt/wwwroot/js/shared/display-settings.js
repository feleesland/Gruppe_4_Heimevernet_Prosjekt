// Appearance and map choice in the account menu; saved in the browser (help with AI)
// Moved here from a <script> block at the bottom of Views/Shared/_Layout.cshtml
// Docs: Bootstrap Color modes - https://getbootstrap.com/docs/5.3/customize/color-modes/
(function () {
    var root = document.documentElement;
    function get(key, fallback) { try { return localStorage.getItem(key) || fallback; } catch (e) { return fallback; } }
    function set(key, value) { try { localStorage.setItem(key, value); } catch (e) { } }

    function applyTheme(choice) {
        var theme = choice === 'auto'
            ? (window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light')
            : choice;
        root.setAttribute('data-bs-theme', theme);
    }

    // ✓ on the chosen ones
    function mark() {
        document.querySelectorAll('[data-theme-choice]').forEach(function (b) {
            b.classList.toggle('active', b.dataset.themeChoice === get('theme', 'auto'));
        });
        document.querySelectorAll('[data-map-choice]').forEach(function (b) {
            b.classList.toggle('active', b.dataset.mapChoice === get('mapStyle', 'topo'));
        });
    }

    document.querySelectorAll('[data-theme-choice]').forEach(function (b) {
        b.addEventListener('click', function () {
            set('theme', b.dataset.themeChoice);
            applyTheme(b.dataset.themeChoice);
            mark();
        });
    });

    // The map page listens for this and changes its pictures right away
    document.querySelectorAll('[data-map-choice]').forEach(function (b) {
        b.addEventListener('click', function () {
            set('mapStyle', b.dataset.mapChoice);
            window.dispatchEvent(new CustomEvent('mapstylechange', { detail: b.dataset.mapChoice }));
            mark();
        });
    });

    mark();
})();