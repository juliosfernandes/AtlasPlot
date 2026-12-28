// VS Code stable with one .vsix (or the reference webview), on a fresh copy of the example
//   node launch.js install <vsix> <name>     the .vsix in the extensions of <name>
//   node launch.js start <name> [ref]        VS Code on a new copy of the example, the designer open (or the reference)
const cp = require('child_process');
const fs = require('fs');
const path = require('path');
const { downloadAndUnzipVSCode, resolveCliArgsFromVSCodeExecutablePath } = require(path.resolve('src/AtlasPlot.VSCode/node_modules/@vscode/test-electron'));
function copy(from, to) {
  fs.mkdirSync(to, { recursive: true });
  for (const e of fs.readdirSync(from, { withFileTypes: true })) {
    if (e.name === 'obj') continue;
    const a = path.join(from, e.name), b = path.join(to, e.name);
    if (e.isDirectory()) copy(a, b); else fs.copyFileSync(a, b);
  }
}
(async () => {
  const [mode, a1, a2] = process.argv.slice(2);
  const exe = await downloadAndUnzipVSCode('stable');
  if (mode === 'install') {
    const extensions = path.join('C:\\real', a2, 'extensions'), user = path.join('C:\\real', a2, 'install-user');
    const [cli, ...args] = resolveCliArgsFromVSCodeExecutablePath(exe);
    const r = cp.spawnSync(cli, [...args, '--user-data-dir', user, '--extensions-dir', extensions, '--install-extension', path.resolve(a1)], { encoding: 'utf8', shell: true });
    console.log((r.stdout || '') + (r.stderr || ''));
    return;
  }
  const base = path.join('C:\\real', a1);
  const workspace = path.join(base, 'Example'), user = path.join(base, 'user'), extensions = path.join(base, 'extensions');
  fs.rmSync(workspace, { recursive: true, force: true });
  fs.rmSync(user, { recursive: true, force: true });
  copy(path.resolve('src/examples/AtlasPlot.Examples.Designer'), workspace);
  fs.mkdirSync(path.join(user, 'User'), { recursive: true });
  fs.writeFileSync(path.join(user, 'User', 'settings.json'), JSON.stringify({
    'window.newWindowDimensions': 'maximized', 'workbench.startupEditor': 'none', 'workbench.secondarySideBar.defaultVisibility': 'hidden',
    'chat.commandCenter.enabled': false, 'extensions.autoUpdate': false, 'extensions.autoCheckUpdates': false, 'update.mode': 'none',
    'workbench.tips.enabled': false, 'security.workspace.trust.enabled': false, 'telemetry.telemetryLevel': 'off',
    'workbench.editorAssociations': { '*.Designer.cs': 'atlasplot.designer' }, 'window.titleBarStyle': 'custom', 'window.restoreWindows': 'none',
  }, null, 2));
  const args = [workspace, '--user-data-dir', user, '--extensions-dir', extensions, '--skip-welcome', '--skip-release-notes', '--disable-workspace-trust'];
  if (a2 === 'ref') args.push('--extensionDevelopmentPath=' + path.resolve('ci/real/ref'));
  else args.splice(1, 0, path.join(workspace, 'Views', 'SettingsView.Designer.cs'));
  const child = cp.spawn(exe, args, { detached: true, stdio: 'ignore' });
  child.unref();
  console.log('launched ' + a1 + (a2 ? ' ' + a2 : ''));
})().catch((e) => { console.error(e); process.exit(1); });
