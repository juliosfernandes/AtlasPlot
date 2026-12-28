// the floor of VS Code on this machine: a webview that only moves a rectangle with the mouse
const vscode = require('vscode');
function activate() {
  const panel = vscode.window.createWebviewPanel('dragReference', 'Drag reference', vscode.ViewColumn.One, { enableScripts: true });
  panel.webview.html = `<!DOCTYPE html><html><body style="margin:0;background:#1e1e1e;overflow:hidden">
<canvas id="c"></canvas>
<script>
  const c = document.getElementById('c'), ctx = c.getContext('2d');
  function size() { c.width = innerWidth * devicePixelRatio; c.height = innerHeight * devicePixelRatio; c.style.width = innerWidth + 'px'; c.style.height = innerHeight + 'px'; draw(80, 80); }
  function draw(x, y) { ctx.setTransform(devicePixelRatio, 0, 0, devicePixelRatio, 0, 0); ctx.fillStyle = '#1e1e1e'; ctx.fillRect(0, 0, innerWidth, innerHeight); ctx.fillStyle = '#ff0000'; ctx.fillRect(x - 30, y - 20, 60, 40); }
  let down = false;
  c.addEventListener('pointerdown', (e) => { down = true; c.setPointerCapture(e.pointerId); draw(e.offsetX, e.offsetY); });
  c.addEventListener('pointermove', (e) => { if (down) draw(e.offsetX, e.offsetY); });
  c.addEventListener('pointerup', () => { down = false; });
  addEventListener('resize', size); size();
</script></body></html>`;
}
module.exports = { activate };
