'use strict';
// AtlasPlot Designer for VS Code: a custom editor for the designer files of AtlasPlot's views (*.Designer.cs). Each tab
// runs its own AtlasPlot.Designer.exe --vscode, which draws the view; the tab shows its frames and sends it the mouse
// and the keys (lib/session.js, media/designer.js).

const fs = require('fs');
const path = require('path');
const vscode = require('vscode');
const { Session } = require('./lib/session');
const { html } = require('./lib/html');

const VIEW_TYPE = 'atlasplot.designer';

let output;
const recent = [];   // the last lines of the output, for the tests

function log(line) {
  output.appendLine(line);
  recent.push(line);
  if (recent.length > 300) recent.shift();
}

/** The designer file of a view: SettingsView.cs gives SettingsView.Designer.cs. */
function designerFileOf(file) {
  if (/\.Designer\.cs$/i.test(file)) return file;
  return file.replace(/\.cs$/i, '.Designer.cs');
}

// the long, real path of a file (a path may come with short 8.3 names, such as C:\Users\RUNNER~1)
function realPath(file) {
  try { return fs.realpathSync.native(file); } catch (e) { return path.resolve(file); }
}

function samePath(a, b) {
  return realPath(a).toLowerCase() === realPath(b).toLowerCase();
}

/** A designer file open in a tab, with the exe that draws it. */
class DesignerDocument {
  constructor(uri, backupText) {
    this.uri = uri;
    this.backupText = backupText;   // a backup to start from (hot exit), else null
    this.session = null;
    this.panel = null;
    this.opened = false;
    this.generation = 0;            // changes when the exe's history is emptied: older edits of VS Code do nothing
    this.lastText = backupText;     // the last text known, to start again after a crash
    this.unsaved = backupText != null;   // the last text has changes not saved: a backup has them until a state says otherwise
    this.state = {};
    this.frames = 0;                // frames received (for the tests)
    this.acks = 0;
    this.conflict = false;          // the file changed on disk while there were edits
    this.size = null;
    this.edits = 0;
    this.viewState = { type: 'starting' };   // what the tab shows: starting, error, crashed or opened; sent again to a view that starts again
    this.commands = Promise.resolve();
    this.disposed = false;
    this.disposeEmitter = new vscode.EventEmitter();
    this.onDidDispose = this.disposeEmitter.event;
  }

  dispose() {
    this.disposed = true;
    if (this.diagnostics) this.diagnostics.delete(this.uri);
    if (this.session) this.session.close();
    this.session = null;
    this.disposeEmitter.fire();
    this.disposeEmitter.dispose();
  }
}

class DesignerEditorProvider {
  constructor(context, diagnostics) {
    this.context = context;
    this.diagnostics = diagnostics;   // the problems of the designer's tab Problems, in VS Code's Problems
    this.editEmitter = new vscode.EventEmitter();
    this.onDidChangeCustomDocument = this.editEmitter.event;
    this.documents = new Set();
    this.forcedBackups = new Map();   // for the tests: a backup to open a file from
    // asks whether to replace a file changed on disk (the tests answer it themselves)
    this.confirmReplace = async (file) => (await vscode.window.showWarningMessage(path.basename(file) + ' was changed on disk. Replace it with the view of the designer?', { modal: true }, 'Replace')) === 'Replace';
    // the theme of VS Code changed, or the setting: every designer open takes its colors
    const relook = () => { for (const d of this.documents) this.sendLook(d); };
    context.subscriptions.push(vscode.window.onDidChangeActiveColorTheme(relook));
    context.subscriptions.push(vscode.workspace.onDidChangeConfiguration((e) => { if (e.affectsConfiguration('atlasplot.designerTheme')) relook(); }));
  }

  exePath() {
    const configured = vscode.workspace.getConfiguration('atlasplot').get('designerPath');
    return configured && configured.trim() ? configured.trim() : path.join(this.context.extensionPath, 'server', 'AtlasPlot.Designer.exe');
  }

  async openCustomDocument(uri, openContext) {
    let backup = openContext && openContext.backupId;
    if (!backup && this.forcedBackups.has(uri.toString())) { backup = this.forcedBackups.get(uri.toString()); this.forcedBackups.delete(uri.toString()); }
    let text = null;
    if (backup) {
      try { text = Buffer.from(await vscode.workspace.fs.readFile(vscode.Uri.parse(backup))).toString('utf8'); } catch (e) { text = null; }
    }
    const document = new DesignerDocument(uri, text);
    document.diagnostics = this.diagnostics;
    this.documents.add(document);
    document.onDidDispose(() => this.documents.delete(document));
    return document;
  }

  async resolveCustomEditor(document, panel) {
    document.panel = panel;
    const media = vscode.Uri.joinPath(this.context.extensionUri, 'media');
    panel.webview.options = { enableScripts: true, localResourceRoots: [media] };
    panel.webview.html = this.html(panel.webview, media);
    panel.webview.onDidReceiveMessage((m) => this.fromView(document, m));
    panel.onDidDispose(() => { if (document.panel === panel) document.panel = null; });
    this.start(document);
  }

  html(webview, media) {
    const nonce = require('crypto').randomBytes(16).toString('base64');
    return html({ scriptUri: webview.asWebviewUri(vscode.Uri.joinPath(media, 'designer.js')).toString(), nonce });
  }

  post(document, message) {
    if (document.panel) document.panel.webview.postMessage(message);
  }

  // what the tab shows, kept: a hidden tab loses its page, which is told again when it starts again
  show(document, state) {
    document.viewState = state;
    this.post(document, state);
  }

  // the exe for the tab: started, then opened when the view tells its size
  async start(document, restartText) {
    if (document.disposed) return;
    const exe = this.exePath();
    if (!fs.existsSync(exe)) {
      this.show(document, { type: 'error', message: 'AtlasPlot.Designer.exe was not found at ' + exe + '. Set atlasplot.designerPath.' });
      return;
    }
    const session = new Session(exe, (line) => log('[' + path.basename(document.uri.fsPath) + '] ' + line));
    document.session = session;
    document.opened = false;
    document.startText = restartText !== undefined ? restartText : document.backupText;
    session.on('message', (json, binary) => this.fromExe(document, session, json, binary));
    session.on('ended', (e) => {
      if (document.session !== session || e.expected || document.disposed) return;
      log('[' + path.basename(document.uri.fsPath) + '] AtlasPlot.Designer ended unexpectedly (code ' + e.code + ')');
      if (this.diagnostics) this.diagnostics.delete(document.uri);   // no designer to keep them true: back after Restart
      this.show(document, { type: 'crashed', message: 'AtlasPlot.Designer ended unexpectedly.' });
    });
    try { await session.start(); }
    catch (error) {
      document.error = error.message;
      log('[' + path.basename(document.uri.fsPath) + '] ' + error.message);
      this.show(document, { type: 'error', message: error.message });
      return;
    }
    if (document.size) this.open(document);
  }

  // the colors of the designer: as VS Code's theme (high contrast as the light or dark one it is), unless the setting
  // atlasplot.designerTheme fixes them. The view on the page keeps the theme it was given
  designerTheme() {
    const chosen = vscode.workspace.getConfiguration('atlasplot').get('designerTheme') || 'auto';
    if (chosen === 'light' || chosen === 'dark') return chosen;
    const kind = vscode.window.activeColorTheme.kind;
    return kind === vscode.ColorThemeKind.Light || kind === vscode.ColorThemeKind.HighContrastLight ? 'light' : 'dark';
  }

  sendLook(document) {
    if (document.session && document.session.running) document.session.send({ type: 'look', theme: this.designerTheme() });
  }

  async open(document) {
    const session = document.session;
    if (!session || !session.running || document.opening) return;
    document.opening = true;
    this.sendLook(document);
    const fields = Object.assign({ path: document.uri.fsPath }, document.size);
    if (document.startText != null) fields.text = document.startText;
    const reply = await session.request('open', fields);
    document.opening = false;
    if (!reply.ok) {
      if (!session.running) return;   // the exe ended while it opened: the tab already offers Restart
      document.error = reply.error;
      log('[' + path.basename(document.uri.fsPath) + '] not opened: ' + reply.error);
      this.show(document, { type: 'error', message: 'The view could not be opened: ' + reply.error });
      return;
    }
    document.opened = true;
    document.generation++;
    this.show(document, { type: 'opened' });
  }

  // a message of the webview
  fromView(document, m) {
    const session = document.session;
    switch (m.type) {
      case 'size':
        document.size = { width: m.width, height: m.height, scale: m.scale };
        if (!session || !session.running) return;
        if (!document.opened) this.open(document);
        else session.send({ type: 'resize', width: m.width, height: m.height, scale: m.scale });
        return;
      case 'ready':
        // the page started (first, or back after the tab was hidden): what it shows, and a complete frame (the last
        // one sent may have been lost with the old page: refresh ends the wait for its ack)
        this.post(document, document.viewState);
        if (session && session.running && document.opened) session.send({ type: 'refresh' });
        return;
      case 'ack': document.acks++; if (session) session.send({ type: 'ack', frame: m.frame }); return;
      case 'restart': this.restart(document); return;
      case 'log': log('[' + path.basename(document.uri.fsPath) + '] view: ' + m.text); return;
      case 'mouse': case 'wheel': case 'key': case 'text': case 'focus':
        if (session && document.opened) session.send(m);
        return;
    }
  }

  restart(document) {
    if (document.session) document.session.close();
    this.show(document, { type: 'starting' });
    // the last text known only when there were changes not saved; else the file as it is on disk
    this.start(document, document.unsaved ? document.lastText : null);
  }

  // a message of the exe
  fromExe(document, session, json, binary) {
    switch (json.type) {
      case 'frame':
        document.frames++;
        this.post(document, Object.assign({}, json, { data: new Uint8Array(binary) }));
        return;
      case 'state': {
        const wasDirty = document.state.dirty;
        document.state = json;
        document.unsaved = !!json.dirty;   // known after the exe is gone: whether its last text had changes
        if (document.conflict && wasDirty && !json.dirty) this.reloadAfterConflict(document);
        this.post(document, { type: 'cursor', cursor: json.cursor });
        return;
      }
      case 'edited': this.edited(document, json.what); return;
      case 'command': this.command(document, json.command, json.count || 1); return;
      case 'openCode': this.openCode(json.path, json.line); return;
      case 'openView':
        vscode.commands.executeCommand('vscode.openWith', vscode.Uri.file(realPath(designerFileOf(json.path))), VIEW_TYPE);
        return;
      case 'changedOnDisk': this.changedOnDisk(document); return;
      case 'problems': this.problems(document, json.problems || []); return;
      case 'refocus': this.refocus(); return;
      case 'beforeWrite': this.beforeWrite(session, json.id, json.path); return;
    }
  }

  // what the designer's tab Problems lists: in VS Code's Problems, on the line where each control is made
  problems(document, list) {
    if (!this.diagnostics || document.disposed) return;
    document.problemLists = (document.problemLists || 0) + 1;   // lists received (for the tests)
    this.diagnostics.set(document.uri, list.map((p) => {
      const line = Math.max(0, (p.line || 1) - 1);
      const d = new vscode.Diagnostic(new vscode.Range(line, 0, line, 1000), p.text, vscode.DiagnosticSeverity.Warning);
      d.source = 'AtlasPlot Designer';
      if (p.field) d.code = p.field;
      return d;
    }));
  }

  // a dialog or a window of the designer closed: Windows gives VS Code's window back, not the keyboard to the tab. The
  // designer tab in front (the one shown now, which may be a view the dialog just opened) takes it
  refocus() {
    setTimeout(() => {
      const tab = vscode.window.tabGroups.activeTabGroup.activeTab;
      if (!tab || !(tab.input instanceof vscode.TabInputCustom) || tab.input.viewType !== VIEW_TYPE) return;
      const document = [...this.documents].find((d) => d.uri.toString() === tab.input.uri.toString());
      if (!document || !document.panel) return;
      document.panel.reveal(document.panel.viewColumn, false);
      this.post(document, { type: 'focus' });
    }, 300);
  }

  edited(document, what) {
    const generation = document.generation;
    document.edits++;
    const provider = this;
    this.editEmitter.fire({
      document,
      label: what,
      undo: async () => provider.step(document, generation, 'undo'),
      redo: async () => provider.step(document, generation, 'redo'),
    });
    this.rememberText(document);
  }

  // an undo or redo of VS Code: asked of the exe, unless the exe's history was emptied since (a reload)
  async step(document, generation, type) {
    if (generation !== document.generation || !document.session || !document.session.running) return;
    const reply = await document.session.request(type);
    if (!reply.ok) vscode.window.showErrorMessage('AtlasPlot Designer: ' + type + ' failed: ' + reply.error);
    this.rememberText(document);
  }

  rememberText(document) {
    clearTimeout(document.textTimer);
    document.textTimer = setTimeout(async () => {
      if (!document.session || !document.session.running) return;
      const reply = await document.session.request('getText');
      if (reply.ok) document.lastText = reply.text;
    }, 400);
  }

  // undo, redo or save of VS Code asked by the designer, count times, one after the other, its tab active
  command(document, command, count) {
    const name = command === 'save' ? 'workbench.action.files.save' : command === 'redo' ? 'redo' : 'undo';
    document.commands = document.commands.then(async () => {
      for (let i = 0; i < count; i++) {
        if (document.panel && !document.panel.active) document.panel.reveal(document.panel.viewColumn, false);
        await vscode.commands.executeCommand(name);
      }
    }).catch((e) => log('command ' + command + ': ' + e.message));
  }

  async openCode(file, line) {
    try {
      const editor = await vscode.window.showTextDocument(vscode.Uri.file(realPath(file)), { viewColumn: vscode.ViewColumn.Beside, preview: false });
      const at = new vscode.Position(Math.max(0, (line || 1) - 1), 0);
      editor.selection = new vscode.Selection(at, at);
      editor.revealRange(new vscode.Range(at, at), vscode.TextEditorRevealType.InCenter);
    } catch (e) { vscode.window.showErrorMessage('AtlasPlot Designer: ' + e.message); }
  }

  // the view went back to the file as saved while the file had changed on disk: what is on disk is read
  async reloadAfterConflict(document) {
    document.conflict = false;
    const reply = await document.session.request('reload');
    if (reply.ok) { document.generation++; this.rememberText(document); }
    else vscode.window.showErrorMessage('AtlasPlot Designer: ' + path.basename(document.uri.fsPath) + ' could not be read again: ' + reply.error);
  }

  async changedOnDisk(document) {
    if (!document.state.dirty) {
      const reply = await document.session.request('reload');
      if (reply.ok) { document.generation++; document.conflict = false; this.rememberText(document); }
      return;
    }
    document.conflict = true;
    vscode.window.showWarningMessage(path.basename(document.uri.fsPath) + ' was changed on disk. Your changes in the designer are kept; saving will ask before replacing the file.');
  }

  // the code-behind or the project is about to be changed: an open file with changes is saved first
  async beforeWrite(session, id, file) {
    try {
      const open = vscode.workspace.textDocuments.find((d) => d.uri.scheme === 'file' && samePath(d.uri.fsPath, file));
      if (open && open.isDirty) {
        const saved = await open.save();
        log('beforeWrite ' + path.basename(file) + ': it had changes, ' + (saved ? 'saved first' : 'NOT saved: the edit is cancelled'));
        session.reply(id, saved, saved ? null : path.basename(file) + ' could not be saved');
        return;
      }
      log('beforeWrite ' + path.basename(file) + ': ' + (open ? 'open with no changes' : 'not open'));
      session.reply(id, true);
    } catch (e) { session.reply(id, false, e.message); }
  }

  // the text of the view; commit: the text being typed kept first (Save As only: a backup must not stop the typing)
  async text(document, commit) {
    if (document.session && document.session.running && document.opened) {
      const reply = await document.session.request('getText', commit ? { commit: true } : {});
      if (reply.ok) { document.lastText = reply.text; return reply.text; }
      throw new Error(reply.error);
    }
    if (document.lastText != null) return document.lastText;
    if (!document.unsaved) return Buffer.from(await vscode.workspace.fs.readFile(document.uri)).toString('utf8').replace(/^\ufeff/, '');   // no change: the file
    throw new Error('AtlasPlot.Designer is not running');
  }

  async saveCustomDocument(document) {
    const conflict = document.conflict;
    if (conflict && !(await this.confirmReplace(document.uri.fsPath))) throw new Error('Not saved: the file changed on disk');
    // no conflict from now: the state the exe sends right after its save (not dirty) must not read the file again
    document.conflict = false;
    const reply = document.session ? await document.session.request('save') : { ok: false, error: 'AtlasPlot.Designer is not running' };
    if (!reply.ok) { document.conflict = conflict; throw new Error('AtlasPlot Designer could not save: ' + reply.error); }
    document.edits = 0;
    document.unsaved = false;
    document.backupText = null;
  }

  // a copy of the text, the class not renamed
  async saveCustomDocumentAs(document, destination) {
    const text = await this.text(document, true);
    await vscode.workspace.fs.writeFile(destination, Buffer.from('\ufeff' + text.replace(/\r?\n/g, '\r\n'), 'utf8'));
  }

  async revertCustomDocument(document) {
    // the edits are gone: a Restart opens the file as it is on disk
    document.unsaved = false;
    document.backupText = null;
    if (document.disposed || !document.session || !document.session.running) { document.lastText = null; return; }   // closing, or ended: nothing to read again
    const reply = await document.session.request('reload');
    if (!reply.ok) throw new Error('AtlasPlot Designer could not revert: ' + reply.error);
    document.generation++;
    document.conflict = false;
    document.edits = 0;
    this.rememberText(document);
  }

  async backupCustomDocument(document, context) {
    const text = await this.text(document);
    await vscode.workspace.fs.writeFile(context.destination, Buffer.from(text, 'utf8'));
    return { id: context.destination.toString(), delete: async () => { try { await vscode.workspace.fs.delete(context.destination); } catch (e) { /* gone */ } } };
  }

  /** The designer document of the active tab, or null. */
  active() {
    for (const d of this.documents) if (d.panel && d.panel.active) return d;
    return null;
  }
}

function activate(context) {
  output = vscode.window.createOutputChannel('AtlasPlot Designer');
  const diagnostics = vscode.languages.createDiagnosticCollection('atlasplot');
  const provider = new DesignerEditorProvider(context, diagnostics);
  context.subscriptions.push(output, diagnostics);
  context.subscriptions.push(vscode.window.registerCustomEditorProvider(VIEW_TYPE, provider, { supportsMultipleEditorsPerDocument: false }));
  context.subscriptions.push(vscode.commands.registerCommand('atlasplot.openDesigner', async (uri) => {
    const target = uri instanceof vscode.Uri ? uri : (vscode.window.activeTextEditor ? vscode.window.activeTextEditor.document.uri : null);
    if (!target || target.scheme !== 'file') { vscode.window.showInformationMessage('Choose a view: its .Designer.cs or its .cs file.'); return; }
    const file = designerFileOf(target.fsPath);
    if (!fs.existsSync(file)) { vscode.window.showErrorMessage(path.basename(file) + ' does not exist: it is the designer file of a view.'); return; }
    await vscode.commands.executeCommand('vscode.openWith', vscode.Uri.file(file), VIEW_TYPE);
  }));
  context.subscriptions.push(vscode.commands.registerCommand('atlasplot.designerCommands', () => {
    const d = provider.active();
    if (d && d.session) d.session.send({ type: 'palette' });
  }));
  return { provider, designerFileOf, VIEW_TYPE, recent };
}

function deactivate() { }

module.exports = { activate, deactivate };
