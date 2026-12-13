// Browser helpers of AtlasPlot.Blazor's FigureView.
export function download(name, mime, base64) {
    const a = document.createElement('a');
    a.href = 'data:' + mime + ';base64,' + base64;
    a.download = name;
    document.body.appendChild(a);
    a.click();
    a.remove();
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
export function init(element) {
    element.addEventListener('wheel', e => e.preventDefault(), { passive: false });
    const onMenu = e => e.target && e.target.closest && e.target.closest('[data-atlas-menu]');
    element.addEventListener('touchstart', e => { if (!onMenu(e)) e.preventDefault(); }, { passive: false });
    element.addEventListener('touchmove', e => { if (!onMenu(e)) e.preventDefault(); }, { passive: false });
    element.addEventListener('contextmenu', e => e.preventDefault());
}
