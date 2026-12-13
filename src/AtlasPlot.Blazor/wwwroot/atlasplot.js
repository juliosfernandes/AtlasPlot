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

// the wheel zooms the figure, not the page (Blazor's own listeners are passive and cannot stop the scroll)
export function init(element) {
    element.addEventListener('wheel', e => e.preventDefault(), { passive: false });
}
