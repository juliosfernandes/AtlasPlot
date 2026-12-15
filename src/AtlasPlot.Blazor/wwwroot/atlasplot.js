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
