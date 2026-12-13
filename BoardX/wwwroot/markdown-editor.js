export function create(host, dotnet, initial, placeholder, readOnly, startInPreview) {
    const area = document.createElement('textarea');
    host.appendChild(area);

    const editor = new EasyMDE({
        element: area,
        initialValue: initial || '',
        placeholder: placeholder || '',
        spellChecker: false,
        autoDownloadFontAwesome: false,
        status: false,
        minHeight: '110px',
        maxHeight: '240px',
        // Preview HTML comes from the server's MarkdownHelper (raw HTML disabled, unsafe links stripped),
        // so it matches how descriptions render elsewhere and never runs EasyMDE's own HTML-allowing renderer.
        previewRender: (text, preview) => {
            dotnet.invokeMethodAsync('Render', text).then(html => { preview.innerHTML = html; });
            return preview.innerHTML;
        },
        toolbar: readOnly ? false : ['bold', 'italic', 'heading', '|', 'quote', 'unordered-list', 'ordered-list', '|',
                  'link', 'code', 'table', '|', 'preview']
    });

    editor.codemirror.on('change', () => dotnet.invokeMethodAsync('OnValueChanged', editor.value()));
    if (readOnly) editor.codemirror.setOption('readOnly', true);
    host._editor = editor;

    if ((startInPreview || readOnly) && (initial || '').trim().length > 0) editor.togglePreview();
}

export function dispose(host) {
    if (host._editor) {
        host._editor.toTextArea();
        host._editor = null;
    }
    host.innerHTML = '';
}
