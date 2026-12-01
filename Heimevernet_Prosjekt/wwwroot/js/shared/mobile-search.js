// Phones (help with AI): the search field is hidden in the green top. 🔍 opens it over the whole top, ← closes it again.
// The look is in css/header.css (header.search-is-open) - Docs: classList (MDN) - https://developer.mozilla.org/docs/Web/API/Element/classList
(function () {
    const header = document.querySelector('header');
    const openButton = document.getElementById('searchOpen');
    if (!header || !openButton) return;

    function open() {
        header.classList.add('search-is-open');
        const field = header.querySelector('.nav-search input');
        if (field) field.focus();
    }

    function close() {
        header.classList.remove('search-is-open');
        openButton.focus();
    }

    openButton.addEventListener('click', open);
    header.querySelectorAll('.search-back').forEach(b => b.addEventListener('click', close));
    document.addEventListener('keydown', e => { if (e.key === 'Escape' && header.classList.contains('search-is-open')) close(); });
})();