// Draft 1: all machines and their jobs.
const ROWS = 4, RACKS = 2;

pages.Machines = () => {
  const servers = state.machines.filter(entry => entry.form === "server"), pcs = state.machines.filter(entry => entry.form === "pc"), isWide = !servers.length;
  page.index = clamp(page.index ?? 0, 0, state.machines.length - 1);
  const next = getNextPlace(), nextGarage = getNextGarage();
  const getNextCard = place => `<div class="machine next"><h2>${place.name}</h2><p>${place.text}</p>${button("Open the shop", "openGarage")}</div>`;
  return `<div class="machines ${isWide ? "wide" : ""}"><div class="machinecolumns"><div class="machinelist">${pcs.map(getMachineCard).join("")}${next?.form === "pc" && pcs.length < ROWS ? getNextCard(next) : ""}</div>${isWide ? "" : `<div class="machinelist racks">${servers.map(getMachineCard).join("")}${servers.length < RACKS && nextGarage ? getNextCard(nextGarage) : ""}</div>`}</div><section class="panel jobpanel">${getJobPanel(state.machines[page.index])}</section></div>`;
};

/** The next place the player can buy. */
function getNextPlace() {
  const pcs = state.machines.filter(entry => entry.form === "pc").length;
  return pcs < GARAGES[state.garage].pcs ? { form: "pc", name: `Place for PC ${pcs + 1}`, text: describePlace(PC_PLACES[pcs]) } : getNextGarage();
}
const describePlace = place => state.best < place.from ? `From ${parameters(place.from)} parameters on, for ${price(place.price)}` : `Available for ${price(place.price)}`;
/** A bigger garage brings its racks along, they are empty. */
function getNextGarage() {
  const bigger = GARAGES[state.garage + 1];
  return bigger ? { form: bigger.servers ? "server" : "pc", name: bigger.name, text: `${bigger.text}. ${describePlace(bigger)}` } : null;
}

function getMachineCard(entry) {
  const index = state.machines.indexOf(entry), job = entry.job, status = getStatus(entry);
  return `<button class="machine ${index === page.index ? "on" : ""} ${status}" data-do="chooseMachine" data-argument="${index}">
    <span class="row"><b>${getMachineName(entry)}</b>${badge(entry)}</span>
    <span class="memory">${entry.missing ? "&nbsp;" : `VRAM <b>${memory(entry.vram)}</b> RAM <b>${memory(entry.ram)}</b> <em>${entry.isOn ? watts(entry.watts) : "0 W"}</em>`}</span>
    ${entry.form === "server" ? getRackPicture(entry, 340, 172) : ""}${getCardJob(entry, job, status)}</button>`;
}

function getCardJob(entry, job, status) {
  if (status === "empty") return `<span class="what">${getMissingText(entry)}</span><span class="now">${entry.form === "server" ? "Push the modules into the rack" : "Install the parts in the garage"}</span>`;
  if (job.type === "free") return `<span class="what">No job</span><span class="now">${status === "off" ? "Switch it on in the garage" : state.models.length ? "Click to give it one" : "Ready for a training"}</span>`;
  if (job.type === "training") return `<span class="what">${state.run.name}, ${parameters(state.run.parameters)} parameters</span><span class="now">${many(state.run.ratings, "rating")}, AI Index ${state.run.index}</span>${bar(() => state.run.index / 100)}`;
  const entryModel = getModel(job.modelId), name = `${status === "off" ? (job.type === "rsi" ? "RSI: " : "Token search: ") : ""}${entryModel.name}`;
  if (job.type === "rsi") return `<span class="what">${name}</span><span class="now">${status === "off" ? "Waits until it is switched on" : live(() => getFocusText(job))}</span>${bar(() => status === "off" || !getUsedFocuses(job).length ? 0 : job.reading / getRoundSeconds(job, entry), "gold")}`;
  return `<span class="what">${name}</span><span class="now">${status === "off" ? "Waits until it is switched on" : isSearchPaused(job) ? "Paused, the tokenizer is full" : `${job.found.toLocaleString("en-US")} found, last <q>${job.last}</q>`}</span>${bar(() => status === "off" || isSearchPaused(job) ? 0 : job.seconds / getAttemptSeconds(entryModel, entry), "teal")}`;
}

function getJobPanel(entry) {
  const status = getStatus(entry), name = getMachineName(entry);
  const head = `<div class="row head"><h1>${name}</h1>${badge(entry)}<span class="grow"></span><span class="soft">${entry.missing ? "" : `${watts(entry.isOn ? entry.watts : 0)} of ${watts(entry.provides)}`}</span></div>`;
  if (status === "empty") return head + note(`${name} is not complete`, entry.form === "server" ? `${getMissingText(entry)}. Order what is missing in the shop and push it into the rack.` : `${entry.missing} of 8 parts are missing. Order them in the shop and install them in the garage.`, button("Open the shop", "openParts", "", "main"));
  if (entry.job.type === "training") return head + getTrainingJob();
  if (entry.job.type !== "free") return head + (status === "off" ? `<p class="gold">Switched off. The job continues as soon as you switch ${name} on in the garage.</p>` : "") + (entry.job.type === "rsi" ? getRsiJob(entry) : getSearchJob(entry));
  if (status === "off") return head + note(`${name} is switched off`, "Press the power button at its case, then it can get a job.");
  if (!state.models.length) return head + note("No finished model yet", "Finish your first training. Then the model can work here: it rates answers for the next one (RSI) or searches for tokens.", button("Go to Training", "openPage", "Training", "main"));
  return head + getNewJob(entry);
}
const note = (title, text, more = "") => `<div class="center"><h2>${title}</h2><p>${text}</p>${more}</div>`;

// ---------- new job ----------
const JOB_TEXTS = {
  rsi: "Recursive self-improvement: a finished model rates the answers for you and makes the next one better.",
  search: "A finished model looks for useful tokens and adds them to one of your tokenizers.",
};

function getNewJob(entry) {
  page.job ??= "rsi";
  const order = { fits: 0, ram: 1, no: 2 }, rank = other => order[getFit(other.parameters, entry).status];
  // What fits comes first, the biggest one at the top.
  const models = [...state.models].sort((a, b) => rank(a) - rank(b) || b.parameters - a.parameters);
  if (!getModel(page.modelId)) page.modelId = (models.find(other => getFit(other.parameters, entry).status === "fits") || models[models.length - 1]).id;
  const chosen = getModel(page.modelId), fit = getFit(chosen.parameters, entry), isRsi = page.job === "rsi";
  if (!getTokenizer(page.tokenizerId)) page.tokenizerId = state.tokenizers[0].id;
  page.focuses ??= [];
  const isOnly = state.machines.filter(other => other.isOn).length === 1;
  const isPaused = !isRsi && isSearchPaused({ tokenizerId: page.tokenizerId });
  return `<div class="row jobtabs">${button("RSI", "chooseJob", "rsi", isRsi ? "on" : "")}${button("Token search", "chooseJob", "search", isRsi ? "" : "on")}<p class="grow">${JOB_TEXTS[page.job]}</p></div>
    <div class="modelhead"><h2>Model</h2><small>${isRsi ? tipText("finds the best answer", "How often it chooses the best of three answers. Guessing would be 33 %.") : tipText("chance per attempt", "Your biggest model has 80 %, smaller ones less.")}</small><small>fit</small></div>
    <div class="modellist" data-scroll="models" style="height:${Math.min(state.kinds.length < 4 ? 4 : 3, models.length) * 42 - 4}px">${models.map(other => { const otherFit = getFit(other.parameters, entry); return `<button class="${other === chosen ? "on" : ""}" data-do="chooseModel" data-argument="${other.id}">${dot(other.kind)}<b>${other.name}</b><span>${parameters(other.parameters)}</span><strong>${percent(isRsi ? getAccuracy(other) : getChance(other))}</strong><em class="${FIT_COLORS[otherFit.status]}">${otherFit.result}</em></button>`; }).join("")}</div>
    ${fitLine(chosen.parameters, entry)}${isRsi && fit.status !== "no" ? `<p class="reads">${chosen.name} reads ${getReadingText(chosen, entry)}</p>` : ""}
    ${isRsi ? getFocusChoice(page.focuses, "toggleFocus") : getTokenizerChoice(chosen, entry, isPaused)}
    ${isOnly ? `<p class="gold">${getMachineName(entry)} is your only machine. While it has this job, you cannot train on it.</p>` : ""}
    ${button(fit.status === "no" ? "The model does not fit" : isRsi ? "Start RSI" : isPaused ? "The tokenizer is full" : "Start token search", "startJob", "", "main start", fit.status === "no" || isPaused)}`;
}

/** The focuses in groups. An empty list means "All". */
function getFocusChoice(chosen, action) {
  const has = focus => !state.run || state.run.focuses.includes(focus), isAll = !chosen.length;
  const skipped = state.run && state.kinds.some(id => getKind(id).focuses.some(focus => !has(focus)));
  const used = state.run ? state.run.focuses.filter(focus => isAll || chosen.includes(focus)).length : 0;
  const text = !state.run ? "No training is running, it starts with the next one" : used ? `Always the weakest of ${used === 1 ? "this one" : `these ${used}`}` : "The running model has none of them";
  return `<div class="row focushead"><h2>${tipText("Practises", "Among the chosen focuses it always takes the weakest one of the model that is trained.")}</h2>${button("All", action, "all", isAll ? "on small" : "small")}<p class="grow ${state.run && !used ? "gold" : ""}">${text}</p></div>
    <div class="focuses">${state.kinds.map(getKind).map(kind => { const isOn = kind.focuses.every(focus => chosen.includes(focus)); return `<button class="group ${isOn ? "on" : ""}" data-do="${action}" data-argument="${kind.id}" data-tip="Choose or remove all of ${kind.name}">${dot(kind.id)}${kind.name}</button><div>${kind.focuses.map(focus => `<button class="chip ${chosen.includes(focus) ? "on" : ""} ${isAll ? "all" : ""} ${has(focus) ? "" : "skipped"}" data-do="${action}" data-argument="${focus}" ${has(focus) ? "" : `data-tip="${state.run.name} does not have this focus, it is skipped"`}>${focus}</button>`).join("")}</div>`; }).join("")}</div>
    ${skipped ? `<p class="legend"><span class="chip skipped">Crossed out</span> ${state.run.name} does not have these. They are skipped.</p>` : ""}`;
}

function getTokenizerChoice(chosen, entry, isPaused) {
  return `<h2>Tokenizer</h2><div class="tokenizerlist" data-scroll="tokenizers">${state.tokenizers.map(tokenizer => `<button class="${tokenizer.id === page.tokenizerId ? "on" : ""}" data-do="chooseTokenizer" data-argument="${tokenizer.id}"><span class="row"><b>${tokenizer.name}</b><span class="grow"></span><span class="${isTokenizerFull(tokenizer) ? "gold" : "soft"}">${tokenizer.tokens.length.toLocaleString("en-US")} of ${state.limit.toLocaleString("en-US")} tokens</span></span><small>${getDatasetNames(tokenizer)}</small></button>`).join("")}</div>
    <div class="facts3"><div><small>One attempt takes</small><b>${Math.round(getAttemptSeconds(chosen, entry))} s</b></div><div><small>Chance to find one</small><b>${percent(getChance(chosen))}</b></div><div><small>About</small><b>${Math.round(60 / getAttemptSeconds(chosen, entry) * getChance(chosen) * 10) / 10} per minute</b></div></div>
    ${isPaused ? `<p class="gold">This tokenizer is full and every token is used. Delete tokens, or get more VRAM and RAM.</p>` : isTokenizerFull(getTokenizer(page.tokenizerId)) ? `<p class="soft">It is full. Tokens that are never used are replaced first, ${getUses(getTokenizer(page.tokenizerId)).useless} are left.</p>` : ""}`;
}
const getDatasetNames = tokenizer => tokenizer.datasets[0] + (tokenizer.datasets.length > 1 ? ` + ${tokenizer.datasets.length - 1}` : "");

// ---------- running jobs ----------
function getRsiJob(entry) {
  const job = entry.job, helper = getModel(job.modelId), accuracy = getAccuracy(helper);
  return `<div class="runner"><h2>${helper.name}</h2><span class="soft">${parameters(helper.parameters)} parameters</span></div>${fitLine(helper.parameters, entry)}
    <div class="facts3"><div><small>${tipText("Finds the best answer", "How often it chooses the best of three answers. Guessing would be 33 %.")}</small><b>${percent(accuracy)}</b></div><div class="two"><small>${state.run ? `Works for ${state.run.name}` : "No training is running"}</small><b>${live(() => getFocusText(job))}</b></div></div>
    <p class="reads">${tipText(`Reads ${getReadingText(helper, entry)}`, `It has ${Math.round(getSpeed(helper.parameters, entry))} tokens per second on ${getMachineName(entry)}. A faster machine or a smaller model reads faster.`)}</p>
    ${bar(() => entry.isOn && getUsedFocuses(job).length ? job.reading / getRoundSeconds(job, entry) : 0, "gold")}
    ${getFocusChoice(job.focuses, "toggleJobFocus")}
    ${button("Stop RSI", "stopJob", "", "start")}`;
}

function getSearchJob(entry) {
  const job = entry.job, finder = getModel(job.modelId), tokenizer = getTokenizer(job.tokenizerId), isPaused = isSearchPaused(job), uses = getUses(tokenizer), seconds = getAttemptSeconds(finder, entry);
  const finds = state.finds.filter(find => find.tokenizerId === tokenizer.id && find.machine === getMachineName(entry)).slice(0, 10);
  return `<div class="runner"><h2>${finder.name}</h2><span class="soft">${parameters(finder.parameters)} parameters</span></div>${fitLine(finder.parameters, entry)}
    <div class="field attempt ${isPaused ? "paused" : ""}">${isPaused ? `<h2 class="gold">Paused, ${tokenizer.name} is full</h2><p>All ${state.limit.toLocaleString("en-US")} tokens are used. The search continues when you delete tokens or get more VRAM and RAM.</p>`
      : `<div class="row"><h2>Attempt ${(job.attempts + 1).toLocaleString("en-US")}</h2><span class="grow"></span>${live(() => entry.isOn ? `${Math.max(0, Math.ceil(seconds - job.seconds))} s left` : "stopped", "soft")}</div>${bar(() => entry.isOn ? job.seconds / seconds : 0, "teal")}`}</div>
    <div class="facts3"><div><small>One attempt takes</small><b>${Math.round(seconds)} s</b></div><div><small>${tipText("Chance to find one", "Your biggest model has 80 %, smaller ones less.")}</small><b>${percent(getChance(finder))}</b></div><div><small>Found so far</small><b>${job.found.toLocaleString("en-US")}</b></div></div>
    <h2>Last finds</h2><div class="finds">${finds.map(find => tokenChip(find.token)).join("") || `<p>Nothing yet.</p>`}</div>
    <h2>${tokenizer.name}</h2><div class="row"><span>${tokenizer.tokens.length.toLocaleString("en-US")} of ${state.limit.toLocaleString("en-US")} tokens</span><span class="grow"></span><span class="good">${uses.letters.toFixed(2)} letters per token</span></div>${bar(() => tokenizer.tokens.length / state.limit, isTokenizerFull(tokenizer) ? "gold" : "")}
    <p>${getDatasetNames(tokenizer)}${isTokenizerFull(tokenizer) && !isPaused ? `. Replaces unused tokens first, ${uses.useless} are left.` : ""}</p>
    <span class="grow"></span><div class="row">${button("Open the tokenizer", "openTokenizer", tokenizer.id, "start grow")}${button("Stop token search", "stopJob", "", "start grow")}</div>`;
}

function getTrainingJob() {
  const run = state.run, helper = state.machines.find(entry => entry.job.type === "rsi" && entry.isOn);
  return `<div class="runner"><h2>${run.name}</h2><span class="soft">${parameters(run.parameters)} parameters, ${getKind(run.kind).name}</span></div>${fitLine(run.parameters, state.machines[run.machineIndex])}
    <div class="facts3"><div><small>AI Index</small><b>${run.index}</b></div><div><small>Ratings</small><b>${run.ratings}</b></div><div><small>Rated by</small><b>${helper ? getModel(helper.job.modelId).name : "you"}</b></div></div>
    <p>There is one training at a time. This machine is free again when the training is finished.</p>
    <span class="grow"></span>${button("Open the training", "openTraining", "", "main start")}`;
}

// ---------- commands ----------
actions.chooseMachine = index => { page.index = Number(index); delete page.modelId; page.focuses = []; render(); };
actions.chooseJob = job => { page.job = job; render(); };
actions.chooseModel = id => { page.modelId = Number(id); render(); };
actions.chooseTokenizer = id => { page.tokenizerId = Number(id); render(); };
function toggle(list, argument) {
  if (argument === "all") return [];
  const kind = KINDS.find(entry => entry.id === argument);
  if (kind) return kind.focuses.every(focus => list.includes(focus)) ? list.filter(focus => !kind.focuses.includes(focus)) : [...new Set([...list, ...kind.focuses])];
  return list.includes(argument) ? list.filter(focus => focus !== argument) : [...list, argument];
}
actions.toggleFocus = argument => { page.focuses = toggle(page.focuses, argument); render(); };
actions.toggleJobFocus = argument => { const job = state.machines[page.index].job; job.focuses = toggle(job.focuses, argument); job.focus = null; render(); };
actions.startJob = () => {
  const entry = state.machines[page.index];
  entry.job = page.job === "rsi" ? { ...rsi(page.modelId, page.focuses), reading: 0 } : { ...search(page.modelId, page.tokenizerId, 0, null, 0), seconds: 0 };
  render();
};
actions.stopJob = () => { state.machines[page.index].job = { type: "free" }; render(); };
actions.openGarage = () => { page = { name: "Shop", category: "garage" }; render(); };
actions.openParts = () => { const entry = state.machines[page.index]; page = { name: "Shop", category: entry.form === "server" ? "gpu" : "case", form: entry.form, machineIndex: page.index }; render(); };
actions.openTokenizer = id => { page = { name: "Tokenizer", tokenizerId: Number(id) }; render(); };
actions.openTraining = () => { page = { name: "Training" }; render(); };

function use(created, pageState) { state = created; state.finds ??= createFinds(); page = pageState; }
function createFinds() {
  return state.machines.filter(entry => entry.job.type === "search").flatMap(entry => {
    const tokens = getTokenizer(entry.job.tokenizerId).tokens.filter(token => token.length > 3 && token.length < 12 && WORDS.includes(token));
    return [entry.job.last, ...tokens.slice(-6 - state.machines.indexOf(entry), -state.machines.indexOf(entry) || undefined)].slice(0, 6).map(token => ({ token, machine: getMachineName(entry), tokenizerId: entry.job.tokenizerId }));
  });
}
const change = (created, action) => { action(created); return created; };
const machines = more => ({ name: "Machines", ...more });
const MACHINE_STATES = [
  { id: "late", name: "6 machines, RSI for all focuses", setup: () => use(createLate(), machines({ index: 0 })) },
  { id: "new-rsi", name: "6 machines, new RSI with chosen focuses", setup: () => use(change(createLate(), created => created.machines[5].job = { type: "free" }), machines({ index: 5, focuses: ["Grammar", "Facts", "Logic", "Honesty", "Syntax", "Debugging", "Algorithms", "Maths", "Diagnosis"] })) },
  { id: "new-search", name: "6 machines, new token search", setup: () => use(createLate(), machines({ index: 1, job: "search", modelId: 9 })) },
  { id: "search", name: "6 machines, token search runs", setup: () => use(createLate(), machines({ index: 5 })) },
  { id: "search-full", name: "Token search paused, tokenizer full", setup: () => use(change(createLate(), created => { created.limit = 88; created.machines[5].job.tokenizerId = 3; }), machines({ index: 5 })) },
  { id: "busy", name: "All machines busy", setup: () => use(makeAllBusy(createLate()), machines({ index: 4 })) },
  { id: "off", name: "Switched off with a job", setup: () => use(createLate(), machines({ index: 2 })) },
  { id: "missing", name: "Parts missing", setup: () => use(createLate(), machines({ index: 3 })) },
  { id: "server-missing", name: "5 machines, the first rack is empty", setup: () => use(createFirstRack(), machines({ index: 4 })) },
  { id: "fits", name: "2 machines, the model fits", setup: () => use(createTwo(), machines({ index: 1, modelId: 4 })) },
  { id: "fits-ram", name: "2 machines, fits with RAM", setup: () => use(createTwo(), machines({ index: 1, modelId: 5, focuses: ["Vocabulary", "Grammar", "Facts"] })) },
  { id: "fits-not", name: "2 machines, does not fit", setup: () => use(createTwo(), machines({ index: 1, modelId: 6 })) },
  { id: "no-training", name: "2 machines, no training runs", setup: () => use(change(createTwo(), created => { created.run = null; created.machines[0].job = { type: "free" }; }), machines({ index: 1 })) },
  { id: "one", name: "One machine, no finished model", setup: () => use(createEarly(), machines({ index: 0 })) },
  { id: "one-model", name: "One machine, first finished model", setup: () => use(change(createEarly(), created => { created.models = [model(1, "General 1", "general", 9000, 0.82)]; created.best = 9000; created.goal = "train a model with 28,125 parameters"; }), machines({ index: 0, job: "search" })) },
  { id: "long", name: "Long names", setup: () => use(makeLongNames(createLate()), machines({ index: 1 })) },
];
