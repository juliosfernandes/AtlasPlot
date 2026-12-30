'use strict';
// The tests of the extension in VS Codes downloaded by @vscode/test-electron, each on a copy of the example project:
// the suite in the newest VS Code and in 1.85.0 (the oldest the extension declares), then the .vsix made by vsce
// installed in a VS Code of its own, which opens a view with it.
const cp = require('child_process');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { runTests, downloadAndUnzipVSCode, resolveCliArgsFromVSCodeExecutablePath } = require('@vscode/test-electron');

const root = path.resolve(__dirname, '..');
const base = path.join(os.tmpdir(), 'atlasplot-vscode-test');

function copy(from, to) {
  fs.mkdirSync(to, { recursive: true });
  for (const entry of fs.readdirSync(from, { withFileTypes: true })) {
    if (entry.name === 'obj') continue;
    const a = path.join(from, entry.name), b = path.join(to, entry.name);
    if (entry.isDirectory()) copy(a, b); else fs.copyFileSync(a, b);
  }
}

// a copy of the example, and a user folder whose window is as large as the screen with no side bars
function prepare(name) {
  const folder = path.join(base, name);
  fs.rmSync(folder, { recursive: true, force: true });
  let workspace = path.join(folder, 'Example');
  copy(path.resolve(root, '..', 'examples', 'AtlasPlot.Examples.Designer'), workspace);
  workspace = fs.realpathSync.native(workspace);   // the long path (the temporary folder may come with 8.3 names)
  // a form of Windows Forms: the same suffix, and it stays in the text editor
  fs.writeFileSync(path.join(workspace, 'Form1.Designer.cs'), 'namespace Demo\r\n{\r\n    partial class Form1\r\n    {\r\n        private void InitializeComponent()\r\n        {\r\n            this.Text = "Form1";\r\n        }\r\n    }\r\n}\r\n');
  const user = path.join(folder, 'user');
  fs.mkdirSync(path.join(user, 'User'), { recursive: true });
  fs.writeFileSync(path.join(user, 'User', 'settings.json'), JSON.stringify({
    'window.newWindowDimensions': 'maximized',
    'workbench.secondarySideBar.defaultVisibility': 'hidden',
    'workbench.startupEditor': 'none',
    'chat.commandCenter.enabled': false,
    'extensions.autoUpdate': false,
    'extensions.autoCheckUpdates': false,
  }, null, 2));
  return { workspace, user, extensions: path.join(folder, 'extensions') };
}

async function suite(version) {
  const p = prepare('suite-' + version);
  console.log('---- the suite in VS Code ' + version);
  await runTests({
    version,
    extensionDevelopmentPath: root,
    extensionTestsPath: path.join(__dirname, 'suite', 'index.js'),
    launchArgs: [p.workspace, '--user-data-dir', p.user, '--extensions-dir', p.extensions, '--disable-extensions', '--disable-workspace-trust', '--skip-welcome', '--skip-release-notes', '--disable-gpu'],
    // ATLASPLOT_CSC: the compiler that checks the code the designer writes (C# 7.3); ATLASPLOT_SHOTS: a folder for pictures of the window
    extensionTestsEnv: { ATLASPLOT_TEST_WORKSPACE: p.workspace, ATLASPLOT_BEFOREWRITE_TIMES: process.env.ATLASPLOT_BEFOREWRITE_TIMES || '', ATLASPLOT_CSC: process.env.ATLASPLOT_CSC || '', ATLASPLOT_SHOTS: process.env.ATLASPLOT_SHOTS ? path.join(process.env.ATLASPLOT_SHOTS, version) : '' },
  });
}

async function installed(vsix) {
  const p = prepare('vsix');
  console.log('---- ' + path.basename(vsix) + ' installed in a clean VS Code');
  const exe = await downloadAndUnzipVSCode('stable');
  const [cli, ...args] = resolveCliArgsFromVSCodeExecutablePath(exe);
  const r = cp.spawnSync(cli, [...args, '--user-data-dir', p.user, '--extensions-dir', p.extensions, '--install-extension', vsix], { encoding: 'utf8', shell: process.platform === 'win32' });
  console.log((r.stdout || '') + (r.stderr || ''));
  if (r.status !== 0) throw new Error('the .vsix was not installed (code ' + r.status + ')');
  await runTests({
    vscodeExecutablePath: exe,
    extensionDevelopmentPath: path.join(__dirname, 'install', 'host'),
    extensionTestsPath: path.join(__dirname, 'install', 'index.js'),
    launchArgs: [p.workspace, '--user-data-dir', p.user, '--extensions-dir', p.extensions, '--disable-workspace-trust', '--skip-welcome', '--skip-release-notes', '--disable-gpu'],
    extensionTestsEnv: { ATLASPLOT_TEST_WORKSPACE: p.workspace, ATLASPLOT_EXTENSIONS: p.extensions },
  });
}

async function main() {
  const failures = [];
  for (const version of (process.env.ATLASPLOT_VSCODE_VERSIONS || 'stable,1.85.0').split(',')) {
    try { await suite(version.trim()); } catch (e) { failures.push('VS Code ' + version + ': ' + (e && e.message ? e.message : e)); }
  }
  const vsix = process.env.ATLASPLOT_VSIX || path.join(root, 'atlasplot-designer.vsix');
  if (process.env.ATLASPLOT_BEFOREWRITE_TIMES) { /* a run of one test many times: no .vsix */ }
  else if (fs.existsSync(vsix)) {
    try { await installed(vsix); } catch (e) { failures.push('the .vsix: ' + (e && e.message ? e.message : e)); }
  } else failures.push('no .vsix at ' + vsix + ': run vsce package first');
  if (failures.length) { console.error('failed: ' + failures.join('; ')); process.exit(1); }
  console.log('extension tests: all passed');
}

main().catch((e) => { console.error(e && e.message ? e.message : e); process.exit(1); });
