const inRoom = [
  { player: "mika", x: 655, feet: 705, look: null },
  { player: "toni", x: 985, feet: 690, look: -1, carries: true },
  { player: "sam", x: 1330, feet: 815, look: -1 },
];
const busyRoom = [
  { player: "mika", x: 655, feet: 705, look: null, icon: "screwdriver" },
  { player: "toni", x: 1010, feet: 672, look: null, icon: "monitor" },
  { player: "sam", x: 1330, feet: 815, look: 0, icon: "pause" },
];
const { you, mika, toni, sam } = PLAYERS;
const overRoom = content => createGarage({ isOnline: false }).replace(/<div class="goal">[\s\S]*/, "") + content;
const overLobby = content => createGarage({ beans: inRoom }) + content;

// Name of the state: group and text in the draft bar, content.
const STATES = {
  room: ["Garage", "Together in the room", () => createGarage({ beans: inRoom, outlines: [["whitePc", mika.color], ["darkPc", sam.color]], toasts: [[toni.color, "Toni joined"]] })],
  busy: ["Garage", "Icons", () => createGarage({ beans: busyRoom })],
  look: ["Garage", "Outline, only you", () => createGarage({ picture: "pc", outlineWidth: 5, outlines: [["nearPc", "#fff"]], hints: [["E", "Open PC 2"], ["F", "Switch off"]] })],
  lookTwo: ["Garage", "You and Sam", () => createGarage({ picture: "pc", outlineWidth: 5, outlines: [["nearPc", "#fff", sam.color]], hints: [["E", "Open PC 2"], ["F", "Switch off"]] })],
  lookAll: ["Garage", "All four", () => createGarage({ picture: "pc", outlineWidth: 5, outlines: [["nearPc", "#fff", mika.color, toni.color, sam.color]], hints: [["E", "Open PC 2"], ["F", "Switch off"]] })],

  tokenizer: ["PC", "Same page", () => createMonitor({ picture: "tokenizer_hunt", cursors: [["mika", 730, 330, true], ["toni", 560, 640, true]], present: { Tokenizer: ["mika", "toni"], Shop: ["sam"] } })],
  rating: ["PC", "Rating together", () => createMonitor({ picture: "training_run-one", cursors: [["mika", 300, 430, true], ["toni", 620, 480, true], ["sam", 960, 400, true]], present: { Training: ["mika", "toni", "sam"] } })],
  shop: ["PC", "Something else selected", () => createMonitor({ picture: "shop_pc-gpu", cursors: [["mika", 590, 320, true], ["sam", 960, 560, false]], present: { Shop: ["mika", "sam"], Machines: ["toni"] } })],

  pauseSolo: ["Menu", "Solo", () => overRoom(createWindow(400, `<h1 id="title">Paused</h1>${createStack([["Continue", "room"], ["Multiplayer", "list"], ["Settings", "pauseSolo"], ["What's new", "pauseSolo"], ["New game", "pauseSolo"], ["Save and quit", "pauseSolo"]])}`))],
  pauseHost: ["Menu", "Host", () => overLobby(createWindow(400, `<h1 id="title">Late night training</h1><p>The game continues.</p>${createStack([["Continue", "room"], ["Players", "playersHost"], ["Settings", "pauseHost"], ["What's new", "pauseHost"], ["Close lobby", "closeLobby"], ["Save and quit", "pauseHost"]])}`))],
  pauseGuest: ["Menu", "Guest", () => overLobby(createWindow(400, `<h1 id="title">Late night training</h1><p>The game continues.</p>${createStack([["Continue", "room"], ["Players", "playersGuest"], ["Settings", "pauseGuest"], ["What's new", "pauseGuest"], ["Leave lobby", "pauseSolo"], ["Quit", "pauseGuest"]])}`))],
  playersHost: ["Menu", "Players, host", () => createGarage({ beans: inRoom.slice(0, 2) }) + createPlayers(true)],
  playersGuest: ["Menu", "Players, guest", () => createGarage({ beans: inRoom.slice(0, 2) }) + createPlayers(false)],

  notice: ["Lobby", "First time", () => overRoom(createMessage("Play online", "Multiplayer runs through Epic Online Services. Epic receives your IP address and an anonymous ID of this PC for it. You do not need an Epic account. Other players only see your username.", [["Agree and continue", "username"], ["Back", "pauseSolo"]]))],
  username: ["Lobby", "Username", () => overRoom(createWindow(480, `<h1 id="title">Your username</h1><p>The other players see this name. Several players can have the same one.</p><div class="stack"><label>Username, 2 to 16 characters<input value="Robin" maxlength="16" autocomplete="off"></label></div>${createRow([["Back", "pauseSolo"], ["Continue", "list", true]])}`))],
  list: ["Lobby", "List", () => overRoom(createLobbyList(LOBBIES))],
  listEmpty: ["Lobby", "Nothing found", () => overRoom(createLobbyList([], "garage club"))],
  createOpen: ["Lobby", "Create, open", () => overRoom(createLobbyForm(false))],
  createLocked: ["Lobby", "Create, password", () => overRoom(createLobbyForm(true))],
  password: ["Lobby", "Join, password", () => overRoom(createWindow(480, `<h1 id="title">Late night training</h1><p>This lobby needs a password.</p><div class="stack"><label>Password<input type="password" autocomplete="off"></label></div>${createRow([["Back", "list"], ["Join", "wrong", true]])}`))],
  wrong: ["Lobby", "Wrong password", () => overRoom(createWindow(480, `<h1 id="title">Late night training</h1><p>This lobby needs a password.</p><div class="stack"><label>Password<input type="password" value="workshop" autocomplete="off"></label></div><p class="problem">Wrong password. 2 attempts left.</p>${createRow([["Back", "list"], ["Join", "connecting", true]])}`))],
  connecting: ["Lobby", "Connecting", () => overRoom(createWindow(480, `<h1 id="title">Joining Late night training</h1><div class="spinner"></div><div class="stack"><button data-state="list">Cancel</button></div>`))],

  remove: ["Messages", "Remove a player", () => overLobby(createMessage("Remove Mika?", "Mika cannot come back into this lobby.", [["Keep", "playersHost"], ["Remove", "playersHost"]], 460))],
  closeLobby: ["Messages", "Close lobby", () => overLobby(createMessage("Close the lobby?", "The game is saved. The other players return to their own games.", [["Keep playing", "room"], ["Close lobby", "pauseSolo"]], 460))],
  removed: ["Messages", "You were removed", () => overRoom(createMessage("The host has removed you", "You are back in your own garage.", [["Continue", "pauseSolo"], ["Other lobbies", "list"]]))],
  ended: ["Messages", "Host has left", () => overRoom(createMessage("The lobby is closed", "Mika has ended the game. You are back in your own garage.", [["Continue", "pauseSolo"], ["Other lobbies", "list"]]))],
  lost: ["Messages", "Connection lost", () => overRoom(createMessage("Connection lost", "The lobby cannot be reached any more. You are back in your own garage.", [["Join again", "connecting"], ["Continue alone", "pauseSolo"]]))],
  offline: ["Messages", "No internet", () => overRoom(createMessage("Multiplayer is not available", "Epic Online Services cannot be reached. Check your internet connection. You can keep playing alone.", [["Try again", "list"], ["Back", "pauseSolo"]]))],
  backup: ["Messages", "Restore backup", () => overRoom(createMessage("Go back to the backup?", "Garage with Mika returns to 30 December, 21:14, before the lobby was last opened. Everything after that is lost.", [["Keep the current game", "createOpen"], ["Go back", "createOpen"]]))],
  deleteSave: ["Messages", "Delete save game", () => overRoom(createMessage("Delete Garage with Mika?", "The save game and its backup will be gone. This cannot be undone.", [["Keep", "createOpen"], ["Delete", "createOpen"]], 480))],
};

function show(name) {
  const screen = document.getElementById("screen");
  screen.classList.remove("monitor");
  screen.innerHTML = STATES[name][2]();
  location.replace("#" + name);
  document.querySelectorAll("#states button").forEach(button => button.setAttribute("aria-pressed", button.dataset.state === name));
  moveCursors();
}

function fitScreen() {
  const stage = document.getElementById("stage");
  const scale = Math.min(stage.clientWidth / 1600, stage.clientHeight / 900);
  document.getElementById("screen").style.transform = `translate(${(stage.clientWidth - 1600 * scale) / 2}px, ${(stage.clientHeight - 900 * scale) / 2}px) scale(${scale})`;
}

const groups = [...new Set(Object.values(STATES).map(([group]) => group))];
document.getElementById("states").innerHTML = groups.map(group => `<div><span>${group}</span>${Object.entries(STATES)
  .filter(([, state]) => state[0] === group)
  .map(([name, state]) => `<button data-state="${name}">${state[1]}</button>`).join("")}</div>`).join("");
document.addEventListener("click", event => {
  const save = event.target.closest(".save");
  if (save) {
    document.querySelectorAll(".save").forEach(other => other.setAttribute("aria-pressed", other === save));
    document.querySelectorAll(".tools button").forEach(button => button.disabled = [...save.parentNode.children].indexOf(save) >= SAVES.length);
    return;
  }

  const button = event.target.closest("[data-state]");
  if (button) {
    show(button.dataset.state);
  }
});
document.addEventListener("input", event => {
  if (event.target.id === "search") {
    const text = event.target.value.trim().toLowerCase();
    document.getElementById("lobbies").innerHTML = createLobbyLines(LOBBIES.filter(([name]) => name.toLowerCase().includes(text)));
  }
});
window.addEventListener("resize", fitScreen);
fitScreen();
show(STATES[location.hash.slice(1)] ? location.hash.slice(1) : "room");
