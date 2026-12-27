// Draft 4: the garage with its four levels, the parts for PCs and the modules for servers.
const CATEGORY_TEXTS = { data: ["Training data", "Bigger models need more texts. Special texts make specialists, they are worth more."], garage: ["Garage", "A bigger garage has more places. Fuse and cooling can always be improved."], own: ["Your parts", "Install parts by hand in a machine that is switched off."] };
const ENDLESS = ["gpu", "ram", "ssd", "psu"];

pages.Shop = () => {
  page.category ??= "gpu";
  page.form ??= "pc";
  const hasServers = state.machines.some(entry => entry.form === "server"), kinds = page.form === "server" ? SERVER_KINDS : PC_KINDS;
  if (state.machines[page.machineIndex]?.form !== page.form) page.machineIndex = state.machines.findIndex(entry => entry.form === page.form);
  if (!CATEGORY_TEXTS[page.category] && !kinds.some(kind => kind[0] === page.category)) page.category = "gpu";
  const [title, text] = CATEGORY_TEXTS[page.category] || [kinds.find(kind => kind[0] === page.category)[1], (page.form === "server" ? SERVER_TIPS : KIND_TIPS)[page.category]];
  return `<div class="shop"><div class="filters"><div class="formswitch">${button("PC", "chooseForm", "pc", page.form === "pc" ? "on" : "")}<span ${hasServers ? "" : `data-tip="The Workshop brings the first server rack."`}><button style="width:100%" class="${page.form === "server" ? "on" : ""}" data-do="chooseForm" data-argument="server" ${hasServers ? "" : "disabled"}>Server</button></span></div>
      ${kinds.map(([id, name]) => button(name, "chooseCategory", id, `filter ${id === page.category ? "on" : ""}`)).join("")}<hr>${[["data", "Training data"], ["garage", "Garage"], ["own", "Your parts"]].map(([id, name]) => button(name, "chooseCategory", id, `filter ${id === page.category ? "on" : ""}`)).join("")}</div>
    <section class="offers"><h1>${title}</h1><p>${text}</p>${page.category === "garage" ? getGarageOffers() : page.category === "data" ? getDataOffers() : page.category === "own" ? `<p>Nothing here. Ordered and removed parts appear in this list.</p>` : page.form === "server" ? getModuleOffers() : getPartOffers()}</section>${page.form === "server" ? getRackPanel() : getBuildPanel()}</div>`;
};

/** A button with the price, or why it cannot be bought. */
function buyButton(cost, from, action, argument = "") {
  if (state.best < from) return button(`First train a model with ${parameters(from)}`, "", "", "", true);
  return button(price(cost), action, argument, "main", state.money < cost, state.money < cost ? `${price(cost - state.money)} missing` : "");
}

// ---------- garage ----------
/** Seen from above: places for PCs at the wall and racks at the side, used ones are filled. */
function getGaragePlan(level) {
  const garage = GARAGES[level], [width, height] = [[120, 104], [148, 118], [178, 124], [178, 124]][level], isHere = level === state.garage, pcs = isHere ? state.machines.filter(entry => entry.form === "pc").length : 0;
  const place = (x, y, w, h, isOwned) => `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="2.5" fill="${isOwned ? "var(--accent)" : "var(--raised)"}" stroke="var(--soft)" stroke-width="1"/>`;
  const rack = y => `${place(142, y, 28, 30, isHere)}<path d="M147 ${y + 5}v20M153 ${y + 5}v20M159 ${y + 5}v20M165 ${y + 5}v20" stroke="${isHere ? "var(--accent-text)" : "var(--soft)"}" stroke-width="2"/>`;
  return `<svg viewBox="0 0 186 130"><g transform="translate(${(186 - width) / 2} ${(130 - height) / 2})"><path d="M${width / 2 - 26} ${height}H3V3H${width - 3}V${height}H${width / 2 + 26}" fill="none" stroke="var(--soft)" stroke-width="3"/><path d="M${width / 2 - 24} ${height}h48" stroke="var(--line)" stroke-width="3"/>
    ${[16, 48, 80, 112].slice(0, garage.pcs).map((x, index) => place(x, 14, 20, 26, index < pcs)).join("")}${[84, 48].slice(0, garage.servers).map(rack).join("")}</g></svg>`;
}

function getGarageOffers() {
  const pcs = state.machines.filter(entry => entry.form === "pc").length, garage = GARAGES[state.garage], place = PC_PLACES[pcs], hasPlace = pcs < garage.pcs;
  const upgrade = (name, names, level, use, action, base) => { const power = value => 150 * 2.5 ** value, title = value => value < names.length ? names[value] : `${names[names.length - 1]} ${value - names.length + 2}`; return `<div class="card"><div class="head"><h2>${name}</h2></div><b>${watts(roundPower(power(level)))} &rarr; ${watts(roundPower(power(level + 1)))}</b><p>${title(level + 1)}</p><p>${use}</p>${buyButton(roundPower(base * 6 ** level), 0, action)}</div>`; };
  return `<div class="garages">${GARAGES.map((entry, level) => { const isHere = level === state.garage; return `<div class="card ${isHere ? "here" : ""} ${level > state.garage && state.best < entry.from ? "locked" : ""}"><div class="plan2">${getGaragePlan(level)}</div><div class="about"><h2>${entry.name}</h2><p>${entry.text}</p><p>About ${entry.size}</p></div>${isHere ? `<span class="state" style="color:var(--accent)">You are here</span>` : level < state.garage ? `<span class="state soft">You were here before</span>` : level > state.garage + 1 ? button(`After the ${GARAGES[level - 1].name.toLowerCase()}`, "", "", "", true) : buyButton(entry.price, entry.from, "buyGarage")}</div>`; }).join("")}</div>
    <div class="upgrades"><div class="card"><div class="head"><h2>Places for PCs</h2></div><b>${pcs} of ${garage.pcs}</b><p>${hasPlace ? `Room for PC ${pcs + 1}. It is empty, a PC needs all 8 kinds of parts.` : state.garage < 1 ? "All places are used. The bigger garage has 4." : "All places are used."}</p>${hasPlace ? buyButton(place.price, place.from, "buyPlace") : ""}</div>
    ${upgrade("Fuse", FUSE_NAMES, state.fuseLevel, `All machines use ${watts(state.watts)}`, "buyFuse", 260)}${upgrade("Cooling", COOLING_NAMES, state.coolingLevel, `The garage has ${state.temperature} °C now`, "buyCooling", 220)}</div>`;
}
const roundPower = value => { const step = 10 ** (Math.floor(Math.log10(value)) - 1); return Math.round(value / step) * step; };

// ---------- parts ----------
/** Example values for one tier of a part. */
function getPart(kind, tier, brand) {
  const [brandName, note, color, factor] = BRANDS[kind][brand], power = 1e4 * 3.75 ** (tier - 1), cost = 60 * 2.4 ** (tier - 1 + (["case", "board", "cooler"].includes(kind) ? tier : 0)), letter = { gpu: brandName === "Voltara" ? "V" : brandName === "Kestrel" ? "K" : "", ram: "R", ssd: "S", cpu: "C" }[kind] || "";
  const series = kind === "gpu" ? { Pyrrhon: "Ember ", Boreon: "Frost " }[brandName] || "" : "";
  const list = names => tier <= names.length ? names[tier - 1] : `${names[names.length - 1]} ${tier - names.length + 1}`;
  const step = Math.ceil(tier / 2), w = value => Math.round(value * (factor.watts || 1));
  const values = {
    gpu: () => [series + letter + tier, [["VRAM", memory(power)], ["Speed", percent(factor.speed || 1)], ["Power", watts(w(60 + tier * 32))]], cost],
    ram: () => ["R" + tier, [["RAM", memory(power * (factor.memory || 1))]], cost * 0.4],
    ssd: () => ["S" + tier, [["Storage", memory(power * 6 * (factor.memory || 1))]], cost * 0.25],
    psu: () => { const provides = roundPower(150 * 1.42 ** (tier - 1)); return [watts(provides), [["Provides", watts(provides)]], cost * 0.3]; },
    cpu: () => ["C" + 2 ** step, [["Finds matches", step + "x"], ["Answers", `+${(step - 1) * 10} %`], ["Power", watts(w(15 + step * 22))]], cost * 0.5],
    board: () => [list(["Uno", "Duo", "Trio", "Quattro"]), [["GPU slots", Math.min(4, step)]], cost * 0.4],
    case: () => [list(["Mini", "Tower", "Big Tower"]), [["Room for", `${Math.min(4, step + 1)} GPUs`], ["Less heat", `${step * 3 + (brandName === "Monolit" ? 5 : 0)} %`]], cost * 0.3],
    cooler: () => [list(["Breeze", "Wind", "Storm", "Blizzard"]), [["Less heat", `${Math.round(step * 6 * (brand ? 1.2 : 1))} %`]], cost * 0.2],
  }[kind]();
  return { name: `${brandName} ${values[0]}`, note, color, effects: values[1], price: Number((values[2] * (factor.price || 1)).toPrecision(3)) };
}

function getPartOffers() {
  const kind = page.category, brands = BRANDS[kind], isEndless = ENDLESS.includes(kind), entry = state.machines[page.machineIndex];
  const highest = state.garage >= 2 ? 13 : state.best > 1e6 ? 7 : 2, finite = { board: 4, case: 3, cooler: 4 }[kind], first = isEndless || kind === "cpu" ? highest : Math.min(finite, state.garage >= 2 ? finite : 2);
  const next = kind === "cpu" ? 2 : 1, tiers = !finite ? [first, first + next] : first < finite ? [first, first + 1] : [first], isFlat = brands.length === 4, hasFree = kind === "gpu" && entry.cards.includes(null);
  return `<div class="cards of${isFlat ? 2 : brands.length}" data-scroll="offers">${tiers.flatMap((tier, step) => brands.map((_, brand) => {
    const oldTier = first - next, part = getPart(kind, tier, brand), old = oldTier > 0 && !hasFree && !entry.missing ? { ...getPart(kind, oldTier, 0), ...(kind === "psu" ? { effects: [["Provides", watts(entry.provides)]] } : {}) } : null, isLocked = step > 0;
    const table = `<table>${part.effects.map(([name, value], index) => `<tr><td>${name}</td><td>${old && String(old.effects[index][1]) !== String(value) ? `${old.effects[index][1]} &rarr; ` : ""}${value}</td></tr>`).join("")}</table>`;
    const picture = `<div class="picture">${getPartPicture(kind, brand, part.color)}</div>`, buy = buyButton(part.price, isLocked ? state.best * 1.6 : 0, "buyPart", part.name);
    return isFlat ? `<div class="card flat ${isLocked ? "locked" : ""}">${picture}<div><h2>${part.name}</h2><small>${part.note}</small></div>${table}${buy}</div>` : `<div class="card ${isLocked ? "locked" : ""}">${picture}<h2>${part.name}</h2><small>${part.note}</small>${table}${buy}</div>`;
  })).join("")}</div>`;
}

function getDataOffers() {
  const offers = DATASETS.filter(dataset => !state.datasets.includes(dataset.id) && state.kinds.includes(dataset.kind)).sort((a, b) => a.supports - b.supports).slice(0, 8);
  return offers.length ? `<div class="cards of2" data-scroll="offers">${offers.map(dataset => `<div class="card"><h2>${dot(dataset.kind)} ${dataset.name}</h2><small>${dataset.kind === "general" ? "General texts" : `Texts for ${getKind(dataset.kind).name} models`}</small><table><tr><td>Alone enough for</td><td>${parameters(dataset.supports)}</td></tr></table>${buyButton(roundPower(dataset.supports ** 0.68 * 0.06), dataset.supports / 6, "buyData", dataset.id)}</div>`).join("")}</div>` : `<p>You own everything there is right now.</p>`;
}

// ---------- modules for the rack ----------
/** The bay for the next module of this kind: a free one, otherwise the weakest of the same kind. -1 if there is none. */
function getTarget(entry, kind) {
  if (kind === "psu") return 5;
  if (kind === "network") return 6;
  const free = entry.bays.indexOf(null);
  if (free >= 0) return free;
  return entry.bays.reduce((weakest, other, index) => other.kind === kind && (weakest < 0 || other.tier < entry.bays[weakest].tier) ? index : weakest, -1);
}
const getBay = (entry, index) => [...entry.bays, entry.power, entry.network][index];

function getModuleOffers() {
  const kind = page.category, entry = state.machines[page.machineIndex], target = getTarget(entry, kind), name = getMachineName(entry), base = MODULES[kind], old = target < 0 ? null : getBay(entry, target), oldModule = old && getModule(old.kind, old.tier, old.brand);
  const highest = state.best > 1e11 ? 4 : state.best > 2e10 ? 2 : 1, free = entry.bays.filter(other => !other).length, isFixed = target > 4, kindName = kind === "gpu" ? base.name : base.name.toLowerCase();
  const [text, color] = isFixed ? old ? [`Replaces ${oldModule.name} in ${name}.`, "soft"] : [`${name} has no ${kindName} yet, it cannot run without one.`, "gold"]
    : target < 0 ? [`${name} is full and has no ${kindName}. Take another module out first.`, "gold"]
    : old ? [`${name} is full. A new one replaces its weakest ${kindName}, ${oldModule.name}.`, "gold"] : [`Goes into a free bay of ${name}, ${free} of 5 ${free === 1 ? "is" : "are"} free.`, "soft"];
  const getEffects = module => ({ gpu: () => [["VRAM", memory(module.memory)], ["Speed", percent(module.speed)], ["Power", watts(module.watts)]], ram: () => [["RAM", memory(module.memory)], ["Power", watts(module.watts)]], ssd: () => [["Storage", memory(module.memory)], ["Power", watts(module.watts)]], cpu: () => [["Answers", `+${module.answers} %`], ["Finds matches", `${module.finds}x`], ["Power", watts(module.watts)]],
    psu: () => [["Provides", watts(module.provides)]], network: () => [["Lost per further GPU module", `${Number(module.loss.toFixed(1))} %`], ["Power", watts(module.watts)]] })[kind]();
  return `<div class="goesinto ${color}">${text}</div><div class="cards of2" data-scroll="offers">${[highest, highest + 1].flatMap((tier, step) => [0, 1].map(brand => {
    const module = getModule(kind, tier, brand), before = oldModule && getEffects(oldModule), isLocked = step > 0;
    return `<div class="card module ${isLocked ? "locked" : ""}"><div class="picture"><svg viewBox="0 0 370 62">${getModuleFront(part(kind, tier, brand), 0, 0, 370, 62, true)}</svg></div><h2>${module.name}</h2><small>${module.note}</small>
      <table>${getEffects(module).map(([label, value], index) => `<tr><td>${label}</td><td>${before && before[index][1] !== value ? `${before[index][1]} &rarr; ` : ""}${value}</td></tr>`).join("")}</table>${target < 0 && !isLocked ? button("No bay for it", "", "", "", true) : buyButton(module.price, isLocked ? state.best * 1.6 : 0, "buyModule", `${kind}/${tier}/${brand}`)}</div>`;
  })).join("")}</div>`;
}

// ---------- the machine at the right ----------
const getBuildTabs = entry => `<div class="buildtabs ${entry.form}">${state.machines.map((other, index) => [other, index]).filter(([other]) => other.form === entry.form).map(([other, index]) => button(getMachineName(other), "chooseBuild", index, index === page.machineIndex ? "on" : "")).join("")}</div>`;
function getBuildState(entry) {
  const provided = entry.provides, next = getNextPlace(), [text, color] = entry.missing ? [getMissingText(entry), "gold"] : entry.isOn ? [entry.job.type === "free" ? "Running, no job" : `Running: ${JOBS[entry.job.type][0]}`, "good"] : ["Complete, but switched off", "soft"];
  return `<div class="buildstate"><div class="row"><span>Power</span><span>${provided ? `${Math.round(entry.watts).toLocaleString("en-US")} of ${watts(provided)}` : watts(0)}</span></div>${bar(() => provided ? entry.watts / provided : 0)}<span class="${color}">${text}</span>${next && page.category !== "garage" ? button(next.name, "openGarage") : ""}</div>`;
}

function getBuildPanel() {
  const entry = state.machines[page.machineIndex];
  const rows = PC_PARTS.map(([part], index) => { const kind = ["case", "board", "cpu", "cooler", "ram", "ssd", "psu"][index], installed = Object.values(entry.parts)[index], owned = kind === "psu" && installed ? `${installed.split(" ")[0]} ${watts(entry.provides)}` : installed; return `<button class="slot ${kind === page.category ? "on" : ""}" data-do="chooseCategory" data-argument="${kind}"><small>${part}</small><span class="${owned ? "" : "gold"}">${owned || "missing"}</span></button>`; }).join("");
  const slots = (entry.cards.length ? entry.cards : [null]).map(card => `<button class="slot ${card ? "" : "free"}" data-do="chooseCategory" data-argument="gpu"><small>GPU</small><span class="${entry.cards.some(Boolean) ? "" : "gold"}">${card || (entry.cards.length ? "free slot" : "missing")}</span></button>`).join("");
  return `<section class="panel build">${getBuildTabs(entry)}${rows}${slots}${getBuildState(entry)}</section>`;
}

/** The rack from the front with all 7 bays. The marked bay is the one the next module goes into. */
function getRackPanel() {
  const entry = state.machines[page.machineIndex], isModule = SERVER_KINDS.some(kind => kind[0] === page.category), target = isModule ? getTarget(entry, page.category) : -1, count = entry.bays.filter(other => other?.kind === "gpu").length;
  const bay = index => {
    const own = getBay(entry, index), module = own && getModule(own.kind, own.tier, own.brand), kind = own?.kind ?? ["psu", "network"][index - 5] ?? (isModule && target < 5 ? page.category : "gpu");
    return `<button class="bay ${own ? "" : index > 4 ? "needed" : "free"} ${index === target ? "target" : ""}" data-do="chooseCategory" data-argument="${kind}" ${own ? `data-tip="${module.name}"` : ""}><svg viewBox="0 0 280 36">${getModuleFront(own, 0, 0, 280, 36, entry.isOn)}</svg><span><b>${own ? `${MODULES[kind].name} ${module.short}` : index > 4 ? `${MODULES[kind].name} missing` : "Free bay"}</b><em>${own ? module.value : ""}</em></span></button>`;
  };
  return `<section class="panel build">${getBuildTabs(entry)}<div class="rackfront">${[0, 1, 2, 3, 4].map(bay).join("")}<hr>${[5, 6].map(bay).join("")}</div>
    ${count > 1 && entry.network ? `<div class="row together">${tipText(`${count} GPU modules together`, "The network unit connects them. A better one loses less speed.")}<span class="grow"></span><span>${percent(entry.together)} speed</span></div>` : ""}${getBuildState(entry)}</section>`;
}

// ---------- commands ----------
actions.chooseCategory = category => { page.category = category; render(); };
actions.chooseForm = form => { page.form = form; render(); };
actions.chooseBuild = index => { page.machineIndex = Number(index); render(); };
const pay = cost => { state.money -= cost; };
actions.buyGarage = () => { pay(GARAGES[++state.garage].price); while (state.machines.filter(entry => entry.form === "server").length < GARAGES[state.garage].servers) state.machines.push(server([], null, null)); render(); };
const addEmpty = () => state.machines.splice(state.machines.filter(entry => entry.form === "pc").length, 0, machine("pc", 0, 0, 0, 0, undefined, { isOn: false, missing: 8 }));
actions.buyPlace = () => { pay(PC_PLACES[state.machines.filter(entry => entry.form === "pc").length].price); addEmpty(); render(); };
actions.buyModule = argument => {
  const [kind, tier, brand] = argument.split("/"), entry = state.machines[page.machineIndex], target = getTarget(entry, kind), module = part(kind, Number(tier), Number(brand));
  pay(getModule(kind, module.tier, module.brand).price);
  if (kind === "psu") entry.power = module; else if (kind === "network") entry.network = module; else entry.bays[target] = module;
  updateServer(entry);
  render();
};
actions.buyFuse = () => { state.fuseLevel++; state.fuse = roundPower(150 * 2.5 ** state.fuseLevel); render(); };
actions.buyCooling = () => { state.coolingLevel++; state.temperature = Math.max(20, state.temperature - 2); render(); };
actions.buyPart = () => { const entry = state.machines[page.machineIndex], slot = entry.cards.indexOf(null); if (page.category === "gpu" && slot >= 0) entry.cards[slot] = "Voltara V7"; render(); };
actions.buyData = id => { state.datasets.push(id); render(); };

const shop = more => ({ name: "Shop", ...more });
const SHOP_STATES = [
  { id: "garage-1", name: "Garage, first one, PC 2 possible", setup: () => use(change(createEarly(), created => { created.best = 1.2e5; created.money = 410; created.goal = "buy the place for PC 2"; }), shop({ category: "garage" })) },
  { id: "garage-2", name: "Garage, bigger garage possible", setup: () => use(change(createTwo(), created => { created.best = 3.4e7; created.money = 26400; }), shop({ category: "garage" })) },
  { id: "garage-3", name: "Garage, workshop, server room possible", setup: () => use(change(createFirstRack(), created => { created.best = 4.3e10; created.money = 2.1e6; created.goal = "move into the server room"; created.machines[4] = server([part("gpu", 2), part("gpu", 2), part("ram", 1)], part("psu", 2), part("network", 1)); created.watts += 3780; created.fuse = 15000; created.fuseLevel = 5; }), shop({ category: "garage", form: "server" })) },
  { id: "garage-4", name: "Garage, server room", setup: () => use(createLate(), shop({ category: "garage", form: "server" })) },
  { id: "server-empty", name: "Server, empty rack", setup: () => use(createFirstRack(), shop({ category: "gpu", form: "server" })) },
  { id: "server-half", name: "Server, half full", setup: () => use(createLate(), shop({ category: "ram", form: "server", machineIndex: 5 })) },
  { id: "server-full", name: "Server, full, replaces the weakest module", setup: () => use(createLate(), shop({ category: "gpu", form: "server", machineIndex: 4 })) },
  { id: "server-no-bay", name: "Server, full, no module of this kind", setup: () => use(createLate(), shop({ category: "ssd", form: "server", machineIndex: 4 })) },
  { id: "server-cpu", name: "Server, processor modules", setup: () => use(createLate(), shop({ category: "cpu", form: "server", machineIndex: 5 })) },
  { id: "server-power", name: "Server, power units", setup: () => use(createLate(), shop({ category: "psu", form: "server", machineIndex: 5 })) },
  { id: "server-network", name: "Server, network units", setup: () => use(createLate(), shop({ category: "network", form: "server", machineIndex: 4 })) },
  { id: "pc-gpu", name: "PC parts, GPUs with 4 brands", setup: () => use(createTwo(), shop({ category: "gpu", machineIndex: 1 })) },
  { id: "pc-cpu", name: "PC parts, CPUs with 3 brands", setup: () => use(createTwo(), shop({ category: "cpu", machineIndex: 0 })) },
  { id: "pc-psu", name: "PC parts, endless power supplies", setup: () => use(createLate(), shop({ category: "psu", machineIndex: 0 })) },
  { id: "pc-empty", name: "PC 4 without parts", setup: () => use(createLate(), shop({ category: "case", machineIndex: 3 })) },
];
