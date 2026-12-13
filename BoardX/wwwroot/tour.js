// Only measures where a tour target is; the tour itself is rendered by Blazor (Components/Shared/Tour.razor).
export function rect(id) {
    const el = document.getElementById(id);
    if (!el) return null;
    el.scrollIntoView({ block: 'nearest', inline: 'nearest' });
    const r = el.getBoundingClientRect();
    if (r.width === 0 && r.height === 0) return null;
    return { x: r.left, y: r.top, width: r.width, height: r.height, viewWidth: window.innerWidth, viewHeight: window.innerHeight };
}
