// WebGL2 for AtlasPlot.Blazor: runs the command buffers that WebGlFunctions.cs writes (one call per frame), and
// drives the frames with requestAnimationFrame. Object numbers come from C#; this file maps them to WebGL objects.
// The operation numbers must match the Op enum of WebGlFunctions.cs, in the same order.

const OPS = [null,
    'ActiveTexture', 'AttachShader', 'BindBuffer', 'BindTexture', 'BindVertexArray', 'BlendFunc', 'BlendFuncSeparate',
    'BufferData', 'Clear', 'ClearColor', 'CompileShader', 'CreateProgram', 'CreateShader', 'DeleteBuffer', 'DeleteProgram',
    'DeleteShader', 'DeleteTexture', 'DeleteVertexArray', 'DepthFunc', 'DepthMask', 'DetachShader', 'Disable',
    'DisableVertexAttribArray', 'DrawArrays', 'DrawElements', 'Enable', 'EnableVertexAttribArray', 'GenBuffer', 'GenerateMipmap',
    'GenTexture', 'GenVertexArray', 'GenFramebuffer', 'BindFramebuffer', 'DeleteFramebuffer', 'GenRenderbuffer',
    'BindRenderbuffer', 'DeleteRenderbuffer', 'RenderbufferStorageMultisample', 'FramebufferRenderbuffer',
    'FramebufferTexture2D', 'Scissor', 'BlitFramebuffer', 'LineWidth', 'LinkProgram', 'PixelStore', 'PolygonOffset', 'ReadPixels',
    'TexImage2D', 'TexParameter', 'Uniform1f', 'Uniform1i', 'Uniform2f', 'Uniform3f', 'Uniform4f', 'UniformMatrix4', 'UseProgram',
    'VertexAttribPointer', 'Viewport', 'VertexAttrib4f', 'TexSubImage2D'];
const OP = {};
OPS.forEach((name, i) => { if (name) OP[name] = i; });

// capabilities WebGL2 has (desktop-only ones, such as line smoothing, are ignored)
const CAPS = new Set([0x0B44 /* CULL_FACE */, 0x0B71 /* DEPTH_TEST */, 0x0BE2 /* BLEND */, 0x0C11 /* SCISSOR_TEST */,
    0x8037 /* POLYGON_OFFSET_FILL */]);

// the WebAssembly memory, for data behind a pointer (fetched again each time: it is replaced when memory grows)
function heap() {
    const runtime = (globalThis.Blazor && globalThis.Blazor.runtime)
        || (globalThis.getDotnetRuntime && globalThis.getDotnetRuntime(0));
    if (runtime && runtime.localHeapViewU8) return runtime.localHeapViewU8();
    if (globalThis.Module && globalThis.Module.HEAPU8) return globalThis.Module.HEAPU8;
    throw new Error('AtlasPlot: no access to the WebAssembly memory');
}

/** True if the browser can make a WebGL2 context. */
export function supported() {
    try {
        const canvas = document.createElement('canvas');
        const gl = canvas.getContext('webgl2');
        return !!gl;
    } catch (e) {
        return false;
    }
}

/** A WebGL2 context on the canvas, for a FigureView (view: its DotNetObjectReference). */
export function create(canvas, view) {
    const gl = canvas.getContext('webgl2', {
        alpha: false, antialias: false, depth: false, stencil: false, premultipliedAlpha: true,
        preserveDrawingBuffer: false, powerPreference: 'high-performance',
    });
    if (!gl) throw new Error('WebGL2 is not available');
    return new GlContext(canvas, gl, view);
}

class GlContext {
    constructor(canvas, gl, view) {
        this.canvas = canvas;
        this.gl = gl;
        this.view = view;
        this.objects = new Map();   // number from C# -> WebGL object (or uniform location)
        this.names = new Map();     // uniform name numbers
        this.frame = 0;
        this.lost = false;
        canvas.addEventListener('webglcontextlost', e => { e.preventDefault(); this.lost = true; });
    }

    // the next frame: sizes the canvas to its box in device pixels (sharp on phones, whose CSS pixel is 2 to 3 device
    // pixels) and asks .NET to draw it; the figure is laid out in CSS pixels
    requestFrame() {
        if (this.frame || this.lost) return;
        this.frame = requestAnimationFrame(() => {
            this.frame = 0;
            const w = Math.max(1, Math.round(this.canvas.clientWidth)), h = Math.max(1, Math.round(this.canvas.clientHeight));
            const scale = Math.min(3, Math.max(1, window.devicePixelRatio || 1));
            const dw = Math.round(w * scale), dh = Math.round(h * scale);
            if (this.canvas.width !== dw) this.canvas.width = dw;
            if (this.canvas.height !== dh) this.canvas.height = dh;
            this.view.invokeMethod('RenderGlFrame', w, h, dw / w);
        });
    }

    dispose() {
        if (this.frame) cancelAnimationFrame(this.frame);
        this.frame = 0;
        this.lost = true;
        const ext = this.gl.getExtension('WEBGL_lose_context');
        if (ext) ext.loseContext();
        this.objects.clear();
    }

    getError() { return this.gl.getError(); }
    getInteger(name) { const v = this.gl.getParameter(name); return typeof v === 'number' ? v : 0; }
    checkFramebufferStatus(target) { return this.gl.checkFramebufferStatus(target); }
    getProgram(id, pname) { return this.gl.getProgramParameter(this.objects.get(id), pname) ? 1 : 0; }
    getShader(id, pname) { return this.gl.getShaderParameter(this.objects.get(id), pname) ? 1 : 0; }
    getProgramInfoLog(id) { return this.gl.getProgramInfoLog(this.objects.get(id)) || ''; }
    getShaderInfoLog(id) { return this.gl.getShaderInfoLog(this.objects.get(id)) || ''; }
    getString(name) {
        if (name === 0x1F01) {   // RENDERER: the real GPU when the browser tells it
            const info = this.gl.getExtension('WEBGL_debug_renderer_info');
            if (info) return String(this.gl.getParameter(info.UNMASKED_RENDERER_WEBGL));
        }
        return String(this.gl.getParameter(name) || '');
    }
    shaderSource(id, source) { this.gl.shaderSource(this.objects.get(id), source); }
    defineName(id, name) { this.names.set(id, name); }
    uniformLocation(id, program, nameId) {
        const location = this.gl.getUniformLocation(this.objects.get(program), this.names.get(nameId));
        if (location) this.objects.set(id, location); else this.objects.delete(id);
    }

    // runs `count` 32-bit words of commands at byte `pointer` of the WebAssembly memory
    run(pointer, count) {
        const gl = this.gl, o = this.objects;
        const bytes = heap();
        const w = new Int32Array(bytes.buffer, bytes.byteOffset + pointer, count);
        const f = new Float32Array(bytes.buffer, bytes.byteOffset + pointer, count);
        const get = id => (id === 0 ? null : (o.has(id) ? o.get(id) : null));
        let i = 0;
        while (i < count) {
            switch (w[i++]) {
                case OP.ActiveTexture: gl.activeTexture(w[i++]); break;
                case OP.AttachShader: gl.attachShader(get(w[i]), get(w[i + 1])); i += 2; break;
                case OP.BindBuffer: gl.bindBuffer(w[i], get(w[i + 1])); i += 2; break;
                case OP.BindTexture: gl.bindTexture(w[i], get(w[i + 1])); i += 2; break;
                case OP.BindVertexArray: gl.bindVertexArray(get(w[i++])); break;
                case OP.BlendFunc: gl.blendFunc(w[i], w[i + 1]); i += 2; break;
                case OP.BlendFuncSeparate: gl.blendFuncSeparate(w[i], w[i + 1], w[i + 2], w[i + 3]); i += 4; break;
                case OP.BufferData: {
                    const target = w[i], size = w[i + 1], data = w[i + 2], usage = w[i + 3];
                    i += 4;
                    const mem = heap();
                    if (data) gl.bufferData(target, mem.subarray(data, data + size), usage);
                    else gl.bufferData(target, size, usage);
                    break;
                }
                case OP.Clear: gl.clear(w[i++]); break;
                case OP.ClearColor: gl.clearColor(f[i], f[i + 1], f[i + 2], f[i + 3]); i += 4; break;
                case OP.CompileShader: gl.compileShader(get(w[i++])); break;
                case OP.CreateProgram: o.set(w[i++], gl.createProgram()); break;
                case OP.CreateShader: o.set(w[i], gl.createShader(w[i + 1])); i += 2; break;
                case OP.DeleteBuffer: gl.deleteBuffer(get(w[i])); o.delete(w[i++]); break;
                case OP.DeleteProgram: gl.deleteProgram(get(w[i])); o.delete(w[i++]); break;
                case OP.DeleteShader: gl.deleteShader(get(w[i])); o.delete(w[i++]); break;
                case OP.DeleteTexture: gl.deleteTexture(get(w[i])); o.delete(w[i++]); break;
                case OP.DeleteVertexArray: gl.deleteVertexArray(get(w[i])); o.delete(w[i++]); break;
                case OP.DepthFunc: gl.depthFunc(w[i++]); break;
                case OP.DepthMask: gl.depthMask(w[i++] !== 0); break;
                case OP.DetachShader: gl.detachShader(get(w[i]), get(w[i + 1])); i += 2; break;
                case OP.Disable: if (CAPS.has(w[i])) gl.disable(w[i]); i++; break;
                case OP.DisableVertexAttribArray: gl.disableVertexAttribArray(w[i++]); break;
                case OP.DrawArrays: gl.drawArrays(w[i], w[i + 1], w[i + 2]); i += 3; break;
                case OP.DrawElements: gl.drawElements(w[i], w[i + 1], w[i + 2], w[i + 3]); i += 4; break;
                case OP.Enable: if (CAPS.has(w[i])) gl.enable(w[i]); i++; break;
                case OP.EnableVertexAttribArray: gl.enableVertexAttribArray(w[i++]); break;
                case OP.GenBuffer: o.set(w[i++], gl.createBuffer()); break;
                case OP.GenerateMipmap: gl.generateMipmap(w[i++]); break;
                case OP.GenTexture: o.set(w[i++], gl.createTexture()); break;
                case OP.GenVertexArray: o.set(w[i++], gl.createVertexArray()); break;
                case OP.GenFramebuffer: o.set(w[i++], gl.createFramebuffer()); break;
                case OP.BindFramebuffer: gl.bindFramebuffer(w[i], get(w[i + 1])); i += 2; break;
                case OP.DeleteFramebuffer: gl.deleteFramebuffer(get(w[i])); o.delete(w[i++]); break;
                case OP.GenRenderbuffer: o.set(w[i++], gl.createRenderbuffer()); break;
                case OP.BindRenderbuffer: gl.bindRenderbuffer(w[i], get(w[i + 1])); i += 2; break;
                case OP.DeleteRenderbuffer: gl.deleteRenderbuffer(get(w[i])); o.delete(w[i++]); break;
                case OP.RenderbufferStorageMultisample:
                    gl.renderbufferStorageMultisample(w[i], w[i + 1], w[i + 2], w[i + 3], w[i + 4]); i += 5; break;
                case OP.FramebufferRenderbuffer: gl.framebufferRenderbuffer(w[i], w[i + 1], w[i + 2], get(w[i + 3])); i += 4; break;
                case OP.FramebufferTexture2D: gl.framebufferTexture2D(w[i], w[i + 1], w[i + 2], get(w[i + 3]), w[i + 4]); i += 5; break;
                case OP.Scissor: gl.scissor(w[i], w[i + 1], w[i + 2], w[i + 3]); i += 4; break;
                case OP.BlitFramebuffer:
                    gl.blitFramebuffer(w[i], w[i + 1], w[i + 2], w[i + 3], w[i + 4], w[i + 5], w[i + 6], w[i + 7], w[i + 8], w[i + 9]);
                    i += 10; break;
                case OP.LineWidth: gl.lineWidth(f[i++]); break;
                case OP.LinkProgram: gl.linkProgram(get(w[i++])); break;
                case OP.PixelStore: gl.pixelStorei(w[i], w[i + 1]); i += 2; break;
                case OP.PolygonOffset: gl.polygonOffset(f[i], f[i + 1]); i += 2; break;
                case OP.ReadPixels: {
                    const x = w[i], y = w[i + 1], width = w[i + 2], height = w[i + 3], format = w[i + 4], type = w[i + 5], data = w[i + 6];
                    i += 7;
                    const mem = heap();
                    gl.readPixels(x, y, width, height, format, type, mem.subarray(data, data + width * height * 4));
                    break;
                }
                case OP.TexImage2D: {
                    const target = w[i], level = w[i + 1], internal = w[i + 2], width = w[i + 3], height = w[i + 4];
                    const border = w[i + 5], format = w[i + 6], type = w[i + 7], data = w[i + 8];
                    i += 9;
                    let pixels = null;
                    if (data) {
                        const mem = heap();
                        pixels = mem.subarray(data, data + width * height * (format === 0x1903 /* RED */ ? 1 : 4));
                    }
                    gl.texImage2D(target, level, internal, width, height, border, format, type, pixels);
                    break;
                }
                case OP.TexSubImage2D: {
                    const target = w[i], level = w[i + 1], x = w[i + 2], y = w[i + 3], width = w[i + 4], height = w[i + 5];
                    const format = w[i + 6], type = w[i + 7], data = w[i + 8];
                    i += 9;
                    const mem = heap();
                    gl.texSubImage2D(target, level, x, y, width, height, format, type,
                        mem.subarray(data, data + width * height * (format === 0x1903 /* RED */ ? 1 : 4)));
                    break;
                }
                case OP.TexParameter: gl.texParameteri(w[i], w[i + 1], w[i + 2]); i += 3; break;
                case OP.Uniform1f: { const l = get(w[i]); if (l) gl.uniform1f(l, f[i + 1]); i += 2; break; }
                case OP.Uniform1i: { const l = get(w[i]); if (l) gl.uniform1i(l, w[i + 1]); i += 2; break; }
                case OP.Uniform2f: { const l = get(w[i]); if (l) gl.uniform2f(l, f[i + 1], f[i + 2]); i += 3; break; }
                case OP.Uniform3f: { const l = get(w[i]); if (l) gl.uniform3f(l, f[i + 1], f[i + 2], f[i + 3]); i += 4; break; }
                case OP.Uniform4f: { const l = get(w[i]); if (l) gl.uniform4f(l, f[i + 1], f[i + 2], f[i + 3], f[i + 4]); i += 5; break; }
                case OP.UniformMatrix4: {
                    const l = get(w[i]), n = w[i + 1], transpose = w[i + 2] !== 0;
                    i += 3;
                    if (l) gl.uniformMatrix4fv(l, transpose, f.slice(i, i + 16 * n));
                    i += 16 * n;
                    break;
                }
                case OP.UseProgram: gl.useProgram(get(w[i++])); break;
                case OP.VertexAttribPointer:
                    gl.vertexAttribPointer(w[i], w[i + 1], w[i + 2], w[i + 3] !== 0, w[i + 4], w[i + 5]); i += 6; break;
                case OP.Viewport: gl.viewport(w[i], w[i + 1], w[i + 2], w[i + 3]); i += 4; break;
                case OP.VertexAttrib4f: gl.vertexAttrib4f(w[i], f[i + 1], f[i + 2], f[i + 3], f[i + 4]); i += 5; break;
                default:
                    throw new Error('AtlasPlot WebGL: unknown command ' + w[i - 1] + ' at word ' + (i - 1));
            }
        }
    }
}
