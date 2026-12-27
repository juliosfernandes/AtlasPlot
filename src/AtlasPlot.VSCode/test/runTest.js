'use strict';
// Runs the tests of the extension in a VS Code downloaded by @vscode/test-electron, on a copy of the example project.
const fs = require('fs');
const os = require('os');
const path = require('path');
const { runTests } = require('@vscode/test-electron');

function copy(from, to) {
  fs.mkdirSync(to, { recursive: true });
  for (const entry of fs.readdirSync(from, { withFileTypes: true })) {
    if (entry.name === 'obj') continue;
    const a = path.join(from, entry.name), b = path.join(to, entry.name);
    if (entry.isDirectory()) copy(a, b); else fs.copyFileSync(a, b);
  }
}

async function main() {
  const root = path.resolve(__dirname, '..');
  const example = path.resolve(root, '..', 'examples', 'AtlasPlot.Examples.Designer');
  let workspace = path.join(os.tmpdir(), 'atlasplot-vscode-test', 'Example');
  fs.rmSync(path.dirname(workspace), { recursive: true, force: true });
  copy(example, workspace);
  workspace = fs.realpathSync.native(workspace);   // the long path (the temporary folder may be given with 8.3 names)
  // a form of Windows Forms: the same suffix, and it stays in the text editor
  fs.writeFileSync(path.join(workspace, 'Form1.Designer.cs'), 'namespace Demo\r\n{\r\n    partial class Form1\r\n    {\r\n        private void InitializeComponent()\r\n        {\r\n            this.Text = "Form1";\r\n        }\r\n    }\r\n}\r\n');
  // a window as large as the screen, with no side bars: room for the page of the designer
  const userData = path.join(os.tmpdir(), 'atlasplot-vscode-test', 'user');
  fs.mkdirSync(path.join(userData, 'User'), { recursive: true });
  fs.writeFileSync(path.join(userData, 'User', 'settings.json'), JSON.stringify({
    'window.newWindowDimensions': 'maximized',
    'workbench.secondarySideBar.defaultVisibility': 'hidden',
    'workbench.startupEditor': 'none',
    'chat.commandCenter.enabled': false,
  }, null, 2));
  await runTests({
    extensionDevelopmentPath: root,
    extensionTestsPath: path.join(__dirname, 'suite', 'index.js'),
    launchArgs: [workspace, '--user-data-dir', userData, '--disable-extensions', '--disable-workspace-trust', '--skip-welcome', '--skip-release-notes', '--disable-gpu'],
    extensionTestsEnv: { ATLASPLOT_TEST_WORKSPACE: workspace },
  });
}

main().catch((e) => { console.error(e && e.message ? e.message : e); process.exit(1); });
