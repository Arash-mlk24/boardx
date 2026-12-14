// The phone menu button: this file only moves it. Where it sits is remembered on this device; what it opens is in Components/Layout/MenuBubble.razor.
const KEY = 'boardx.menu-bubble';
const SIZE = 52;
const EDGE = 12;
const TOP = 56 + EDGE;
const root = document.documentElement;

let dock = { side: 'end', y: 0.82 };
let drag = null;
let moved = false;
let started = false;

const rtl = () => getComputedStyle(root).direction === 'rtl';
const clampY = y => Math.min(Math.max(y, TOP), Math.max(innerHeight - SIZE - EDGE - 8, TOP));
// "start" is the left edge in English and the right edge in Persian.
const edgeX = side => (side === 'start') === rtl() ? innerWidth - SIZE - EDGE : EDGE;

function place(x, y) {
    root.style.setProperty('--bubble-x', x + 'px');
    root.style.setProperty('--bubble-y', y + 'px');
    root.dataset.bubblePlaced = '';
}

function settle() {
    place(edgeX(dock.side), clampY(dock.y * innerHeight));
}

function down(e) {
    const button = e.target.closest('#menu-bubble');
    if (!button || drag) return;
    const r = button.getBoundingClientRect();
    drag = { id: e.pointerId, px: e.clientX, py: e.clientY, x: r.left, y: r.top, button };
    moved = false;
    button.setPointerCapture(e.pointerId);
}

function move(e) {
    if (!drag || e.pointerId !== drag.id) return;
    const dx = e.clientX - drag.px, dy = e.clientY - drag.py;
    if (!moved && Math.hypot(dx, dy) < 6) return;
    moved = true;
    drag.button.dataset.dragging = '';
    place(Math.min(Math.max(drag.x + dx, EDGE), innerWidth - SIZE - EDGE), clampY(drag.y + dy));
}

function up(e) {
    if (!drag || e.pointerId !== drag.id) return;
    const button = drag.button;
    drag = null;
    delete button.dataset.dragging;
    if (!moved) return;
    const r = button.getBoundingClientRect();
    const onRight = r.left + SIZE / 2 > innerWidth / 2;
    dock = { side: onRight === rtl() ? 'start' : 'end', y: clampY(r.top) / innerHeight };
    try { localStorage.setItem(KEY, JSON.stringify(dock)); } catch { /* Storage may be unavailable. */ }
    settle();
}

// A drag can end with a click on the button; that must not open the menu.
function click(e) {
    if (moved && e.target.closest('#menu-bubble')) {
        moved = false;
        e.stopPropagation();
        e.preventDefault();
    }
}

function key(e) {
    if (e.key === 'Escape') document.getElementById('menu-sheet-close')?.click();
}

export function start() {
    if (started) return;
    started = true;
    try {
        const saved = JSON.parse(localStorage.getItem(KEY) ?? 'null');
        if (saved && (saved.side === 'start' || saved.side === 'end') && saved.y >= 0 && saved.y <= 1) dock = saved;
    } catch { /* A broken saved value is ignored. */ }
    // Only a button the user has moved before is placed here; otherwise the stylesheet keeps it bottom-end.
    if (localStorage.getItem(KEY)) settle();
    document.addEventListener('pointerdown', down);
    document.addEventListener('pointermove', move);
    document.addEventListener('pointerup', up);
    document.addEventListener('pointercancel', up);
    document.addEventListener('click', click, true);
    document.addEventListener('keydown', key);
    window.addEventListener('resize', onResize);
}

function onResize() {
    if (root.dataset.bubblePlaced !== undefined) settle();
}

export function stop() {
    started = false;
    document.removeEventListener('pointerdown', down);
    document.removeEventListener('pointermove', move);
    document.removeEventListener('pointerup', up);
    document.removeEventListener('pointercancel', up);
    document.removeEventListener('click', click, true);
    document.removeEventListener('keydown', key);
    window.removeEventListener('resize', onResize);
}
