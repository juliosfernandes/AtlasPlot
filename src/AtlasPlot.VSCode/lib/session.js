'use strict';
// One AtlasPlot.Designer.exe --vscode for one tab: the named pipe (made here, one connection), the process, the requests
// and their replies. The protocol is described at the top of src/AtlasPlot.Designer/Server/Channel.cs.

const cp = require('child_process');
const crypto = require('crypto');
const net = require('net');
const { EventEmitter } = require('events');
const { encode, Decoder } = require('./protocol');

const PROTOCOL = 1;

class Session extends EventEmitter {
  /**
   * @param {string} exe the AtlasPlot.Designer.exe to run
   * @param {(line: string) => void} log where its stderr goes
   */
  constructor(exe, log) {
    super();
    this.exe = exe;
    this.log = log;
    this.socket = null;
    this.process = null;
    this.server = null;
    this.nextId = 1;
    this.pending = new Map();
    this.closed = false;
    this.closing = false;
    this.hello = null;
  }

  /** Starts the exe and waits for its hello; rejects when it cannot start or speaks another protocol. */
  start(timeoutMs = 30000) {
    return new Promise((resolve, reject) => {
      const name = 'atlasplot-designer-' + crypto.randomBytes(12).toString('hex');   // the exe takes the name alone
      const pipePath = '\\\\.\\pipe\\' + name;
      let settled = false;
      const fail = (error) => {
        if (settled) return;
        settled = true;
        this.close();
        reject(error);
      };
      const timer = setTimeout(() => fail(new Error('AtlasPlot.Designer did not start in ' + timeoutMs / 1000 + ' s')), timeoutMs);
      this.server = net.createServer((socket) => {
        if (this.socket) { socket.destroy(); return; }   // one connection only
        this.socket = socket;
        this.server.close();   // no other connection
        const decoder = new Decoder((json, binary) => {
          if (!this.hello) {
            if (json.type !== 'hello' || json.protocol !== PROTOCOL) {
              clearTimeout(timer);
              fail(new Error('AtlasPlot.Designer speaks protocol ' + json.protocol + ' (' + json.type + '); this extension speaks ' + PROTOCOL + '. Update the extension or the designer.'));
              return;
            }
            this.hello = json;
            clearTimeout(timer);
            settled = true;
            resolve(json);
            return;
          }
          this.received(json, binary);
        }, (error) => this.log('protocol: ' + error.message));
        socket.on('data', (chunk) => decoder.push(chunk));
        socket.on('error', (error) => this.log('pipe: ' + error.message));
        socket.on('close', () => this.ended());
      });
      this.server.on('error', (error) => fail(error));
      this.server.listen(pipePath, () => {
        try {
          this.process = cp.spawn(this.exe, ['--vscode', name], { stdio: ['ignore', 'ignore', 'pipe'], windowsHide: true });
        } catch (error) { clearTimeout(timer); fail(error); return; }
        this.process.on('error', (error) => { clearTimeout(timer); fail(new Error('AtlasPlot.Designer could not start: ' + error.message)); });
        let line = '';
        this.process.stderr.setEncoding('utf8');
        this.process.stderr.on('data', (text) => {
          line += text;
          let i;
          while ((i = line.indexOf('\n')) >= 0) { this.log(line.slice(0, i).replace(/\r$/, '')); line = line.slice(i + 1); }
        });
        this.process.on('exit', (code) => {
          if (line) this.log(line);
          clearTimeout(timer);
          if (!settled) fail(new Error('AtlasPlot.Designer ended at once (code ' + code + '); see the output "AtlasPlot Designer"'));
          this.ended(code);
        });
      });
    });
  }

  received(json, binary) {
    if (json.type === 'reply') {
      const p = this.pending.get(json.id);
      if (p) { this.pending.delete(json.id); p(json); }
      return;
    }
    this.emit('message', json, binary);
  }

  /** Sends a message that has no reply. */
  send(json) {
    if (this.closed || !this.socket) return false;
    this.socket.write(encode(json));
    return true;
  }

  /** Sends a request; resolves with its reply ({ok: false, error} when the exe has gone). */
  request(type, fields = {}) {
    if (this.closed || !this.socket) return Promise.resolve({ type: 'reply', ok: false, error: 'AtlasPlot.Designer is not running' });
    const id = this.nextId++;
    return new Promise((resolve) => {
      this.pending.set(id, resolve);
      this.socket.write(encode(Object.assign({ type, id }, fields)));
    });
  }

  /** Answers a request of the exe (beforeWrite). */
  reply(id, ok, error) {
    this.send({ type: 'reply', id, ok, error: ok ? null : (error || 'refused') });
  }

  get running() { return !this.closed && !!this.socket; }

  ended(code) {
    if (this.closed) return;
    this.closed = true;
    for (const p of this.pending.values()) p({ type: 'reply', ok: false, error: 'AtlasPlot.Designer ended' });
    this.pending.clear();
    if (this.socket) this.socket.destroy();
    this.emit('ended', { code, expected: this.closing });
  }

  /** Closes the pipe: the exe ends by itself (it is killed if it is still there 5 s later). */
  close() {
    this.closing = true;
    if (this.server) try { this.server.close(); } catch (e) { /* closed */ }
    if (this.socket) this.socket.destroy();
    const p = this.process;
    if (p && p.exitCode === null) {
      const kill = setTimeout(() => { if (p.exitCode === null) try { p.kill(); } catch (e) { /* gone */ } }, 5000);
      p.once('exit', () => clearTimeout(kill));
    }
    this.ended();
  }
}

module.exports = { Session, PROTOCOL };
