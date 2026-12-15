// Browser helpers of AtlasPlot.Blazor's FigureView.
export function download(name, mime, base64) {
    const a = document.createElement('a');
    a.href = 'data:' + mime + ';base64,' + base64;
    a.download = name;
    document.body.appendChild(a);
    a.click();
    a.remove();
}

export function dispose(element) {
    if (element && element._atlasResize) { element._atlasResize.disconnect(); element._atlasResize = null; }
}

export function toggleFullscreen(element) {
    if (document.fullscreenElement) { document.exitFullscreen(); return false; }
    element.requestFullscreen();
    return true;
}

export function focus(element) { element.focus({ preventScroll: true }); }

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
    const onMenu = e => e.target && e.target.closest && e.target.closest('[data-atlas-menu]');
    element.addEventListener('touchstart', e => { if (!onMenu(e)) e.preventDefault(); }, { passive: false });
    element.addEventListener('touchmove', e => { if (!onMenu(e)) e.preventDefault(); }, { passive: false });
    element.addEventListener('contextmenu', e => e.preventDefault());
}

// the invisible input of the view: focused while a text field in the figure is edited, so a phone shows its keyboard.
// A real keyboard's keys reach the view's own key handlers (the events bubble up); text from an on-screen keyboard
// (which sends no usable key codes) is read from the input and sent on. The input keeps two characters, so that
// Backspace always has something to delete and is seen.
const SENTINEL = '  ';
export function initText(element, input, view) {
    if (!input) return;
    const reset = () => { input.value = SENTINEL; try { input.setSelectionRange(2, 2); } catch (e) { } };
    reset();
    let byKey = false;
    input.addEventListener('keydown', e => {
        byKey = !!e.key && (e.key.length === 1 || e.key === 'Backspace' || e.key === 'Delete' || e.key === 'Enter');
    });
    input.addEventListener('compositionend', e => {
        if (e.data) view.invokeMethodAsync('OnSoftText', e.data);
        byKey = false;
        reset();
    });
    input.addEventListener('input', e => {
        if (e.isComposing || e.inputType === 'insertCompositionText') return;   // a word being composed: wait for its end
        if (!byKey) {
            if (e.inputType && e.inputType.startsWith('delete')) view.invokeMethodAsync('OnSoftKey', 'Backspace');
            else if (e.data) view.invokeMethodAsync('OnSoftText', e.data);
            else if (input.value.length > SENTINEL.length) view.invokeMethodAsync('OnSoftText', input.value.substring(SENTINEL.length));
        }
        byKey = false;
        reset();
    });
    // a tap on a text field of the figure focuses the input inside the touch itself (touchstart's default is
    // prevented, so no click follows): a focus later, from .NET, would not open a phone's keyboard
    element.addEventListener('touchend', e => {
        const t = e.changedTouches && e.changedTouches[0];
        const rects = element._textRects;
        if (!t || !rects || rects.length === 0) return;
        const box = element.getBoundingClientRect();
        const x = t.clientX - box.left, y = t.clientY - box.top;
        for (let i = 0; i + 3 < rects.length; i += 4) {
            if (x >= rects[i] && x <= rects[i] + rects[i + 2] && y >= rects[i + 1] && y <= rects[i + 1] + rects[i + 3]) {
                reset();
                input.focus({ preventScroll: true });
                try { input.setSelectionRange(2, 2); } catch (err) { }
                return;
            }
        }
    });
    // the view loses the keyboard only when it goes outside it (not to its own input)
    element.addEventListener('focusout', e => {
        if (!e.relatedTarget || !element.contains(e.relatedTarget)) view.invokeMethodAsync('OnFocusLost');
    });
}

export function setTextRects(element, rects) { element._textRects = rects; }

export function focusText(input, on) {
    if (!input) return;
    if (on) {
        input.value = SENTINEL;
        input.focus({ preventScroll: true });
        try { input.setSelectionRange(2, 2); } catch (e) { }
    } else if (document.activeElement === input) {
        input.parentElement.focus({ preventScroll: true });   // back to the view: its keys still work
    }
}
