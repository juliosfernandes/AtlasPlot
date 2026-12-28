'use strict';
// The tab's page (lib/html.js and media/designer.js) in a Chromium, with acquireVsCodeApi played by the test and the
// keyboard and the mouse of the browser (CDP): what goes to the designer, what reaches VS Code (a listener on window, as
// VS Code's webview host has: a key stopped on the way does not reach it), the text typed, the frames drawn.
//   node test/webview.js            (CHROME_PATH: the Chrome to use)
const fs = require('fs');
const http = require('http');
const path = require('path');
const zlib = require('zlib');
const puppeteer = require('puppeteer-core');
const { html } = require('../lib/html');

const lines = [];
let failed = 0;
function check(ok, what) { const line = (ok ? 'ok    ' : 'FAIL  ') + what; lines.push(line); console.log(line); if (!ok) failed++; }

function chrome() {
  const known = [process.env.CHROME_PATH, 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', 'C:\\Program Files (x86)\\Google\\Chrome\\Application\\chrome.exe',
    '/usr/bin/google-chrome', '/usr/bin/chromium', '/usr/bin/chromium-browser'];
  return known.find((p) => p && fs.existsSync(p));
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function main() {
  const script = fs.readFileSync(path.join(__dirname, '..', 'media', 'designer.js'));
  const nonce = 'dGVzdC1ub25jZQ==';
  const server = http.createServer((req, res) => {
    if (req.url === '/designer.js') { res.writeHead(200, { 'Content-Type': 'text/javascript' }); res.end(script); return; }
    res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' });
    res.end(html({ scriptUri: '/designer.js', nonce }));
  });
  await new Promise((r) => server.listen(0, '127.0.0.1', r));
  const url = 'http://127.0.0.1:' + server.address().port + '/';
  const browser = await puppeteer.launch({ executablePath: chrome(), headless: true, args: ['--no-sandbox'] });
  try {
    for (const scale of [1, 1.5]) await run(browser, url, scale);
  } finally {
    await browser.close();
    server.close();
  }
  console.log('webview: ' + (failed === 0 ? 'all passed' : failed + ' failed'));
  process.exit(failed === 0 ? 0 : 1);
}

async function run(browser, url, scale) {
  const page = await browser.newPage();
  await page.setViewport({ width: 800, height: 500, deviceScaleFactor: scale });
  // VS Code's side: acquireVsCodeApi, and the listener of its webview host on the window
  await page.evaluateOnNewDocument(() => {
    window.__sent = [];
    window.__vscode = [];
    window.acquireVsCodeApi = () => ({ postMessage: (m) => window.__sent.push(m.data ? Object.assign({}, m, { data: '[bytes]' }) : m) });
    window.addEventListener('keydown', (e) => window.__vscode.push({ key: e.key, ctrl: e.ctrlKey, shift: e.shiftKey, alt: e.altKey }));
    window.addEventListener('keyup', (e) => window.__vscode.push({ up: true, key: e.key, ctrl: e.ctrlKey, shift: e.shiftKey, alt: e.altKey }));
  });
  await page.goto(url);
  const client = await page.target().createCDPSession();
  const sent = () => page.evaluate(() => window.__sent);
  const clear = () => page.evaluate(() => { window.__sent = []; window.__vscode = []; });
  const tag = ' (scale ' + scale + ')';

  await sleep(300);
  const first = await sent();
  const size = first.find((m) => m.type === 'size');
  check(size && size.width === 800 && size.height === 500 && size.scale === scale, 'the tab sends its size in CSS pixels and its scale' + tag + ': ' + JSON.stringify(size));
  check(await page.evaluate(() => !document.getElementById('message').hidden && document.getElementById('text').textContent.indexOf('Starting') === 0), 'the first opening says Starting AtlasPlot Designer…' + tag);

  // a frame: a canvas of the size of half the view, pixels known, inflated and drawn, then acknowledged
  const fw = Math.ceil(400 * scale), fh = Math.ceil(300 * scale);
  const pixels = Buffer.alloc(fw * fh * 4);
  for (let y = 0; y < fh; y++) for (let x = 0; x < fw; x++) {
    const i = (y * fw + x) * 4;
    pixels[i] = x % 256; pixels[i + 1] = y % 256; pixels[i + 2] = (x * 7 + y * 3) % 256; pixels[i + 3] = 255;
  }
  await clear();
  await page.evaluate((f) => window.postMessage(Object.assign(f, { data: new Uint8Array(f.data) }), '*'),
    { type: 'frame', frame: 1, x: 0, y: 0, width: fw, height: fh, figureWidth: fw, figureHeight: fh, data: [...zlib.deflateRawSync(pixels)] });
  await page.waitForFunction(() => window.__sent.some((m) => m.type === 'ack' && m.frame === 1), { timeout: 5000 }).catch(() => null);
  const drawn = await page.evaluate((w, h) => {
    const c = document.getElementById('view');
    return { width: c.width, height: c.height, css: c.getBoundingClientRect().width, data: [...c.getContext('2d').getImageData(0, 0, w, h).data] };
  }, fw, fh);
  let differ = 0;
  for (let i = 0; i < pixels.length; i++) if (drawn.data[i] !== pixels[i]) differ++;
  check((await sent()).some((m) => m.type === 'ack' && m.frame === 1) && drawn.width === fw && drawn.height === fh && Math.abs(drawn.css - 400) < 1 && differ === 0,
    'a frame drawn with its pixels, ' + fw + ' x ' + fh + ' device pixels on 400 CSS pixels, then acked' + tag + (differ ? ': ' + differ + ' bytes differ' : ''));
  // a rectangle of the next frame, at its place
  const part = Buffer.alloc(10 * 5 * 4, 200);
  await page.evaluate((f) => window.postMessage(Object.assign(f, { data: new Uint8Array(f.data) }), '*'),
    { type: 'frame', frame: 2, x: 20, y: 30, width: 10, height: 5, figureWidth: fw, figureHeight: fh, data: [...zlib.deflateRawSync(part)] });
  await page.waitForFunction(() => window.__sent.some((m) => m.type === 'ack' && m.frame === 2), { timeout: 5000 }).catch(() => null);
  const at = await page.evaluate(() => [...document.getElementById('view').getContext('2d').getImageData(20, 30, 1, 1).data, ...document.getElementById('view').getContext('2d').getImageData(19, 30, 1, 1).data]);
  check(at[0] === 200 && at[1] === 200 && at[4] === 19, 'the rectangle of the next frame drawn at its place' + tag);

  // the view open: the message over the canvas goes away (the extension says so once the designer opened the view)
  await page.evaluate(() => window.postMessage({ type: 'opened' }, '*'));
  await sleep(50);
  check(await page.evaluate(() => document.getElementById('message').hidden), 'opened: the message goes away' + tag);

  // the keys: kept by the designer (sent, not reaching VS Code) or left to VS Code (not sent)
  await page.mouse.click(50, 50);   // the canvas: the hidden text box takes the keyboard
  await clear();
  const designer = ['Control+KeyS', 'Control+KeyZ', 'Control+KeyY', 'Control+KeyC', 'Control+KeyX', 'Control+KeyV', 'Control+KeyD', 'Control+KeyF', 'Control+KeyA',
    'Control+Shift+KeyZ', 'Delete', 'Backspace', 'F2', 'F5', 'Shift+F5', 'Escape', 'Enter', 'Tab', 'Shift+Tab', 'ArrowLeft', 'Shift+ArrowRight', 'ArrowUp', 'ArrowDown',
    'Home', 'Shift+End', 'Alt+ArrowUp', 'Alt+ArrowDown', 'Control+ArrowLeft', 'Control+ArrowRight', 'Control+Shift+ArrowLeft', 'Control+Shift+ArrowRight',
    'Control+Home', 'Control+End', 'Control+Shift+Home', 'Control+Shift+End', 'Control+Backspace', 'Control+Delete', 'Control+Shift+Backspace', 'Control+Shift+Delete',
    'PageUp', 'PageDown'];
  const vscodeKeys = ['Control+Shift+KeyP', 'F1', 'Control+KeyN', 'Control+KeyO', 'Control+KeyW', 'Control+Tab', 'Control+F4', 'Control+PageUp', 'Control+PageDown',
    'Control+Shift+KeyF', 'Control+Shift+KeyX', 'Control+Shift+KeyD', 'Control+Shift+KeyS', 'Control+Shift+KeyC', 'Control+Shift+KeyY', 'Control+KeyK', 'Control+ArrowUp', 'Control+ArrowDown'];
  const press = async (combo) => {
    const keys = combo.split('+');
    for (const k of keys.slice(0, -1)) await page.keyboard.down(k);
    await page.keyboard.press(keys[keys.length - 1]);
    for (const k of keys.slice(0, -1).reverse()) await page.keyboard.up(k);
  };
  const wrongDesigner = [], wrongVscode = [];
  for (const combo of designer.concat(vscodeKeys)) {
    await clear();
    await press(combo);
    await sleep(20);
    const s = await sent(), v = await page.evaluate(() => window.__vscode);
    const main = combo.split('+').pop();
    const toDesigner = s.some((m) => m.type === 'key' && m.kind === 'down' && !['Shift', 'Control', 'Alt'].includes(m.key));
    const toVscode = v.some((e) => !e.up && !['Shift', 'Control', 'Alt', 'Unidentified'].includes(e.key));   // Unidentified: the key with no shortcut shown to VS Code with an Alt
    if (designer.includes(combo) && (!toDesigner || toVscode)) wrongDesigner.push(combo + (toDesigner ? '' : ' not sent') + (toVscode ? ' reached VS Code' : ''));
    if (vscodeKeys.includes(combo) && (toDesigner || !toVscode)) wrongVscode.push(combo + (toDesigner ? ' sent to the designer' : '') + (toVscode ? '' : ' did not reach VS Code'));
    void main;
  }
  check(wrongDesigner.length === 0, 'the keys of the designer go to it and not to VS Code' + tag + (wrongDesigner.length ? ': ' + wrongDesigner.join(', ') : ''));
  check(wrongVscode.length === 0, 'every other combination goes on to VS Code' + tag + (wrongVscode.length ? ': ' + wrongVscode.join(', ') : ''));

  // text typed: each character once, accents too
  const texts = async () => (await sent()).filter((m) => m.type === 'text').map((m) => m.text).join('');
  await clear();
  await page.keyboard.type('Ação 1');
  await sleep(50);
  check(await texts() === 'Ação 1', 'text typed, once each, accents too' + tag + ': "' + await texts() + '"');
  // a composition (an input method): its text once, at its end
  await clear();
  await client.send('Input.imeSetComposition', { text: '´', selectionStart: 1, selectionEnd: 1 });
  await client.send('Input.imeSetComposition', { text: 'é', selectionStart: 1, selectionEnd: 1 });
  await client.send('Input.insertText', { text: 'é' });
  await sleep(50);
  check(await texts() === 'é', 'a composition: its text once' + tag + ': "' + await texts() + '"');
  // a dead key, then the letter: é once, nothing to VS Code
  await clear();
  await client.send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Dead', code: 'Quote', windowsVirtualKeyCode: 222 });
  await client.send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Dead', code: 'Quote', windowsVirtualKeyCode: 222 });
  await client.send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'é', code: 'KeyE', text: 'é', unmodifiedText: 'é', windowsVirtualKeyCode: 69 });
  await client.send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'é', code: 'KeyE', windowsVirtualKeyCode: 69 });
  await sleep(50);
  const deadToVscode = (await page.evaluate(() => window.__vscode)).filter((e) => !e.up && e.key === 'é');
  check(await texts() === 'é' && deadToVscode.length === 0, 'a dead key then a letter: é once, not to VS Code' + tag + ': "' + await texts() + '"');
  // AltGr (Ctrl+Alt on Windows) making a character: the character, no shortcut, not to VS Code
  await clear();
  // as Windows sends it: the key down, then the character it makes
  await client.send('Input.dispatchKeyEvent', { type: 'rawKeyDown', modifiers: 3, key: '@', code: 'Digit2', windowsVirtualKeyCode: 50 });
  await client.send('Input.dispatchKeyEvent', { type: 'char', modifiers: 3, key: '@', code: 'Digit2', text: '@', unmodifiedText: '@', windowsVirtualKeyCode: 50 });
  await client.send('Input.dispatchKeyEvent', { type: 'keyUp', modifiers: 3, key: '@', code: 'Digit2', windowsVirtualKeyCode: 50 });
  await sleep(50);
  const altGrKeys = (await sent()).filter((m) => m.type === 'key' && m.kind === 'down' && (m.ctrl || m.alt));
  const altGrVscode = (await page.evaluate(() => window.__vscode)).filter((e) => !e.up && e.key === '@');
  check(await texts() === '@' && altGrKeys.length === 0 && altGrVscode.length === 0, 'AltGr+2: @ typed once, no shortcut, not to VS Code' + tag + ': "' + await texts() + '"');

  // the keyboard given back (after a dialog or a window of F5): the hidden text box takes it
  await page.evaluate(() => document.activeElement.blur());
  await page.evaluate(() => window.postMessage({ type: 'focus' }, '*'));
  await sleep(50);
  check(await page.evaluate(() => !!document.activeElement && document.activeElement.id === 'input'), 'focus: the hidden text box takes the keyboard' + tag);

  // left Ctrl+Alt+K on ABNT2 (AltGr makes nothing with K): no text, the key goes on to VS Code
  await clear();
  await client.send('Input.dispatchKeyEvent', { type: 'rawKeyDown', modifiers: 3, key: 'k', code: 'KeyK', windowsVirtualKeyCode: 75 });
  await client.send('Input.dispatchKeyEvent', { type: 'keyUp', modifiers: 3, key: 'k', code: 'KeyK', windowsVirtualKeyCode: 75 });
  await sleep(50);
  const ctrlAltK = (await page.evaluate(() => window.__vscode)).filter((e) => !e.up && e.key === 'k');
  check(await texts() === '' && ctrlAltK.length === 1, 'Ctrl+Alt+K: no text, on to VS Code' + tag + ': "' + await texts() + '", ' + ctrlAltK.length + ' to VS Code');

  // Alt+Up taken by the designer: VS Code must not take the Alt let go as pressed alone (it would focus its menu bar)
  await clear();
  await page.keyboard.down('Alt');
  await page.keyboard.press('ArrowUp');
  await page.keyboard.up('Alt');
  await sleep(20);
  const altUp = await page.evaluate(() => window.__vscode);
  const altSent = (await sent()).filter((m) => m.type === 'key' && m.key === 'Alt').map((m) => m.kind).join(' ');
  await clear();
  await page.keyboard.press('Alt');
  await sleep(20);
  const alone = await page.evaluate(() => window.__vscode);
  const between = altUp.slice(altUp.findIndex((e) => !e.up && e.key === 'Alt') + 1, altUp.findIndex((e) => e.up && e.key === 'Alt'));
  check(between.some((e) => !e.up && e.key === 'Unidentified' && e.alt) && !altUp.some((e) => e.key === 'ArrowUp') && altSent === 'down up'
    && !alone.some((e) => e.key !== 'Alt'),
    'Alt+Up: VS Code sees a key with no shortcut between the Alt pressed and let go (no menu bar), not the arrow; the designer gets the Alt; Alt alone stays alone' + tag + ': ' + JSON.stringify(altUp.map((e) => (e.up ? '^' : '') + e.key)) + ' / ' + altSent);

  // a drag that leaves the canvas: the moves go on (captured), no leave before the release
  await clear();
  await page.mouse.move(100, 100);
  await page.mouse.down();
  for (let i = 1; i <= 10; i++) { await page.mouse.move(100 + i * 60, 100 + i * 30); await sleep(20); }
  await page.mouse.up();
  await sleep(100);
  const drag = (await sent()).filter((m) => m.type === 'mouse');
  const outside = drag.filter((m) => m.kind === 'move' && m.x > 400);
  const upAt = drag.findIndex((m) => m.kind === 'up'), leaveAt = drag.findIndex((m) => m.kind === 'leave');
  check(outside.length > 0 && upAt > 0 && (leaveAt < 0 || leaveAt > upAt) && drag[upAt].x > 400,
    'a drag out of the canvas: moves outside it (' + outside.length + '), the release there, no leave before it' + tag);
  // the moves: at most one a frame, never after a release that came later
  const order = drag.map((m) => m.kind).join(' ');
  check(/^(move )*down (move )*up/.test(order), 'the mouse in order: ' + order.slice(0, 80) + tag);

  // the wheel: small steps add up to one step of 100 pixels
  await page.mouse.move(100, 100);
  await clear();
  // the browser gives the wheel in CSS pixels: 30 device pixels are 30 / scale of them; steps short of 100 send nothing
  const steps = Math.ceil(100 / (30 / scale));
  for (let i = 0; i < steps - 1; i++) { await page.mouse.wheel({ deltaY: 30 }); await sleep(20); }
  const before = (await sent()).filter((m) => m.type === 'wheel').length;
  await page.mouse.wheel({ deltaY: 30 });
  await sleep(50);
  const after = (await sent()).filter((m) => m.type === 'wheel');
  check(before === 0 && after.length === 1 && after[0].delta === 1, 'the wheel: ' + (steps - 1) + ' small steps send nothing, the next one step down' + tag + ' (' + before + ' then ' + JSON.stringify(after) + ')');
  await page.close();
}

main().catch((e) => { console.error(e); process.exit(1); });
