// MP4 export in the browser: the frames drawn by .NET are encoded by the browser's own video encoder (WebCodecs,
// often in hardware: H.264, or VP9 where there is no H.264 encoder) and written into an MP4 file by mp4-muxer. Used by FigureView's WebCodecsWriter.
import { Muxer, ArrayBufferTarget } from './mp4-muxer.mjs';

// the WebAssembly memory, for the pixels behind a pointer (fetched again each time: it is replaced when memory grows)
function heap() {
    const runtime = (globalThis.Blazor && globalThis.Blazor.runtime)
        || (globalThis.getDotnetRuntime && globalThis.getDotnetRuntime(0));
    if (runtime && runtime.localHeapViewU8) return runtime.localHeapViewU8();
    if (globalThis.Module && globalThis.Module.HEAPU8) return globalThis.Module.HEAPU8;
    throw new Error('AtlasPlot: no access to the WebAssembly memory');
}

// the codecs to try, the one every player plays first: H.264 constrained baseline, main and high (level 4.0: up to
// 1920 × 1080), then VP9 (browsers without an H.264 encoder, as plain Chromium)
const codecs = [
    { codec: 'avc1.42E028', muxer: 'avc' }, { codec: 'avc1.4D4028', muxer: 'avc' }, { codec: 'avc1.640028', muxer: 'avc' },
    { codec: 'vp09.00.40.08', muxer: 'vp9' },
];

async function configFor(width, height, fps) {
    if (typeof VideoEncoder === 'undefined' || typeof VideoFrame === 'undefined') return null;
    for (const c of codecs) {
        const config = { codec: c.codec, width, height, framerate: fps, bitrate: Math.round(width * height * fps * 0.1),
                         latencyMode: 'quality' };
        if (c.muxer === 'avc') config.avc = { format: 'avc' };
        try {
            const support = await VideoEncoder.isConfigSupported(config);
            if (support.supported) return { config: support.config, muxer: c.muxer };
        } catch (e) { }
    }
    return null;
}

/** The codec the browser would use at this size (even width and height), or null if it can encode none. */
export async function codec(width, height, fps) {
    const c = await configFor(width, height, fps);
    return c ? c.config.codec : null;
}

/** True if the browser can encode a video at this size (even width and height). */
export async function supported(width, height, fps) {
    return (await configFor(width, height, fps)) !== null;
}

/** Starts an MP4 of width × height at fps frames a second; returns its encoder. */
export async function start(width, height, fps) {
    const c = await configFor(width, height, fps);
    if (!c) throw new Error('the browser cannot encode a video at ' + width + ' × ' + height);
    return new Mp4Encoder(c.config, c.muxer, width, height, fps);
}

class Mp4Encoder {
    constructor(config, codec, width, height, fps) {
        this.width = width;
        this.height = height;
        this.fps = fps;
        this.frames = 0;
        this.error = null;
        this.target = new ArrayBufferTarget();
        this.muxer = new Muxer({ target: this.target, fastStart: 'in-memory',
                                 video: { codec, width, height, frameRate: fps } });
        this.encoder = new VideoEncoder({
            output: (chunk, meta) => this.muxer.addVideoChunk(chunk, meta),
            error: e => { this.error = e; },
        });
        this.encoder.configure(config);
    }

    /** Encodes the RGBA frame at pointer (width × height × 4 bytes of the WebAssembly memory); a key frame each 2 s. */
    add(pointer) {
        if (this.error) throw this.error;
        const bytes = this.width * this.height * 4;
        // the frame copies the pixels: .NET may reuse its buffer at once
        const frame = new VideoFrame(heap().slice(pointer, pointer + bytes), {
            format: 'RGBA', codedWidth: this.width, codedHeight: this.height,
            timestamp: Math.round(this.frames * 1e6 / this.fps), duration: Math.round(1e6 / this.fps) });
        this.encoder.encode(frame, { keyFrame: this.frames % Math.max(1, Math.round(2 * this.fps)) === 0 });
        frame.close();
        this.frames++;
    }

    /** Frames waiting in the encoder (the caller gives the thread back when it grows). */
    queue() { return this.encoder.encodeQueueSize; }

    /** Finishes the file and downloads it as name. */
    async finish(name) {
        await this.encoder.flush();
        if (this.error) throw this.error;
        this.encoder.close();
        this.muxer.finalize();
        const url = URL.createObjectURL(new Blob([this.target.buffer], { type: 'video/mp4' }));
        const a = document.createElement('a');
        a.href = url;
        a.download = name;
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 60000);
        return this.target.buffer.byteLength;
    }

    /** Drops the file (an export that failed or was stopped). */
    cancel() {
        try { this.encoder.close(); } catch (e) { }
    }
}
