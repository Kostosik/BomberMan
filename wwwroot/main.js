import { dotnet } from "./_framework/dotnet.js";

const startButton = document.getElementById("start-button");
const stopButton = document.getElementById("stop-button");
const statusElement = document.getElementById("status");
const errorOutput = document.getElementById("error-output");
const startMatchButton =
    document.getElementById("start-match-button");

let browserEntryPoint = null;
let runtimePromise = null;
let arenaTextureLoaded = false;
let animationFrameId = 0;
let running = false;
let previousTimestamp = null;
let players34TextureLoaded = false;
function setStatus(value) {
    statusElement.textContent = value;
}

function showError(error) {
    console.error(error);

    errorOutput.hidden = false;
    errorOutput.textContent = error?.stack ?? String(error);

    setStatus("Error");
}

function getNetworkUrl() {
    const scheme =
        location.protocol === "https:" ? "wss" : "ws";

    return `${scheme}://${location.hostname}:8080/network`;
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

async function loadTexture(url, registerTexture, textureName) {
    const response = await fetch(url);

    if (!response.ok) {
        throw new Error(
            `Failed to load ${textureName} texture: ${response.status}`);
    }

    const blob = await response.blob();
    const bitmap = await createImageBitmap(blob);

    try {
        const canvas = document.createElement("canvas");

        canvas.width = bitmap.width;
        canvas.height = bitmap.height;

        const context = canvas.getContext(
            "2d",
            { willReadFrequently: true });

        if (!context) {
            throw new Error(
                `Could not create 2D canvas for ${textureName}.`);
        }

        context.drawImage(bitmap, 0, 0);

        const pixels = context.getImageData(
            0,
            0,
            bitmap.width,
            bitmap.height).data;

        let binary = "";
        const chunkSize = 0x4000;

        for (let offset = 0; offset < pixels.length; offset += chunkSize) {
            const chunk = pixels.subarray(
                offset,
                offset + chunkSize);

            binary += String.fromCharCode(...chunk);
        }

        registerTexture(
            bitmap.width,
            bitmap.height,
            btoa(binary));
    }
    finally {
        bitmap.close();
    }
}

async function loadArenaTexture(entryPoint) {
    if (arenaTextureLoaded) {
        return;
    }

    await loadTexture(
        "./Assets/Textures/Arena/arena.png",
        (width, height, rgba) =>
            entryPoint.RegisterArenaTexture(width, height, rgba),
        "arena");

    arenaTextureLoaded = true;
}

async function loadPlayers34Texture(entryPoint) {
    if (players34TextureLoaded) {
        return;
    }

    await loadTexture(
        "./Assets/Textures/Players/players_3_4_atlas.png",
        (width, height, rgba) =>
            entryPoint.RegisterPlayers34Texture(width, height, rgba),
        "players 3-4");

    players34TextureLoaded = true;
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
    startMatchButton.disabled = true;
    startButton.disabled = false;
    stopButton.disabled = true;

    if (errorOutput.hidden) {
        setStatus("Stopped");
    }
}
startMatchButton.addEventListener("click", () => {
    try {
        browserEntryPoint.RequestMatchStart();
        setStatus("Match start requested");
    }
    catch (error) {
        showError(error);
    }
});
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
        startMatchButton.disabled =
            !browserEntryPoint.IsNetworkConnected();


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

        await loadArenaTexture(browserEntryPoint);
        await loadPlayers34Texture(browserEntryPoint);

        await browserEntryPoint.StartAsync(getNetworkUrl());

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
