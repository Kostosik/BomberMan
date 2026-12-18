import { dotnet } from "./_framework/dotnet.js";

const startButton = document.getElementById("start-button");
const stopButton = document.getElementById("stop-button");
const statusElement = document.getElementById("status");
const errorOutput = document.getElementById("error-output");
const startMatchButton =
    document.getElementById("start-match-button");
const gameHud = document.getElementById("game-hud");
const hudPlayer = document.getElementById("hud-player");
const hudBombs = document.getElementById("hud-bombs");
const hudRadius = document.getElementById("hud-radius");
const hudThrow = document.getElementById("hud-throw");
const lobbyConnectionStatus =
    document.getElementById("lobby-connection-status");

const lobbyPlayerCount =
    document.getElementById("lobby-player-count");

const lobbyPlayerList =
    document.getElementById("lobby-player-list");

const lobbyMatchStatus =
    document.getElementById("lobby-match-status");

const lobbyDiagnostic =
    document.getElementById("lobby-diagnostic");

let lastLobbyUiUpdate = -Infinity;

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

const reconnectTokenStorageKey =
    "bomberman.reconnect-token.v1";

function getSavedReconnectToken() {
    try {
        return localStorage.getItem(reconnectTokenStorageKey) ?? "";
    }
    catch {
        return "";
    }
}

function synchronizeReconnectToken(state) {
    try {
        if (state.shouldClearReconnectToken) {
            localStorage.removeItem(reconnectTokenStorageKey);
            return;
        }

        if (typeof state.reconnectToken === "string" &&
            state.reconnectToken.length > 0) {
            localStorage.setItem(
                reconnectTokenStorageKey,
                state.reconnectToken);
        }
    }
    catch (error) {
        console.warn("Could not persist reconnect token.", error);
    }
}

function updateGameHud() {
    if (!browserEntryPoint) {
        gameHud.hidden = true;
        return;
    }

    const state = JSON.parse(
        browserEntryPoint.GetMatchHudStateJson());

    if (!state.isMatchRunning || !state.player) {
        gameHud.hidden = true;
        return;
    }

    const player = state.player;

    gameHud.hidden = false;

    hudPlayer.textContent =
        `PLAYER ${player.playerNumber}`;

    hudBombs.textContent =
        `+${player.extraBombs}`;

    hudRadius.textContent =
        `+${player.extraBlastRadius}`;

    hudThrow.textContent =
        player.canThrowBomb
            ? "READY [E]"
            : "LOCKED";

    hudThrow.classList.toggle(
        "ready",
        player.canThrowBomb);

    hudThrow.classList.toggle(
        "locked",
        !player.canThrowBomb);
}

function updateLobbyUi() {
    const state = browserEntryPoint
        ? JSON.parse(browserEntryPoint.GetLobbyStateJson())
        : {
            connectionStatus: "Stopped",
            connectionFailureReason: null,
            isConnected: false,
            localPlayerId: 0,
            lobby: null
        };
    synchronizeReconnectToken(state);
    const lobby = state.lobby;

    lobbyConnectionStatus.textContent =
        state.connectionStatus;

    if (state.connectionFailureReason) {
        lobbyDiagnostic.textContent =
            `Connection error: ${state.connectionFailureReason}`;
    }
    else if (!state.isConnected) {
        lobbyDiagnostic.textContent =
            "Waiting for server connection.";
    }
    else if (!lobby) {
        lobbyDiagnostic.textContent =
            "Connected. Waiting for lobby state.";
    }
    else {
        lobbyDiagnostic.textContent =
            `Lobby update: ${lobby.sequence}`;
    }

    const maxPlayers = lobby?.maxPlayers ?? 4;
    const players = new Map(
        (lobby?.players ?? [])
            .map(player => [player.playerId, player]));

    lobbyPlayerList.replaceChildren();

    let connectedCount = 0;

    for (let playerId = 1; playerId <= maxPlayers; playerId++) {
        const player = players.get(playerId);

        if (player?.isConnected) {
            connectedCount++;
        }

        const slot = document.createElement("li");

        const playerName = document.createElement("span");
        playerName.className = "player-name";
        playerName.textContent =
            `Player ${playerId}` +
            (state.localPlayerId === playerId ? " (You)" : "");

        const playerStatus = document.createElement("span");
        playerStatus.className = "player-state";

        if (!player) {
            slot.className = "player-slot empty";
            playerStatus.textContent = "Empty";
        }
        else if (player.isConnected) {
            slot.className = "player-slot connected";
            playerStatus.textContent = "Connected";
        }
        else {
            slot.className = "player-slot disconnected";
            playerStatus.textContent = "Disconnected";
        }

        slot.append(playerName, playerStatus);
        lobbyPlayerList.append(slot);
    }

    lobbyPlayerCount.textContent =
        `${connectedCount}/${maxPlayers}`;

    lobbyMatchStatus.textContent =
        !lobby
            ? "Waiting for server"
            : lobby.isMatchLocked
                ? "In progress"
                : "Waiting for players";

    startMatchButton.disabled =
        !state.isConnected ||
        !lobby ||
        lobby.isMatchLocked ||
        connectedCount < 2;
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
    gameHud.hidden = true;
    try {
        browserEntryPoint?.Stop();
        updateLobbyUi();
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
        startMatchButton.disabled = true;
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

        if (timestamp - lastLobbyUiUpdate >= 250) {
            updateLobbyUi();
            updateGameHud();

            lastLobbyUiUpdate = timestamp;
        }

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

        const reconnectToken = getSavedReconnectToken();

        await browserEntryPoint.StartAsync(
            getNetworkUrl(),
            reconnectToken);
        updateLobbyUi();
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
