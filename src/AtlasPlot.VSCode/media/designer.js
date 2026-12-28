// The tab of AtlasPlot Designer: draws the frames the designer sends (only what changed), and sends it the mouse, the
// wheel, the keys it keeps and the text typed. Every other key goes on to VS Code.
(function () {
  'use strict';
  const vscode = acquireVsCodeApi();
  const canvas = document.getElementById('view');
  const ctx = canvas.getContext('2d');
  const input = document.getElementById('input');
  const message = document.getElementById('message');
  const messageText = document.getElementById('text');
  const restart = document.getElementById('restart');

  // ---- size and scale ----
  let scale = window.devicePixelRatio || 1;
  let sizeQueued = false;
  function sendSize() {
    sizeQueued = false;
    scale = window.devicePixelRatio || 1;
    const width = Math.max(1, Math.floor(document.documentElement.clientWidth));
    const height = Math.max(1, Math.floor(document.documentElement.clientHeight));
    vscode.postMessage({ type: 'size', width, height, scale });
  }
  function queueSize() {
    if (sizeQueued) return;
    sizeQueued = true;
    requestAnimationFrame(sendSize);
  }
  new ResizeObserver(queueSize).observe(document.documentElement);
  // a change of DPI (the window moved to another screen): a query of the scale now, made again after each change
  function watchScale() {
    const query = window.matchMedia('(resolution: ' + (window.devicePixelRatio || 1) + 'dppx)');
    query.addEventListener('change', function changed() { query.removeEventListener('change', changed); queueSize(); watchScale(); });
  }
  watchScale();

  // ---- frames, one after the other: inflated, drawn, then acknowledged ----
  const frames = [];
  let drawing = false;
  async function drawFrames() {
    if (drawing) return;
    drawing = true;
    while (frames.length) {
      const f = frames.shift();
      try {
        if (canvas.width !== f.figureWidth || canvas.height !== f.figureHeight) {
          canvas.width = f.figureWidth;
          canvas.height = f.figureHeight;
        }
        canvas.style.width = (f.figureWidth / scale) + 'px';
        canvas.style.height = (f.figureHeight / scale) + 'px';
        const stream = new Blob([f.data]).stream().pipeThrough(new DecompressionStream('deflate-raw'));
        const pixels = new Uint8ClampedArray(await new Response(stream).arrayBuffer());
        if (pixels.length === f.width * f.height * 4) ctx.putImageData(new ImageData(pixels, f.width, f.height), f.x, f.y);
      } catch (e) { vscode.postMessage({ type: 'log', text: 'a frame not drawn: ' + e }); }
      vscode.postMessage({ type: 'ack', frame: f.frame });
    }
    drawing = false;
  }

  // ---- what the extension sends ----
  const cursors = { Cross: 'crosshair', Move: 'move', SizeNS: 'ns-resize', SizeWE: 'ew-resize', SizeNWSE: 'nwse-resize', SizeNESW: 'nesw-resize', Rotate: 'grab', Text: 'text', Hand: 'pointer', No: 'not-allowed' };
  function show(text, withRestart) {
    messageText.textContent = text;
    restart.hidden = !withRestart;
    message.hidden = false;
  }
  window.addEventListener('message', (e) => {
    const m = e.data;
    switch (m.type) {
      case 'frame': frames.push(m); drawFrames(); return;
      case 'cursor': canvas.style.cursor = cursors[m.cursor] || 'default'; return;
      case 'opened': message.hidden = true; input.focus(); break;
      case 'focus': input.focus(); return;   // the keyboard given back after a dialog or a window of the designer
      case 'starting': show('Starting AtlasPlot Designer…', false); break;
      case 'error': show(m.message, true); break;   // an error starting or opening: Restart may cure it
      case 'crashed': show(m.message, true); break;
      default: return;
    }
    vscode.postMessage({ type: 'log', text: 'shows ' + m.type + (message.hidden || restart.hidden ? '' : ' with Restart') });
  });
  restart.addEventListener('click', () => vscode.postMessage({ type: 'restart' }));

  // ---- the mouse, in CSS pixels; at most one move a frame, never ahead of a press or a release ----
  function modifiers(e) { return { shift: e.shiftKey, ctrl: e.ctrlKey || e.metaKey, alt: e.altKey }; }
  let pendingMove = null, moveQueued = false;
  function flushMove() {
    moveQueued = false;
    if (!pendingMove) return;
    vscode.postMessage(pendingMove);
    pendingMove = null;
  }
  function mouse(kind, e) {
    return Object.assign({ type: 'mouse', kind, button: e.button, x: e.offsetX, y: e.offsetY }, modifiers(e));
  }
  canvas.addEventListener('pointerdown', (e) => {
    e.preventDefault();
    input.focus();
    try { canvas.setPointerCapture(e.pointerId); } catch (x) { /* gone */ }
    flushMove();
    vscode.postMessage(mouse('down', e));
  });
  canvas.addEventListener('pointerup', (e) => {
    flushMove();
    vscode.postMessage(mouse('up', e));
    try { canvas.releasePointerCapture(e.pointerId); } catch (x) { /* gone */ }
  });
  canvas.addEventListener('pointermove', (e) => {
    pendingMove = mouse('move', e);
    if (!moveQueued) { moveQueued = true; requestAnimationFrame(flushMove); }
  });
  canvas.addEventListener('pointerleave', (e) => {
    if (e.buttons) return;   // a drag goes on outside (the pointer is captured)
    flushMove();
    vscode.postMessage({ type: 'mouse', kind: 'leave' });
  });
  canvas.addEventListener('contextmenu', (e) => e.preventDefault());
  document.addEventListener('contextmenu', (e) => e.preventDefault());

  // ---- the wheel: a step every 100 pixels ----
  let wheel = 0;
  canvas.addEventListener('wheel', (e) => {
    e.preventDefault();
    const unit = e.deltaMode === 1 ? 40 : e.deltaMode === 2 ? document.documentElement.clientHeight : 1;
    wheel += e.deltaY * unit;
    const base = Object.assign({ type: 'wheel', x: e.offsetX, y: e.offsetY }, modifiers(e));
    while (wheel >= 100) { flushMove(); vscode.postMessage(Object.assign({ delta: 1 }, base)); wheel -= 100; }
    while (wheel <= -100) { flushMove(); vscode.postMessage(Object.assign({ delta: -1 }, base)); wheel += 100; }
  }, { passive: false });

  // ---- the keyboard: a hidden text box takes the text (dead keys, AltGr, composition) ----
  input.addEventListener('focus', () => vscode.postMessage({ type: 'focus', focused: true }));
  window.addEventListener('focus', () => { if (document.activeElement !== input) input.focus(); });   // the tab given the keyboard: the text box takes it
  input.addEventListener('blur', () => vscode.postMessage({ type: 'focus', focused: false }));
  canvas.addEventListener('mousedown', () => input.focus());

  const arrows = { ArrowLeft: 1, ArrowRight: 1, ArrowUp: 1, ArrowDown: 1 };
  const plain = { Delete: 1, Backspace: 1, F2: 1, F5: 1, Escape: 1, Enter: 1, Tab: 1, Home: 1, End: 1, PageUp: 1, PageDown: 1, ArrowLeft: 1, ArrowRight: 1, ArrowUp: 1, ArrowDown: 1 };
  const byWord = { ArrowLeft: 1, ArrowRight: 1, Home: 1, End: 1, Backspace: 1, Delete: 1 };   // with Ctrl: a field moves and erases by word
  function altGraph(e) { return !!(e.getModifierState && e.getModifierState('AltGraph')); }
  // the character each key makes alone, in the keyboard layout of the system (where the browser says it)
  let layoutMap = null;
  if (navigator.keyboard && navigator.keyboard.getLayoutMap) {
    const loadLayout = () => navigator.keyboard.getLayoutMap().then((m) => { layoutMap = m; }).catch(() => { layoutMap = null; });
    loadLayout();
    if (navigator.keyboard.addEventListener) navigator.keyboard.addEventListener('layoutchange', loadLayout);
  }
  // AltGr making a character (Ctrl+Alt on Windows): text, not a shortcut. Ctrl+Alt with a key AltGr makes nothing with
  // (Ctrl+Alt+K on ABNT2) comes with the key's own character: a shortcut, and no text
  function altGrCharacter(e) {
    if (!(altGraph(e) || (e.ctrlKey && e.altKey)) || e.key.length !== 1) return false;
    const own = (layoutMap && layoutMap.get(e.code)) || (/^Key[A-Z]$/.test(e.code) ? e.code.charAt(3) : /^Digit[0-9]$/.test(e.code) ? e.code.charAt(5) : null);
    return !own || e.key.toLowerCase() !== own.toLowerCase();
  }

  // the keys the designer keeps; none of them may reach VS Code's own commands
  function designerKey(e) {
    if (altGrCharacter(e)) return false;
    const ctrl = e.ctrlKey || e.metaKey, alt = e.altKey, shift = e.shiftKey, k = e.key;
    if (ctrl && alt) return false;
    if (ctrl && shift) return k.toLowerCase() === 'z' || !!byWord[k];   // with Ctrl+Shift, only Z (and selecting by word)
    if (ctrl) return (k.length === 1 && 'szycxvdfa'.indexOf(k.toLowerCase()) >= 0) || !!byWord[k];
    if (alt) return !shift && !!arrows[k];
    return !!plain[k];   // with Shift too (Shift+Tab, Shift+F5, selecting)
  }

  function key(kind, e) {
    return Object.assign({ type: 'key', kind, key: e.key }, modifiers(e), { ctrl: (e.ctrlKey || e.metaKey) && !altGraph(e), alt: e.altKey && !altGraph(e) });
  }

  let composed = null;   // the text a composition just gave: the input event that may follow it is not sent again
  input.addEventListener('keydown', (e) => {
    composed = null;
    if (e.isComposing || e.keyCode === 229) return;   // a composition: its text comes at its end
    if (altGrCharacter(e)) {
      // its text sent here, the text box kept from typing it too: it is never sent twice
      e.preventDefault();
      e.stopPropagation();
      vscode.postMessage({ type: 'text', text: e.key });
      return;
    }
    if (designerKey(e)) {
      e.preventDefault();
      e.stopPropagation();   // not to VS Code
      // Alt held with it (Alt+Up): VS Code, which sees the Alt, is shown that a key went with it (one with no
      // shortcut), or it would take the Alt let go as pressed alone and focus its menu bar
      if (e.altKey) window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Unidentified', code: '', altKey: true, bubbles: true }));
      vscode.postMessage(key('down', e));
      return;
    }
    const ctrl = (e.ctrlKey || e.metaKey) && !altGraph(e), alt = e.altKey && !altGraph(e);
    if (e.key === 'Shift' || e.key === 'Control' || e.key === 'Alt' || e.key === 'Meta' || e.key === 'AltGraph') {
      vscode.postMessage(key('down', e));   // held keys: the designer knows them; VS Code sees them too
      return;
    }
    if (!ctrl && !alt && e.key.length === 1) {
      e.stopPropagation();   // a character: the key to the designer, its text from the input event
      vscode.postMessage(key('down', e));
      return;
    }
    // anything else is VS Code's (Ctrl+Shift+P, F1, Ctrl+N, Ctrl+W, Ctrl+Tab, Ctrl+PageDown...)
  });
  input.addEventListener('keyup', (e) => {
    if (e.isComposing || e.keyCode === 229) return;
    const ctrl = (e.ctrlKey || e.metaKey) && !altGraph(e), alt = e.altKey && !altGraph(e);
    if (designerKey(e) || e.key === 'Shift' || e.key === 'Control' || e.key === 'Alt' || e.key === 'Meta' || (!ctrl && !alt && e.key.length === 1)) {
      if (designerKey(e)) e.stopPropagation();
      vscode.postMessage(key('up', e));
    }
  });
  input.addEventListener('compositionend', (e) => {
    if (e.data) { vscode.postMessage({ type: 'text', text: e.data }); composed = e.data; }
    input.value = '';
  });
  input.addEventListener('input', (e) => {
    if (e.isComposing) return;
    const text = e.data;
    if (text && (e.inputType === 'insertText' || e.inputType === 'insertReplacementText') && text !== composed) vscode.postMessage({ type: 'text', text });
    composed = null;
    input.value = '';
  });
  // a paste or a cut of the browser is not wanted: the designer does them with the clipboard of Windows
  input.addEventListener('paste', (e) => e.preventDefault());
  input.addEventListener('cut', (e) => e.preventDefault());
  input.addEventListener('copy', (e) => e.preventDefault());

  window.addEventListener('error', (e) => vscode.postMessage({ type: 'log', text: 'error: ' + e.message }));
  vscode.postMessage({ type: 'log', text: 'the view started, ' + document.documentElement.clientWidth + ' x ' + document.documentElement.clientHeight + ' at ' + (window.devicePixelRatio || 1) });
  sendSize();
  vscode.postMessage({ type: 'ready' });
  input.focus();
})();
