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

// the browser may refuse the clipboard (a page without https, the user said no): then nothing is copied or pasted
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
        else if (e.key === 'Escape') { e.preventDefault(); view.invokeMethodAsync('OnNativeEnd'); }
        else if (e.key === 'Tab') { if (takesTab(element, e)) { e.preventDefault(); view.invokeMethodAsync('OnNativeTab', !e.shiftKey); } }
        else if (e.key === 'ArrowUp' || e.key === 'ArrowDown') { e.preventDefault(); view.invokeMethodAsync('OnNativeKey', e.key); }
    });
    input.addEventListener('keyup', e => e.stopPropagation());
    input.addEventListener('input', () => { if (editing) view.invokeMethodAsync('OnNativeText', input.value); });
    input.addEventListener('blur', () => { if (editing) view.invokeMethodAsync('OnNativeEnd'); });
    for (const type of ['pointerdown', 'pointermove', 'pointerup', 'mousedown', 'mouseup', 'mousemove', 'touchstart', 'touchmove', 'wheel'])
        input.addEventListener(type, e => { if (editing) e.stopPropagation(); }, { passive: true });
    // a tap on a text field shows and focuses the box inside the touch itself: a phone opens its keyboard only for
    // a focus during the user's gesture, and the tap reaches .NET later (touchstart's default is prevented)
    element.addEventListener('touchend', e => {
        const t = e.changedTouches && e.changedTouches[0];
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

export function beginEdit(input, x, y, w, h, text, font, size, bold, color, background, start, length) {
    if (!input) return;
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

export function endEdit(input) {
    if (!input) return;
    input._setEditing(false);
    const focused = document.activeElement === input;
    input._scale = 1;
    Object.assign(input.style, { left: '0px', top: '0px', width: '1px', height: '1px', opacity: '0', pointerEvents: 'none', transform: 'none' });
    if (focused) input.parentElement.focus({ preventScroll: true });   // back to the view: its keys work again
}
