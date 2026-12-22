// Guided tours: page-side helpers for Services/TourService.cs (highlight a control, scroll a card into view).
(function () {
    'use strict';

    const style = document.createElement('style');
    style.textContent = `
.tour-hl { outline: 2px solid #ffb35c !important; outline-offset: 3px; border-radius: 8px; animation: tour-hl-pulse 1.6s ease-in-out infinite; }
.fab.tour-hl { border-radius: 50%; }
@keyframes tour-hl-pulse { 0%, 100% { box-shadow: 0 0 0 0 rgba(255,179,92,0.55); } 50% { box-shadow: 0 0 0 7px rgba(255,179,92,0); } }
@media (prefers-reduced-motion: reduce) { .tour-hl { animation: none; } }`;
    document.head.appendChild(style);

    let timer = null;

    // "selector" or "selector >> text": elements matching the selector whose text contains the text.
    function find(spec) {
        const [sel, text] = spec.split('>>').map(s => s.trim());
        let els = Array.from(document.querySelectorAll(sel));
        if (text) els = els.filter(e => (e.textContent || '').toLowerCase().includes(text.toLowerCase()));
        return els;
    }

    function clear() {
        if (timer) { clearTimeout(timer); timer = null; }
        document.querySelectorAll('.tour-hl').forEach(e => e.classList.remove('tour-hl'));
    }

    window.AstroTool = window.AstroTool || {};
    window.AstroTool.tour = {
        // Ring the control(s) a step talks about. The page may still be rendering, so retry for a moment.
        highlight(spec, scroll) {
            clear();
            if (!spec) return;
            let tries = 0;
            const attempt = () => {
                const els = spec.split(',,').flatMap(find);
                if (els.length) {
                    els.forEach(e => e.classList.add('tour-hl'));
                    if (scroll) els[0].scrollIntoView({ block: 'nearest', behavior: 'smooth' });
                } else if (++tries < 15) timer = setTimeout(attempt, 150);
            };
            attempt();
        },
        // Bring the card (section) whose title contains the text to the top of the page.
        scrollTo(title) {
            let tries = 0;
            const attempt = () => {
                const t = find('.card-title >> ' + title)[0];
                if (t) (t.closest('.card') || t).scrollIntoView({ block: 'start' });
                else if (++tries < 15) setTimeout(attempt, 150);
            };
            attempt();
        },
    };
})();
