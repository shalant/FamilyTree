window.ftDownloadFile = (filename, content, mimeType) => {
    const blob = new Blob([content], { type: mimeType });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filename;
    a.click();
    URL.revokeObjectURL(url);
};

// Submits an existing <form> already rendered in the DOM (its fields, including
// <AntiforgeryToken />, are populated server-side by Blazor) rather than building
// one from scratch here — a JS-built form has no way to carry a valid antiforgery
// token, since that token is minted server-side and tied to the antiforgery cookie.
window.ftSubmitFormById = (formId) => {
    const form = document.getElementById(formId);
    if (form) form.submit();
};

window.ftOpenUrl = (url) =>
    window.open(url, '_blank', 'noopener,noreferrer');

window.ftTimeZone = () => Intl.DateTimeFormat().resolvedOptions().timeZone || null;

window.ftSetTheme = (theme) =>
    document.documentElement.setAttribute('data-theme', theme);

// Is this a phone, upright or sideways? The same question as app.css's phone styles ("Mobile baseline").
window.ftIsPhone = () => window.matchMedia(
    '(max-width: 768px), (max-height: 500px) and (max-width: 1000px) and (pointer: coarse)').matches;

// The viewer's look settings (ViewPreferences): leaves 'on'|'off', years 'off'|'faint'|'clear'.
// app.css reads data-leaves and data-years; leaf-intro.js sets the same attributes before first paint.
window.ftSetViewPrefs = (leaves, years, motion) => {
    const root = document.documentElement;
    root.setAttribute('data-leaves', leaves);
    root.setAttribute('data-years', years);
    root.setAttribute('data-motion', motion);
};

// Compresses an image from <input id=inputId> at fileIndex.
// Returns base64-encoded JPEG, or null if not an image / compression fails.
window.ftCompressImage = (inputId, fileIndex, maxPx, quality) => {
    const input = document.getElementById(inputId);
    if (!input || !input.files || input.files.length <= fileIndex) return Promise.resolve(null);
    const file = input.files[fileIndex];
    if (!file.type.startsWith('image/')) return Promise.resolve(null);

    return new Promise((resolve) => {
        const img = new Image();
        const url = URL.createObjectURL(file);
        img.onload = () => {
            URL.revokeObjectURL(url);
            let w = img.naturalWidth, h = img.naturalHeight;
            if (w > maxPx || h > maxPx) {
                const r = Math.min(maxPx / w, maxPx / h);
                w = Math.round(w * r); h = Math.round(h * r);
            }
            const canvas = document.createElement('canvas');
            canvas.width = w; canvas.height = h;
            canvas.getContext('2d').drawImage(img, 0, 0, w, h);
            canvas.toBlob(blob => {
                if (!blob) { resolve(null); return; }
                const reader = new FileReader();
                reader.onload = () => resolve(reader.result.split(',')[1]);
                reader.onerror = () => resolve(null);
                reader.readAsDataURL(blob);
            }, 'image/jpeg', quality);
        };
        img.onerror = () => { URL.revokeObjectURL(url); resolve(null); };
        img.src = url;
    });
};

// Reconnect-modal buttons — CSP's script-src has no 'unsafe-inline', so these can't be
// wired via onclick="..." attributes in App.razor's static markup; attach listeners here
// instead (this modal is only ever shown/hidden by Blazor's own JS, not @onclick, since
// it's rendered before/outside the SignalR circuit that @onclick relies on).
document.getElementById('ft-reconnect-retry')?.addEventListener('click', () => window.Blazor.reconnect());
document.getElementById('ft-reconnect-reload')?.addEventListener('click', () => location.reload());
document.getElementById('ft-reconnect-reload-now')?.addEventListener('click', () => location.reload());

// Auto-reload when Blazor's circuit is rejected (stale tab after server restart/deployment).
(function () {
    const modal = document.getElementById('components-reconnect-modal');
    if (!modal) return;
    let countdownTimer = null;
    new MutationObserver(() => {
        if (modal.classList.contains('components-reconnect-rejected')) {
            if (countdownTimer) return;
            let secs = 3;
            const el = document.getElementById('ft-reload-countdown');
            countdownTimer = setInterval(() => {
                secs--;
                if (el) el.textContent = secs;
                if (secs <= 0) { clearInterval(countdownTimer); location.reload(); }
            }, 1000);
        } else {
            clearInterval(countdownTimer);
            countdownTimer = null;
        }
    }).observe(modal, { attributes: true, attributeFilter: ['class'] });
})();

// While disconnected, ask the server how it is. A 502 or 503 is a restart, usually a deploy: say
// so, and reload once it answers again (the old circuit is gone with the old process). No answer
// at all is more likely the visitor's own connection, which the other messages cover.
(function () {
    const modal = document.getElementById('components-reconnect-modal');
    if (!modal) return;
    let timer = null;
    const showing = () => /components-reconnect-(show|failed|rejected)/.test(modal.className);
    async function check() {
        try {
            const { status } = await fetch('/health', { cache: 'no-store' });
            if (!showing()) return;
            if (status === 502 || status === 503) modal.classList.add('ft-server-down');
            else if (status === 200 && modal.classList.contains('ft-server-down')) location.reload();
        } catch { /* offline: ask again */ }
    }
    new MutationObserver(() => {
        if (showing() && !timer) {
            check();
            timer = setInterval(check, 5000);
        } else if (!showing() && timer) {
            clearInterval(timer);
            timer = null;
            modal.classList.remove('ft-server-down');
        }
    }).observe(modal, { attributes: true, attributeFilter: ['class'] });
})();

// Browser-side drafts for the story page (docs: StoryRespond). A document-level listener, not a
// Blazor event, so words are kept even when the SignalR connection is down. Fields opt in with
// data-ft-draft="<field>" and data-ft-draft-key="<key>"; CSP has no 'unsafe-inline', so this
// has to live in a file.
window.ftDraft = (function () {
    const store = () => { try { return window.localStorage; } catch (e) { return null; } };
    const name = (key, field) => key + ':' + field;
    document.addEventListener('input', (e) => {
        const t = e.target, s = store();
        if (!s || !t || !t.dataset || !t.dataset.ftDraft || !t.dataset.ftDraftKey) return;
        try {
            if (t.value) s.setItem(name(t.dataset.ftDraftKey, t.dataset.ftDraft), t.value);
            else s.removeItem(name(t.dataset.ftDraftKey, t.dataset.ftDraft));
        } catch (err) { /* storage full or blocked: carry on without a draft */ }
    });
    return {
        works: () => {
            const s = store();
            if (!s) return false;
            try { s.setItem('ft-draft:probe', '1'); s.removeItem('ft-draft:probe'); return true; }
            catch (e) { return false; }
        },
        load: (key) => {
            const s = store();
            if (!s) return null;
            const get = (f) => s.getItem(name(key, f));
            const draft = { name: get('name'), title: get('title'), body: get('body') };
            return draft.name || draft.title || draft.body ? draft : null;
        },
        clear: (key) => {
            const s = store();
            if (!s) return;
            ['name', 'title', 'body'].forEach((f) => s.removeItem(name(key, f)));
        },
    };
})();

window.ftSvgToPng = async (svgContent, filename) => {
    const parser = new DOMParser();
    const svgEl  = parser.parseFromString(svgContent, 'image/svg+xml').documentElement;
    let w = parseInt(svgEl.getAttribute('width'))  || 1600;
    let h = parseInt(svgEl.getAttribute('height')) || 900;

    const maxW = 3000;
    if (w > maxW) { h = Math.round(h * maxW / w); w = maxW; }

    const blob = new Blob([svgContent], { type: 'image/svg+xml;charset=utf-8' });
    const url  = URL.createObjectURL(blob);

    await new Promise(resolve => {
        const img = new Image(w, h);
        img.onload = () => {
            const canvas = document.createElement('canvas');
            canvas.width = w; canvas.height = h;
            const ctx = canvas.getContext('2d');
            ctx.fillStyle = '#f7f5f0';
            ctx.fillRect(0, 0, w, h);
            ctx.drawImage(img, 0, 0, w, h);
            URL.revokeObjectURL(url);
            canvas.toBlob(png => {
                if (!png) { resolve(); return; }
                const a = document.createElement('a');
                a.href = URL.createObjectURL(png);
                a.download = filename;
                a.click();
                setTimeout(() => URL.revokeObjectURL(a.href), 1000);
                resolve();
            }, 'image/png');
        };
        img.onerror = () => { URL.revokeObjectURL(url); resolve(); };
        img.src = url;
    });
};

// Removes the static #ft-splash shown by App.razor while the interactive circuit
// connects (prerendering is off, so nothing else paints until then).
window.ftHideSplash = () => {
    // How far the first loading screen's animations have got, so the next one carries on from there.
    // Their own clock, not the page's: they start when the screen is first drawn.
    const splash = document.getElementById('ft-splash');
    if (splash) {
        const times = splash.getAnimations({ subtree: true }).map(a => a.currentTime ?? 0);
        const elapsed = times.length ? Math.max(...times) : performance.now();
        document.documentElement.style.setProperty('--ft-load-elapsed', `${Math.round(elapsed)}ms`);
    }
    splash?.remove();
};

// A link back to the tree cross-fades instead of cutting (2026-12-23). Browsers without View
// Transitions, and anyone who asked for less motion, get the plain link. The old page stays on screen
// until the tree page has drawn something (its loading green, canvas or empty state), or 1s at most.
// preventDefault also tells Blazor to leave the click alone, so we navigate ourselves.
window.addEventListener('click', (e) => {
    if (e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
    const link = e.target instanceof Element ? e.target.closest('a[href]') : null;
    if (!link || link.target || link.hasAttribute('download')) return;
    const url = new URL(link.href, location.href);
    if (url.origin !== location.origin || url.pathname !== '/' || location.pathname === '/') return;
    if (!document.startViewTransition || !window.Blazor?.navigateTo
        || window.matchMedia('(prefers-reduced-motion: reduce)').matches
        || document.documentElement.getAttribute('data-motion') === 'off') return;

    e.preventDefault();
    document.startViewTransition(() => new Promise((done) => {
        const drawn = () => document.querySelector('.ft-loading-surface, #ft-viewport, .ft-empty-tree');
        const finish = () => { observer.disconnect(); clearTimeout(timer); done(); };
        const observer = new MutationObserver(() => { if (drawn()) finish(); });
        const timer = setTimeout(finish, 1000);
        observer.observe(document.body, { childList: true, subtree: true });
        window.Blazor.navigateTo(url.pathname + url.search + url.hash);
    }));
}, true);

// Called when the tree canvas first draws: the once-a-day grow-in (leaf-intro.js) has 4 seconds
// from here, then its class comes off so nothing added later animates.
window.ftLeafIntroSettle = () => {
    setTimeout(() => document.documentElement.classList.remove('ft-leaf-intro'), 4500);
};

// The light breeze (FamilyTreeCanvas calls this on first draw): every 20 seconds one generation's
// photoless leaves sway (.ft-breeze-go, app.css), a gust crossing left to right over 6 seconds, and the
// next 20 seconds the next generation, round and round, so only one row ever moves at a time.
// Skipped while the tab is hidden or the once-a-day grow-in is playing, and never under reduced motion.
// Twin ribbons: two faint curved lines that cross the row with the gust (6.6s), a short-lived overlay.
function ftBreezeRibbons(leaves) {
    const host = leaves[0].offsetParent;
    if (!host) return;
    const minX = Math.min(...leaves.map(n => n.offsetLeft));
    const maxX = Math.max(...leaves.map(n => n.offsetLeft + n.offsetWidth));
    const cy = leaves.reduce((t, n) => t + n.offsetTop + n.offsetHeight / 2, 0) / leaves.length;
    const el = document.createElement('div');
    el.className = 'ft-breeze-ribbons';
    el.setAttribute('aria-hidden', 'true');
    el.style.cssText = `position:absolute;left:0;top:${cy - 70}px;width:320px;height:140px;pointer-events:none;opacity:0;color:var(--ft-green-500);filter:blur(3.5px)`;
    el.innerHTML = '<svg width="320" height="140" viewBox="0 0 320 140"><defs><linearGradient id="ftrg" x1="0" x2="1"><stop offset="0" stop-color="currentColor" stop-opacity="0"/><stop offset=".5" stop-color="currentColor" stop-opacity=".55"/><stop offset="1" stop-color="currentColor" stop-opacity="0"/></linearGradient></defs><path d="M0 52 C80 30 160 78 320 46" fill="none" stroke="url(#ftrg)" stroke-width="4" stroke-linecap="round"/><path d="M20 92 C110 66 190 112 300 84" fill="none" stroke="url(#ftrg)" stroke-width="3" stroke-linecap="round"/></svg>';
    host.appendChild(el); // at the end, so Blazor's child indexes are undisturbed; it is gone again in 7s
    el.animate([
        { transform: `translateX(${minX - 340}px)`, opacity: 0 },
        { opacity: 1, offset: 0.12 },
        { opacity: 1, offset: 0.85 },
        { transform: `translateX(${maxX + 20}px)`, opacity: 0 }
    ], { duration: 6600, easing: 'linear', delay: 400, fill: 'both' }).onfinish = () => el.remove();
}
let _breezeTimer = null;
let _breezeNext = 0;
window.ftBreezeStart = () => {
    if (_breezeTimer || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    const tick = () => {
        if (document.hidden || document.documentElement.classList.contains('ft-leaf-intro')
            || document.documentElement.getAttribute('data-leaves') === 'off'
            || document.documentElement.getAttribute('data-motion') === 'off') return;
        const leaves = [...document.querySelectorAll('.person-node--leaf:not(.person-node--focus)[data-row]')];
        const rows = [...new Set(leaves.map(n => +n.dataset.row))].sort((a, b) => a - b);
        if (!rows.length) return;
        const row = rows[_breezeNext++ % rows.length];
        const go = leaves.filter(n => +n.dataset.row === row);
        go.forEach(n => n.classList.add('ft-breeze-go'));
        ftBreezeRibbons(go);
        setTimeout(() => go.forEach(n => n.classList.remove('ft-breeze-go')), 12000);
    };
    _breezeTimer = setInterval(tick, 20000);
    setTimeout(tick, 4000);
};

// True on a touch screen (a phone or tablet), where the tree zooms by pinching, not scrolling.
// A story mark on the tree opens the person drawer at its stories. The drawer is still sliding
// in, so scroll only the drawer's own box once it has had time to arrive.
window.ftShowStories = () => setTimeout(() => {
    const el = document.getElementById('ft-drawer-stories');
    el?.scrollIntoView({ block: 'start', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
}, 250);

window.ftIsTouchScreen = () => window.matchMedia('(pointer: coarse)').matches;

// Calls Home's OnTreeGesture once, on the first touch or click that lands on the tree canvas, so the
// first-visit hint can go away once the visitor has started using the tree.
window.ftWatchFirstTreeGesture = (dotNetRef) => {
    const onDown = (e) => {
        if (!(e.target instanceof Element) || !e.target.closest('.ft-viewport')) return;
        document.removeEventListener('pointerdown', onDown, true);
        dotNetRef.invokeMethodAsync('OnTreeGesture').catch(() => {});
    };
    document.addEventListener('pointerdown', onDown, true);
};

// Clicking a MudBlazor field makes the server ask the browser to focus it. On a slow connection the
// request arrives after the user has moved on, and pulled the cursor back mid-word: a last name ended
// up partly in First name (2026-12-25). So don't take the cursor from one box back to a box the user
// has just left.
(() => {
    const isBox = e => e instanceof HTMLTextAreaElement
        || (e instanceof HTMLInputElement && !['button', 'checkbox', 'radio', 'submit', 'file'].includes(e.type));
    const left = new WeakMap();   // box -> when the user moved from it to another box
    document.addEventListener('focusout', e => {
        if (isBox(e.target) && isBox(e.relatedTarget)) left.set(e.target, Date.now());
    }, true);
    document.addEventListener('focusin', e => left.delete(e.target), true);

    const focus = HTMLElement.prototype.focus;
    HTMLElement.prototype.focus = function (...args) {
        const current = document.activeElement;
        if (current !== this && isBox(current) && Date.now() - (left.get(this) ?? 0) < 10000) return;
        return focus.apply(this, args);
    };
})();
