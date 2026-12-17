function normalizeBindingName(name) {
    const value = String(name).trim().toUpperCase();

    switch (value) {
        case "ARROWUP": return "UP";
        case "ARROWDOWN": return "DOWN";
        case "ARROWLEFT": return "LEFT";
        case "ARROWRIGHT": return "RIGHT";
        case "SPACEBAR": return "SPACE";
        default: return value;
    }
}

function getBindingName(code) {
    if (code.startsWith("Key")) {
        return code.substring(3).toUpperCase();
    }

    if (code.startsWith("Digit")) {
        return code.substring(5);
    }

    switch (code) {
        case "ArrowUp": return "UP";
        case "ArrowDown": return "DOWN";
        case "ArrowLeft": return "LEFT";
        case "ArrowRight": return "RIGHT";
        case "Space": return "SPACE";
        default: return code.toUpperCase();
    }
}

export function createKeyboard(canvasElementId) {
    const canvas = document.getElementById(canvasElementId);

    if (!(canvas instanceof HTMLCanvasElement)) {
        throw new Error(
            `Canvas '${canvasElementId}' was not found.`);
    }

    const pressedKeys = new Set();

    let disposed = false;

    const previousTabIndex = canvas.getAttribute("tabindex");
    const changedTabIndex = canvas.tabIndex < 0;

    if (changedTabIndex) {
        canvas.tabIndex = 0;
    }

    function clearPressedKeys() {
        pressedKeys.clear();
    }

    function focusCanvas() {
        if (!disposed) {
            canvas.focus({ preventScroll: true });
        }
    }

    function onKeyDown(event) {
        if (disposed || document.activeElement !== canvas) {
            return;
        }

        const keyName = getBindingName(event.code);

        if (!keyName) {
            return;
        }

        pressedKeys.add(keyName);

        if (
            event.code === "Space" ||
            event.code.startsWith("Arrow")
        ) {
            event.preventDefault();
        }
    }

    function onKeyUp(event) {
        if (disposed) {
            return;
        }

        const keyName = getBindingName(event.code);

        pressedKeys.delete(keyName);
    }

    canvas.addEventListener("keydown", onKeyDown);
    canvas.addEventListener("keyup", onKeyUp);
    canvas.addEventListener("blur", clearPressedKeys);
    canvas.addEventListener("pointerdown", focusCanvas);

    window.addEventListener("blur", clearPressedKeys);

    canvas.focus({ preventScroll: true });

    return {
        isKeyDown(keyName) {
            if (
                disposed ||
                document.activeElement !== canvas
            ) {
                return false;
            }

            return pressedKeys.has(
                normalizeBindingName(keyName));
        },

        dispose() {
            if (disposed) {
                return;
            }

            disposed = true;

            clearPressedKeys();

            canvas.removeEventListener("keydown", onKeyDown);
            canvas.removeEventListener("keyup", onKeyUp);
            canvas.removeEventListener("blur", clearPressedKeys);
            canvas.removeEventListener("pointerdown", focusCanvas);

            window.removeEventListener("blur", clearPressedKeys);

            if (changedTabIndex) {
                if (previousTabIndex === null) {
                    canvas.removeAttribute("tabindex");
                } else {
                    canvas.setAttribute(
                        "tabindex",
                        previousTabIndex);
                }
            }
        }
    };
}

export function isKeyDown(keyboard, keyName) {
    return keyboard.isKeyDown(keyName);
}

export function disposeKeyboard(keyboard) {
    keyboard.dispose();
}

export function createPointer(canvasElementId) {
    const canvas = document.getElementById(canvasElementId);

    if (!(canvas instanceof HTMLCanvasElement)) {
        throw new Error(
            `Canvas '${canvasElementId}' was not found.`);
    }

    const state = {
        disposed: false,

        positionX: 0,
        positionY: 0,
        hasPosition: false,

        pendingDeltaX: 0,
        pendingDeltaY: 0,

        frameDeltaX: 0,
        frameDeltaY: 0,

        pendingScroll: 0,
        frameScroll: 0,

        pressedButtons: new Set()
    };

    function updatePosition(event) {
        const rect = canvas.getBoundingClientRect();

        const scaleX = rect.width > 0
            ? canvas.clientWidth / rect.width
            : 1;

        const scaleY = rect.height > 0
            ? canvas.clientHeight / rect.height
            : 1;

        const x = (event.clientX - rect.left) * scaleX;
        const y = (event.clientY - rect.top) * scaleY;

        if (state.hasPosition) {
            state.pendingDeltaX += x - state.positionX;
            state.pendingDeltaY += y - state.positionY;
        }

        state.positionX = x;
        state.positionY = y;
        state.hasPosition = true;
    }

    function isMousePointer(event) {
        return event.pointerType === "mouse";
    }

    function onPointerMove(event) {
        if (state.disposed || !isMousePointer(event)) {
            return;
        }

        updatePosition(event);
    }

    function onPointerDown(event) {
        if (
            state.disposed ||
            !isMousePointer(event) ||
            !canvas.contains(event.target)
        ) {
            return;
        }

        updatePosition(event);
        state.pressedButtons.add(event.button);
    }

    function onPointerUp(event) {
        if (state.disposed || !isMousePointer(event)) {
            return;
        }

        updatePosition(event);
        state.pressedButtons.delete(event.button);
    }

    function onPointerCancel(event) {
        if (!isMousePointer(event)) {
            return;
        }

        state.pressedButtons.clear();
    }

    function onWheel(event) {
        if (state.disposed) {
            return;
        }

        let deltaY = event.deltaY;

        if (event.deltaMode === WheelEvent.DOM_DELTA_LINE) {
            deltaY *= 16;
        }
        else if (event.deltaMode === WheelEvent.DOM_DELTA_PAGE) {
            deltaY *= Math.max(canvas.clientHeight, 1);
        }

        // Один стандартный шаг колеса примерно равен 1.0.
        // Прокрутка вверх возвращает положительное значение.
        state.pendingScroll += -deltaY / 100;

        event.preventDefault();
    }

    function onContextMenu(event) {
        event.preventDefault();
    }

    function onWindowBlur() {
        state.pressedButtons.clear();

        state.pendingDeltaX = 0;
        state.pendingDeltaY = 0;

        state.frameDeltaX = 0;
        state.frameDeltaY = 0;

        state.pendingScroll = 0;
        state.frameScroll = 0;
    }

    state.dispose = () => {
        if (state.disposed) {
            return;
        }

        state.disposed = true;
        state.pressedButtons.clear();

        window.removeEventListener("pointermove", onPointerMove);
        window.removeEventListener("pointerup", onPointerUp);
        window.removeEventListener("pointercancel", onPointerCancel);
        window.removeEventListener("blur", onWindowBlur);

        canvas.removeEventListener("pointerdown", onPointerDown);
        canvas.removeEventListener("wheel", onWheel);
        canvas.removeEventListener("contextmenu", onContextMenu);
    };

    window.addEventListener("pointermove", onPointerMove);
    window.addEventListener("pointerup", onPointerUp);
    window.addEventListener("pointercancel", onPointerCancel);
    window.addEventListener("blur", onWindowBlur);

    canvas.addEventListener("pointerdown", onPointerDown);
    canvas.addEventListener("wheel", onWheel, { passive: false });
    canvas.addEventListener("contextmenu", onContextMenu);

    return state;
}

export function updatePointer(pointer) {
    if (!pointer || pointer.disposed) {
        throw new Error("Pointer is unavailable.");
    }

    pointer.frameDeltaX = pointer.pendingDeltaX;
    pointer.frameDeltaY = pointer.pendingDeltaY;
    pointer.frameScroll = pointer.pendingScroll;

    pointer.pendingDeltaX = 0;
    pointer.pendingDeltaY = 0;
    pointer.pendingScroll = 0;
}

export function getPointerPositionX(pointer) {
    return pointer.positionX;
}

export function getPointerPositionY(pointer) {
    return pointer.positionY;
}

export function getPointerRelativeDeltaX(pointer) {
    return pointer.frameDeltaX;
}

export function getPointerRelativeDeltaY(pointer) {
    return pointer.frameDeltaY;
}

export function getPointerScrollDelta(pointer) {
    return pointer.frameScroll;
}

export function isPointerButtonDown(pointer, button) {
    return !pointer.disposed &&
        pointer.pressedButtons.has(button);
}

export function disposePointer(pointer) {
    pointer?.dispose?.();
}