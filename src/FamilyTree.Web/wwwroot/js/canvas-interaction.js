// Figma-style pan/zoom for the family tree canvas.
// JS owns the transform; Blazor owns the content — no style conflicts.
// Pointer Events unify mouse/touch/pen into one code path: setPointerCapture
// keeps delivering events to _viewport even if the pointer leaves its bounds,
// so no window-level fallback listeners are needed the way plain mousedown required.

// const EDGE_MARGIN = 150; // min pixels of canvas that must remain in viewport
const EDGE_MARGIN = 40; // min pixels of canvas that must remain in viewport

let _viewport = null;
let _transform = null;
let _zoom = 1;
let _panX = 0;
let _panY = 0;
let _dragging = false;
let _lastX = 0;
let _lastY = 0;
let _activePointers = new Map(); // pointerId -> {x, y}
let _pinchStartDist = null;      // distance between the two active pointers, updated each move
let _press = null;               // a press on a person that may turn into a drag
let _panned = false;             // that drag happened, so its click must not open anyone

// How far a press on a person must move to count as a drag rather than a tap.
const DRAG_SLOP = 8;

// Zoomed out past this, names can't be read. It sits under the 0.3 floor of the opening view,
// so going back to it always clears "Back to me".
const TOO_SMALL_ZOOM = 0.28;

export function init(viewportId, transformId, focusX, focusY, genTopY, genBotY, genLeftX, genRightX) {
    dispose();

    _viewport = document.getElementById(viewportId);
    _transform = document.getElementById(transformId);
    if (!_viewport || !_transform) return;

    _applyDefaultView(focusX, focusY, genTopY, genBotY, genLeftX, genRightX);

    _syncTimeline();

    // Reveal after the correct position is applied — prevents the SSR-position flash
    _viewport.style.opacity = '1';

    _viewport.addEventListener('wheel', _onWheel, { passive: false });
    _viewport.addEventListener('pointerdown', _onPointerDown);
    _viewport.addEventListener('pointermove', _onPointerMove);
    _viewport.addEventListener('pointerup', _onPointerUp);
    _viewport.addEventListener('pointercancel', _onPointerCancel);
    _viewport.addEventListener('pointerleave', _onPointerUp);
    _viewport.addEventListener('click', _onClick, true);
    _viewport.addEventListener('dragstart', _onDragStart);
    _viewport.style.cursor = 'grab';
}

// Re-fits ±1 generation around the focus person, same as the initial load —
// unlike centerOn(), this also resets zoom rather than just re-panning at
// whatever zoom level the user is currently at.
export function resetView(focusX, focusY, genTopY, genBotY, genLeftX, genRightX) {
    if (!_viewport) return;
    _applyDefaultView(focusX, focusY, genTopY, genBotY, genLeftX, genRightX);
}

// Width of the decade-label column on the left (label at left:10px, about 34px wide, plus room).
const TIMELINE_GUTTER = 52;

// On a phone the fixed app bar covers the top of the full-screen canvas, so the framed area starts
// below it.
function _appBarBottom() {
    if (!window.ftIsPhone()) return 0;
    const bar = document.getElementById('ft-appbar');
    return bar ? Math.max(0, bar.getBoundingClientRect().bottom) : 0;
}

function _applyDefaultView(focusX, focusY, genTopY, genBotY, genLeftX, genRightX) {
    const rect = _viewport.getBoundingClientRect();

    if (genTopY != null && genBotY != null && genBotY > genTopY) {
        // Fit ±1 generation in the viewport (parents row → children row), and, when the family's
        // width is known, fit that across too: a tall narrow phone is limited by width, not height,
        // and fitting only the height zoomed in until the parents were cut off.
        const genHeight = genBotY - genTopY;
        const padding = 140; // air above and below, so grandparents and grandchildren peek in
        const topInset = _appBarBottom();
        const availH = Math.max(rect.height - topInset, 100);
        const zoomH = availH / (genHeight + padding * 2);

        // The decade labels (#ft-timeline) sit over the canvas's left edge, so the framed area
        // starts to their right: on a phone the family fills the width and its leftmost name
        // used to land under a label (2026-11-22).
        const leftInset = TIMELINE_GUTTER;
        const rightInset = 16;
        const availW = Math.max(rect.width - leftInset - rightInset, 100);

        let zoomW = Infinity;
        if (genLeftX != null && genRightX != null && genRightX > genLeftX) {
            // A margin either side where there is room; a phone needs all its width.
            const side = window.ftIsPhone() ? 0 : 80;
            zoomW = availW / (genRightX - genLeftX + side * 2);
        }

        // Capped at 1.1x (2.5x, then 1.5x until 2026-12-23): a small family filled the whole
        // window, and nothing hinted that there was more tree above or below.
        const fit = Math.min(zoomH, 1.1);
        const widthLimited = zoomW < fit;
        _zoom = Math.max(Math.min(fit, zoomW), 0.3);

        const midY = (genTopY + genBotY) / 2;
        // Width-limited: centre the family, so all of it is on screen. Otherwise keep the focus
        // person centred, as before.
        const centreX = widthLimited ? (genLeftX + genRightX) / 2 : focusX;
        _panX = widthLimited
            ? leftInset + availW / 2 - centreX * _zoom
            : rect.width / 2 - centreX * _zoom;
        _panY = topInset + availH / 2 - midY * _zoom;
    } else {
        _zoom = 0.8;
        _panX = rect.width  / 2 - focusX * _zoom;
        _panY = rect.height / 2 - focusY * _zoom;
    }

    _clampPan();
    _applyTransform();
}

export function dispose() {
    if (_viewport) {
        _viewport.removeEventListener('wheel', _onWheel);
        _viewport.removeEventListener('pointerdown', _onPointerDown);
        _viewport.removeEventListener('pointermove', _onPointerMove);
        _viewport.removeEventListener('pointerup', _onPointerUp);
        _viewport.removeEventListener('pointercancel', _onPointerCancel);
        _viewport.removeEventListener('pointerleave', _onPointerUp);
        _viewport.removeEventListener('click', _onClick, true);
        _viewport.removeEventListener('dragstart', _onDragStart);
        _viewport.style.cursor = '';
    }
    _activePointers.clear();
    _pinchStartDist = null;
    _press = null;
    _panned = false;
    _dragging = false;
    _viewport = null;
    _transform = null;
}

export function zoomIn() {
    if (!_viewport) return;
    const rect = _viewport.getBoundingClientRect();
    _applyZoomAt(1.2, rect.width / 2, rect.height / 2);
}

export function zoomOut() {
    if (!_viewport) return;
    const rect = _viewport.getBoundingClientRect();
    _applyZoomAt(1 / 1.2, rect.width / 2, rect.height / 2);
}

// After the tree is redrawn (an add, edit or delete), the layout can put everyone somewhere new.
// Pan by however far the anchor person moved, so they stay put on screen at the same zoom.
export function keepInPlace(oldX, oldY, newX, newY) {
    if (!_viewport) return;
    _panX += (oldX - newX) * _zoom;
    _panY += (oldY - newY) * _zoom;
    _clampPan();
    _applyTransform(); // also positions any decade labels the redraw added
}

// Opening or folding a branch (2027-01-01: it used to jump). holdPlaces notes where
// everything marked data-glide is on screen; glide, after the redraw, slides each from there and
// fades in what is new, including the lines, which can't slide with their people.
let _held = null;

export function holdPlaces() {
    _held = null;
    const root = document.documentElement;
    if (!_viewport || root.getAttribute('data-motion') === 'off'
        || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    _held = new Map([..._viewport.querySelectorAll('[data-glide]')]
        .map(el => [el.dataset.glide, el.getBoundingClientRect()]));
}

export function glide() {
    const held = _held;
    _held = null;
    if (!held || !_viewport) return;
    const easing = 'cubic-bezier(.4, 0, .2, 1)';
    // One keyframe at the start: each ends at whatever the stylesheet says (a faded name stays faded).
    const fadeIn = el => el.animate([{ opacity: 0, offset: 0 }],
        { duration: 300, delay: 300, easing, fill: 'backwards' });
    for (const el of _viewport.querySelectorAll('[data-glide]')) {
        const was = held.get(el.dataset.glide);
        if (!was) { fadeIn(el); continue; }
        const now = el.getBoundingClientRect();
        // By centres: a person's circle can change size when the focus changes.
        const dx = (was.left + was.width / 2 - now.left - now.width / 2) / _zoom;
        const dy = (was.top + was.height / 2 - now.top - now.height / 2) / _zoom;
        if (Math.abs(dx) < 0.5 && Math.abs(dy) < 0.5) continue;
        // `translate`, not `transform`, which the leaves already use for their lean.
        el.animate([{ translate: `${dx}px ${dy}px` }, { translate: '0px 0px' }], { duration: 450, easing });
    }
    const lines = _viewport.querySelector('.ft-svg');
    if (lines) fadeIn(lines);
}

export function centerOn(focusX, focusY) {
    if (!_viewport) return;
    const rect = _viewport.getBoundingClientRect();
    _panX = rect.width  / 2 - focusX * _zoom;
    _panY = rect.height / 2 - focusY * _zoom;
    _clampPan();
    _applyTransform();
}

function _onWheel(e) {
    e.preventDefault();
    // Zoom by how far the wheel or fingers actually moved. A mouse notch (about 100) is one 1.1
    // step; a trackpad sends many tiny events, which used to be a full step each and ran to the
    // limit in one swipe. A trackpad pinch arrives as ctrl+wheel with small deltas, so it counts
    // for more; some browsers report lines rather than pixels.
    const pixels = e.deltaY * (e.deltaMode === 1 ? 33 : e.deltaMode === 2 ? 400 : 1);
    const perPixel = e.ctrlKey ? 0.01 : Math.log(1.1) / 100;
    const factor = Math.exp(-Math.max(-100, Math.min(100, pixels)) * perPixel);
    const rect = _viewport.getBoundingClientRect();
    _applyZoomAt(factor, e.clientX - rect.left, e.clientY - rect.top);
}

function _applyZoomAt(factor, mx, my) {
    // Math.min with _zoom: a view already below the floor must not jump up when zooming out.
    const newZoom = Math.min(Math.max(_zoom * factor, Math.min(_minZoom(), _zoom)), 8);
    const scale = newZoom / _zoom;
    _panX = mx - scale * (mx - _panX);
    _panY = my - scale * (my - _panY);
    _zoom = newZoom;
    _clampPan();
    _applyTransform();
}

// The furthest you can zoom out: 30%, or for a tree too big to fit at that size, a little past
// the zoom that shows all of it. Never below 5%.
function _minZoom() {
    const content = _transform?.firstElementChild;
    if (!content || !content.offsetWidth || !content.offsetHeight) return 0.3;
    const fitAll = Math.min(_viewport.clientWidth / content.offsetWidth,
                            _viewport.clientHeight / content.offsetHeight);
    return Math.max(0.05, Math.min(0.3, fitAll * 0.8));
}

function _distance(p1, p2) {
    return Math.hypot(p1.x - p2.x, p1.y - p2.y);
}

function _midpoint(p1, p2) {
    return { x: (p1.x + p2.x) / 2, y: (p1.y + p2.y) / 2 };
}

function _onPointerDown(e) {
    if (e.button !== 0) return;
    _panned = false;
    // A press on a person is left alone until it moves: capturing the pointer now would send
    // its click to the viewport. Anything clickable on a person must be listed. (Until
    // 2026-12-23 such a press never panned, so the tree seemed stuck when faces filled a phone.)
    if (_activePointers.size === 0 && e.target.closest('.person-node, .person-story-mark, .person-add-photo, .ft-crossing, .ft-fold')) {
        _press = { id: e.pointerId, x: e.clientX, y: e.clientY };
        return;
    }
    if (_press) { // a second finger while one rests on a person: that is a pinch
        _activePointers.set(_press.id, { x: _press.x, y: _press.y });
        _viewport.setPointerCapture(_press.id);
        _press = null;
        _panned = true;
    }

    _viewport.setPointerCapture(e.pointerId);
    _activePointers.set(e.pointerId, { x: e.clientX, y: e.clientY });

    if (_activePointers.size === 2) {
        _dragging = false;
        const [p1, p2] = [..._activePointers.values()];
        _pinchStartDist = _distance(p1, p2);
    } else if (_activePointers.size === 1) {
        _dragging = true;
        _lastX = e.clientX;
        _lastY = e.clientY;
        if (e.pointerType === 'mouse') _viewport.style.cursor = 'grabbing';
        e.preventDefault();
    }
}

function _onPointerMove(e) {
    if (_press && _press.id === e.pointerId) {
        if (Math.hypot(e.clientX - _press.x, e.clientY - _press.y) < DRAG_SLOP) return;
        _viewport.setPointerCapture(e.pointerId);
        _activePointers.set(e.pointerId, { x: _press.x, y: _press.y });
        _lastX = _press.x;
        _lastY = _press.y;
        _press = null;
        _dragging = true;
        _panned = true;
        if (e.pointerType === 'mouse') _viewport.style.cursor = 'grabbing';
    }
    if (!_activePointers.has(e.pointerId)) return;
    _activePointers.set(e.pointerId, { x: e.clientX, y: e.clientY });

    if (_activePointers.size === 2) {
        const rect = _viewport.getBoundingClientRect();
        const [p1, p2] = [..._activePointers.values()];
        const newDist = _distance(p1, p2);
        const mid = _midpoint(p1, p2);
        if (_pinchStartDist) {
            const factor = newDist / _pinchStartDist;
            _applyZoomAt(factor, mid.x - rect.left, mid.y - rect.top);
        }
        _pinchStartDist = newDist;
        return;
    }

    if (!_dragging) return;
    _panX += e.clientX - _lastX;
    _panY += e.clientY - _lastY;
    _lastX = e.clientX;
    _lastY = e.clientY;
    _clampPan();
    _applyTransform();
}

// A drag that began on a person must not also open them. The click, if the browser sends one,
// arrives before this timer.
function _onClick(e) {
    if (_panned) e.stopPropagation();
}

// Photos and links can otherwise be dragged off as files, which cancels the pan.
function _onDragStart(e) {
    e.preventDefault();
}

function _onPointerUp(e) {
    if (_press && _press.id === e.pointerId) _press = null;
    if (_panned) setTimeout(() => { _panned = false; }, 0);
    _activePointers.delete(e.pointerId);
    if (_viewport && _viewport.hasPointerCapture && _viewport.hasPointerCapture(e.pointerId)) {
        _viewport.releasePointerCapture(e.pointerId);
    }

    if (_activePointers.size === 1) {
        // Dropping from a pinch back to one finger — resume panning from
        // that finger's current position instead of jumping.
        const [remaining] = [..._activePointers.values()];
        _dragging = true;
        _lastX = remaining.x;
        _lastY = remaining.y;
        _pinchStartDist = null;
    } else {
        _dragging = false;
        _pinchStartDist = null;
    }

    if (_viewport) _viewport.style.cursor = 'grab';
}

function _onPointerCancel(e) {
    _onPointerUp(e);
}

// Prevent panning past EDGE_MARGIN px beyond canvas boundaries.
// When the canvas is smaller than the viewport (zoomed out), center it instead.
function _clampPan() {
    if (!_viewport || !_transform) return;
    const vw = _viewport.clientWidth;
    const vh = _viewport.clientHeight;
    const content = _transform.firstElementChild;
    if (!content) return;
    const cw = content.offsetWidth  * _zoom;
    const ch = content.offsetHeight * _zoom;

    // Allow panning so that any point on the canvas can be centered.
    // Range: from "rightmost canvas pixel at viewport centre"
    //        to   "leftmost canvas pixel at viewport centre".
    // This fixes the bug where nodes near the canvas left/top edge
    // couldn't be centred because the old clamp (maxX=0) prevented
    // positive panX values.
    _panX = Math.min(vw / 2, Math.max(vw / 2 - cw, _panX));
    _panY = Math.min(vh / 2, Math.max(vh / 2 - ch, _panY));
    _keepSomeoneInView(content, vw, vh);
}

// A tree has big empty corners (old generations on one side, young on the other), so staying on
// the canvas still let a viewer drag to a blank screen. The middle of the window is kept within
// reach of the people level with it. Gaps between people stay crossable: an earlier rule that
// pulled back to the nearest person trapped the view on whoever it was leaving.
function _keepSomeoneInView(content, vw, vh) {
    const people = [...content.querySelectorAll('.person-node')].map(node => {
        const half = parseFloat(node.style.width) / 2;
        return { x: parseFloat(node.style.left) + half, y: parseFloat(node.style.top) + half };
    });
    if (!people.length) return;

    // How far from the middle of the window a person can be and still be clear of its edges and
    // the bars across the top, in canvas units.
    const sx = Math.max(0, vw / 2 - Math.min(90, vw / 4)) / _zoom;
    const up = Math.max(0, vh / 2 - Math.min(150, vh / 3)) / _zoom;
    const down = Math.max(0, vh / 2 - Math.min(110, vh / 4)) / _zoom;
    const clamp = (v, a, b) => Math.min(Math.max(v, Math.min(a, b)), Math.max(a, b));

    const ys = people.map(p => p.y);
    const cy = clamp((vh / 2 - _panY) / _zoom, Math.min(...ys) - down, Math.max(...ys) + up);

    // Sideways, people level with the window set the limits. Those above or below it count less
    // the farther off they are, so the limits change smoothly while dragging up or down.
    let left = Infinity, right = -Infinity;
    for (const p of people) {
        const off = Math.max(0, p.y - (cy + down), (cy - up) - p.y);
        left = Math.min(left, p.x - sx + off * 3);
        right = Math.max(right, p.x + sx - off * 3);
    }
    const cx = clamp((vw / 2 - _panX) / _zoom, left, right);

    _panX = vw / 2 - cx * _zoom;
    _panY = vh / 2 - cy * _zoom;
}

function _applyTransform() {
    if (!_transform) return;
    _transform.style.transform = `translate(${_panX}px, ${_panY}px) scale(${_zoom})`;
    _syncTimeline();
    _syncBackToMe();
}

// Offers "Back to me" once the viewer's own person has left the window, or the tree is too small
// to read (seen on a phone 2026-12-24: zoomed right out, nothing led back). Blazor shows the button
// too when the tree is centred on someone else; it never writes this attribute, so it survives.
function _syncBackToMe() {
    const button = document.getElementById('ft-back-to-me');
    const me = _transform.querySelector('.person-node--me');
    if (!button || !me || !_viewport) return;
    const half = parseFloat(me.style.width) / 2;
    const x = (parseFloat(me.style.left) + half) * _zoom + _panX;
    const y = (parseFloat(me.style.top) + half) * _zoom + _panY;
    const off = _zoom < TOO_SMALL_ZOOM
        || x < 40 || x > _viewport.clientWidth - 40 || y < 120 || y > _viewport.clientHeight - 60;
    button.toggleAttribute('data-offscreen', off);
}

let _yearsTimer = null;

function _syncTimeline() {
    const timeline = document.getElementById('ft-timeline');
    if (!timeline) return;
    // On a phone the years show only while the tree is moving (app.css).
    timeline.classList.add('ft-timeline--moving');
    clearTimeout(_yearsTimer);
    _yearsTimer = setTimeout(() => timeline.classList.remove('ft-timeline--moving'), 1200);
    const vh = _viewport ? _viewport.clientHeight : window.innerHeight;
    const labels = timeline.querySelectorAll('[data-canvas-y]');
    labels.forEach(el => {
        const canvasY = parseFloat(el.dataset.canvasY);
        el.style.top = (canvasY * _zoom + _panY) + 'px';
    });

    // A year never sits on a person or their name: it steps aside until they have moved on
    // (seen on a phone 2026-12-24). Positions are all set first, so the page is measured once.
    const edge = timeline.getBoundingClientRect().right;
    const covered = [...(_transform?.querySelectorAll('.person-node, .person-label') ?? [])]
        .map(el => el.getBoundingClientRect())
        .filter(r => r.left < edge);
    labels.forEach(el => {
        const screenY = parseFloat(el.style.top);
        const box = el.getBoundingClientRect();
        const hidden = screenY < -20 || screenY > vh + 20 || covered.some(r =>
            r.left < box.right && r.right > box.left && r.top < box.bottom && r.bottom > box.top);
        el.style.visibility = hidden ? 'hidden' : 'visible';
    });
}
