// Browser helpers of AtlasPlot.Blazor's FigureView.
export async function download(name, mime, data) {
    const blob = new Blob([await data.arrayBuffer()], { type: mime });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = name;
    document.body.appendChild(a);
    a.click();
    a.remove();
    // the browser needs the URL until the download has started
    setTimeout(() => URL.revokeObjectURL(url), 60000);
}

export function dispose(element) {
    if (element && element._atlasResize) { element._atlasResize.disconnect(); element._atlasResize = null; }
}

export function toggleFullscreen(element) {
    if (document.fullscreenElement) { document.exitFullscreen(); return false; }
    element.requestFullscreen();
    return true;
}

// the view takes the keyboard, unless something inside it has it (its text box, being edited)
export function focus(element) {
    if (document.activeElement && element.contains(document.activeElement)) return;
    element.focus({ preventScroll: true });
}

const SCROLL_KEYS = [' ', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'PageUp', 'PageDown', 'Home', 'End'];

// what the figure does with the keys now: 'n' and 'p', Tab and Shift+Tab have a control to go to; 'f', one has the focus
export function setKeys(element, keys) { element._atlasKeys = keys; }
function keysOf(element) { return element._atlasKeys || ''; }
function takesTab(element, e) { return !e.ctrlKey && !e.altKey && !e.metaKey && keysOf(element).includes(e.shiftKey ? 'p' : 'n'); }

// a link of the figure: a page in a new tab (a browser that blocks pop-ups long after a click may keep it from opening), a mail in the mail program
export function openUri(uri) {
    if (uri.startsWith("mailto:")) { window.location.href = uri; return; }
    window.open(uri, "_blank", "noopener");
}
// the browser may refuse the clipboard (a page without https, the user said no): then nothing is copied or pasted
// keys that may be a shortcut in a box being typed in: F1 to F12, or Ctrl or Alt (not both, not AltGr: they type) with a key
// the box does not keep (the arrows, Home, End, Delete, Backspace, Ctrl with C, V, X, A, Z or Y)
function shortcutWhileTyping(e) {
    if (/^F([1-9]|1[0-2])$/.test(e.key)) return true;
    if (e.getModifierState && e.getModifierState('AltGraph')) return false;
    if (e.ctrlKey === e.altKey) return false;
    if (['Control', 'Alt', 'Shift', 'Meta', 'ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End', 'PageUp', 'PageDown',
         'Delete', 'Backspace', 'Insert', 'Enter', 'Tab', 'Escape'].includes(e.key)) return false;
    return !(e.ctrlKey && ['c', 'v', 'x', 'a', 'z', 'y'].includes(e.key.toLowerCase()));
}

export function copyText(text) { if (navigator.clipboard) navigator.clipboard.writeText(text).catch(() => { }); }
export async function pasteText() {
    try { return navigator.clipboard ? await navigator.clipboard.readText() : ''; } catch (e) { return ''; }
}

export function vibrate(ms) { if (navigator.vibrate) navigator.vibrate(ms); }

// the wheel zooms the figure, not the page (Blazor's own listeners are passive and cannot stop the scroll);
// touches drive the figure through pointer events, so the browser must not also turn them into mouse events,
// double-tap zoom or a long-press menu (taps on the figure's own context menu still go through)
export function init(element, view) {
    // a new size (a side panel hidden, a phone turned, the window resized) draws a new frame at once: otherwise the
    // browser stretches the last one until something else asks for a frame
    if (view && window.ResizeObserver) {
        let pending = false;
        element._atlasResize = new ResizeObserver(() => {
            if (pending) return;
            pending = true;
            requestAnimationFrame(() => { pending = false; view.invokeMethodAsync('OnResized'); });
        });
        element._atlasResize.observe(element);
    }
    element.addEventListener('wheel', e => e.preventDefault(), { passive: false });
    // the keys a control of the figure uses do nothing in the page: Tab while there is another control to go to, the
    // arrows and Space (which scroll) while one has the focus
    element.addEventListener('keydown', e => {
        if (e.key === 'Tab') { if (takesTab(element, e)) e.preventDefault(); }
        else if (keysOf(element).includes('f') && SCROLL_KEYS.includes(e.key)) e.preventDefault();
    });
    const onMenu = e => e.target && e.target.closest && e.target.closest('[data-atlas-menu]');
    element.addEventListener('touchstart', e => { if (!onMenu(e)) e.preventDefault(); }, { passive: false });
    element.addEventListener('touchmove', e => { if (!onMenu(e)) e.preventDefault(); }, { passive: false });
    element.addEventListener('contextmenu', e => e.preventDefault());
    // a press gives the view the keyboard here, before .NET hears of it, and not by the browser afterwards: the
    // browser's own focus would come after a text field began its editing and take the keyboard from its box
    element.addEventListener('mousedown', e => {
        if (onMenu(e) || (e.target && e.target.tagName === 'INPUT')) return;
        e.preventDefault();
        focus(element);
    });
}

// the view's native text box: while a text field of the figure is edited it sits over the field's text, in its font
// and colors, and the browser does the editing (selection, input methods, the clipboard, a phone's keyboard and its
// corrections). Its keys stay with it (they do not reach the figure); its text goes back to .NET.
export function initText(element, input, view) {
    if (!input) return;
    let editing = false;
    input._setEditing = on => { editing = on; };
    input.addEventListener('keydown', e => {
        e.stopPropagation();
        if (!editing) return;
        if (e.key === 'Enter') { e.preventDefault(); view.invokeMethodAsync('OnNativeSubmit'); }
        else if (e.key === 'Escape') { e.preventDefault(); view.invokeMethodAsync('OnNativeEscape'); }
        else if (e.key === 'Tab') { if (takesTab(element, e)) { e.preventDefault(); view.invokeMethodAsync('OnNativeTab', !e.shiftKey); } }
        else if (e.key === 'ArrowUp' || e.key === 'ArrowDown') { e.preventDefault(); view.invokeMethodAsync('OnNativeKey', e.key); }
        else if (shortcutWhileTyping(e)) {
            // a command of the figure (Ctrl+S): asked at once where the runtime allows it (WebAssembly), so the page's own
            // use of the key (saving the page) is stopped; on a server the command runs, the page may act too
            let ran = false;
            try { ran = view.invokeMethod('OnNativeShortcut', e.key, e.ctrlKey, e.altKey, e.shiftKey); }
            catch { view.invokeMethodAsync('OnNativeShortcut', e.key, e.ctrlKey, e.altKey, e.shiftKey); }
            if (ran) e.preventDefault();
        }
    });
    input.addEventListener('keyup', e => e.stopPropagation());
    // a password is never copied or cut, even shown (a password input already refuses)
    // nor dragged out of it (shown, it is an input of text)
    for (const type of ['copy', 'cut', 'dragstart']) input.addEventListener(type, e => { if (input._password) e.preventDefault(); });
    input.addEventListener('contextmenu', e => {
        // the field's own menu (a right click, the menu key, Shift+F10), and never the browser's on a password
        if (input._menu) { e.preventDefault(); view.invokeMethodAsync('OnNativeContextMenu'); }
        else if (input._password) e.preventDefault();
    });
    input.addEventListener('input', () => { if (editing) view.invokeMethodAsync('OnNativeText', input.value); });
    input.addEventListener('blur', () => { if (editing) view.invokeMethodAsync('OnNativeEnd'); });
    for (const type of ['pointerdown', 'pointermove', 'pointerup', 'mousedown', 'mouseup', 'mousemove', 'touchstart', 'touchmove', 'wheel'])
        input.addEventListener(type, e => { if (editing) e.stopPropagation(); }, { passive: true });
    // a tap on a text field shows and focuses the box inside the touch itself: a phone opens its keyboard only for
    // a focus during the user's gesture, and the tap reaches .NET later (touchstart's default is prevented)
    let start = null;   // a drag (of a number) is not a tap
    element.addEventListener('touchstart', e => { const t = e.touches[0]; start = e.touches.length === 1 ? { x: t.clientX, y: t.clientY } : null; }, { passive: true });
    element.addEventListener('touchend', e => {
        const t = e.changedTouches && e.changedTouches[0];
        if (!t || !start || Math.hypot(t.clientX - start.x, t.clientY - start.y) > 10) return;
        const rects = element._textRects;
        if (!t || !rects || rects.length === 0 || editing) return;
        const box = element.getBoundingClientRect();
        const x = t.clientX - box.left, y = t.clientY - box.top;
        for (let i = 0; i + 3 < rects.length; i += 4) {
            if (x >= rects[i] && x <= rects[i] + rects[i + 2] && y >= rects[i + 1] && y <= rects[i + 1] + rects[i + 3]) {
                place(input, rects[i], rects[i + 1], rects[i + 2], rects[i + 3]);
                input.focus({ preventScroll: true });
                return;
            }
        }
    });
    // the view loses the keyboard only when it goes outside it (not to its own box)
    element.addEventListener('focusout', e => {
        if (!e.relatedTarget || !element.contains(e.relatedTarget)) view.invokeMethodAsync('OnFocusLost');
    });
}

// iOS zooms the page into an input whose text is smaller than 16px: the box keeps 16px text and is scaled down
function place(input, x, y, w, h) {
    const k = input._scale || 1;
    Object.assign(input.style, {
        left: x + 'px', top: (y + h / 2 - h / k / 2) + 'px', width: (w / k) + 'px', height: (h / k) + 'px',
        transform: k === 1 ? 'none' : 'scale(' + k + ')', transformOrigin: 'left center', opacity: '1', pointerEvents: 'auto',
    });
}

export function setTextRects(element, rects) { element._textRects = rects; }

export function beginEdit(input, x, y, w, h, text, font, size, bold, color, background, start, length, password, hidden, menu) {
    if (!input) return;
    input._menu = !!menu;
    // a password: the browser's password input (hidden, or shown for an eye button), never copied or cut
    input._password = !!password;
    input.type = password && hidden ? 'password' : 'text';
    input.autocomplete = password ? 'current-password' : 'off';
    input._scale = size < 16 ? size / 16 : 1;
    place(input, x, y, w, h);
    Object.assign(input.style, {
        font: (bold ? 'bold ' : '') + Math.max(16, size) + 'px "' + font + '", system-ui, sans-serif', color: color, background: background,
        border: '0', outline: 'none', padding: '0', margin: '0', boxSizing: 'border-box',
    });
    input.value = text;
    input._setEditing(true);
    if (document.activeElement !== input) input.focus({ preventScroll: true });
    try { input.setSelectionRange(start, start + length); } catch (e) { }
}

export function moveEdit(input, x, y, w, h) { if (input) place(input, x, y, w, h); }

// the program changed the field while it is edited: the input shows its text and selection
export function setEdit(input, text, start, length, password, hidden) {
    if (!input) return;
    // the program may make the field a password, or no longer one, or show or hide it, while it is edited
    input._password = !!password;
    input.type = password && hidden ? 'password' : 'text';
    input.autocomplete = password ? 'current-password' : 'off';
    if (input.value !== text) input.value = text;
    try { input.setSelectionRange(start, start + length); } catch (e) { }
}

export function endEdit(input) {
    if (!input) return;
    input._setEditing(false);
    const focused = document.activeElement === input;
    // nothing of a password stays in the page
    if (input._password) { input.value = ''; input.type = 'text'; input._password = false; }
    input._scale = 1;
    Object.assign(input.style, { left: '0px', top: '0px', width: '1px', height: '1px', opacity: '0', pointerEvents: 'none', transform: 'none' });
    if (focused) input.parentElement.focus({ preventScroll: true });   // back to the view: its keys work again
}

// text and files dragged from other programs over the view: the figure's elements that take drops say what a drop
// does (the answer comes back late, so the effect shown is the one of the last move)
export function initDrops(element, view) {
    let effect = 'none';
    const allowed = a => ({ none: 0, copy: 1, move: 2, copyMove: 3, link: 4, copyLink: 5, linkMove: 6, all: 7 })[a] ?? 7;
    const keys = e => (e.altKey ? 1 : 0) | (e.ctrlKey ? 2 : 0) | (e.shiftKey ? 4 : 0) | (e.metaKey ? 8 : 0);
    const at = e => { const r = element.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; };
    const kinds = dt => { const t = Array.from((dt && dt.types) || []); return [t.includes('text/plain'), t.includes('Files')]; };
    element.addEventListener('dragover', e => {
        const [text, files] = kinds(e.dataTransfer);
        if (!text && !files) return;
        e.preventDefault();
        e.dataTransfer.dropEffect = effect;
        const [x, y] = at(e);
        view.invokeMethodAsync('OnBrowserDragOver', x, y, text, files, allowed(e.dataTransfer.effectAllowed), keys(e)).then(r => { effect = r; });
    });
    element.addEventListener('dragleave', e => {
        if (e.relatedTarget && element.contains(e.relatedTarget)) return;
        effect = 'none';
        view.invokeMethodAsync('OnBrowserDragLeave');
    });
    element.addEventListener('drop', async e => {
        const dt = e.dataTransfer;
        const [hasText, hasFiles] = kinds(dt);
        if (!hasText && !hasFiles) return;
        e.preventDefault();
        const [x, y] = at(e);
        const text = hasText ? dt.getData('text/plain') : null;
        const list = Array.from(dt.files || []);
        const effects = allowed(dt.effectAllowed), held = keys(e);
        effect = 'none';
        const files = [];
        for (const f of list) {
            const bytes = new Uint8Array(await f.arrayBuffer());
            let s = '';
            for (let i = 0; i < bytes.length; i += 0x8000) s += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x8000));
            files.push({ name: f.name, data: btoa(s) });
        }
        view.invokeMethodAsync('OnBrowserDrop', x, y, text, files, effects, held);
    });
}
