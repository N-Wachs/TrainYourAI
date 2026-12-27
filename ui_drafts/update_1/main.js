// The bar outside of the interface: drafts and their states. Also time, clicks and tips.
const DRAFTS = { machines: MACHINE_STATES, training: TRAINING_STATES, tokenizer: TOKENIZER_STATES, shop: SHOP_STATES, hud: HUD_STATES };
const DRAFT_NAMES = { machines: "1 Machines", training: "2 Training", tokenizer: "3 Tokenizer", shop: "4 Shop", hud: "5 Line at a machine" };

/** Address: index.html#machines/late, optional /light and /picture (only the interface, for screenshots). */
function open() {
  const [name = "machines", id, ...options] = location.hash.slice(1).split("/");
  draft = { name: DRAFTS[name] ? name : "machines", options };
  const list = DRAFTS[draft.name], chosen = list.find(entry => entry.id === id) || list[0];
  draft.id = chosen.id;
  document.body.classList.toggle("picture", options.includes("picture"));
  document.getElementById("screen").className = options.includes("light") ? "light" : "dark";
  document.getElementById("look").textContent = options.includes("light") ? "Dark" : "Light";
  document.getElementById("drafts").innerHTML = Object.keys(DRAFTS).map(key => `<button class="${key === draft.name ? "on" : ""}" data-go="${key}">${DRAFT_NAMES[key]}</button>`).join("");
  document.getElementById("states").innerHTML = `<select>${list.map(entry => `<option value="${entry.id}" ${entry === chosen ? "selected" : ""}>${entry.name}</option>`).join("")}</select>`;
  chosen.setup();
  document.getElementById("screen").innerHTML = "";
  render();
  fit();
}
const go = (name, id, isLight) => location.hash = [name, id, ...(isLight ? ["light"] : [])].join("/");
const isLight = () => document.getElementById("screen").classList.contains("light");

function fit() {
  const isPicture = document.body.classList.contains("picture"), top = isPicture ? 0 : 52, scale = isPicture ? 1 : Math.min(innerWidth / 1600, (innerHeight - top) / 900);
  document.getElementById("screen").style.transform = `scale(${scale})`;
  document.getElementById("stage").style.cssText = `width:${1600 * scale}px;height:${900 * scale}px;margin:${isPicture ? 0 : Math.max(0, (innerHeight - top - 900 * scale) / 2)}px auto 0`;
}
addEventListener("resize", fit);
addEventListener("hashchange", open);
document.getElementById("tools").addEventListener("click", event => {
  if (event.target.dataset.go) go(event.target.dataset.go, DRAFTS[event.target.dataset.go][0].id, isLight());
  if (event.target.id === "look") go(draft.name, draft.id, !isLight());
});
document.getElementById("states").addEventListener("change", event => go(draft.name, event.target.value, isLight()));

// Like in the game, a button reacts as soon as the mouse button goes down.
const screenElement = document.getElementById("screen");
let isDragging = false, sure = null;
screenElement.addEventListener("pointerdown", event => {
  isDragging = event.target.matches("input[type=range]");
  const element = event.target.closest("[data-do]");
  if (!element || element.disabled || event.button !== 0) return;
  if (element.dataset.sure && sure !== element.dataset.sure + element.dataset.argument) {
    sure = element.dataset.sure + element.dataset.argument;
    element.textContent = element.dataset.sure;
    setTimeout(() => { if (sure) { sure = null; render(); } }, 3000);
    return;
  }
  sure = null;
  actions[element.dataset.do](element.dataset.argument, element);
});
addEventListener("pointerup", () => { if (isDragging) { isDragging = false; render(); } });
screenElement.addEventListener("input", event => actions[event.target.dataset.input]?.(event.target.value, event.target));
screenElement.addEventListener("keydown", event => { if (event.key === "Enter" && event.target.dataset.do) actions[event.target.dataset.do](event.target.dataset.argument, event.target); });
screenElement.addEventListener("pointerover", event => {
  const tip = document.getElementById("tip"), element = event.target.closest("[data-tip]");
  if (!tip) return;
  tip.style.display = element ? "block" : "none";
  if (!element) return;
  tip.textContent = element.dataset.tip;
  const scale = screenElement.getBoundingClientRect().width / 1600, origin = screenElement.getBoundingClientRect(), box = element.getBoundingClientRect();
  const left = clamp((box.left - origin.left) / scale, 8, 1592 - tip.offsetWidth), below = (box.bottom - origin.top) / scale + 8;
  tip.style.left = left + "px";
  tip.style.top = (below + tip.offsetHeight > 892 ? (box.top - origin.top) / scale - tip.offsetHeight - 8 : below) + "px";
});

let last = performance.now();
setInterval(() => {
  const now = performance.now(), seconds = Math.min(0.5, (now - last) / 1000);
  last = now;
  if (!state || page.name === "Hud" || draft.options.includes("picture")) return;
  const hasChanged = step(seconds);
  if (hasChanged && !isDragging && !sure) render(); else updateLive();
}, 100);

/** Time for all jobs. Returns true if more than the live values changed. */
function step(seconds) {
  let hasChanged = false;
  for (const entry of state.machines) {
    if (!entry.isOn || entry.missing) continue;
    const job = entry.job;
    if (job.type === "rsi" && getUsedFocuses(job).length) {
      job.reading += seconds;
      if (job.reading > 5) {
        const focuses = getUsedFocuses(job);
        job.reading = 0;
        job.focus = focuses[(focuses.indexOf(job.focus) + 1) % focuses.length];
        state.run.ratings++;
        hasChanged = true;
      }
    }
    if (job.type === "search" && !isSearchPaused(job)) {
      job.seconds += seconds;
      if (job.seconds >= getAttemptSeconds(getModel(job.modelId), entry)) {
        job.seconds = 0;
        job.attempts++;
        if (Math.random() < getChance(getModel(job.modelId))) findToken(job);
        hasChanged = true;
      }
    }
  }
  if (state.run?.testLeft > 0 && (state.run.testLeft -= seconds) <= 0) {
    state.run.lastIndex = state.run.index;
    state.run.index = Math.min(99, state.run.index + 0.9);
    hasChanged = true;
  }
  return hasChanged;
}

function findToken(job) {
  const tokenizer = getTokenizer(job.tokenizerId), known = new Set(tokenizer.tokens), token = CANDIDATES.filter(part => !known.has(part))[Math.floor(Math.random() * 5)];
  if (!token) return;
  if (isTokenizerFull(tokenizer)) {
    const counts = getUses(tokenizer).counts, useless = tokenizer.tokens.findIndex(other => !counts.has(other));
    tokenizer.tokens.splice(useless, 1);
  }
  tokenizer.tokens.push(token);
  job.found++;
  job.last = token;
  state.finds.unshift({ token, machine: getMachineName(state.machines.find(entry => entry.job === job)), tokenizerId: tokenizer.id });
  state.finds.length = Math.min(state.finds.length, 12);
}

open();
