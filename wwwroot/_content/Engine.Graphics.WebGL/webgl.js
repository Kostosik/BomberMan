// =============================================================================
// Context
// =============================================================================

export function createContext(canvasElementId) {
    const canvas = document.getElementById(canvasElementId);

    if (!(canvas instanceof HTMLCanvasElement)) {
        throw new Error(
            `Canvas '${canvasElementId}' not found.`);
    }

    const logicalWidth = canvas.clientWidth;
    const logicalHeight = canvas.clientHeight;

    if (logicalWidth > 0 && logicalHeight > 0) {
        const pixelRatio = window.devicePixelRatio || 1;

        const width = Math.max(
            1,
            Math.round(logicalWidth * pixelRatio));

        const height = Math.max(
            1,
            Math.round(logicalHeight * pixelRatio));

        if (canvas.width !== width) {
            canvas.width = width;
        }

        if (canvas.height !== height) {
            canvas.height = height;
        }
    }

    const gl = canvas.getContext("webgl2");

    if (!gl) {
        throw new Error(
            "WebGL2 context creation failed.");
    }

    return { canvas, gl };
}

function getGl(context) {
    if (!context?.gl) {
        throw new Error(
            "Invalid WebGL2 context handle.");
    }

    return context.gl;
}

const canvasResizeObservers = new WeakMap();

function getResizeObserverBoxSize(value) {
    if (!value) {
        return null;
    }

    return Array.isArray(value)
        ? value[0]
        : value;
}

function queueCanvasResize(
    state,
    logicalWidth,
    logicalHeight,
    framebufferWidth,
    framebufferHeight) {

    logicalWidth = Math.round(logicalWidth);
    logicalHeight = Math.round(logicalHeight);

    framebufferWidth = Math.round(framebufferWidth);
    framebufferHeight = Math.round(framebufferHeight);

    if (logicalWidth <= 0 ||
        logicalHeight <= 0 ||
        framebufferWidth <= 0 ||
        framebufferHeight <= 0) {
        return;
    }

    const previous = state.requested;

    const unchanged =
        previous.logicalWidth === logicalWidth &&
        previous.logicalHeight === logicalHeight &&
        previous.framebufferWidth === framebufferWidth &&
        previous.framebufferHeight === framebufferHeight;

    if (unchanged) {
        state.pending = null;
        return;
    }

    state.pending = {
        logicalWidth,
        logicalHeight,
        framebufferWidth,
        framebufferHeight
    };
}

export function observeCanvasResize(context) {
    const canvas = context?.canvas;
    const gl = getGl(context);

    if (!canvas) {
        throw new Error("Canvas is unavailable.");
    }

    if (canvasResizeObservers.has(context)) {
        return;
    }

    const state = {
        observer: null,
        windowResizeHandler: null,
        usesDevicePixelBox: false,
        pending: null,

        requested: {
            logicalWidth: canvas.clientWidth || canvas.width,
            logicalHeight: canvas.clientHeight || canvas.height,
            framebufferWidth: canvas.width,
            framebufferHeight: canvas.height
        }
    };

    const observer = new ResizeObserver(entries => {
        for (const entry of entries) {
            const content = getResizeObserverBoxSize(
                entry.contentBoxSize);

            const logicalWidth = content?.inlineSize
                ?? entry.contentRect.width;

            const logicalHeight = content?.blockSize
                ?? entry.contentRect.height;

            const devicePixels = state.usesDevicePixelBox
                ? getResizeObserverBoxSize(
                    entry.devicePixelContentBoxSize)
                : null;

            const pixelRatio = window.devicePixelRatio || 1;

            const framebufferWidth = devicePixels
                ? devicePixels.inlineSize
                : Math.round(logicalWidth * pixelRatio);

            const framebufferHeight = devicePixels
                ? devicePixels.blockSize
                : Math.round(logicalHeight * pixelRatio);

            queueCanvasResize(
                state,
                logicalWidth,
                logicalHeight,
                framebufferWidth,
                framebufferHeight);
        }
    });

    canvasResizeObservers.set(context, state);

    state.observer = observer;

    try {
        observer.observe(canvas, {
            box: "device-pixel-content-box"
        });

        state.usesDevicePixelBox = true;
    }
    catch {
        observer.observe(canvas, {
            box: "content-box"
        });

        state.usesDevicePixelBox = false;
    }

    // Fallback для изменения devicePixelRatio в браузерах,
    // которые не поддерживают device-pixel-content-box.
    if (!state.usesDevicePixelBox) {
        state.windowResizeHandler = () => {
            const logicalWidth = canvas.clientWidth;
            const logicalHeight = canvas.clientHeight;
            const pixelRatio = window.devicePixelRatio || 1;

            queueCanvasResize(
                state,
                logicalWidth,
                logicalHeight,
                logicalWidth * pixelRatio,
                logicalHeight * pixelRatio);
        };

        window.addEventListener(
            "resize",
            state.windowResizeHandler);
    }
}

export function takePendingCanvasResize(context) {
    const state = canvasResizeObservers.get(context);

    if (!state || !state.pending) {
        return "";
    }

    const canvas = context.canvas;
    const gl = getGl(context);

    const pending = state.pending;
    state.pending = null;

    // Не изменяем атрибуты без необходимости:
    // каждый такой сброс очищает drawing buffer.
    if (canvas.width !== pending.framebufferWidth) {
        canvas.width = pending.framebufferWidth;
    }

    if (canvas.height !== pending.framebufferHeight) {
        canvas.height = pending.framebufferHeight;
    }

    state.requested = pending;

    // Реальный размер drawing buffer может отличаться
    // от запрошенного, если браузер ограничивает размеры.
    return [
        pending.logicalWidth,
        pending.logicalHeight,
        gl.drawingBufferWidth,
        gl.drawingBufferHeight
    ].join("|");
}

export function stopCanvasResizeObserver(context) {
    const state = canvasResizeObservers.get(context);

    if (!state) {
        return;
    }

    state.observer?.disconnect();

    if (state.windowResizeHandler) {
        window.removeEventListener(
            "resize",
            state.windowResizeHandler);
    }

    state.pending = null;

    canvasResizeObservers.delete(context);
}

export function getCanvasLogicalWidth(context) {
    const canvas = context?.canvas;

    if (!canvas) {
        throw new Error("Canvas is unavailable.");
    }

    return canvas.clientWidth > 0
        ? canvas.clientWidth
        : canvas.width;
}

export function getCanvasLogicalHeight(context) {
    const canvas = context?.canvas;

    if (!canvas) {
        throw new Error("Canvas is unavailable.");
    }

    return canvas.clientHeight > 0
        ? canvas.clientHeight
        : canvas.height;
}

export function getCanvasFramebufferWidth(context) {
    return getGl(context).drawingBufferWidth;
}

export function getCanvasFramebufferHeight(context) {
    return getGl(context).drawingBufferHeight;
}

export function viewport(context, x, y, width, height) {
    getGl(context).viewport(
        x,
        y,
        width,
        height);
}

export function clearColor(context, red, green, blue, alpha) {
    getGl(context).clearColor(
        red,
        green,
        blue,
        alpha);
}

export function clear(context, mask) {
    getGl(context).clear(mask);
}

export function flush(context) {
    getGl(context).flush();
}

// =============================================================================
// Render state
// =============================================================================

export function applyRenderState(
    context,
    blendEnabled,
    sourceColorFactor,
    destinationColorFactor,
    colorEquation,
    sourceAlphaFactor,
    destinationAlphaFactor,
    alphaEquation,
    depthTestEnabled,
    depthWriteEnabled,
    depthFunction,
    cullEnabled,
    cullFace,
    frontFace,
    polygonOffsetEnabled,
    polygonOffsetFactor,
    polygonOffsetUnits,
    scissorEnabled,
    scissorX,
    scissorY,
    scissorWidth,
    scissorHeight) {

    const gl = getGl(context);

    // Blending.
    if (blendEnabled) {
        gl.enable(gl.BLEND);

        gl.blendFuncSeparate(
            sourceColorFactor,
            destinationColorFactor,
            sourceAlphaFactor,
            destinationAlphaFactor);

        gl.blendEquationSeparate(
            colorEquation,
            alphaEquation);
    }
    else {
        gl.disable(gl.BLEND);
    }

    // Depth.
    if (depthTestEnabled) {
        gl.enable(gl.DEPTH_TEST);
    }
    else {
        gl.disable(gl.DEPTH_TEST);
    }

    gl.depthMask(depthWriteEnabled);
    gl.depthFunc(depthFunction);

    // Face culling.
    if (cullEnabled) {
        gl.enable(gl.CULL_FACE);
        gl.cullFace(cullFace);
    }
    else {
        gl.disable(gl.CULL_FACE);
    }

    gl.frontFace(frontFace);

    // Polygon offset.
    if (polygonOffsetEnabled) {
        gl.enable(gl.POLYGON_OFFSET_FILL);

        gl.polygonOffset(
            polygonOffsetFactor,
            polygonOffsetUnits);
    }
    else {
        gl.disable(gl.POLYGON_OFFSET_FILL);
    }

    // Scissor.
    if (scissorEnabled) {
        gl.enable(gl.SCISSOR_TEST);

        gl.scissor(
            scissorX,
            scissorY,
            scissorWidth,
            scissorHeight);
    }
    else {
        gl.disable(gl.SCISSOR_TEST);
    }
}

// =============================================================================
// Buffer clearing
// =============================================================================

export function clearBuffers(
    context,
    clearColor,
    clearDepth,
    red,
    green,
    blue,
    alpha) {

    const gl = getGl(context);

    if (!clearColor && !clearDepth) {
        return;
    }

    const previousScissorEnabled = gl.isEnabled(
        gl.SCISSOR_TEST);

    const previousDepthWrite = gl.getParameter(
        gl.DEPTH_WRITEMASK);

    let mask = 0;

    try {
        // Clear the complete attachment regardless of the active scissor.
        if (previousScissorEnabled) {
            gl.disable(gl.SCISSOR_TEST);
        }

        if (clearColor) {
            gl.clearColor(
                red,
                green,
                blue,
                alpha);

            mask |= gl.COLOR_BUFFER_BIT;
        }

        if (clearDepth) {
            // Depth clear is affected by DEPTH_WRITEMASK.
            gl.depthMask(true);

            mask |= gl.DEPTH_BUFFER_BIT;
        }

        gl.clear(mask);
    }
    finally {
        gl.depthMask(previousDepthWrite);

        if (previousScissorEnabled) {
            gl.enable(gl.SCISSOR_TEST);
        }
    }
}

// =============================================================================
// Buffers
// =============================================================================

function createBufferSourceData(data) {
    if (data == null) {
        throw new TypeError(
            "Graphics buffer data is missing.");
    }

    if (data instanceof Uint8Array) {
        return new Uint8Array(data);
    }

    if (ArrayBuffer.isView(data)) {
        return new Uint8Array(
            data.buffer,
            data.byteOffset,
            data.byteLength).slice();
    }

    if (data instanceof ArrayBuffer) {
        return new Uint8Array(data.slice(0));
    }

    return Uint8Array.from(data);
}

export function createBuffer(
    context,
    sizeInBytes,
    usage) {

    const gl = getGl(context);

    if (!Number.isSafeInteger(sizeInBytes) ||
        sizeInBytes <= 0) {
        throw new RangeError(
            "Graphics buffer size must be positive.");
    }

    const buffer = gl.createBuffer();

    if (!buffer) {
        throw new Error(
            "WebGL failed to create a graphics buffer.");
    }

    // COPY_WRITE_BUFFER позволяет выделять память,
    // не меняя состояние текущего VAO.
    const previousBuffer = gl.getParameter(
        gl.COPY_WRITE_BUFFER_BINDING);

    try {
        gl.bindBuffer(
            gl.COPY_WRITE_BUFFER,
            buffer);

        gl.bufferData(
            gl.COPY_WRITE_BUFFER,
            sizeInBytes,
            usage);

        return buffer;
    }
    catch (error) {
        gl.deleteBuffer(buffer);
        throw error;
    }
    finally {
        gl.bindBuffer(
            gl.COPY_WRITE_BUFFER,
            previousBuffer);
    }
}

export function updateBuffer(
    context,
    buffer,
    offsetInBytes,
    data) {

    const gl = getGl(context);

    if (!buffer) {
        throw new TypeError(
            "Graphics buffer is missing.");
    }

    if (!Number.isSafeInteger(offsetInBytes) ||
        offsetInBytes < 0) {
        throw new RangeError(
            "Graphics buffer offset must be non-negative.");
    }

    const bytes = createBufferSourceData(data);

    if (bytes.byteLength === 0) {
        return;
    }

    const previousBuffer = gl.getParameter(
        gl.COPY_WRITE_BUFFER_BINDING);

    try {
        gl.bindBuffer(
            gl.COPY_WRITE_BUFFER,
            buffer);

        gl.bufferSubData(
            gl.COPY_WRITE_BUFFER,
            offsetInBytes,
            bytes);
    }
    finally {
        gl.bindBuffer(
            gl.COPY_WRITE_BUFFER,
            previousBuffer);
    }
}

export function deleteBuffer(
    context,
    buffer) {

    const gl = getGl(context);

    if (buffer) {
        gl.deleteBuffer(buffer);
    }
}

export function getMaxAnisotropy(context) {
    const gl = getGl(context);

    const extension = gl.getExtension(
        "EXT_texture_filter_anisotropic");

    if (!extension) {
        return 1.0;
    }

    const maxAnisotropy = gl.getParameter(
        extension.MAX_TEXTURE_MAX_ANISOTROPY_EXT);

    return Number.isFinite(maxAnisotropy)
        ? maxAnisotropy
        : 1.0;
}

// =============================================================================
// Textures
// =============================================================================

function createTextureSourceData(pixels, pixelType) {
    if (!pixels) {
        throw new TypeError(
            "Texture pixel data is missing.");
    }

    // byte[] из C# interop нормализуется к Uint8Array.
    const bytes = pixels instanceof Uint8Array
        ? new Uint8Array(pixels)
        : Uint8Array.from(pixels);

    switch (pixelType) {
        case 0x1401: // UNSIGNED_BYTE
            return bytes;

        case 0x140B: // HALF_FLOAT
            if (bytes.byteLength % 2 !== 0) {
                throw new RangeError(
                    "Half-float texture data must contain an even number of bytes.");
            }

            return new Uint16Array(
                bytes.buffer,
                bytes.byteOffset,
                bytes.byteLength / 2);

        case 0x1406: // FLOAT
            if (bytes.byteLength % 4 !== 0) {
                throw new RangeError(
                    "Float texture data must contain a multiple of four bytes.");
            }

            return new Float32Array(
                bytes.buffer,
                bytes.byteOffset,
                bytes.byteLength / 4);

        default:
            throw new Error(
                `Unsupported WebGL texture pixel type: ${pixelType}.`);
    }
}

export function createTexture(
    context,
    width,
    height,
    internalFormat,
    pixelFormat,
    pixelType,
    minFilter,
    magFilter,
    wrapS,
    wrapT,
    anisotropy,
    pixels,
    hasPixelData,
    generateMipmaps) {

    const gl = getGl(context);

    if (width <= 0 || height <= 0) {
        throw new RangeError(
            "Texture dimensions must be positive.");
    }

    const texture = gl.createTexture();

    if (!texture) {
        throw new Error(
            "WebGL failed to create a texture.");
    }

    const previousTexture = gl.getParameter(
        gl.TEXTURE_BINDING_2D);

    try {
        gl.bindTexture(
            gl.TEXTURE_2D,
            texture);

        gl.texParameteri(
            gl.TEXTURE_2D,
            gl.TEXTURE_MIN_FILTER,
            minFilter);

        gl.texParameteri(
            gl.TEXTURE_2D,
            gl.TEXTURE_MAG_FILTER,
            magFilter);

        gl.texParameteri(
            gl.TEXTURE_2D,
            gl.TEXTURE_WRAP_S,
            wrapS);

        gl.texParameteri(
            gl.TEXTURE_2D,
            gl.TEXTURE_WRAP_T,
            wrapT);

        if (anisotropy > 1.0) {
            const extension = gl.getExtension(
                "EXT_texture_filter_anisotropic");

            if (!extension) {
                throw new Error(
                    "Anisotropic filtering is not supported.");
            }

            gl.texParameterf(
                gl.TEXTURE_2D,
                extension.TEXTURE_MAX_ANISOTROPY_EXT,
                anisotropy);
        }

        const sourceData = hasPixelData
            ? createTextureSourceData(pixels, pixelType)
            : null;

        gl.texImage2D(
            gl.TEXTURE_2D,
            0,
            internalFormat,
            width,
            height,
            0,
            pixelFormat,
            pixelType,
            sourceData);

        if (generateMipmaps) {
            gl.generateMipmap(
                gl.TEXTURE_2D);
        }

        return texture;
    }
    catch (error) {
        gl.deleteTexture(texture);
        throw error;
    }
    finally {
        // Не изменяем состояние текстур, установленное вызывающей стороной.
        gl.bindTexture(
            gl.TEXTURE_2D,
            previousTexture);
    }
}

export function deleteTexture(context, texture) {
    const gl = getGl(context);

    if (texture) {
        gl.deleteTexture(texture);
    }
}

// =============================================================================
// Render targets
// =============================================================================

export function createRenderTarget(
    context,
    colorTexture,
    depthTexture,
    width,
    height,
    hasColorAttachment,
    hasDepthAttachment,
    depthAttachmentMode) {

    const gl = getGl(context);

    if (width <= 0 || height <= 0) {
        throw new RangeError(
            "Render target dimensions must be positive.");
    }

    if (!hasColorAttachment && !hasDepthAttachment) {
        throw new Error(
            "A render target must have at least one attachment.");
    }

    if (hasColorAttachment && !colorTexture) {
        throw new Error(
            "Color attachment texture is missing.");
    }

    const useDepthTexture =
        hasDepthAttachment &&
        depthAttachmentMode === 1;

    const useDepthRenderbuffer =
        hasDepthAttachment &&
        depthAttachmentMode === 0;

    if (useDepthTexture && !depthTexture) {
        throw new Error(
            "Depth attachment texture is missing.");
    }

    if (hasDepthAttachment &&
        !useDepthTexture &&
        !useDepthRenderbuffer) {
        throw new Error(
            `Unsupported depth attachment mode: ${depthAttachmentMode}.`);
    }

    // Сохраняем состояние WebGL перед созданием framebuffer.
    const previousFramebuffer = gl.getParameter(
        gl.FRAMEBUFFER_BINDING);

    const previousRenderbuffer = gl.getParameter(
        gl.RENDERBUFFER_BINDING);

    const framebuffer = gl.createFramebuffer();

    if (!framebuffer) {
        throw new Error(
            "WebGL failed to create a framebuffer.");
    }

    let depthRenderbuffer = null;

    try {
        gl.bindFramebuffer(
            gl.FRAMEBUFFER,
            framebuffer);

        // ---------------------------------------------------------------------
        // Color attachment
        // ---------------------------------------------------------------------

        if (hasColorAttachment) {
            gl.framebufferTexture2D(
                gl.FRAMEBUFFER,
                gl.COLOR_ATTACHMENT0,
                gl.TEXTURE_2D,
                colorTexture,
                0);

            gl.drawBuffers([
                gl.COLOR_ATTACHMENT0
            ]);

            gl.readBuffer(
                gl.COLOR_ATTACHMENT0);
        }
        else {
            // Depth-only framebuffer.
            gl.drawBuffers([
                gl.NONE
            ]);

            gl.readBuffer(
                gl.NONE);
        }

        // ---------------------------------------------------------------------
        // Depth attachment
        // ---------------------------------------------------------------------

        if (useDepthTexture) {
            gl.framebufferTexture2D(
                gl.FRAMEBUFFER,
                gl.DEPTH_ATTACHMENT,
                gl.TEXTURE_2D,
                depthTexture,
                0);
        }
        else if (useDepthRenderbuffer) {
            depthRenderbuffer = gl.createRenderbuffer();

            if (!depthRenderbuffer) {
                throw new Error(
                    "WebGL failed to create a depth renderbuffer.");
            }

            gl.bindRenderbuffer(
                gl.RENDERBUFFER,
                depthRenderbuffer);

            gl.renderbufferStorage(
                gl.RENDERBUFFER,
                gl.DEPTH_COMPONENT24,
                width,
                height);

            gl.framebufferRenderbuffer(
                gl.FRAMEBUFFER,
                gl.DEPTH_ATTACHMENT,
                gl.RENDERBUFFER,
                depthRenderbuffer);
        }

        // ---------------------------------------------------------------------
        // Validation
        // ---------------------------------------------------------------------

        const status = gl.checkFramebufferStatus(
            gl.FRAMEBUFFER);

        if (status !== gl.FRAMEBUFFER_COMPLETE) {
            throw new Error(
                `WebGL framebuffer is incomplete: 0x${status.toString(16)}.`);
        }

        return {
            framebuffer,
            depthRenderbuffer
        };
    }
    catch (error) {
        if (depthRenderbuffer) {
            gl.deleteRenderbuffer(
                depthRenderbuffer);
        }

        gl.deleteFramebuffer(
            framebuffer);

        throw error;
    }
    finally {
        // Восстанавливаем состояние вызывающей стороны.
        gl.bindRenderbuffer(
            gl.RENDERBUFFER,
            previousRenderbuffer);

        gl.bindFramebuffer(
            gl.FRAMEBUFFER,
            previousFramebuffer);
    }
}

export function deleteRenderTarget(context, target) {
    const gl = getGl(context);

    if (!target) {
        return;
    }

    if (target.framebuffer) {
        const currentFramebuffer = gl.getParameter(
            gl.FRAMEBUFFER_BINDING);

        // Нельзя оставлять удалённый framebuffer привязанным.
        if (currentFramebuffer === target.framebuffer) {
            gl.bindFramebuffer(
                gl.FRAMEBUFFER,
                null);
        }

        gl.deleteFramebuffer(
            target.framebuffer);

        target.framebuffer = null;
    }

    if (target.depthRenderbuffer) {
        gl.deleteRenderbuffer(
            target.depthRenderbuffer);

        target.depthRenderbuffer = null;
    }
}

export function bindRenderTarget(context, target, hasTarget) {
    const gl = getGl(context);

    const framebuffer = hasTarget
        ? target?.framebuffer
        : null;

    if (hasTarget && !framebuffer) {
        throw new Error(
            "Invalid WebGL render target.");
    }

    gl.bindFramebuffer(
        gl.FRAMEBUFFER,
        framebuffer);
}

// =============================================================================
// Shaders
// =============================================================================

function compileShader(gl, type, source, stageName) {
    if (!source || typeof source !== "string") {
        throw new TypeError(
            `${stageName} shader source is missing.`);
    }

    const shader = gl.createShader(type);

    if (!shader) {
        throw new Error(
            `WebGL failed to create ${stageName} shader.`);
    }

    try {
        gl.shaderSource(
            shader,
            source);

        gl.compileShader(shader);

        const compiled = gl.getShaderParameter(
            shader,
            gl.COMPILE_STATUS);

        if (!compiled) {
            const log = gl.getShaderInfoLog(shader);

            throw new Error(
                `WebGL ${stageName} shader compilation failed:\n` +
                (log || "No compiler diagnostics available."));
        }

        return shader;
    }
    catch (error) {
        gl.deleteShader(shader);
        throw error;
    }
}

export function createProgram(
    context,
    vertexSource,
    fragmentSource) {

    const gl = getGl(context);

    let vertexShader = null;
    let fragmentShader = null;
    let program = null;

    try {
        vertexShader = compileShader(
            gl,
            gl.VERTEX_SHADER,
            vertexSource,
            "vertex");

        fragmentShader = compileShader(
            gl,
            gl.FRAGMENT_SHADER,
            fragmentSource,
            "fragment");

        program = gl.createProgram();

        if (!program) {
            throw new Error(
                "WebGL failed to create a shader program.");
        }

        gl.attachShader(
            program,
            vertexShader);

        gl.attachShader(
            program,
            fragmentShader);

        gl.linkProgram(program);

        const linked = gl.getProgramParameter(
            program,
            gl.LINK_STATUS);

        if (!linked) {
            const log = gl.getProgramInfoLog(program);

            throw new Error(
                "WebGL shader program linking failed:\n" +
                (log || "No linker diagnostics available."));
        }

        return program;
    }
    catch (error) {
        if (program) {
            gl.deleteProgram(program);
        }

        throw error;
    }
    finally {
        if (program && vertexShader) {
            gl.detachShader(
                program,
                vertexShader);
        }

        if (program && fragmentShader) {
            gl.detachShader(
                program,
                fragmentShader);
        }

        if (vertexShader) {
            gl.deleteShader(vertexShader);
        }

        if (fragmentShader) {
            gl.deleteShader(fragmentShader);
        }
    }
}

export function deleteProgram(context, program) {
    const gl = getGl(context);

    if (program) {
        gl.deleteProgram(program);
    }
}

// =============================================================================
// Shader program parameters
// =============================================================================

// Uniform locations are cached per native WebGL program.
const uniformLocationCache = new WeakMap();

function tryGetUniformLocation(gl, program, name) {
    if (!program) {
        throw new TypeError(
            "Shader program is missing.");
    }

    if (!name || typeof name !== "string") {
        throw new TypeError(
            "Uniform name is missing.");
    }

    let locations = uniformLocationCache.get(program);

    if (!locations) {
        locations = new Map();
        uniformLocationCache.set(program, locations);
    }

    if (locations.has(name)) {
        return locations.get(name);
    }

    const location = gl.getUniformLocation(
        program,
        name);

    locations.set(name, location);

    return location;
}

function getUniformLocation(gl, program, name) {
    const location = tryGetUniformLocation(
        gl,
        program,
        name);

    if (location === null) {
        throw new Error(
            `Shader uniform '${name}' was not found.`);
    }

    return location;
}

export function trySetProgramVector2(
    context,
    program,
    name,
    x,
    y) {

    const gl = getGl(context);

    const location = tryGetUniformLocation(
        gl,
        program,
        name);

    if (location === null) {
        return false;
    }

    gl.uniform2f(
        location,
        x,
        y);

    return true;
}

export function useProgram(context, program) {
    const gl = getGl(context);

    if (!program) {
        throw new TypeError(
            "Shader program is missing.");
    }

    gl.useProgram(program);
}

export function stopUsingProgram(context) {
    getGl(context).useProgram(null);
}

export function setProgramInt32(
    context,
    program,
    name,
    value) {

    const gl = getGl(context);

    const location = getUniformLocation(
        gl,
        program,
        name);

    gl.uniform1i(
        location,
        value);
}

export function setProgramFloat(
    context,
    program,
    name,
    value) {

    const gl = getGl(context);

    const location = getUniformLocation(
        gl,
        program,
        name);

    gl.uniform1f(
        location,
        value);
}

export function setProgramVector2(
    context,
    program,
    name,
    x,
    y) {

    const gl = getGl(context);

    const location = getUniformLocation(
        gl,
        program,
        name);

    gl.uniform2f(
        location,
        x,
        y);
}

export function setProgramVector3(
    context,
    program,
    name,
    x,
    y,
    z) {

    const gl = getGl(context);

    const location = getUniformLocation(
        gl,
        program,
        name);

    gl.uniform3f(
        location,
        x,
        y,
        z);
}

export function setProgramMatrix4x4(
    context,
    program,
    name,
    m11, m12, m13, m14,
    m21, m22, m23, m24,
    m31, m32, m33, m34,
    m41, m42, m43, m44) {
    const gl = getGl(context);
    const location = getUniformLocation(gl, program, name);

    gl.uniformMatrix4fv(
        location,
        false,
        new Float32Array([
            m11, m12, m13, m14,
            m21, m22, m23, m24,
            m31, m32, m33, m34,
            m41, m42, m43, m44
        ]));
}

// -----------------------------------------------------------------------------
// Shader resource binding
// -----------------------------------------------------------------------------

export function getMaxTextureImageUnits(context) {
    const gl = getGl(context);

    const maxUnits = gl.getParameter(
        gl.MAX_TEXTURE_IMAGE_UNITS);

    if (!Number.isInteger(maxUnits) || maxUnits <= 0) {
        throw new Error(
            "WebGL2 does not expose fragment texture units.");
    }

    return maxUnits;
}

export function createSampler(
    context,
    minFilter,
    magFilter,
    wrapS,
    wrapT,
    anisotropy) {

    const gl = getGl(context);

    if (!Number.isFinite(anisotropy) || anisotropy < 1.0) {
        throw new RangeError(
            "Anisotropy must be finite and at least 1.");
    }

    const sampler = gl.createSampler();

    if (!sampler) {
        throw new Error(
            "WebGL failed to create a sampler.");
    }

    try {
        gl.samplerParameteri(
            sampler,
            gl.TEXTURE_MIN_FILTER,
            minFilter);

        gl.samplerParameteri(
            sampler,
            gl.TEXTURE_MAG_FILTER,
            magFilter);

        gl.samplerParameteri(
            sampler,
            gl.TEXTURE_WRAP_S,
            wrapS);

        gl.samplerParameteri(
            sampler,
            gl.TEXTURE_WRAP_T,
            wrapT);

        if (anisotropy > 1.0) {
            const extension = gl.getExtension(
                "EXT_texture_filter_anisotropic");

            if (!extension) {
                throw new Error(
                    "Anisotropic filtering is not supported.");
            }

            gl.samplerParameterf(
                sampler,
                extension.TEXTURE_MAX_ANISOTROPY_EXT,
                anisotropy);
        }

        return sampler;
    }
    catch (error) {
        gl.deleteSampler(sampler);
        throw error;
    }
}

export function deleteSampler(context, sampler) {
    const gl = getGl(context);

    if (sampler) {
        gl.deleteSampler(sampler);
    }
}

export function bindTextureUnit(context, unit, texture) {
    const gl = getGl(context);

    if (!texture) {
        throw new Error(
            "Cannot bind an invalid WebGL texture.");
    }

    gl.activeTexture(gl.TEXTURE0 + unit);

    try {
        gl.bindTexture(
            gl.TEXTURE_2D,
            texture);
    }
    finally {
        gl.activeTexture(gl.TEXTURE0);
    }
}

export function unbindTextureUnit(context, unit) {
    const gl = getGl(context);

    gl.activeTexture(gl.TEXTURE0 + unit);

    try {
        gl.bindTexture(
            gl.TEXTURE_2D,
            null);
    }
    finally {
        gl.activeTexture(gl.TEXTURE0);
    }
}

export function bindSampler(context, unit, sampler) {
    const gl = getGl(context);

    if (!sampler) {
        throw new Error(
            "Cannot bind an invalid WebGL sampler.");
    }

    gl.bindSampler(unit, sampler);
}

export function unbindSampler(context, unit) {
    getGl(context).bindSampler(unit, null);
}

export function createVertexArray(context) {
    const gl = getGl(context);
    const vertexArray = gl.createVertexArray();

    if (!vertexArray) {
        throw new Error(
            "WebGL failed to create a vertex array.");
    }

    return vertexArray;
}

export function deleteVertexArray(context, vertexArray) {
    const gl = getGl(context);

    if (vertexArray) {
        gl.deleteVertexArray(vertexArray);
    }
}

export function drawFullscreen(context, vertexArray) {
    const gl = getGl(context);

    if (!vertexArray) {
        throw new TypeError(
            "Fullscreen vertex array is missing.");
    }

    const previousVertexArray = gl.getParameter(
        gl.VERTEX_ARRAY_BINDING);

    try {
        gl.bindVertexArray(vertexArray);

        gl.drawArrays(
            gl.TRIANGLES,
            0,
            3);
    }
    finally {
        gl.bindVertexArray(previousVertexArray);
    }
}

export function configureTextureVertexArray(
    context,
    vertexArray,
    buffer,
    strideInBytes) {

    const gl = getGl(context);

    if (!vertexArray || !buffer) {
        throw new TypeError(
            "Texture renderer vertex resources are missing.");
    }

    if (strideInBytes !== 16) {
        throw new RangeError(
            "Unexpected texture renderer vertex stride.");
    }

    const previousVertexArray = gl.getParameter(
        gl.VERTEX_ARRAY_BINDING);

    const previousArrayBuffer = gl.getParameter(
        gl.ARRAY_BUFFER_BINDING);

    try {
        gl.bindVertexArray(vertexArray);
        gl.bindBuffer(gl.ARRAY_BUFFER, buffer);

        // aPosition: vec2, offset 0.
        gl.enableVertexAttribArray(0);
        gl.vertexAttribPointer(
            0,
            2,
            gl.FLOAT,
            false,
            strideInBytes,
            0);

        // aTexCoord: vec2, offset 8.
        gl.enableVertexAttribArray(1);
        gl.vertexAttribPointer(
            1,
            2,
            gl.FLOAT,
            false,
            strideInBytes,
            8);
    }
    finally {
        gl.bindVertexArray(previousVertexArray);
        gl.bindBuffer(
            gl.ARRAY_BUFFER,
            previousArrayBuffer);
    }
}

export function drawTextureBatch(
    context,
    vertexArray,
    texture,
    vertexCount) {

    const gl = getGl(context);

    if (!vertexArray || !texture) {
        throw new TypeError(
            "Texture renderer draw resources are missing.");
    }

    if (!Number.isSafeInteger(vertexCount) ||
        vertexCount <= 0 ||
        vertexCount % 3 !== 0) {
        throw new RangeError(
            "Texture renderer vertex count must be a positive multiple of three.");
    }

    const previousVertexArray = gl.getParameter(
        gl.VERTEX_ARRAY_BINDING);

    const previousActiveTexture = gl.getParameter(
        gl.ACTIVE_TEXTURE);

    let previousTexture = null;
    let previousSampler = null;

    let textureCaptured = false;
    let samplerCaptured = false;

    try {
        gl.activeTexture(gl.TEXTURE0);

        previousTexture = gl.getParameter(
            gl.TEXTURE_BINDING_2D);

        textureCaptured = true;

        previousSampler = gl.getParameter(
            gl.SAMPLER_BINDING);

        samplerCaptured = true;

        gl.bindVertexArray(vertexArray);
        gl.bindTexture(gl.TEXTURE_2D, texture);
        gl.bindSampler(0, null);

        gl.drawArrays(
            gl.TRIANGLES,
            0,
            vertexCount);
    }
    finally {
        try {
            gl.bindVertexArray(previousVertexArray);
        }
        finally {
            try {
                gl.activeTexture(gl.TEXTURE0);

                try {
                    if (textureCaptured) {
                        gl.bindTexture(
                            gl.TEXTURE_2D,
                            previousTexture);
                    }
                }
                finally {
                    if (samplerCaptured) {
                        gl.bindSampler(
                            0,
                            previousSampler);
                    }
                }
            }
            finally {
                gl.activeTexture(previousActiveTexture);
            }
        }
    }
}