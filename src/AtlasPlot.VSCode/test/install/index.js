'use strict';
// In a VS Code where only the .vsix is installed: the extension is the installed one, and a view opens with it.
const path = require('path');
const vscode = require('vscode');

async function run() {
  const ext = vscode.extensions.getExtension('JulioCesarSantanaFernandes.atlasplot-designer');
  if (!ext) throw new Error('the extension is not installed');
  const extensions = path.resolve(process.env.ATLASPLOT_EXTENSIONS).toLowerCase();
  if (!path.resolve(ext.extensionPath).toLowerCase().startsWith(extensions)) throw new Error('not the installed extension: ' + ext.extensionPath);
  console.log('ok    the extension installed from the .vsix, ' + ext.packageJSON.version + ', at ' + ext.extensionPath);
  const api = await ext.activate();
  const file = path.join(process.env.ATLASPLOT_TEST_WORKSPACE, 'Views', 'SettingsView.Designer.cs');
  await vscode.commands.executeCommand('vscode.openWith', vscode.Uri.file(file), 'atlasplot.designer');
  const end = Date.now() + 90000;
  let d = null;
  while (Date.now() < end) {
    d = [...api.provider.documents].find((x) => x.uri.fsPath.toLowerCase() === file.toLowerCase());
    if (d && d.frames > 0 && d.acks > 0) break;
    await new Promise((r) => setTimeout(r, 200));
  }
  if (!d || !d.acks) throw new Error('no frame of the view in 90 s; output: ' + api.recent.slice(-20).join(' | '));
  console.log('ok    a view open with the installed extension: ' + d.frames + ' frames drawn by its tab, its exe at ' + api.provider.exePath());
  await vscode.commands.executeCommand('workbench.action.closeAllEditors');
}

module.exports = { run };
