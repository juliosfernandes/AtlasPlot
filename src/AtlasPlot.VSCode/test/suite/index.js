'use strict';
// The tests of the extension, run inside VS Code (test/runTest.js). The webview is VS Code's own: it draws the frames
// and acknowledges them. The mouse and the keys are sent to the designer as the webview sends them.
const assert = require('assert');
const cp = require('child_process');
const fs = require('fs');
const os = require('os');
const path = require('path');
const vscode = require('vscode');

const VIEW = 'atlasplot.designer';
const lines = [];
let failed = 0;

function log(line) { lines.push(line); console.log(line); }

async function test(name, body) {
  const start = Date.now();
  try { await body(); log('ok    ' + name + ' (' + ((Date.now() - start) / 1000).toFixed(1) + ' s)'); }
  catch (e) { failed++; log('FAIL  ' + name + ': ' + (e && e.stack ? e.stack : e)); }
}

function sleep(ms) { return new Promise((r) => setTimeout(r, ms)); }

let describe = () => '';

async function waitFor(condition, ms, what) {
  const end = Date.now() + ms;
  while (Date.now() < end) {
    if (await condition()) return;
    await sleep(100);
  }
  throw new Error('waited ' + ms / 1000 + ' s for ' + (typeof what === 'function' ? what() : what) + '; ' + describe());
}

function readText(file) { return fs.readFileSync(file, 'utf8').replace(/^\ufeff/, '').replace(/\r\n/g, '\n'); }

function tabOf(file) {
  for (const group of vscode.window.tabGroups.all)
    for (const tab of group.tabs)
      if (tab.input && tab.input.uri && tab.input.uri.fsPath.toLowerCase() === file.toLowerCase()) return tab;
  return null;
}

async function run() {
  const workspace = process.env.ATLASPLOT_TEST_WORKSPACE;
  const file = path.join(workspace, 'Views', 'SettingsView.Designer.cs');
  const behind = path.join(workspace, 'Views', 'SettingsView.cs');
  const uri = vscode.Uri.file(file);
  const api = await vscode.extensions.getExtension('JulioCesarSantanaFernandes.atlasplot-designer').activate();
  const provider = api.provider;
  // every line of the output (api.recent keeps the last ones): the files the designer had to try again, and its errors
  const output = [];
  const push = api.recent.push;
  api.recent.push = function () { output.push(...arguments); return push.apply(this, arguments); };
  const documentOf = () => [...provider.documents].find((d) => d.uri.fsPath.toLowerCase() === file.toLowerCase());
  let d = null;
  describe = () => {
    const x = d || documentOf();
    return (x ? JSON.stringify({ size: x.size, opened: x.opened, frames: x.frames, acks: x.acks, error: x.error, hello: x.session && x.session.hello, running: x.session && x.session.running, state: x.state }) : 'no designer document')
      + '\n  output:\n    ' + api.recent.slice(-25).join('\n    ');
  };

  const send = (m) => d.session.send(m);
  const text = async () => (await d.session.request('getText')).text;
  const move = (x, y) => send({ type: 'mouse', kind: 'move', button: 0, x, y });
  const click = async (p) => {
    await sleep(700);   // never a double click with the click before
    move(p.x, p.y);
    send({ type: 'mouse', kind: 'down', button: 0, x: p.x, y: p.y });
    send({ type: 'mouse', kind: 'up', button: 0, x: p.x, y: p.y });
    await text();
  };
  const doubleClick = async (p) => {
    await sleep(700);
    move(p.x, p.y);
    for (const kind of ['down', 'up', 'down', 'up']) send({ type: 'mouse', kind, button: 0, x: p.x, y: p.y });
  };
  const key = (k, mods = {}) => { for (const kind of ['down', 'up']) send(Object.assign({ type: 'key', kind, key: k, shift: false, ctrl: false, alt: false }, mods)); };
  const typeText = async (control, value) => {
    await click(control);
    key('F2');
    await waitFor(() => d.state.typing, 5000, 'a field with the keyboard');
    send({ type: 'text', text: value });
    key('Enter');
    await waitFor(async () => (await text()).includes('"' + value + '"'), 5000, value + ' in the view');
  };

  // the controls of the page, found by the status bar under the mouse
  let found = {};
  const scan = async () => {
    found = {};
    const under = /(\S+) \(([^)]+)\) {3}-?\d+ × -?\d+ {3}at -?\d+, -?\d+/;
    const w = d.size.width, h = d.size.height;
    const probe = async (x, y) => {
      move(x, y);
      await text();
      const m = under.exec(d.state.status || '');
      if (m) (found[m[1]] = found[m[1]] || []).push({ x, y });
    };
    for (let y = 20; y < h; y += 30) for (let x = 20; x < w; x += 30) await probe(x, y);
    // finer where the page is (the controls of the view, not the view itself)
    const hits = Object.keys(found).filter((k) => k !== 'view').reduce((a, k) => a.concat(found[k]), []);
    if (!hits.length) return;
    const left = Math.max(2, Math.min(...hits.map((p) => p.x)) - 30), right = Math.min(w - 2, Math.max(...hits.map((p) => p.x)) + 30);
    const top = Math.max(2, Math.min(...hits.map((p) => p.y)) - 30), bottom = Math.min(h - 2, Math.max(...hits.map((p) => p.y)) + 60);
    found = {};
    for (let y = top; y <= bottom; y += 10) for (let x = left; x <= right; x += 10) await probe(x, y);
  };
  const at = (name) => {
    const hits = found[name];
    if (!hits) throw new Error(name + ' not found under the mouse (found: ' + Object.keys(found).join(', ') + '); the tab ' + JSON.stringify(d.size) + ', the status: ' + d.state.status);
    return { x: hits.reduce((s, p) => s + p.x, 0) / hits.length, y: hits.reduce((s, p) => s + p.y, 0) / hits.length };
  };
  // the designer alone in the window: the code beside, the other tabs closed (all saved)
  const alone = async () => {
    await vscode.commands.executeCommand('workbench.action.files.saveAll');
    await activate();
    await vscode.commands.executeCommand('workbench.action.closeEditorsInOtherGroups');
    await vscode.commands.executeCommand('workbench.action.closeOtherEditors');
    await activate();
    await sleep(1000);
    await scan();
  };
  const activate = async () => { await vscode.commands.executeCommand('vscode.openWith', uri, VIEW); await waitFor(() => tabOf(file) && tabOf(file).isActive, 5000, 'the designer tab active'); };

  for (const command of ['workbench.action.closeSidebar', 'workbench.action.closeAuxiliaryBar', 'workbench.action.closePanel'])
    try { await vscode.commands.executeCommand(command); } catch (e) { /* not in this version */ }

  await test('open a view and receive a frame, drawn by the tab', async () => {
    await vscode.commands.executeCommand('vscode.openWith', uri, VIEW);
    await waitFor(() => (d = documentOf()) && d.frames > 0 && d.acks > 0, 90000, 'a frame drawn and acknowledged');
    assert.ok(d.session.hello && d.session.hello.protocol === 1, 'hello, protocol 1');
    log('note  the tab is ' + d.size.width + ' x ' + d.size.height + ' at ' + d.size.scale);
    move(d.size.width / 2, d.size.height / 2);
    await text();
    log('note  the status in the middle: ' + d.state.status);
    await scan();
    log('note  found under the mouse: ' + Object.keys(found).map((k) => k + ' x' + found[k].length).join(', '));
  });

  // only the test of beforeWrite, many times (ATLASPLOT_BEFOREWRITE_TIMES): to see whether a failure comes back
  const times = Number(process.env.ATLASPLOT_BEFOREWRITE_TIMES || 0);
  if (times > 0) {
    // the designer alone, the code-behind open in VS Code (not shown): changed, not saved, before each double click
    await alone();
    const code = await vscode.workspace.openTextDocument(behind);
    const target = ['methodBox', 'nameBox', 'stepsBox'].find((n) => found[n]);
    log('note  the target: ' + target + ' at ' + JSON.stringify(at(target)) + ', the tab ' + JSON.stringify(d.size));
    for (let i = 1; i <= times; i++) {
      await test('beforeWrite ' + i + ' of ' + times, async () => {
        const note = '// a note not saved, ' + i;
        const change = new vscode.WorkspaceEdit();
        change.insert(code.uri, new vscode.Position(0, 0), note + '\r\n');
        assert.ok(await vscode.workspace.applyEdit(change) && code.isDirty, 'the code-behind has changes');
        await activate();
        await waitFor(() => d.size.width > 900, 10000, 'the designer alone, as wide as when it was scanned');
        await doubleClick(at(target));
        await waitFor(() => !code.isDirty && readText(behind).includes(note) && readText(behind).includes(target + '_'), 15000,
          () => 'the code-behind saved, then its handler (dirty ' + code.isDirty + ', note in the document ' + code.getText().includes(note) + ', note on disk ' + readText(behind).includes(note)
            + ', handler on disk ' + readText(behind).includes(target + '_') + ', version ' + code.version + ')');
        // the code openCode shows beside (it may come a little after the handler): shown, then closed
        await waitFor(() => vscode.window.visibleTextEditors.some((e) => e.document.uri.fsPath.toLowerCase() === behind.toLowerCase()), 10000, 'the code shown beside');
        await activate();
        await vscode.commands.executeCommand('workbench.action.closeEditorsInOtherGroups');
        await activate();
        await sleep(1000);
        await vscode.commands.executeCommand('undo');   // the event taken away again (its method stays in the code)
        await sleep(1000);
      });
    }
    log('beforeWrite: ' + (times - failed) + ' of ' + times + ' passed');
    if (failed) throw new Error(failed + ' of ' + times + ' failed');
    return;
  }

  await test('edit a control: the tab is dirty, the view has the text', async () => {
    await typeText(at('saveButton'), 'Gravar');
    await waitFor(() => tabOf(file).isDirty, 5000, 'the tab dirty');
  });

  await test('undo until the view is as saved, then save', async () => {
    await activate();
    await vscode.commands.executeCommand('workbench.action.files.save');
    await waitFor(() => !tabOf(file).isDirty, 10000, 'the tab saved');
    assert.ok(readText(file).includes('"Gravar"'), 'the file has the text saved');
    await typeText(at('saveButton'), 'Outro');
    await waitFor(() => tabOf(file).isDirty, 5000, 'the tab dirty again');
    await vscode.commands.executeCommand('undo');
    await waitFor(() => !tabOf(file).isDirty, 10000, 'undo: the tab as saved');
    const now = await text();
    assert.ok(now.includes('"Gravar"') && !now.includes('"Outro"'), 'the view as saved after undo');
    await vscode.commands.executeCommand('workbench.action.files.save');
    assert.strictEqual(readText(file), (await text()).replace(/\r\n/g, '\n'), 'saved: the file is the view');
  });

  await test('Ctrl+Z on the page: the designer asks VS Code to undo', async () => {
    await typeText(at('saveButton'), 'Desfeito');
    key('Escape');
    await waitFor(() => tabOf(file).isDirty, 5000, 'dirty');
    key('z', { ctrl: true });
    await waitFor(async () => !(await text()).includes('"Desfeito"'), 10000, 'the edit undone through VS Code');
    await waitFor(() => !tabOf(file).isDirty, 5000, 'the tab as saved');
  });

  await test('the theme of the designer from VS Code: the setting changes its colors, not the view', async () => {
    await activate();
    const config = vscode.workspace.getConfiguration('atlasplot');
    const before = await text();
    const light = [vscode.ColorThemeKind.Light, vscode.ColorThemeKind.HighContrastLight].includes(vscode.window.activeColorTheme.kind);
    for (const theme of light ? ['dark', 'auto'] : ['light', 'auto']) {   // each one a change of colors
      const frames = documentOf().frames;
      await config.update('designerTheme', theme, vscode.ConfigurationTarget.Global);
      await waitFor(() => documentOf().frames > frames, 10000, 'the designer drawn again in ' + theme);
    }
    await sleep(500);
    assert.ok(!tabOf(file).isDirty, 'the tab not dirty');
    assert.strictEqual(await text(), before, 'the view as it was');
  });

  await test('the file changed on disk with no edits: read again; an older undo of VS Code leaves the view alone', async () => {
    await activate();
    await typeText(at('saveButton'), 'Antes');
    await vscode.commands.executeCommand('workbench.action.files.save');
    await waitFor(() => !tabOf(file).isDirty, 10000, 'saved');
    fs.writeFileSync(file, '\ufeff' + fs.readFileSync(file, 'utf8').replace(/^\ufeff/, '').replace('"Antes"', '"Fora"'));
    await waitFor(async () => (await text()).includes('"Fora"'), 10000, 'the change on disk read');
    await vscode.commands.executeCommand('undo');   // the edit "Antes", made before the file was read again
    await sleep(1500);
    const after = await text();
    log('note  after the reload, VS Code\'s undo of an older edit: the tab is ' + (tabOf(file).isDirty ? 'dirty' : 'not dirty') + ', the view ' + (after.includes('"Fora"') ? 'unchanged' : 'CHANGED'));
    assert.ok(after.includes('"Fora"'), 'the view unchanged by the older undo');
    await vscode.commands.executeCommand('redo');
    await sleep(500);
    if (tabOf(file).isDirty) { await activate(); await vscode.commands.executeCommand('workbench.action.files.save'); }
  });

  await test('backup, then the tab opened again from it', async () => {
    await activate();
    await typeText(at('saveButton'), 'Backup');
    const backup = vscode.Uri.file(path.join(os.tmpdir(), 'atlasplot-vscode-test', 'backup.txt'));
    const result = await provider.backupCustomDocument(d, { destination: backup });
    assert.ok(readText(backup.fsPath).includes('"Backup"') && !readText(file).includes('"Backup"'), 'the backup has the edit, the file not');
    const pid = d.session.process.pid;
    await vscode.commands.executeCommand('workbench.action.revertAndCloseActiveEditor');
    await waitFor(() => !documentOf(), 10000, 'the tab closed');
    provider.forcedBackups.set(uri.toString(), result.id);
    await vscode.commands.executeCommand('vscode.openWith', uri, VIEW);
    await waitFor(() => (d = documentOf()) && d.frames > 0 && d.opened, 90000, 'the tab open again');
    assert.notStrictEqual(d.session.process.pid, pid, 'a new process');
    assert.ok((await text()).includes('"Backup"'), 'the view from the backup');
    await provider.revertCustomDocument(d);   // VS Code reverts only what it holds dirty: this tab came from a backup of the test
    await waitFor(async () => !(await text()).includes('"Backup"'), 10000, 'reverted');
  });

  // a backup while a text is typed (VS Code makes them by itself): the typing goes on
  const backupNow = async () => provider.backupCustomDocument(d, { destination: vscode.Uri.file(path.join(os.tmpdir(), 'atlasplot-vscode-test', 'backup-' + Date.now() + '.txt')) });

  await test('a backup in the middle of a text typed on the page: the whole text kept', async () => {
    await activate();
    await click(at('saveButton'));
    key('F2');
    await waitFor(() => d.state.typing, 5000, 'a field with the keyboard');
    send({ type: 'text', text: 'Meia' });
    await sleep(2000);
    await backupNow();
    send({ type: 'text', text: 'Volta' });
    key('Enter');
    await waitFor(async () => (await text()).includes('"MeiaVolta"'), 5000, () => 'MeiaVolta in the view');
  });

  await test('a backup in the middle of a name typed in the inspector: the whole name kept', async () => {
    await click(at('saveButton'));
    key('F2', { shift: true });
    await waitFor(() => d.state.typing, 5000, 'the name with the keyboard');
    send({ type: 'text', text: 'gravar' });
    await sleep(2000);
    await backupNow();
    send({ type: 'text', text: 'Botao' });
    key('Enter');
    await waitFor(async () => (await text()).includes('private Button gravarBotao;'), 5000, 'the field renamed gravarBotao');
    await vscode.commands.executeCommand('undo');   // the name back, for the tests after
    await waitFor(async () => (await text()).includes('private Button saveButton;'), 5000, 'the name undone');
  });

  await test('a backup while the palette is open and typed in: it stays open with its text', async () => {
    key('Escape');
    key('P', { ctrl: true, shift: true });
    await waitFor(() => d.state.typing, 5000, 'the palette with the keyboard');
    send({ type: 'text', text: 'lay' });
    await sleep(2000);
    await backupNow();
    await text();
    const open = d.state.typing;
    send({ type: 'text', text: 'out' });
    await text();
    const after = d.state.typing;
    key('Escape');
    assert.ok(open && after, 'the palette kept the keyboard through the backup (' + open + ', ' + after + ')');
  });

  await test('Save As: a copy of the text, the text being typed included, the class not renamed', async () => {
    await activate();
    await click(at('saveButton'));
    key('F2');
    await waitFor(() => d.state.typing, 5000, 'a field with the keyboard');
    send({ type: 'text', text: 'Copia' });
    const copy = vscode.Uri.file(path.join(workspace, 'Views', 'CopyView.Designer.cs'));
    const before = readText(file);
    await provider.saveCustomDocumentAs(d, copy);
    const written = readText(copy.fsPath);
    assert.ok(written.includes('"Copia"') && written.includes('partial class SettingsView') && readText(file) === before, 'the copy has the text typed and the class; the file unchanged');
    fs.unlinkSync(copy.fsPath);
    await vscode.commands.executeCommand('undo');
    await waitFor(async () => !(await text()).includes('"Copia"'), 5000, 'undone');
  });

  await test('openView: the view opened in a tab of its own, then shown again', async () => {
    const main = path.join(workspace, 'Views', 'MainView.Designer.cs');
    provider.fromExe(d, d.session, { type: 'openView', path: path.join(workspace, 'Views', 'MainView.cs') });
    await waitFor(() => tabOf(main) && [...provider.documents].some((x) => x.uri.fsPath.toLowerCase() === main.toLowerCase() && x.frames > 0), 60000, 'MainView in the designer');
    const count = provider.documents.size;
    await activate();
    provider.fromExe(d, d.session, { type: 'openView', path: main });
    await waitFor(() => tabOf(main).isActive, 10000, 'MainView shown again');
    assert.strictEqual(provider.documents.size, count, 'no second tab');
    await vscode.commands.executeCommand('workbench.action.closeActiveEditor');
    await activate();
  });

  await test('the size changes: resize only, no refresh (a refresh is for a view that starts again)', async () => {
    await activate();
    await sleep(3000);   // a page that starts again after the tab came back sends its size and a refresh: before the spy
    const sentNow = [];
    const original = d.session.send.bind(d.session);
    d.session.send = (m) => { sentNow.push(m.type); return original(m); };
    try {
      await vscode.commands.executeCommand('workbench.action.toggleSidebarVisibility');
      await waitFor(() => sentNow.includes('resize'), 10000, 'a resize');
      await vscode.commands.executeCommand('workbench.action.toggleSidebarVisibility');
      await sleep(1000);
    } finally { d.session.send = original; }
    assert.ok(!sentNow.includes('refresh'), 'sent: ' + sentNow.join(' '));
  });

  await test('a conflict on disk, then undo back to the saved view: the file read again', async () => {
    await activate();
    await vscode.commands.executeCommand('workbench.action.files.save');
    await waitFor(() => !tabOf(file).isDirty, 10000, 'saved');
    await typeText(at('saveButton'), 'Conflito');
    await waitFor(() => tabOf(file).isDirty, 5000, 'dirty');
    fs.writeFileSync(file, '\ufeff' + fs.readFileSync(file, 'utf8').replace(/^\ufeff/, '').replace(/this\.(\w+)\.Content = "[^"]*";/, 'this.$1.Content = "DeFora";'));
    await waitFor(() => d.conflict, 10000, 'the conflict seen');
    assert.ok(!(await text()).includes('"DeFora"'), 'the view keeps its edit');
    await vscode.commands.executeCommand('undo');
    await waitFor(async () => (await text()).includes('"DeFora"'), 10000, 'the file read again once the view is as saved');
    assert.ok(!d.conflict && !tabOf(file).isDirty, 'no conflict left, not dirty');
  });

  await test('beforeWrite: the code-behind open with changes is saved before the handler goes in', async () => {
    const code = await vscode.workspace.openTextDocument(behind);
    const editor = await vscode.window.showTextDocument(code, { viewColumn: vscode.ViewColumn.Beside, preview: false });
    await editor.edit((e) => e.insert(new vscode.Position(0, 0), '// a note not saved\r\n'));
    assert.ok(code.isDirty, 'the code-behind has changes');
    await activate();
    await sleep(1000);
    await scan();   // the code beside: the page has moved
    const target = ['methodBox', 'nameBox', 'stepsBox'].find((n) => found[n]);
    await doubleClick(at(target));
    await waitFor(() => !code.isDirty && readText(behind).includes('// a note not saved') && readText(behind).includes(target + '_'), 15000,
      () => 'the code-behind saved, then its handler (dirty ' + code.isDirty + ', note in the document ' + code.getText().includes('// a note not saved') + ', note on disk ' + readText(behind).includes('// a note not saved')
        + ', handler on disk ' + readText(behind).includes(target + '_') + ', the document ' + code.uri.fsPath + ', version ' + code.version + ')');
    assert.ok((await text()).includes('+= this.' + target + '_'), 'the handler in the view');
    await activate();
    await vscode.commands.executeCommand('workbench.action.files.save');
    await waitFor(() => !tabOf(file).isDirty, 10000, 'saved');
  });

  await test('hide the tab and show it again: a complete frame', async () => {
    await activate();
    const column = tabOf(file).group.viewColumn;
    const frames = d.frames, acks = d.acks;
    await vscode.window.showTextDocument(vscode.Uri.file(path.join(workspace, 'Form1.Designer.cs')), { viewColumn: column, preview: false });
    await sleep(1000);
    await activate();
    await waitFor(() => d.frames > frames && d.acks > acks, 20000, 'a frame after the tab came back');
  });

  await test('the designer ends while its tab is hidden: back, the tab says so and Restart starts it again', async () => {
    await activate();
    const column = tabOf(file).group.viewColumn;
    await vscode.window.showTextDocument(vscode.Uri.file(path.join(workspace, 'Form1.Designer.cs')), { viewColumn: column, preview: false });
    await sleep(500);
    const pid = d.session.process.pid;
    process.kill(pid);
    await waitFor(() => !d.session.running, 10000, 'the designer gone');
    const shown = api.recent.length;
    await activate();
    await waitFor(() => api.recent.slice(shown).some((l) => /view: shows crashed/.test(l)), 10000, 'the tab showing the crash and Restart');
    const frames = d.frames;
    provider.fromView(d, { type: 'restart' });
    await waitFor(() => d.session.running && d.opened && d.session.process.pid !== pid && d.frames > frames, 60000, 'started again');
    await waitFor(() => api.recent.slice(shown).some((l) => /view: shows opened/.test(l)), 10000, 'the tab showing the view');
  });

  await test('the .cs not saved, a rename, undo: what the user wrote stays in the .cs', async () => {
    await alone();
    const code = await vscode.workspace.openTextDocument(behind);
    const editor = await vscode.window.showTextDocument(code, { viewColumn: vscode.ViewColumn.Beside, preview: false });
    await editor.edit((e) => e.insert(new vscode.Position(0, 0), '// written before the rename, not saved\r\n'));
    await activate();
    await sleep(1000);
    await scan();
    await click(at('cancelButton'));
    key('F2', { shift: true });
    await waitFor(() => d.state.typing, 5000, 'the name with the keyboard');
    send({ type: 'text', text: 'closeButton' });
    key('Enter');
    await waitFor(async () => (await text()).includes('private Button closeButton;') && readText(behind).includes('// written before the rename, not saved'), 10000, 'renamed, the .cs saved first');
    await activate();
    await vscode.commands.executeCommand('undo');
    await waitFor(async () => (await text()).includes('private Button cancelButton;'), 10000, 'the rename undone');
    await sleep(1000);
    assert.ok(readText(behind).includes('// written before the rename, not saved'), 'the text of the user on disk after undo');
    assert.ok(code.getText().includes('// written before the rename, not saved'), 'and in the editor');
    await vscode.commands.executeCommand('workbench.action.files.save');
  });

  await test('saving over a conflict keeps the undo of VS Code working', async () => {
    await alone();
    await typeText(at('saveButton'), 'Sobre');
    fs.writeFileSync(file, '\ufeff' + fs.readFileSync(file, 'utf8').replace(/^\ufeff/, '').replace(/this\.(\w+)\.Content = "[^"]*";/, 'this.$1.Content = "Externo";'));
    await waitFor(() => d.conflict, 10000, 'the conflict seen');
    provider.confirmReplace = async () => true;
    // the reply of the save and the state after it in one piece of the pipe, as they may come: the state is handled
    // before the code that waited for the reply goes on
    const received = d.session.received.bind(d.session);
    let held = null;
    d.session.received = (json, binary) => {
      if (json.type === 'reply' && !held) { held = json; return; }
      if (held && json.type === 'state') { const r = held; held = { done: true }; received(r); }
      received(json, binary);
    };
    try { await vscode.commands.executeCommand('workbench.action.files.save'); }
    finally { d.session.received = received; }
    await waitFor(() => !tabOf(file).isDirty, 10000, 'saved');
    await sleep(1000);
    assert.ok(readText(file).includes('"Sobre"'), 'the view replaced the file');
    await vscode.commands.executeCommand('undo');
    await waitFor(async () => !(await text()).includes('"Sobre"'), 5000, 'the edit undone after the save (the history of the designer kept)');
    await vscode.commands.executeCommand('redo');
    await vscode.commands.executeCommand('workbench.action.files.save');
  });

  await test('revert after a crash: Restart opens the file, not the edits reverted', async () => {
    await alone();
    await typeText(at('saveButton'), 'Descartar');
    await sleep(1000);   // the last text known has the edit
    process.kill(d.session.process.pid);
    await waitFor(() => !d.session.running, 10000, 'the designer gone');
    await vscode.commands.executeCommand('workbench.action.files.revert');
    await waitFor(() => !tabOf(file).isDirty, 5000, 'reverted');
    const frames = d.frames;
    provider.fromView(d, { type: 'restart' });
    await waitFor(() => d.session.running && d.opened && d.frames > frames, 60000, 'started again');
    assert.ok(!(await text()).includes('"Descartar"'), 'the file as on disk, not the edits reverted');
  });

  await test('a crash while the view opens: the tab offers Restart', async () => {
    await activate();
    const shown = api.recent.length;
    provider.restart(d);
    await waitFor(() => d.session && d.session.hello && !d.opened, 30000, 'started, not opened yet');
    process.kill(d.session.process.pid);
    await waitFor(() => api.recent.slice(shown).some((l) => /view: shows (crashed|error) with Restart/.test(l)), 10000, 'the tab showing Restart');
    const frames = d.frames;
    provider.fromView(d, { type: 'restart' });
    await waitFor(() => d.session.running && d.opened && d.frames > frames, 60000, 'started again');
  });

  await test('a tab opened from a backup, the designer gone before its first state: Restart keeps the backup', async () => {
    await alone();
    await typeText(at('saveButton'), 'Recuperado');
    const backup = vscode.Uri.file(path.join(os.tmpdir(), 'atlasplot-vscode-test', 'backup-crash.txt'));
    const result = await provider.backupCustomDocument(d, { destination: backup });
    assert.ok(readText(backup.fsPath).includes('"Recuperado"') && !readText(file).includes('"Recuperado"'), 'the backup has the edit, the file not');
    await vscode.commands.executeCommand('workbench.action.revertAndCloseActiveEditor');
    await waitFor(() => !documentOf(), 10000, 'the tab closed');
    // the designer of the tab ends once it has said hello, before the view is opened: no state was ever received
    const open = provider.open;
    let killed = null;
    provider.open = function (document) {
      if (!killed && document.uri.fsPath.toLowerCase() === file.toLowerCase()) {
        killed = document;
        process.kill(document.session.process.pid);
        return Promise.resolve();
      }
      return open.apply(this, arguments);
    };
    const shown = api.recent.length;
    try {
      provider.forcedBackups.set(uri.toString(), result.id);
      await vscode.commands.executeCommand('vscode.openWith', uri, VIEW);
      await waitFor(() => killed && api.recent.slice(shown).some((l) => /view: shows (crashed|error) with Restart/.test(l)), 60000, 'the designer gone, the tab showing Restart');
    } finally { provider.open = open; }
    d = documentOf();
    log('note  before the first state: unsaved ' + d.unsaved + ', state.dirty ' + d.state.dirty);
    const frames = d.frames;
    provider.fromView(d, { type: 'restart' });
    await waitFor(() => d.session.running && d.opened && d.frames > frames, 60000, 'started again');
    assert.ok((await text()).includes('"Recuperado"'), 'the edit of the backup kept after Restart');
    await provider.revertCustomDocument(d);
    await waitFor(async () => !(await text()).includes('"Recuperado"'), 10000, 'reverted');
  });

  await test('a dialog or a window of F5 closed (refocus): the designer tab takes the keyboard back', async () => {
    await alone();
    await vscode.commands.executeCommand('workbench.view.explorer');   // the keyboard elsewhere, as after a window of its own
    await sleep(500);
    const fromView = provider.fromView;
    let focused = false;
    provider.fromView = function (document, m) { if (m && m.type === 'focus' && m.focused) focused = true; return fromView.apply(this, arguments); };
    try {
      provider.fromExe(d, d.session, { type: 'refocus' }, Buffer.alloc(0));
      await waitFor(() => focused, 5000, 'the hidden text box of the tab focused');
    } finally { provider.fromView = fromView; }
  });

  // ---- the controls of the later stages, in a view that has one of each (StagesView): opened, their editors reached from
  // the designer's palette and the inspector's search box, edited, saved, compiled as C# 7.3 and opened again unchanged
  const stagesFile = path.join(workspace, 'Views', 'StagesView.Designer.cs');
  const stagesBehind = path.join(workspace, 'Views', 'StagesView.cs');
  const stagesUri = vscode.Uri.file(stagesFile);
  const stagesOf = () => [...provider.documents].find((x) => x.uri.fsPath.toLowerCase() === stagesFile.toLowerCase());
  const stagesText = readText(stagesFile);
  const extensionPath = vscode.extensions.getExtension('JulioCesarSantanaFernandes.atlasplot-designer').extensionPath;
  // a picture of the whole screen (VS Code with the designer's tab), when the run asks for them
  const shot = async (name) => {
    const dir = process.env.ATLASPLOT_SHOTS;
    if (!dir) return;
    try { await vscode.commands.executeCommand('notifications.clearAll'); } catch (e) { /* none */ }
    await sleep(300);
    fs.mkdirSync(dir, { recursive: true });
    const out = path.join(dir, name + '.png').replace(/'/g, "''");
    const ps = "Add-Type -AssemblyName System.Windows.Forms,System.Drawing; $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds; "
      + "$bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height; $g = [System.Drawing.Graphics]::FromImage($bmp); "
      + "$g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size); $bmp.Save('" + out + "'); $g.Dispose(); $bmp.Dispose()";
    try { cp.execFileSync('powershell', ['-NoProfile', '-NonInteractive', '-Command', ps], { timeout: 20000 }); log('note  picture ' + name + '.png'); }
    catch (e) { log('note  no picture ' + name + ': ' + e.message); }
  };
  // the code of a view compiled as C# 7.3 against the assemblies the extension carries: its usings are the right ones
  const compile = (files, what) => {
    const csc = process.env.ATLASPLOT_CSC;
    if (!csc) { log('note  no compiler (ATLASPLOT_CSC): ' + what + ' not compiled'); return; }
    assert.ok(fs.existsSync(csc), 'the compiler named by ATLASPLOT_CSC exists: ' + csc);
    const server = path.join(extensionPath, 'server');
    const refs = fs.readdirSync(server).filter((f) => /\.dll$/i.test(f) && /^(AtlasPlot|ScottPlot|SkiaSharp|HarfBuzzSharp|OpenTK|netstandard|System\.)/i.test(f)).map((f) => '/r:' + path.join(server, f));
    const facade = path.join(process.env.WINDIR || 'C:\\Windows', 'Microsoft.NET', 'Framework64', 'v4.0.30319', 'netstandard.dll');
    if (!refs.some((r) => /netstandard\.dll$/i.test(r)) && fs.existsSync(facade)) refs.push('/r:' + facade);
    const out = path.join(os.tmpdir(), 'atlasplot-vscode-test', 'compiled-' + Date.now() + '.dll');
    const r = cp.spawnSync(csc, ['/nologo', '/langversion:7.3', '/target:library', '/nowarn:1701,1702,1591', '/out:' + out, ...refs, ...files], { encoding: 'utf8' });
    const errors = ((r.stdout || '') + (r.stderr || '')).split(/\r?\n/).filter((l) => / error /.test(l));
    assert.ok(r.status === 0 && errors.length === 0, what + ' compiles as C# 7.3 (code ' + r.status + '):\n    ' + (errors.length ? errors.join('\n    ') : (r.stdout || '') + (r.stderr || '')));
    log('note  ' + what + ': compiled as C# 7.3 with ' + refs.length + ' references');
  };
  // a control selected by its name: the designer's Find a control, the name, Enter (no position on the page needed)
  const select = async (name) => {
    key('f', { ctrl: true });
    await waitFor(() => d.state.typing, 5000, 'Find a control with the keyboard');
    key('a', { ctrl: true });
    send({ type: 'text', text: name });
    await text();
    key('Enter');
    await waitFor(() => (d.state.status || '').includes('Selected ' + name), 5000, () => name + ' selected (the status: ' + d.state.status + ')');
  };
  // the text of a control typed on the page (F2), as typeText does with a click
  const typeIn = async (name, value) => {
    await select(name);
    key('F2');
    await waitFor(() => d.state.typing, 5000, 'the text of ' + name + ' with the keyboard');
    send({ type: 'text', text: value });
    key('Enter');
    await waitFor(async () => (await text()).includes('"' + value + '"'), 5000, value + ' in the view');
  };
  const activateStages = async () => { await vscode.commands.executeCommand('vscode.openWith', stagesUri, VIEW); await waitFor(() => tabOf(stagesFile) && tabOf(stagesFile).isActive, 5000, 'the tab of StagesView active'); };
  // a command of the designer's palette: Ctrl+Shift+P on the page, its name typed, Enter
  const palette = async (name) => {
    key('P', { ctrl: true, shift: true });
    await waitFor(() => d.state.typing, 5000, 'the palette with the keyboard');
    send({ type: 'text', text: name });
    await text();
    key('Enter');
    await text();
  };
  // the row of a property in the inspector: Find a property, its name, Enter: the keyboard in its editor
  const findProperty = async (name) => {
    await palette('Find a property');
    await waitFor(() => d.state.typing, 5000, 'the search box of the inspector with the keyboard');
    key('a', { ctrl: true });
    send({ type: 'text', text: name });
    await text();
    key('Enter');
    await text();
  };
  // the view selected: a control in its root panel, the panel above it, then the root's task Select the view
  // the view's tasks (Add command): those of its root panel too
  const selectView = async () => select('root');
  const dialogOpen = async (pattern) => {
    await waitFor(() => d.state.dialog != null && pattern.test(d.state.dialog), 10000, () => 'a dialog ' + pattern + ' (the state says ' + JSON.stringify(d.state.dialog) + ')');
    await sleep(800);   // drawn and shown by the tab
  };
  const dialogClosed = async () => waitFor(() => d.state.dialog == null, 10000, 'the dialog closed');
  // a dialog a failed test left open: closed, so the next starts clean
  const calm = async () => { for (let i = 0; i < 4 && d && d.state && d.state.dialog != null; i++) { key('Escape'); await text(); await sleep(300); } };
  const undoTo = async (wanted, what) => {
    for (let i = 0; i < 10 && (await text()) !== wanted; i++) { await activateStages(); await vscode.commands.executeCommand('undo'); await sleep(500); }
    assert.strictEqual(await text(), wanted, what);
  };

  await test('a view with a control of each stage opens with its text as the file, no problem', async () => {
    await vscode.commands.executeCommand('workbench.action.files.saveAll');
    await vscode.commands.executeCommand('workbench.action.closeAllEditors');
    const start = Date.now();
    await vscode.commands.executeCommand('vscode.openWith', stagesUri, VIEW);
    await waitFor(() => (d = stagesOf()) && d.frames > 0 && d.acks > 0 && d.opened, 90000, 'StagesView drawn');
    log('note  StagesView opened and drawn in ' + ((Date.now() - start) / 1000).toFixed(1) + ' s');
    assert.strictEqual((await text()).replace(/\r\n/g, '\n'), stagesText, 'the designer writes the file as it is');
    await waitFor(() => d.problemLists > 0, 10000, 'the list of problems received');
    assert.strictEqual(vscode.languages.getDiagnostics(stagesUri).length, 0, 'no problem: ' + vscode.languages.getDiagnostics(stagesUri).map((x) => x.message).join('; '));
    for (const name of ['runsList', 'stepsGrid', 'codeBox', 'methodsBox', 'helpLink', 'runButton', 'notes']) await select(name);
    await shot('stages-view');
  });

  await test('the editor of the columns with their types, from the palette', async () => {
    await calm();
    const before = await text();
    await select('stepsGrid');
    await palette('Edit columns');
    await dialogOpen(/column/i);
    await shot('columns-editor');
    key('Escape');
    await dialogClosed();
    assert.strictEqual(await text(), before, 'cancelled: the view unchanged');
  });

  await test('the editor of formatted text, from the palette: OK writes the same code', async () => {
    await calm();
    const before = await text();
    await select('notes');
    await palette('Edit formatted text');
    await dialogOpen(/formatted text/i);
    await shot('pieces-editor');
    key('Enter');   // OK: the pieces as they were
    await dialogClosed();
    await sleep(500);
    assert.strictEqual(await text(), before, 'the code of the pieces read back and written unchanged');
    assert.ok(!tabOf(stagesFile).isDirty, 'no edit');
  });

  await test('the row Pattern in the inspector: a pattern typed, a wrong one in VS Code\'s Problems, its test field', async () => {
    await calm();
    const before = await text();
    await select('codeBox');
    await findProperty('Pattern');
    await waitFor(() => d.state.typing, 5000, 'the keyboard in the row Pattern');
    key('a', { ctrl: true });
    send({ type: 'text', text: '[' });
    key('Enter');
    await waitFor(async () => (await text()).includes('this.codeBox.Pattern = "[";'), 5000, 'the pattern written');
    await waitFor(() => vscode.languages.getDiagnostics(stagesUri).some((x) => x.code === 'codeBox'), 10000,
      () => 'the problem of codeBox in VS Code (' + vscode.languages.getDiagnostics(stagesUri).map((x) => x.code + ': ' + x.message).join('; ') + ')');
    const problem = vscode.languages.getDiagnostics(stagesUri).find((x) => x.code === 'codeBox');
    const line = stagesText.split('\n').findIndex((l) => l.includes('this.codeBox = new'));
    log('note  in VS Code\'s Problems: line ' + (problem.range.start.line + 1) + ': ' + problem.message);
    assert.strictEqual(problem.range.start.line, line, 'on the line where codeBox is made');
    await vscode.commands.executeCommand('workbench.actions.view.problems');
    await activateStages();
    await sleep(800);
    await shot('problems');
    await vscode.commands.executeCommand('workbench.action.closePanel');
    await activateStages();
    // undone: the pattern of the file back, the problem gone; then a text tested against it (the field under the row)
    await undoTo(before, 'undone: the pattern of the file');
    await waitFor(() => !vscode.languages.getDiagnostics(stagesUri).some((x) => x.code === 'codeBox'), 10000,
      () => 'the problem gone (still: ' + vscode.languages.getDiagnostics(stagesUri).map((x) => x.code + ': ' + x.message).join('; ') + ')');
    await findProperty('Pattern');
    await waitFor(() => d.state.typing, 5000, 'the keyboard in the row Pattern');
    for (let i = 0; i < 3; i++) { key('Tab'); await text(); if (d.state.typing) break; }   // the field to test a text (after Ready, if Tab stops there)
    send({ type: 'text', text: 'AB-12' });
    await text();
    await sleep(800);
    await shot('pattern-test');
    key('Escape');
    await undoTo(before, 'undone: the view as it was');
  });

  await test('the commands: the row Command of a button, the list of the view (Add command)', async () => {
    await calm();
    const before = await text();
    await select('runButton');
    await findProperty('Command');
    key('ArrowUp');   // (none)
    await waitFor(async () => !(await text()).includes('this.runButton.Command ='), 5000, 'the command taken off the button');
    await sleep(500);
    await shot('command-row');
    await undoTo(before, 'undone');
    await selectView();
    await palette('Add command');
    await waitFor(async () => ((await text()).match(/ = new FigureCommand\(\);/g) || []).length === 2, 5000, 'a second command in the view');
    await sleep(500);
    await shot('commands-list');
    await undoTo(before, 'undone');
  });

  await test('StagesView edited, saved, compiled as C# 7.3, opened again unchanged', async () => {
    await calm();
    await activateStages();
    await typeIn('helpLink', 'Ajuda');
    await vscode.commands.executeCommand('workbench.action.files.save');
    await waitFor(() => !tabOf(stagesFile).isDirty, 10000, 'saved');
    const saved = readText(stagesFile);
    assert.strictEqual(saved, stagesText.replace('this.helpLink.Content = "Help";', 'this.helpLink.Content = "Ajuda";'), 'only the text edited changed in the file');
    compile([stagesFile, stagesBehind], 'StagesView');
    await vscode.commands.executeCommand('workbench.action.closeActiveEditor');
    await waitFor(() => !stagesOf(), 10000, 'the tab closed');
    await vscode.commands.executeCommand('vscode.openWith', stagesUri, VIEW);
    await waitFor(() => (d = stagesOf()) && d.frames > 0 && d.opened, 90000, 'StagesView open again');
    assert.strictEqual((await text()).replace(/\r\n/g, '\n'), saved, 'opened again: the text is the file');
    await sleep(1000);
    await typeIn('helpLink', 'Help');
    await vscode.commands.executeCommand('workbench.action.files.save');
    await waitFor(() => !tabOf(stagesFile).isDirty, 10000, 'saved');
    assert.strictEqual(readText(stagesFile), stagesText, 'the file as it was, byte for byte');
  });

  await test('what the designer writes into a view that lacks the usings: they come with it (C# 7.3)', async () => {
    // SettingsView knows nothing of commands: a command added and chosen by a button brings using AtlasPlot.Interactivity
    await calm();
    if (stagesOf() && tabOf(stagesFile) && tabOf(stagesFile).isDirty) { await activateStages(); await vscode.commands.executeCommand('workbench.action.files.revert'); }   // a test before failed
    await vscode.commands.executeCommand('workbench.action.files.saveAll');
    await vscode.commands.executeCommand('workbench.action.closeAllEditors');
    await vscode.commands.executeCommand('vscode.openWith', uri, VIEW);
    await waitFor(() => (d = documentOf()) && d.frames > 0 && d.opened, 90000, 'SettingsView open');
    await sleep(1000);
    const before = await text();
    assert.ok(!before.includes('using AtlasPlot.Interactivity;'), 'SettingsView has no using AtlasPlot.Interactivity');
    await selectView();
    await palette('Add command');
    await waitFor(async () => (await text()).includes(' = new FigureCommand();'), 5000, 'a command in the view');
    await select('saveButton');
    await findProperty('Command');
    key('ArrowDown');   // the command just added
    await waitFor(async () => /this\.saveButton\.Command = this\.\w+;/.test(await text()), 5000, 'the button runs it');
    const written = await text();
    assert.ok(written.includes('using AtlasPlot.Interactivity;'), 'the using of FigureCommand written');
    await activate();
    await vscode.commands.executeCommand('workbench.action.files.save');
    await waitFor(() => !tabOf(file).isDirty, 10000, 'saved');
    compile([file, behind], 'SettingsView with a command');
    for (let i = 0; i < 10 && (await text()) !== before; i++) { await activate(); await vscode.commands.executeCommand('undo'); await sleep(500); }
    assert.strictEqual(await text(), before, 'undone');
    await vscode.commands.executeCommand('workbench.action.files.save');
  });

  await test('close the tabs: no AtlasPlot.Designer.exe is left', async () => {
    const pid = d.session.process.pid;
    let exit = null;
    d.session.process.once('exit', (code, signal) => { exit = { code, signal }; });
    await vscode.commands.executeCommand('workbench.action.closeAllEditors');
    await waitFor(() => { try { process.kill(pid, 0); return false; } catch (e) { return true; } }, 10000, 'the process gone');
    await waitFor(() => exit, 5000, 'its exit code');
    log('note  the designer of a view open, its pipe closed: exit code ' + exit.code + (exit.signal ? ', signal ' + exit.signal : ''));
    assert.strictEqual(exit.code, 0, 'the designer ends by itself with code 0 when the pipe closes, not killed');
    const list = cp.execSync('tasklist /FI "IMAGENAME eq AtlasPlot.Designer.exe" /NH', { encoding: 'utf8' });
    assert.ok(!/AtlasPlot\.Designer\.exe/i.test(list), 'no designer process: ' + list.trim());
  });

  await test('a Form1.Designer.cs of Windows Forms opens in the text editor', async () => {
    const form = path.join(workspace, 'Form1.Designer.cs');
    await vscode.commands.executeCommand('vscode.open', vscode.Uri.file(form));
    await waitFor(() => vscode.window.activeTextEditor && vscode.window.activeTextEditor.document.uri.fsPath.toLowerCase() === form.toLowerCase(), 5000, 'the text editor');
    const tab = tabOf(form);
    assert.ok(tab && tab.input instanceof vscode.TabInputText, 'a text tab');
    assert.ok(![...provider.documents].length, 'no designer opened');
  });

  const busy = output.filter((l) => / was busy: /.test(l));
  log('note  files busy, tried again: ' + busy.length + (busy.length ? '\n    ' + busy.join('\n    ') : ''));
  const errors = output.filter((l) => /an action failed|AtlasPlot\.Designer: System\./.test(l));
  if (errors.length) log('note  errors of the designer:\n    ' + errors.join('\n    '));
  log('extension: ' + (failed === 0 ? 'all passed' : failed + ' failed'));
  if (failed) throw new Error(failed + ' tests failed');
}

module.exports = { run };
