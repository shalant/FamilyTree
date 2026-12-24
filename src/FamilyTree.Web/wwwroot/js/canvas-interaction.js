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
    _viewport.style.cursor = 'grab';
}

// Re-fits ±1 generation around the focus person, same as the initial load —
// unlike centerOn(), this also resets zoom rather than just re-panning at
// whatever zoom level the user is currently at.
export function resetView(focusX, focusY, genTopY, genBotY, genLeftX, genRightX) {
    if (!_viewport) return;
    _applyDefaultView(focusX, focusY, genTopY, genBotY, genLeftX, genRightX);
}

// Phones and tablets (the app's one mobile breakpoint): the fixed app bar covers the top of the
// full-screen canvas, so the framed area starts below it.
const MOBILE_MAX_WIDTH = 768;

// Width of the decade-label column on the left (label at left:10px, about 34px wide, plus room).
const TIMELINE_GUTTER = 52;

function _appBarBottom(viewportWidth) {
    if (viewportWidth > MOBILE_MAX_WIDTH) return 0;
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
        const padding = 80;
        const topInset = _appBarBottom(rect.width);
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
            zoomW = availW / (genRightX - genLeftX);
        }

        // Capped at 1.5x (was 2.5x until 2026-12-21): a family of three or four filled the whole
        // window with names the size of headlines.
        const fit = Math.min(zoomH, 1.5);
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
        _viewport.style.cursor = '';
    }
    _activePointers.clear();
    _pinchStartDist = null;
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
    // Anything clickable on a person must be listed: capturing the pointer for a pan would
    // send its click to the viewport instead.
    if (e.target.closest('.person-node, .person-story-mark, .person-add-photo')) return;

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

function _onPointerUp(e) {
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
// the canvas still let a viewer drag to a blank screen with no idea how to get back. At least one
// person is always kept inside the window, clear of its edges and the bars across the top.
function _keepSomeoneInView(content, vw, vh) {
    const side = Math.min(90, vw / 4);
    const top = Math.min(150, vh / 3);
    const bottom = vh - Math.min(110, vh / 4);
    let dx = 0, dy = 0, nearest = Infinity;
    for (const node of content.querySelectorAll('.person-node')) {
        const half = parseFloat(node.style.width) / 2;
        const x = (parseFloat(node.style.left) + half) * _zoom + _panX;
        const y = (parseFloat(node.style.top) + half) * _zoom + _panY;
        const ox = Math.min(Math.max(x, side), vw - side) - x;
        const oy = Math.min(Math.max(y, top), bottom) - y;
        const distance = Math.hypot(ox, oy);
        if (distance === 0) return;
        if (distance < nearest) { nearest = distance; dx = ox; dy = oy; }
    }
    if (nearest === Infinity) return;
    _panX += dx;
    _panY += dy;
}

function _applyTransform() {
    if (!_transform) return;
    _transform.style.transform = `translate(${_panX}px, ${_panY}px) scale(${_zoom})`;
    _syncTimeline();
}

function _syncTimeline() {
    const timeline = document.getElementById('ft-timeline');
    if (!timeline) return;
    const vh = _viewport ? _viewport.clientHeight : window.innerHeight;
    const labels = timeline.querySelectorAll('[data-canvas-y]');
    labels.forEach(el => {
        const canvasY = parseFloat(el.dataset.canvasY);
        const screenY = canvasY * _zoom + _panY;
        el.style.top = screenY + 'px';
        el.style.visibility = (screenY < -20 || screenY > vh + 20) ? 'hidden' : 'visible';
    });
}
