// The floor of VS Code on this machine: a webview that only moves a rectangle with the mouse. Each frame it draws is noted
// (the time of the mouse event it shows, the time it was painted) in C:\real\ref-timing.log, as the designer's timings.
const vscode = require('vscode');
const fs = require('fs');
function activate() {
  const panel = vscode.window.createWebviewPanel('dragReference', 'Drag reference', vscode.ViewColumn.One, { enableScripts: true });
  panel.webview.onDidReceiveMessage((m) => { try { fs.appendFileSync('C:\\real\\ref-timing.log', 'TIMING ' + JSON.stringify(m) + '\n'); } catch (e) { /* no folder */ } });
  panel.webview.html = `<!DOCTYPE html><html><body style="margin:0;background:#1e1e1e;overflow:hidden">
<canvas id="c"></canvas>
<script>
  const vscode = acquireVsCodeApi();
  const c = document.getElementById('c'), ctx = c.getContext('2d');
  function size() { c.width = innerWidth * devicePixelRatio; c.height = innerHeight * devicePixelRatio; c.style.width = innerWidth + 'px'; c.style.height = innerHeight + 'px'; draw(80, 80); }
  function draw(x, y) { ctx.setTransform(devicePixelRatio, 0, 0, devicePixelRatio, 0, 0); ctx.fillStyle = '#1e1e1e'; ctx.fillRect(0, 0, innerWidth, innerHeight); ctx.fillStyle = '#ff0000'; ctx.fillRect(x - 30, y - 20, 60, 40); }
  let down = false, shown = null;
  function noted(e) {
    const evt = performance.timeOrigin + e.timeStamp;
    if (!shown) requestAnimationFrame(() => { vscode.postMessage({ evt: shown, paint: performance.timeOrigin + performance.now() }); shown = null; });
    shown = evt;
  }
  c.addEventListener('pointerdown', (e) => { down = true; c.setPointerCapture(e.pointerId); draw(e.offsetX, e.offsetY); });
  c.addEventListener('pointermove', (e) => { if (down) { draw(e.offsetX, e.offsetY); noted(e); } });
  c.addEventListener('pointerup', () => { down = false; });
  addEventListener('resize', size); size();
</script></body></html>`;
}
module.exports = { activate };
