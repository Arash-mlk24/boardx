export function create(host, dotnet, initial, placeholder, readOnly) {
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
        toolbar: readOnly ? false : ['bold', 'italic', 'heading', '|', 'quote', 'unordered-list', 'ordered-list', '|',
                  'link', 'code', 'table', '|', 'preview']
    });

    editor.codemirror.on('change', () => dotnet.invokeMethodAsync('OnValueChanged', editor.value()));
    if (readOnly) editor.codemirror.setOption('readOnly', true);
    host._editor = editor;
}

export function dispose(host) {
    if (host._editor) {
        host._editor.toTextArea();
        host._editor = null;
    }
    host.innerHTML = '';
}
