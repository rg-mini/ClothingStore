// Branded page loader.
// - Visible from the first paint (the markup is in the layout), hidden once the page has loaded.
// - On later navigations it appears only if the page takes longer than SHOW_DELAY, and stays at least MIN_VISIBLE.
// - A safety timeout makes sure it can never stay stuck.
(function () {
    const loader = document.getElementById('siteLoader');
    if (!loader) return;

    const statementEl = document.getElementById('siteLoaderStatement');
    const SHOW_DELAY = 400;       // ms before a navigation shows the loader (short navigations never flash it)
    const MIN_VISIBLE = 600;      // ms the loader stays once shown (stops flicker)
    const MAX_VISIBLE = 15000;    // ms; the loader hides itself if something went wrong
    const STATEMENT_MS = 3000;    // how long each fashion line stays
    const FADE_MS = 450;

    const statements = [
        'Fashion awaits you.',
        'Redefine your everyday style.',
        'Elegance in every detail.',
        'Discover your next favourite look.',
        'Style is a way to express yourself.',
        'Dress the way you feel.',
        'Where style meets comfort.',
        'A little detail makes a big difference.',
        'Your style, your statement.',
        'Curated for your wardrobe.'
    ];

    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)');

    let shownAt = performance.now();   // the loader is already visible on first load
    let showTimer = null;
    let safetyTimer = null;
    let hideTimer = null;
    let rotateTimer = null;
    let index = Math.floor(Math.random() * statements.length);

    // ----- fashion statements: one at a time, fading between them -----
    function setStatement(text) { if (statementEl) statementEl.textContent = text; }

    function nextStatement() {
        index = (index + 1) % statements.length;
        if (!statementEl) return;
        if (reduceMotion.matches) { setStatement(statements[index]); return; }
        statementEl.classList.add('is-fading');
        setTimeout(function () {
            setStatement(statements[index]);
            statementEl.classList.remove('is-fading');
        }, FADE_MS);
    }

    function startRotation() {
        stopRotation();
        setStatement(statements[index]);
        rotateTimer = setInterval(nextStatement, STATEMENT_MS);
    }
    function stopRotation() { if (rotateTimer) { clearInterval(rotateTimer); rotateTimer = null; } }

    // ----- show / hide -----
    function show() {
        clearTimeout(showTimer); showTimer = null;
        clearTimeout(hideTimer); hideTimer = null;
        loader.classList.remove('is-hiding');
        loader.classList.add('is-visible');
        shownAt = performance.now();
        startRotation();

        clearTimeout(safetyTimer);
        safetyTimer = setTimeout(hide, MAX_VISIBLE);
    }

    function hide() {
        clearTimeout(showTimer); showTimer = null;
        clearTimeout(safetyTimer); safetyTimer = null;
        if (!loader.classList.contains('is-visible')) return;

        const wait = Math.max(0, MIN_VISIBLE - (performance.now() - shownAt));
        clearTimeout(hideTimer);
        hideTimer = setTimeout(function () {
            loader.classList.add('is-hiding');
            const done = function () {
                loader.classList.remove('is-visible', 'is-hiding');
                stopRotation();
            };
            if (reduceMotion.matches) done();
            else setTimeout(done, 380);
        }, wait);
    }

    // Public hooks, for other scripts that want it. Always pair them.
    window.siteLoader = { show: show, hide: hide };

    // ----- first load: visible until the page has loaded -----
    startRotation();
    safetyTimer = setTimeout(hide, MAX_VISIBLE);
    if (document.readyState === 'complete') hide();
    else window.addEventListener('load', hide, { once: true });

    // Back / forward button restores pages from memory without a load event.
    window.addEventListener('pageshow', function (e) { if (e.persisted) hide(); });

    // ----- later navigations -----
    function scheduleShow() {
        if (showTimer || loader.classList.contains('is-visible')) return;
        showTimer = setTimeout(show, SHOW_DELAY);
    }

    function isPlainLeftClick(e) {
        return e.button === 0 && !e.metaKey && !e.ctrlKey && !e.shiftKey && !e.altKey && !e.defaultPrevented;
    }

    document.addEventListener('click', function (e) {
        if (!isPlainLeftClick(e)) return;

        const link = e.target.closest('a[href]');
        if (!link) return;
        if (link.hasAttribute('data-no-loader') || link.hasAttribute('download')) return;
        if (link.target && link.target !== '_self') return;

        const href = link.getAttribute('href');
        if (!href || href.startsWith('#') || /^(mailto:|tel:|javascript:)/i.test(href)) return;
        if (link.hasAttribute('data-bs-toggle') || link.hasAttribute('data-bs-dismiss')) return;

        let url;
        try { url = new URL(link.href, window.location.href); } catch (_) { return; }
        if (url.origin !== window.location.origin) return;
        if (url.pathname === window.location.pathname && url.search === window.location.search) return;

        scheduleShow();
    });

    document.addEventListener('submit', function (e) {
        const form = e.target;
        if (!(form instanceof HTMLFormElement)) return;
        if (form.hasAttribute('data-no-loader')) return;
        if ((form.target && form.target !== '_self') || form.hasAttribute('data-bs-dismiss')) return;

        // Wait a tick: validation scripts and other handlers may cancel the submit.
        setTimeout(function () {
            if (e.defaultPrevented) return;
            scheduleShow();
        }, 0);
    });

    // If the browser leaves the page, the next page shows its own loader. If it stays (download, error), hide.
    window.addEventListener('pagehide', function () { clearTimeout(showTimer); showTimer = null; });
    window.addEventListener('error', function () { if (loader.classList.contains('is-visible') && document.readyState === 'complete') hide(); });
})();