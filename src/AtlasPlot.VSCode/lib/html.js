'use strict';
// The page of a designer tab: a canvas for the frames, a hidden text box for the keys and the text, a message with a
// Restart button. The script (media/designer.js) is given by its URI; the content security policy allows only the
// scripts and styles of this nonce.

/** The HTML of the tab. */
function html({ scriptUri, nonce }) {
  return `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'nonce-${nonce}'; script-src 'nonce-${nonce}';">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<style nonce="${nonce}">
  html, body { margin: 0; padding: 0; width: 100%; height: 100%; overflow: hidden; background: var(--vscode-editor-background); }
  #view { position: absolute; left: 0; top: 0; display: block; outline: none; touch-action: none; }
  #input { position: absolute; left: 0; top: 0; width: 1px; height: 1px; opacity: 0; border: 0; padding: 0; resize: none; overflow: hidden; }
  #message { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 12px;
             font-family: var(--vscode-font-family); color: var(--vscode-foreground); background: var(--vscode-editor-background); text-align: center; padding: 24px; }
  #message[hidden] { display: none; }
  #message button { font: inherit; padding: 4px 14px; color: var(--vscode-button-foreground); background: var(--vscode-button-background); border: 0; cursor: pointer; }
</style>
</head>
<body>
<canvas id="view"></canvas>
<textarea id="input" autocomplete="off" autocorrect="off" autocapitalize="off" spellcheck="false" aria-label="AtlasPlot Designer"></textarea>
<div id="message" hidden><div id="text">Starting AtlasPlot Designer…</div><button id="restart" hidden>Restart</button></div>
<script nonce="${nonce}" src="${scriptUri}"></script>
</body>
</html>`;
}

module.exports = { html };
