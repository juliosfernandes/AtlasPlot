'use strict';
// (a trial of the CI: this pull request is closed)
// The framing of the messages between the extension and AtlasPlot.Designer.exe --vscode (described at the top of
// src/AtlasPlot.Designer/Server/Channel.cs): 4 bytes the length of the JSON, 4 bytes the length of the binary part
// (unsigned, little-endian), the JSON in UTF-8, the binary part.

const MAX_LENGTH = 256 * 1024 * 1024;

/** Encodes a message. */
function encode(json, binary) {
  const text = Buffer.from(JSON.stringify(json), 'utf8');
  const bin = binary ? Buffer.from(binary) : Buffer.alloc(0);
  const header = Buffer.alloc(8);
  header.writeUInt32LE(text.length, 0);
  header.writeUInt32LE(bin.length, 4);
  return Buffer.concat([header, text, bin]);
}

/** Splits the bytes that come into messages: push(chunk) calls onMessage(json, binary) for each whole one. */
class Decoder {
  constructor(onMessage, onError) {
    this.onMessage = onMessage;
    this.onError = onError;
    this.chunks = [];
    this.length = 0;
  }

  push(chunk) {
    this.chunks.push(chunk);
    this.length += chunk.length;
    if (this.need && this.length < this.need) return;   // a large frame still coming: not joined at each piece
    this.need = 0;
    while (this.length >= 8) {
      const all = this.chunks.length === 1 ? this.chunks[0] : Buffer.concat(this.chunks);
      this.chunks = [all];
      const jsonLength = all.readUInt32LE(0), binLength = all.readUInt32LE(4);
      if (jsonLength > MAX_LENGTH || binLength > MAX_LENGTH) {
        this.onError(new Error('a message of ' + jsonLength + ' + ' + binLength + ' bytes'));
        this.chunks = [];
        this.length = 0;
        return;
      }
      const total = 8 + jsonLength + binLength;
      if (this.length < total) { this.need = total; return; }
      const text = all.toString('utf8', 8, 8 + jsonLength);
      const binary = all.subarray(8 + jsonLength, total);
      const rest = all.subarray(total);
      this.chunks = rest.length ? [rest] : [];
      this.length = rest.length;
      let json;
      try { json = JSON.parse(text); } catch (e) { this.onError(new Error('not JSON: ' + e.message)); continue; }
      this.onMessage(json, Buffer.from(binary));
    }
  }
}

module.exports = { encode, Decoder };
