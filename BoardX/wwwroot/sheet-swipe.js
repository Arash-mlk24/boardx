// Swipe-down-to-dismiss for BottomSheet: drags the sheet with the pointer on its handle and asks Blazor to close it.
// It only moves the element and reports the decision; whether the sheet is open stays in Blazor.
export function attach(handle, panel, backdrop, dotnet) {
    let active = false;
    let pointerId = 0;
    let startY = 0;
    let dy = 0;
    let lastY = 0;
    let lastT = 0;
    let velocity = 0;

    handle.addEventListener('pointerdown', e => {
        if (e.button > 0) return;
        active = true;
        pointerId = e.pointerId;
        startY = lastY = e.clientY;
        lastT = performance.now();
        dy = 0;
        velocity = 0;
        try { handle.setPointerCapture(pointerId); } catch { }
        panel.style.transition = 'none';
        backdrop.style.transition = 'none';
    });

    handle.addEventListener('pointermove', e => {
        if (!active || e.pointerId !== pointerId) return;
        const now = performance.now();
        if (now > lastT) velocity = (e.clientY - lastY) / (now - lastT);
        lastY = e.clientY;
        lastT = now;
        dy = Math.max(0, e.clientY - startY);
        panel.style.transform = `translateY(${dy}px)`;
        backdrop.style.opacity = String(Math.max(0, 1 - dy / Math.max(1, panel.offsetHeight)));
    });

    const finish = (e, cancelled) => {
        if (!active || e.pointerId !== pointerId) return;
        active = false;
        try { handle.releasePointerCapture(pointerId); } catch { }

        const far = dy > Math.min(120, panel.offsetHeight * 0.3);
        const flick = velocity > 0.6 && dy > 24;
        if (!cancelled && (far || flick)) {
            // The slide-out in app.css continues from the current offset.
            dotnet.invokeMethodAsync('Dismiss');
            return;
        }

        panel.style.transition = 'transform 200ms ease-out';
        backdrop.style.transition = 'opacity 200ms ease-out';
        panel.style.transform = '';
        backdrop.style.opacity = '';
        setTimeout(() => {
            panel.style.transition = '';
            backdrop.style.transition = '';
        }, 220);
    };

    handle.addEventListener('pointerup', e => finish(e, false));
    handle.addEventListener('pointercancel', e => finish(e, true));
}
