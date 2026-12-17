import { dotnet } from "./_framework/dotnet.js";

const startButton = document.getElementById("start-button");
const stopButton = document.getElementById("stop-button");
const statusElement = document.getElementById("status");
const errorOutput = document.getElementById("error-output");

let browserEntryPoint = null;
let runtimePromise = null;

let animationFrameId = 0;
let running = false;
let previousTimestamp = null;

function setStatus(value) {
    statusElement.textContent = value;
}

function showError(error) {
    console.error(error);

    errorOutput.hidden = false;
    errorOutput.textContent = error?.stack ?? String(error);

    setStatus("Error");
}

function clearError() {
    errorOutput.hidden = true;
    errorOutput.textContent = "";
}

async function getBrowserEntryPoint() {
    if (!runtimePromise) {
        runtimePromise = (async () => {
            const runtime = await dotnet.create();
            const config = runtime.getConfig();

            const assemblyExports =
                await runtime.getAssemblyExports(
                    config.mainAssemblyName);

            return assemblyExports.GameProject
                .Browser.BrowserEntryPoint;
        })();
    }

    return runtimePromise;
}

function stopAnimationLoop() {
    running = false;
    previousTimestamp = null;

    if (animationFrameId !== 0) {
        cancelAnimationFrame(animationFrameId);
        animationFrameId = 0;
    }
}

function stopGame() {
    stopAnimationLoop();

    try {
        browserEntryPoint?.Stop();
    }
    catch (error) {
        showError(error);
    }

    startButton.disabled = false;
    stopButton.disabled = true;

    if (errorOutput.hidden) {
        setStatus("Stopped");
    }
}

function frame(timestamp) {
    animationFrameId = 0;

    if (!running) {
        return;
    }

    const deltaSeconds = previousTimestamp === null
        ? 0
        : (timestamp - previousTimestamp) / 1000;

    previousTimestamp = timestamp;

    try {
        const keepRunning =
            browserEntryPoint.Frame(deltaSeconds);

        if (!keepRunning) {
            stopGame();
            return;
        }
    }
    catch (error) {
        stopAnimationLoop();

        try {
            browserEntryPoint?.Stop();
        }
        catch {
            // Preserve the original frame error.
        }

        startButton.disabled = false;
        stopButton.disabled = true;

        showError(error);
        return;
    }

    animationFrameId = requestAnimationFrame(frame);
}

async function startGame() {
    startButton.disabled = true;
    clearError();
    setStatus("Starting...");

    try {
        browserEntryPoint ??=
            await getBrowserEntryPoint();

        await browserEntryPoint.StartAsync();

        previousTimestamp = null;
        running = true;

        stopButton.disabled = false;
        setStatus("Running");

        animationFrameId = requestAnimationFrame(frame);
    }
    catch (error) {
        running = false;

        startButton.disabled = false;
        stopButton.disabled = true;

        showError(error);
    }
}

startButton.addEventListener("click", startGame);
stopButton.addEventListener("click", stopGame);

window.addEventListener("pagehide", stopGame);
