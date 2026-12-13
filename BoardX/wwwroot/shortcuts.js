// Keyboard shortcuts: this file only reads keys; what each one does is decided in Components/Shared/Shortcuts.razor.
let handler = null;
let pendingG = 0;

function typing(e) {
    const t = e.target;
    return t && (t.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(t.tagName) || t.closest('.EasyMDEContainer'));
}

function onKey(e) {
    if (!handler || e.ctrlKey || e.metaKey || e.altKey || e.defaultPrevented || typing(e)) return;
    const key = e.key;

    // Some layouts report Shift+/ as "/" with shiftKey rather than "?".
    const help = key === '?' || (key === '/' && e.shiftKey);

    if (pendingG && Date.now() - pendingG < 1200) {
        pendingG = 0;
        if ('mbsrd'.includes(key.toLowerCase())) {
            e.preventDefault();
            handler.invokeMethodAsync('Go', key.toLowerCase());
        }
        return;
    }
    pendingG = 0;

    if (key === 'g') { pendingG = Date.now(); return; }
    if (help) { e.preventDefault(); handler.invokeMethodAsync('Help'); return; }
    if (key === '/') {
        const search = document.querySelector('main input[type=search]');
        if (search) { e.preventDefault(); search.focus(); search.select(); }
        return;
    }
    if (key === 'c') { e.preventDefault(); handler.invokeMethodAsync('Create'); }
}

export function start(dotnet) {
    handler = dotnet;
    document.addEventListener('keydown', onKey);
}

export function stop() {
    handler = null;
    document.removeEventListener('keydown', onKey);
}
