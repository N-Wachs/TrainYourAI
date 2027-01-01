const createWindow = (width, content) => `<div id="shade"><div id="window" role="dialog" aria-modal="true" aria-labelledby="title" style="width:${width}px">${content}</div></div>`;
const createStack = buttons => `<div class="stack">${buttons.map(([text, state], index) => `<button data-state="${state}"${index === 0 ? ' class="main"' : ""}>${text}</button>`).join("")}</div>`;
const createRow = buttons => `<div class="row">${buttons.map(([text, state, isMain]) => `<button data-state="${state}"${isMain ? ' class="main"' : ""}>${text}</button>`).join("")}</div>`;

// name, host, players, garage, has a password, other version
const LOBBIES = [
  ["Late night training", "Mika", 2, "Workshop", true],
  ["Bean factory", "Jo", 3, "Bigger garage", false],
  ["Beginners welcome", "Kim", 1, "Garage", false],
  ["To 1T and beyond", "Alex", 4, "Server room", false],
  ["Token hunters", "Mika", 2, "Bigger garage", true],
  ["Old friends", "Charlie", 1, "Garage", true, "1.5.1"],
];

const createLobbyLine = ([name, host, count, garage, isLocked, version]) => `<div class="line${version ? " other" : ""}">
  <b title="${name}">${name}${isLocked ? ICONS.lock : ""}</b><span>${host}</span><span>${count} of 4</span>
  ${version ? `<em>Has version ${version}</em>` : `<span>${garage}</span><button class="small" data-state="${isLocked ? "password" : "connecting"}"${count === 4 ? " disabled" : ""}>${count === 4 ? "Full" : "Join"}</button>`}</div>`;

const createLobbyList = (lobbies, search = "") => createWindow(980, `
  <div class="top"><h1 id="title">Multiplayer</h1><div><span>Playing as <b style="color:var(--text)">${PLAYERS.you.name}</b></span><button class="small" data-state="username">Change name</button></div></div>
  <div class="search"><input id="search" aria-label="Search for a lobby" placeholder="Search for a lobby" value="${search}" autocomplete="off"><button class="icon" aria-label="Refresh the list" title="Refresh" data-state="list">${ICONS.refresh}</button></div>
  <div class="table" id="lobbies">${createLobbyLines(lobbies)}</div>
  ${createRow([["Back", "pauseSolo"], ["Create lobby", "createOpen", true]])}`);

const createLobbyLines = lobbies => lobbies.length
  ? `<div class="line head"><span>Lobby</span><span>Host</span><span>Players</span><span>Garage</span></div>${lobbies.map(createLobbyLine).join("")}`
  : `<div class="empty"><b>No lobby found</b>Try another name or create your own lobby.</div>`;

const SAVES = [
  ["Garage with Mika", "Workshop, $48.6M, played yesterday"],
  ["Saturday group", "Garage, $1,240, played on 27 December"],
];

const createLobbyForm = isLocked => createWindow(980, `
  <h1 id="title">Create lobby</h1>
  <div class="columns">
    <div><h2>Which save game?</h2>
      <div class="saves">${SAVES.map(([name, text], index) => `<button class="save" aria-pressed="${index === 0}">${name}<small>${text}</small></button>`).join("")}
        <button class="save" aria-pressed="false">New game<small>Starts with an empty garage</small></button>
        <button class="save" aria-pressed="false">Copy of your solo game<small>Your solo game stays as it is</small></button></div>
      <div class="tools"><button class="small">Rename</button><button class="small" data-state="backup">Restore backup</button><button class="small" data-state="deleteSave">Delete</button></div>
    </div>
    <div class="fields">
      <label>Lobby name<input value="Late night training" maxlength="24"></label>
      <div class="switch" role="group" aria-label="Who can join"><button aria-pressed="${!isLocked}" data-state="createOpen">Open</button><button aria-pressed="${isLocked}" data-state="createLocked">With password</button></div>
      ${isLocked
        ? `<label>Password<input type="password" value="garage" maxlength="32"></label>`
        : `<div class="warning">Everyone can join an open lobby and buy, sell or delete everything in your garage.</div>`}
    </div>
  </div>
  ${createRow([["Back", "list"], ["Create lobby", "pauseHost", true]])}`);

const createPlayers = isHost => createWindow(560, `
  <h1 id="title">Players</h1><p>Late night training, 3 of 4</p>
  <div class="players">${["you", "mika", "toni"].map((id, index) => {
    const isLobbyHost = isHost ? index === 0 : index === 1;
    const notes = [index === 0 ? "You" : "", isLobbyHost ? "Host" : ""].filter(Boolean).join(", ");
    return `<div class="player" style="--color:${PLAYERS[id].color}"><i class="swatch"></i><b>${PLAYERS[id].name}</b><span>${notes}</span>${isHost && index > 0 ? `<button class="small" data-state="remove">Remove</button>` : ""}</div>`;
  }).join("")}<div class="player free">Free place</div></div>
  ${createStack([["Back", isHost ? "pauseHost" : "pauseGuest"]])}`);

const createMessage = (title, text, buttons, width = 560) => createWindow(width, `<h1 id="title">${title}</h1><p>${text}</p>${createStack(buttons)}`);
