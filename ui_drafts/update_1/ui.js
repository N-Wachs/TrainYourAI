// Shared by all drafts: numbers, the fit text, rules for the example data, live values, clicks.
let state, page, draft;

// ---------- numbers, the same as NumberTexts in the game ----------
const cut = (value, decimals) => (Math.floor(value * 10 ** decimals + 1e-6) / 10 ** decimals).toFixed(decimals);
function parameters(value) {
  if (value < 1e5) return Math.floor(value).toLocaleString("en-US");
  const suffixes = ["K", "M", "B", "T"];
  let index = -1;
  while (value >= 1000 && index < 3) { value /= 1000; index++; }
  return cut(value, index === 0 ? 1 : 2).replace(/\.?0+$/, "") + suffixes[index];
}
function memory(value) {
  const units = ["KB", "MB", "GB", "TB", "PB"];
  let unit = 0;
  while (value >= 999.5 && unit < 4) { value /= 1000; unit++; }
  const text = value.toFixed(value >= 99.95 ? 0 : value >= 9.995 ? 1 : 2);
  return (text.includes(".") ? text.replace(/\.?0+$/, "") : text) + " " + units[unit];
}
const money = value => "$" + (value < 1000 ? value.toFixed(2) : value < 1e6 ? Math.floor(value).toLocaleString("en-US") : parameters(value));
const price = value => money(value).replace(".00", "");
const watts = value => Math.round(value).toLocaleString("en-US") + " W";
const percent = share => Math.round(share * 100) + " %";
const clamp = (value, from, to) => Math.min(to, Math.max(from, value));
const many = (count, name) => `${count.toLocaleString("en-US")} ${name}${count === 1 ? "" : "s"}`;
const escapeText = text => String(text).replace(/[&<>"]/g, letter => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[letter]);

// ---------- machines and models ----------
const getKind = id => KINDS.find(kind => kind.id === id);
const getModel = id => state.models.find(entry => entry.id === id);
const getTokenizer = id => state.tokenizers.find(entry => entry.id === id);
const getStage = value => (STAGES.filter(stage => stage[1] <= value).pop() || STAGES[0])[0];
function getMachineName(entry) {
  return `${entry.form === "server" ? "Server" : "PC"} ${state.machines.filter(other => other.form === entry.form).indexOf(entry) + 1}`;
}

/** The only place that makes the fit text. status: "fits", "ram" or "no". */
function getFit(size, entry) {
  const needsRam = size > entry.vram * 1.0001, fits = entry.vram > 0 && size <= (entry.vram + entry.ram) * 1.0001;
  const status = !fits ? "no" : needsRam ? "ram" : "fits";
  const result = { fits: "Fits", ram: "Fits, but slower", no: "Does not fit" }[status];
  return { status, needsRam, result, text: `Needs ${memory(size)}. ${getMachineName(entry)} has ${memory(entry.vram)} VRAM${needsRam ? ` + ${memory(entry.ram)} RAM` : ""}. ${result}` };
}
const FIT_COLORS = { fits: "good", ram: "gold", no: "bad" };
const fitLine = (size, entry) => { const fit = getFit(size, entry); return `<p class="fit ${FIT_COLORS[fit.status]}">${fit.text}</p>`; };

const getSlowness = (size, entry) => 1 + 4 * clamp(1 - entry.vram / size, 0, 1);
const getSpeed = (size, entry) => entry.vram > 0 && size > 0 ? Math.min(999, 34 * (entry.speed ?? 1) * entry.vram / (size * getSlowness(size, entry))) : 0;
const getAttemptSeconds = (entry, machineEntry) => clamp(1000 / Math.max(1, getSpeed(entry.parameters, machineEntry)), 10, 60);
const getChance = entry => clamp(0.8 - 0.15 * Math.log10(Math.max(...state.models.map(other => other.parameters)) / entry.parameters), 0.2, 0.8);
const getAccuracy = entry => clamp((0.3 + 0.6 * entry.quality) * (state.run ? clamp(1 + 0.15 * Math.log10(entry.parameters / state.run.parameters), 0.6, 1.1) : 1), 0.2, 0.95);

/** How long a model reads the question and all answers, the same as GetRsiReadingSeconds in the game. */
const getReadingSeconds = (entry, machineEntry) => clamp(1100 / Math.max(0.01, getSpeed(entry.parameters, machineEntry) * getUses(state.tokenizers[0]).letters * 12), 0.1, 20);
const getReadingText = (entry, machineEntry) => { const seconds = getReadingSeconds(entry, machineEntry); return `one set of answers in about ${seconds < 9.95 ? cut(seconds + 0.05, 1).replace(".0", "") : Math.round(seconds)} s`; };
/** Reading, then it waits until the trained model has written new answers. */
const getRoundSeconds = (job, machineEntry) => getReadingSeconds(getModel(job.modelId), machineEntry) + 3;

/** "3 of 8 parts missing" or "Power unit and GPU module missing". */
function getMissingText(entry) {
  if (entry.form === "pc") return `${entry.missing} of 8 parts missing`;
  if (!entry.missing) return "";
  const names = getMissingKinds(entry), last = names.pop(), text = names.length ? `${names.join(", ")} and ${last}` : last;
  return `${text[0].toUpperCase()}${text.slice(1)} missing`;
}

const JOBS = { free: ["Free", "good"], training: ["Training", "accent"], rsi: ["RSI", "gold"], search: ["Token search", "teal"], off: ["Switched off", "soft"], empty: ["Not complete", "soft"] };
/** What a machine shows: free, training, rsi, search, off or empty. */
const getStatus = entry => entry.missing ? "empty" : !entry.isOn ? "off" : entry.job.type;
const badge = entry => { const [name, color] = JOBS[getStatus(entry)]; return `<span class="badge ${color}">${name}</span>`; };

/** The chosen focuses that the running model has. Without a choice all of them. */
const getUsedFocuses = job => state.run ? state.run.focuses.filter(focus => !job.focuses.length || job.focuses.includes(focus)) : [];
function getFocusText(job) {
  if (!state.run) return "Waits for the next training";
  if (!getUsedFocuses(job).length) return "Waits for a model with its focuses";
  return `Practises ${job.focus || getUsedFocuses(job)[0]}`;
}
const isTokenizerFull = tokenizer => tokenizer.tokens.length >= state.limit;
const isSearchPaused = job => isTokenizerFull(getTokenizer(job.tokenizerId)) && !getUses(getTokenizer(job.tokenizerId)).useless;

// ---------- tokenizer rules ----------
/** Cuts the texts into tokens, the longest one first. */
function split(word, tokens, longest) {
  const parts = [];
  for (let from = 0; from < word.length;) {
    let length = Math.min(longest, word.length - from);
    while (length > 1 && !tokens.has(word.substr(from, length))) length--;
    parts.push(word.substr(from, length));
    from += length;
  }
  return parts;
}
const usesOf = new Map();
/** How often every token is used in the texts, and the letters per token. */
function getUses(tokenizer) {
  const key = tokenizer.tokens.length + tokenizer.tokens[tokenizer.tokens.length - 1], known = usesOf.get(tokenizer);
  if (known && known.key === key) return known;
  const tokens = new Set(tokenizer.tokens), longest = Math.max(1, ...tokenizer.tokens.map(token => token.length)), counts = new Map();
  let letters = 0, parts = 0;
  for (const word of WORDS) for (const part of split(word, tokens, longest)) { counts.set(part, (counts.get(part) || 0) + 1); letters += part.length; parts++; }
  const result = { key, counts, letters: letters / parts, useless: tokenizer.tokens.filter(token => !counts.has(token)).length };
  usesOf.set(tokenizer, result);
  return result;
}
const TOKEN_COLORS = ["#f0b9a0", "#a9d3c5", "#e8d38c", "#b9c4ea", "#dcb3d4", "#bcd79a"];
function getTokenColor(token) {
  let hash = 7;
  for (const letter of token) hash = (Math.imul(hash, 31) + letter.charCodeAt(0)) >>> 0;
  return TOKEN_COLORS[hash % 6];
}
const tokenChip = token => `<span class="token" style="background:${getTokenColor(token)}">${escapeText(token)}</span>`;

// ---------- live values: only these change between two clicks ----------
let liveParts = [];
/** A text that is brought up to date all the time. */
const live = (getText, style = "") => `<span class="${style}" data-live="${liveParts.push(element => { const text = getText(); if (element.textContent !== text) element.textContent = text; }) - 1}">${escapeText(getText())}</span>`;
/** A bar, getShare returns 0 to 1. */
const bar = (getShare, color = "") => `<span class="bar ${color}"><span data-live="${liveParts.push(element => element.style.width = clamp(getShare(), 0, 1) * 100 + "%") - 1}" style="width:${clamp(getShare(), 0, 1) * 100}%"></span></span>`;
const updateLive = () => document.querySelectorAll("[data-live]").forEach(element => liveParts[element.dataset.live](element));

const button = (text, action, argument = "", style = "", isDisabled = false, tip = "") =>
  `<button class="${style}" data-do="${action}" data-argument="${escapeText(argument)}" ${isDisabled ? "disabled" : ""} ${tip ? `data-tip="${escapeText(tip)}"` : ""}>${text}</button>`;
const tipText = (text, tip, style = "") => `<span class="tip ${style}" data-tip="${escapeText(tip)}">${text}</span>`;
const dot = kind => `<i class="dot" style="background:${getKind(kind).color}"></i>`;

// ---------- frame: status, dock, next goal ----------
const PAGES = ["Training", "Machines", "Tokenizer", "Models", "Market", "Chat", "Shop"];
const pages = {}, actions = {};

function render() {
  liveParts = [];
  const screen = document.getElementById("screen"), focused = document.activeElement?.id, scrolls = Object.fromEntries([...screen.querySelectorAll("[data-scroll]")].map(element => [element.dataset.scroll, element.scrollTop]));
  if (page.name === "Hud") { screen.innerHTML = pages.Hud(); return; }
  const isHot = state.temperature > 32, isFull = state.watts / state.fuse > 0.95;
  screen.innerHTML = `
    <header id="status">
      <div style="left:30px"><small>Money</small><b class="good">${money(state.money)}</b><i>+${money(state.income)} /s</i></div>
      <div style="left:374px"><small>${tipText("Best model", "The biggest model you have trained well. Bigger ones unlock new hardware, texts and places.")}</small><b>${state.best ? parameters(state.best) : "none yet"}</b><i>${state.best ? getStage(state.best) : ""}</i></div>
      <div class="meter" style="left:688px"><small>${tipText("Power", `${watts(state.watts)} of ${watts(state.fuse)}. Above the limit the fuse trips.`)}</small><b>${watts(state.watts)}</b>${bar(() => state.watts / state.fuse, isFull ? "bad" : "")}</div>
      <div class="meter" style="left:962px"><small>${tipText("Garage", "When the garage is too hot, the AI answers slower, at most by half.")}</small><b>${state.temperature} °C</b>${bar(() => (state.temperature - 19) / 13, isHot ? "bad" : "")}</div>
    </header>
    <nav id="dock">${PAGES.map(name => `<button class="${name === page.name ? "on" : ""}" data-do="openPage" data-argument="${name}">${getIcon(name)}${name}</button>`).join("")}</nav>
    <main id="page">${pages[page.name]?.() ?? `<div class="panel center"><p>This page does not change in this draft.</p></div>`}</main>
    <footer id="strip">Next: <b>${state.goal}</b></footer><div id="tip"></div>`;
  screen.querySelectorAll("[data-scroll]").forEach(element => element.scrollTop = scrolls[element.dataset.scroll] || 0);
  afterRender.forEach(action => action());
  if (focused) document.getElementById(focused)?.focus();
}
const afterRender = [];

actions.openPage = name => { page = { name }; render(); };
