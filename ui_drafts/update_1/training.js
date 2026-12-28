// Draft 2: plan a training on one chosen machine, and the page of a running training.
const SMALLEST = 1000, KNOB = 34, MAX_DATASETS = 8;
const getDataset = id => DATASETS.find(dataset => dataset.id === id);

pages.Training = () => state.run ? getRunning() : getPlan();

// ---------- plan ----------
function getPlan() {
  const free = entry => getStatus(entry) === "free";
  if (!page.mix) page.mix = [{ id: state.datasets.map(getDataset).filter(dataset => dataset.kind === "general").pop().id, share: 100 }];
  if (!state.machines[page.machineIndex] || !free(state.machines[page.machineIndex])) page.machineIndex = state.machines.reduce((best, entry, index) => free(entry) && (best < 0 || entry.vram > state.machines[best].vram) ? index : best, -1);
  page.kind ??= getDataset(page.mix[0].id).kind;
  page.share ??= getShareOf(getMachine() ? getMachine().vram : SMALLEST);
  page.tokenizerId ??= [...state.tokenizers].sort((a, b) => getUses(b).letters - getUses(a).letters)[0].id;
  return `<div class="plan">${getSizePanel(free)}${getFactsPanel()}${getMixPanel()}</div>`;
}
const getMachine = () => state.machines[page.machineIndex];

/** What limits the size: the memory of this one machine, the data or the storage. */
function getLimit() {
  const entry = getMachine();
  const limits = [["memory", entry ? entry.vram + entry.ram : 0], ["data", Math.min(...page.mix.filter(part => part.share > 0).map(part => getDataset(part.id).supports / (part.share / 100)))], ["storage", state.storageFree]];
  const [reason, value] = limits.reduce((a, b) => b[1] < a[1] ? b : a);
  return { reason, value };
}
function getSize() {
  const limit = getLimit().value;
  if (limit < SMALLEST) return 0;
  if (page.share >= 0.999) return limit;
  const size = SMALLEST * (limit / SMALLEST) ** page.share, step = 10 ** (Math.floor(Math.log10(size)) - 1);
  return Math.min(limit, Math.round(size / step) * step);
}
const getShareOf = size => { const limit = getLimit().value; return limit <= SMALLEST ? 1 : clamp(Math.log(Math.max(size, SMALLEST) / SMALLEST) / Math.log(limit / SMALLEST), 0, 1); };

const BUSY = { training: "Training", rsi: "RSI", search: "Token search", off: "Off", empty: "Not complete" };
function describeBusy(entry) {
  const name = getMachineName(entry), status = getStatus(entry);
  return { rsi: `${name} is busy: RSI with ${getModel(entry.job.modelId)?.name}. Stop the job on the Machines page first.`, search: `${name} is busy: ${getModel(entry.job.modelId)?.name} searches for tokens. Stop the job on the Machines page first.`, off: `${name} is switched off. Switch it on in the garage.`, empty: `${name} is not complete. ${getMissingText(entry)}.` }[status];
}

function getSizePanel(isFree) {
  return `<section class="panel size"><div class="row"><h2>New model</h2><p class="grow">It learns from zero and has to fit into one machine.</p>${button("Machines", "openPage", "Machines", "small")}</div>
    <div class="machinepick">${state.machines.map((entry, index) => { const status = getStatus(entry); return `<span ${isFree(entry) ? "" : `data-tip="${describeBusy(entry)}"`}><button style="width:100%" class="${index === page.machineIndex ? "on" : ""}" data-do="planMachine" data-argument="${index}" ${isFree(entry) ? "" : "disabled"}>${getMachineName(entry)}<small>${isFree(entry) ? memory(entry.vram) : BUSY[status]}</small></button></span>`; }).join("")}</div>
    <div class="digits" id="digits">${getDigits()}</div><div class="zones" id="zones">${getZones()}</div>
    <input type="range" min="0" max="1000" value="${page.share * 1000}" data-input="planSize" ${getLimit().value < SMALLEST ? "disabled" : ""} aria-label="Parameters">
    <div class="row limits"><span class="grow" id="planfit">${getPlanFit()}</span><span id="limit">${getLimitText()}</span>${getLimitButton()}</div></section>`;
}
function getDigits() {
  const text = Math.floor(getSize()).toString(), all = text.padStart(12, "0"), start = 12 - text.length;
  return [...all].map((digit, index) => `<span class="${index >= start && getSize() ? "on" : ""}">${digit}</span>${index % 3 === 2 && index < 11 ? `<i class="${index >= start ? "on" : ""}">,</i>` : ""}`).join("");
}
function getZones() {
  const entry = getMachine();
  if (!entry) return `<span style="flex:1;border-color:var(--line)">no free machine</span>`;
  const isRam = getLimit().value > entry.vram * 1.001, end = KNOB / 2 + (972 - KNOB) * getShareOf(entry.vram);
  return `<span style="width:${isRam ? end - 2 + "px" : "100%"}">VRAM ${memory(entry.vram)}</span>${isRam ? `<span class="ramzone">${972 - end > 110 ? `+ RAM ${memory(entry.ram)}` : 972 - end > 55 ? "+ RAM" : "&nbsp;"}</span>` : ""}`;
}
const getPlanFit = () => getMachine() && getSize() ? fitLine(getSize(), getMachine()) : "";
const getLimitText = () => getMachine() ? `at most ${parameters(getLimit().value)}, limited by ${getLimit().reason}` : "all machines are busy";
function getLimitButton() {
  if (!getMachine()) return "";
  const [text, category] = { memory: ["Get a GPU", "gpu"], data: ["Get more data", "data"], storage: [getMachine().form === "server" ? "Get storage" : "Get a bigger SSD", "ssd"] }[getLimit().reason];
  return button(text, "openShop", category, "small");
}

function getMixPanel() {
  const isWide = page.mix.length > 4, shares = {};
  page.mix.forEach(part => { const kind = getDataset(part.id).kind; shares[kind] = (shares[kind] || 0) + part.share; });
  const special = Object.entries(shares).filter(([kind, share]) => kind !== "general" && share >= 40).sort((a, b) => b[1] - a[1])[0], general = shares.general || 0;
  const becomes = special ? `Becomes a <b style="color:${getKind(special[0]).color}">${getKind(special[0]).name}</b> model${general < 20 ? `, but it speaks badly without 20 % general texts` : ""}` : "Becomes a General model";
  const kinds = state.kinds.map(getKind), owned = state.datasets.map(getDataset), isFull = page.mix.length >= MAX_DATASETS, limit = getLimit();
  return `<section class="panel mix"><div class="row"><h2>${tipText("Training data", "The texts the model learns from. Their mix decides what kind of model it becomes: 40 % texts of one field make a specialist.")}</h2><small>${page.mix.length} of at most ${MAX_DATASETS}</small><p class="grow ${special && general < 20 ? "bad" : ""}" style="text-align:right">${becomes}</p></div>
    <div class="shares ${isWide ? "wide" : ""}">${page.mix.map((part, index) => { const dataset = getDataset(part.id), enough = dataset.supports / (Math.max(1, part.share) / 100); return `<div class="share" ${isWide ? `data-tip="${dataset.name}, enough for ${parameters(enough)}"` : ""}>${dot(dataset.kind)}<span>${dataset.name}</span><input type="range" min="0" max="100" value="${part.share}" data-input="planShare" data-index="${index}" style="--fill:${getKind(dataset.kind).color};--share:${part.share}%" ${page.mix.length === 1 ? "disabled" : ""} aria-label="${dataset.name}"><b>${Math.round(part.share)} %</b>${isWide ? "" : `<em class="${limit.reason === "data" && enough <= limit.value * 1.01 ? "gold" : ""}">enough for ${parameters(enough)}</em>`}${page.mix.length > 1 ? button("&times;", "planToggle", dataset.id, "", false, `Learn without ${dataset.name}`) : "<span></span>"}</div>`; }).join("")}</div>
    <div class="kindtabs">${kinds.length > 1 ? kinds.map(kind => { const count = owned.filter(dataset => dataset.kind === kind.id).length; return count ? `<button class="${kind.id === page.kind ? "on" : ""}" data-do="planKind" data-argument="${kind.id}">${dot(kind.id)}${kind.name} <b>${count}</b></button>` : ""; }).join("") : `<small>Your datasets</small>`}</div>
    <div class="datasetchips" data-scroll="datasets">${owned.filter(dataset => dataset.kind === page.kind).sort((a, b) => b.supports - a.supports).map(dataset => { const isUsed = page.mix.some(part => part.id === dataset.id); return button(`${dataset.name} <small>${parameters(dataset.supports)}</small>`, "planToggle", dataset.id, isUsed ? "on" : "", !isUsed && isFull, isUsed ? "Click to remove it" : isFull ? "Remove one to add another" : `Alone enough for ${parameters(dataset.supports)} parameters`); }).join("")}</div></section>`;
}

function getFactRows() {
  const entry = getMachine(), size = getSize(), letters = getUses(getTokenizer(page.tokenizerId)).letters;
  if (!entry || !size) return [["Memory", "nothing"], ["Speed", "nothing"], ["Answers with", "0 tok/s"], ["You wait about", "no answers"], ["Can reach", "nothing"], ["Storage", `${memory(state.storageFree)} free`]];
  const slowness = getSlowness(size, entry), speed = getSpeed(size, entry), wait = (size < 1e6 ? 160 : 380) / (speed * letters), share = Math.min(1, entry.vram / size);
  return [["Memory", share < 1 ? `${memory(size * share)} + ${memory(size * (1 - share))} RAM` : `${memory(size)} VRAM`], ["Speed", slowness > 1.005 ? `${slowness.toFixed(1)} times slower` : "full speed"], ["Answers with", `${speed < 100 ? speed.toFixed(1) : Math.round(speed)} tok/s`], ["You wait about", `${wait < 10 ? wait.toFixed(1) : Math.round(wait)} s per answer`], ["Can reach", getStage(size)], ["Storage", `${memory(size)} of ${memory(state.storageFree)} free`]];
}
const FACT_TIPS = { Memory: "One parameter needs 1 KB, so 1M parameters need 1 GB. What fits in the VRAM runs at full speed, the part in the RAM is 5 times slower.", "Answers with": "Tokens per second. A good tokenizer puts more letters into every token.", "You wait about": "How long you wait for the answers before you can rate them.", "Can reach": "How well a model of this size can speak at best.", Storage: "A finished model needs as much storage as memory." };
const getFactTable = () => getFactRows().map(([name, value]) => `<tr><td>${FACT_TIPS[name] ? tipText(name, FACT_TIPS[name]) : name}</td><td>${value}</td></tr>`).join("");

function getFactsPanel() {
  const entry = getMachine(), hasBusy = !entry;
  return `<section class="panel facts"><table id="facts">${getFactTable()}</table>
    <div class="row" style="margin-top:14px"><h2>${tipText("Tokenizer", "The model gets its own copy. A tokenizer helps most with the texts it was made for.")}</h2><small class="grow" style="text-align:right">speed with this mix</small></div>
    <div class="choices" data-scroll="tokenizers">${state.tokenizers.map(tokenizer => `<button class="${tokenizer.id === page.tokenizerId ? "on" : ""}" data-do="planTokenizer" data-argument="${tokenizer.id}"><b>${tokenizer.name}</b><small>${getDatasetNames(tokenizer)}</small><strong class="good">${getUses(tokenizer).letters.toFixed(2)}x</strong></button>`).join("")}</div>
    <div class="problem">${hasBusy ? `<p class="bad">All machines are busy or switched off. Stop a job on the Machines page.</p>` : ""}</div>
    ${hasBusy ? button("Open Machines", "openPage", "Machines", "main start") : button(`Start training on ${getMachineName(entry)}`, "startTraining", "", "main start")}</section>`;
}

/** While a slider moves, only the numbers change. */
function updatePlan() {
  document.getElementById("digits").innerHTML = getDigits();
  document.getElementById("zones").innerHTML = getZones();
  document.getElementById("planfit").innerHTML = getPlanFit();
  document.getElementById("limit").textContent = getLimitText();
  document.getElementById("facts").innerHTML = getFactTable();
}
actions.planSize = value => { page.share = value / 1000; updatePlan(); };
actions.planShare = (value, element) => {
  const index = Number(element.dataset.index), others = page.mix.filter((_, other) => other !== index), sum = others.reduce((total, part) => total + part.share, 0) || 1, share = clamp(Number(value), 1, 100 - others.length);
  others.forEach(part => part.share = Math.max(1, part.share / sum * (100 - share)));
  page.mix[index].share = share;
  document.querySelectorAll(".share").forEach((row, other) => { const part = page.mix[other], slider = row.querySelector("input"); if (other !== index) slider.value = part.share; slider.style.setProperty("--share", part.share + "%"); row.querySelector("b").textContent = Math.round(part.share) + " %"; });
  updatePlan();
};
actions.planMachine = index => { const size = getSize(); page.machineIndex = Number(index); page.share = getShareOf(size); render(); };
actions.planKind = kind => { page.kind = kind; render(); };
actions.planTokenizer = id => { page.tokenizerId = Number(id); render(); };
actions.planToggle = id => {
  const index = page.mix.findIndex(part => part.id === id);
  if (index >= 0 && page.mix.length === 1) return;
  if (index >= 0) page.mix.splice(index, 1); else page.mix.push({ id, share: 100 / (page.mix.length + 1) });
  const sum = page.mix.reduce((total, part) => total + part.share, 0);
  page.mix.forEach(part => part.share *= 100 / sum);
  render();
};
actions.openShop = category => { page = { name: "Shop", category, form: getMachine()?.form, machineIndex: page.machineIndex }; render(); };
actions.startTraining = () => {
  state.run = createRun("general", getSize(), page.machineIndex, { name: `General ${state.models.length + 7}`, ratings: 0, index: 0, lastIndex: 0 });
  getMachine().job = { type: "training" };
  page = { name: "Training" };
  render();
};

// ---------- running training ----------
function getRunning() {
  const run = state.run, helper = getHelper(), entry = state.machines[run.machineIndex], task = run.parameters < 5e4 ? EARLY_TASK : TASK, focus = helper ? helper.job.focus || getUsedFocuses(helper.job)[0] : run.focus;
  return `<div class="running"><section class="panel rating"><div class="row"><h1>${focus}</h1><p class="grow">${focus === "Grammar" || task === EARLY_TASK ? task.about : ""}</p><p>${run.name} on ${getMachineName(entry)}, ${parameters(run.parameters)} parameters</p></div>
    <div class="question">${task.question}</div><h2>${helper ? `${getModel(helper.job.modelId).name} chooses the best answer` : page.rated === undefined ? "Which answer is the best?" : page.rated === task.best ? "Right" : "That was not the best one"}</h2>
    <div class="answers">${task.answers.map((answer, index) => `<button class="${page.rated === undefined ? "" : index === task.best ? "best" : index === page.rated ? "wrong" : ""}" data-do="rate" data-argument="${index}">${answer}</button>`).join("")}</div>
    <p style="margin-top:20px">${helper ? "You can still rate yourself, your click counts first." : page.rated === undefined ? "" : button("Next task", "nextTask", "", "main")}</p></section>
    <section class="panel tests"><div class="row"><small>${tipText("AI Index", "Sums up what a model can do. The same scale for all models.")}</small><span class="index">${run.index ? run.index.toFixed(1) : "?"}</span><small class="grow" style="text-align:right">last test ${run.lastIndex || "none"}<br>${many(run.ratings, "rating")}</small></div>
    ${getTests(run)}<p class="note">${run.testLeft > 0 ? "The training pauses while the model answers the tests." : run.ratings < 5 ? "Rate some answers, then test how good the model is." : `${(run.index - run.lastIndex).toFixed(1)} points better than in the last test.`}</p>
    <div class="two">${button(run.testLeft > 0 ? "Testing" : "Run tests, 3 s", "runTests", "", "", run.testLeft > 0)}${button("Finish training", "finishTraining", "", "main")}</div>${getHelperPart(helper)}</section></div>`;
}
const getHelper = () => state.machines.find(entry => entry.job.type === "rsi" && entry.isOn && getUsedFocuses(entry.job).length);

function getTests(run) {
  const names = run.parameters < 1e6 ? TESTS.early : TESTS.late, own = run.kind === "code" ? 2 : 0;
  const rows = names.map((name, index) => { const now = clamp(run.index * (1.35 - index * 0.13), 0, 99), before = clamp(run.lastIndex * (1.33 - index * 0.13), 0, 99); return `<tr class="${index >= names.length - own ? "own" : ""}"><td>${name}</td><td>${bar(() => now / 100, index >= names.length - own ? "gold" : "")}</td><td><b>${run.index ? Math.round(now) : ""}</b></td><td>${run.lastIndex ? Math.round(before) : ""}</td></tr>`; }).join("");
  const points = run.index ? [0.42, 0.61, 0.75, 0.84, 0.9, run.lastIndex / run.index, 1].map((share, index) => [28 + index * 52, 104 - share * run.index]) : [];
  return `<table><tr><th>Test</th><th></th><th>Now</th><th>Last</th></tr>${rows}</table><svg viewBox="0 0 348 118">${[14, 59, 104].map(y => `<path d="M0 ${y}h348" stroke="var(--line)"/>`).join("")}<polyline points="${points.map(point => point.join(",")).join(" ")}" fill="none" stroke="var(--accent)" stroke-width="3" stroke-linejoin="round"/>${points.map(([x, y]) => `<circle cx="${x}" cy="${y}" r="4" fill="var(--accent)"/>`).join("")}</svg>`;
}

/** The compact RSI part: what runs now, everything else is on the Machines page. */
function getHelperPart(helper) {
  const title = tipText("RSI", "Recursive self-improvement: a finished model rates for you and makes the next one better. It needs a machine of its own.", "gold");
  if (helper) {
    const job = helper.job, finder = getModel(job.modelId), count = getUsedFocuses(job).length;
    return `<div class="field helper"><div class="row"><h2>${title}</h2><small>${finder.name} on ${getMachineName(helper)}</small></div><span class="line">${live(() => getFocusText(job))}</span>${bar(() => job.reading / getRoundSeconds(job, helper), "gold")}<p>${job.focuses.length ? `${count} chosen focus${count === 1 ? "" : "es"}` : "All focuses"}, finds the best in ${percent(getAccuracy(finder))}</p>${button("Change it in Machines", "openMachine", state.machines.indexOf(helper))}</div>`;
  }
  const free = state.machines.findIndex(entry => getStatus(entry) === "free"), waiting = state.machines.find(entry => entry.job.type === "rsi");
  const text = !state.models.length ? "A finished model can rate the answers for you. Finish your first training for it." : waiting ? `${getMachineName(waiting)} ${waiting.isOn ? "waits, this model has none of its focuses." : "has this job, but is switched off."}` : free >= 0 ? `${getMachineName(state.machines[free])} is free. A finished model can rate the answers for you there.` : state.machines.length === 1 ? "A second PC can do it: a finished model rates the answers for you." : "All other machines are busy or switched off.";
  return `<div class="field helper"><h2>${title}</h2><p>${text}</p>${button(free >= 0 && state.models.length ? `Give ${getMachineName(state.machines[free])} the job` : "Open Machines", "openMachine", free >= 0 ? free : waiting ? state.machines.indexOf(waiting) : 0, free >= 0 && state.models.length ? "main" : "")}</div>`;
}
actions.rate = index => { if (page.rated === undefined) { page.rated = Number(index); state.run.ratings++; render(); } };
actions.nextTask = () => { delete page.rated; render(); };
actions.runTests = () => { state.run.testLeft = 3; render(); };
actions.openMachine = index => { page = { name: "Machines", index: Number(index) }; render(); };
actions.finishTraining = () => {
  const run = state.run;
  state.models.push(model(Date.now(), run.name, run.kind, run.parameters, 0.8));
  state.best = Math.max(state.best, run.parameters);
  state.machines[run.machineIndex].job = { type: "free" };
  state.run = null;
  page = { name: "Training" };
  render();
};

function stopTraining(created) { created.machines[created.run.machineIndex].job = { type: "free" }; created.run = null; return created; }
const plan = more => ({ name: "Training", ...more });
const BIG_MIX = [["Everything Ever Written", 24], ["Closed-Source Code", 22], ["Closed-Source Code, volume 2", 20], ["Programming Questions", 4], ["University Textbooks, volume 2", 10], ["Licensed Call Recordings, volume 2", 8], ["Clinical Trials, volume 2", 7], ["Collected World Literature", 5]].map(([id, share]) => ({ id, share }));
const TRAINING_STATES = [
  { id: "plan-late", name: "Plan, 6 machines, 40 datasets", setup: () => use(stopTraining(createLate()), plan({ mix: BIG_MIX, kind: "code" })) },
  { id: "plan-ram", name: "Plan, bigger than the VRAM", setup: () => use(change(stopTraining(createTwo()), created => created.machines[0].job = rsi(4)), plan({ machineIndex: 1, share: 0.98, mix: [{ id: "Public Library", share: 70 }, { id: "Cooking Blogs", share: 30 }] })) },
  { id: "plan-fits", name: "Plan, fits in the VRAM", setup: () => use(stopTraining(createTwo()), plan({ machineIndex: 0 })) },
  { id: "plan-four", name: "Plan, server, 4 datasets", setup: () => use(change(stopTraining(createLate()), created => created.machines[5].job = { type: "free" }), plan({ mix: BIG_MIX.slice(0, 4).map((part, index) => ({ ...part, share: [34, 30, 26, 10][index] })), kind: "medicine", machineIndex: 5, share: 0.99 })) },
  { id: "plan-busy", name: "Plan, all machines busy", setup: () => use(change(makeAllBusy(stopTraining(createLate())), created => created.machines[4].job = search(12, 1, 3, "people", 5)), plan({})) },
  { id: "plan-rack", name: "Plan, the first rack is empty", setup: () => use(createFirstRack(), plan({ mix: [{ id: "Half the Internet", share: 100 }] })) },
  { id: "plan-early", name: "Plan, one machine", setup: () => use(createEarly(), plan({})) },
  { id: "run-rsi", name: "Running, with RSI", setup: () => use(createLate(), plan({})) },
  { id: "run-free", name: "Running, RSI possible", setup: () => use(createTwo(), plan({})) },
  { id: "run-one", name: "Running, one machine only", setup: () => use(change(createEarly(), created => { created.run = createRun("general", 9000, 0, { name: "General 1", ratings: 3, index: 0, lastIndex: 0, focus: "Letters", focuses: ["Letters", "Syllables", "Word lengths"] }); created.machines[0].job = { type: "training" }; created.goal = "rate the answers of your model"; }), plan({})) },
  { id: "run-long", name: "Running, long names", setup: () => use(makeLongNames(createLate()), plan({})) },
];
