// The preview for PhotoEditDialog: draws the photo turned and mirrored, and lets the part to keep
// be dragged out with a mouse or a finger. The server does the real edit (MediumService.EditAsync);
// this must turn then mirror, in that order, as it does. Tones are a CSS filter on the canvas.
const loaded = new Map();

function load(url) {
    if (!loaded.has(url)) {
        loaded.set(url, new Promise((resolve, reject) => {
            const img = new Image();
            img.onload = () => resolve(img);
            img.onerror = () => { loaded.delete(url); reject(new Error('photo did not load')); };
            img.src = url;
        }));
    }
    return loaded.get(url);
}

export async function draw(stage, url, turns, mirrored) {
    const img = await load(url);
    const canvas = stage.querySelector('canvas');
    const sideways = turns % 2 === 1;
    canvas.width = sideways ? img.naturalHeight : img.naturalWidth;
    canvas.height = sideways ? img.naturalWidth : img.naturalHeight;
    const ctx = canvas.getContext('2d');
    ctx.translate(canvas.width / 2, canvas.height / 2);
    if (mirrored) ctx.scale(-1, 1);
    ctx.rotate(turns * Math.PI / 2);
    ctx.drawImage(img, -img.naturalWidth / 2, -img.naturalHeight / 2);
    clearCrop(stage);
    listen(stage);
}

export function clearCrop(stage) {
    stage.ftCrop = null;
    stage.querySelector('.ft-crop__box').hidden = true;
}

// [left, top, width, height] as fractions of the picture, or null for all of it.
export function crop(stage) {
    return stage.ftCrop ?? null;
}

function listen(stage) {
    if (stage.ftListening) return;
    stage.ftListening = true;
    const canvas = stage.querySelector('canvas');
    const box = stage.querySelector('.ft-crop__box');
    let start = null;

    const point = e => {
        const r = canvas.getBoundingClientRect();
        const clamp = v => Math.min(1, Math.max(0, v));
        return [clamp((e.clientX - r.left) / r.width), clamp((e.clientY - r.top) / r.height)];
    };
    const show = e => {
        const [x, y] = point(e);
        const c = [Math.min(x, start[0]), Math.min(y, start[1]), Math.abs(x - start[0]), Math.abs(y - start[1])];
        // A tap or a slip of the hand is not a crop.
        stage.ftCrop = c[2] > 0.03 && c[3] > 0.03 ? c : null;
        box.hidden = !stage.ftCrop;
        ['left', 'top', 'width', 'height'].forEach((side, i) => box.style[side] = `${c[i] * 100}%`);
    };

    stage.addEventListener('pointerdown', e => {
        e.preventDefault();
        stage.setPointerCapture(e.pointerId);
        start = point(e);
        show(e);
    });
    stage.addEventListener('pointermove', e => { if (start) show(e); });
    stage.addEventListener('pointerup', () => start = null);
    stage.addEventListener('pointercancel', () => start = null);
}
