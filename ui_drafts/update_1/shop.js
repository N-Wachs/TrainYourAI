// Draft 4: the garage with its three sizes, and the parts for PCs and servers.
const CATEGORY_TEXTS = { data: ["Training data", "Bigger models need more texts. Special texts make specialists, they are worth more."], garage: ["Garage", "A bigger garage has more places. Fuse and cooling can always be improved."], own: ["Your parts", "Install parts by hand in a machine that is switched off."] };
const ENDLESS = ["gpu", "ram", "ssd", "psu"];

pages.Shop = () => {
  page.category ??= "gpu";
  page.form ??= "pc";
  const hasServers = state.machines.some(entry => entry.form === "server"), kinds = page.form === "server" ? SERVER_KINDS : PC_KINDS;
  if (state.machines[page.machineIndex]?.form !== page.form) page.machineIndex = state.machines.findIndex(entry => entry.form === page.form);
  const [title, text] = CATEGORY_TEXTS[page.category] || [kinds.find(kind => kind[0] === page.category)[1], KIND_TIPS[page.category]];
  return `<div class="shop"><div class="filters"><div class="formswitch">${button("PC", "chooseForm", "pc", page.form === "pc" ? "on" : "")}<span ${hasServers ? "" : `data-tip="Servers need the Workshop and a bay in its rack."`}><button style="width:100%" class="${page.form === "server" ? "on" : ""}" data-do="chooseForm" data-argument="server" ${hasServers ? "" : "disabled"}>Server</button></span></div>
      ${kinds.map(([id, name]) => button(name, "chooseCategory", id, `filter ${id === page.category ? "on" : ""}`)).join("")}<hr>${[["data", "Training data"], ["garage", "Garage"], ["own", "Your parts"]].map(([id, name]) => button(name, "chooseCategory", id, `filter ${id === page.category ? "on" : ""}`)).join("")}</div>
    <section class="offers"><h1>${title}</h1><p>${text}</p>${page.category === "garage" ? getGarageOffers() : page.category === "data" ? getDataOffers() : page.category === "own" ? `<p>Nothing here. Ordered and removed parts appear in this list.</p>` : getPartOffers()}</section>${getBuildPanel(kinds)}</div>`;
};

/** A button with the price, or why it cannot be bought. */
function buyButton(cost, from, action, argument = "") {
  if (state.best < from) return button(`First train a model with ${parameters(from)}`, "", "", "", true);
  return button(price(cost), action, argument, "main", state.money < cost, state.money < cost ? `${price(cost - state.money)} missing` : "");
}

// ---------- garage ----------
/** Seen from above: places for PCs and the rack, bought ones are filled. */
function getGaragePlan(level) {
  const garage = GARAGES[level], [width, height] = [[120, 104], [148, 118], [178, 124]][level], isHere = level === state.garage, pcs = isHere ? state.machines.filter(entry => entry.form === "pc").length : 0, servers = isHere ? state.machines.filter(entry => entry.form === "server").length : 0;
  const place = (x, y, w, h, isOwned) => `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="2.5" fill="${isOwned ? "var(--accent)" : "var(--raised)"}" stroke="var(--soft)" stroke-width="1"/>`;
  const spots = [[16, 14], [48, 14], [80, 14], [112, 14]];
  return `<svg viewBox="0 0 186 130"><g transform="translate(${(186 - width) / 2} ${(130 - height) / 2})"><path d="M${width / 2 - 26} ${height}H3V3H${width - 3}V${height}H${width / 2 + 26}" fill="none" stroke="var(--soft)" stroke-width="3"/><path d="M${width / 2 - 24} ${height}h48" stroke="var(--line)" stroke-width="3"/>
    ${spots.slice(0, garage.pcs).map(([x, y], index) => place(x, y, 20, 26, index < pcs)).join("")}${garage.servers ? `<rect x="136" y="50" width="32" height="54" rx="3" fill="none" stroke="var(--soft)"/>` + Array.from({ length: 4 }, (_, index) => place(140, 90 - index * 12.5, 24, 9, index < servers)).join("") : ""}</g></svg>`;
}

function getGarageOffers() {
  const pcs = state.machines.filter(entry => entry.form === "pc").length, servers = state.machines.filter(entry => entry.form === "server").length, garage = GARAGES[state.garage];
  const places = (name, owned, all, list, text, action, missing) => `<div class="card"><div class="head"><h2>${name}</h2><b>${owned} of ${all}</b></div><p>${owned < all ? text : missing}</p>${owned < all ? buyButton(list[owned].price, list[owned].from, action) : ""}</div>`;
  const upgrade = (name, names, level, effect, use, action, base) => { const power = value => 150 * 2.5 ** value, title = value => value < names.length ? names[value] : `${names[names.length - 1]} ${value - names.length + 2}`; return `<div class="card"><div class="head"><h2>${name}</h2><b>${watts(roundPower(power(level)))} &rarr; ${watts(roundPower(power(level + 1)))}</b></div><p>${title(level + 1)} instead of ${title(level)}</p><p>${use}</p>${buyButton(roundPower(base * 6 ** level), 0, action)}</div>`; };
  return `<div class="garages">${GARAGES.map((entry, level) => { const isHere = level === state.garage; return `<div class="card ${isHere ? "here" : ""} ${level > state.garage && state.best < entry.from ? "locked" : ""}"><div class="plan2">${getGaragePlan(level)}</div><h2>${entry.name}</h2><p>${entry.text}<br>About ${entry.size}</p>${isHere ? `<span class="state" style="color:var(--accent)">You are here</span>` : level < state.garage ? `<span class="state soft">You were here before</span>` : level > state.garage + 1 ? button("After the bigger garage", "", "", "", true) : buyButton(entry.price, entry.from, "buyGarage")}</div>`; }).join("")}</div>
    <div class="upgrades">${places("Places for PCs", pcs, garage.pcs, PC_PLACES, `Room for PC ${pcs + 1}. It is empty, a PC needs all 8 kinds of parts.`, "buyPlace", state.garage < 1 ? "All places are used. The bigger garage has 4." : "All places are used.")}
    ${garage.servers ? places("Bays for servers", servers, garage.servers, SERVER_PLACES, `The next free bay of the rack. A server needs its own parts.`, "buyBay", "The rack is full.") : `<div class="card locked"><div class="head"><h2>Bays for servers</h2></div><p>Only the Workshop has a rack.</p></div>`}
    ${upgrade("Fuse", FUSE_NAMES, state.fuseLevel, "Allows", `All machines use ${watts(state.watts)}`, "buyFuse", 260)}${upgrade("Cooling", COOLING_NAMES, state.coolingLevel, "Cools", `The garage has ${state.temperature} °C now`, "buyCooling", 220)}</div>`;
}
const roundPower = value => { const step = 10 ** (Math.floor(Math.log10(value)) - 1); return Math.round(value / step) * step; };

// ---------- parts ----------
/** Example values for one tier of a part. */
function getPart(kind, tier, brand, isServer) {
  const [brandName, note, color, factor] = BRANDS[kind][brand], power = 1e4 * 3.75 ** (tier - 1), cost = 60 * 2.4 ** (tier - 1 + (["case", "board", "cooler"].includes(kind) ? isServer ? 9 : tier : 0)) * (isServer ? 2.6 : 1), letter = isServer ? "A" : { gpu: brandName === "Voltara" ? "V" : brandName === "Kestrel" ? "K" : "", ram: "R", ssd: "S", cpu: "C" }[kind] || "";
  const scale = isServer ? 2 : 1, series = kind === "gpu" ? { Pyrrhon: "Ember ", Boreon: "Frost " }[brandName] || "" : "";
  const list = (names, serverNames) => { const chosen = isServer ? serverNames : names; return tier <= chosen.length ? chosen[tier - 1] : `${chosen[chosen.length - 1]} ${tier - chosen.length + 1}`; };
  const step = Math.ceil(tier / 2), w = value => Math.round(value * (factor.watts || 1));
  const values = {
    gpu: () => [series + letter + tier, [["VRAM", memory(power * scale)], ["Speed", percent(factor.speed || 1)], ["Power", watts(w((60 + tier * 32) * (isServer ? 1.7 : 1)))]], cost],
    ram: () => [(isServer ? "E" : "R") + tier, [["RAM", memory(power * scale * (factor.memory || 1))]], cost * 0.4],
    ssd: () => [(isServer ? "E" : "S") + tier, [["Storage", memory(power * 6 * scale * (factor.memory || 1))]], cost * 0.25],
    psu: () => { const provides = roundPower((isServer ? 1500 : 150) * 1.42 ** (tier - 1)); return [watts(provides), [["Provides", watts(provides)]], cost * 0.3]; },
    cpu: () => [(isServer ? "E" : "C") + 2 ** step * (isServer ? 2 : 1), [["Finds matches", step + "x"], ["Answers", `+${(step - 1) * 10} %`], ["Power", watts(w(15 + step * 22))]], cost * 0.5],
    board: () => [list(["Uno", "Duo", "Trio", "Quattro"], ["Octo"]), [[isServer ? "Card slots" : "GPU slots", isServer ? 8 : Math.min(4, step)]], cost * 0.4],
    case: () => [list(["Mini", "Tower", "Big Tower"], ["Rack 2U", "Rack 4U"]), [["Room for", isServer ? "8 cards" : `${Math.min(4, step + 1)} GPUs`], ["Less heat", `${step * 3 + (brandName === "Monolit" ? 5 : 0)} %`]], cost * 0.3],
    cooler: () => [list(["Breeze", "Wind", "Storm", "Blizzard"], ["Gale", "Hurricane"]), [["Less heat", `${Math.round(step * 6 * (brand ? 1.2 : 1))} %`]], cost * 0.2],
  }[kind]();
  return { name: `${brandName} ${values[0]}`, note, color, effects: values[1], price: Number((values[2] * (factor.price || 1)).toPrecision(3)) };
}

function getPartOffers() {
  const kind = page.category, isServer = page.form === "server", brands = BRANDS[kind], isEndless = ENDLESS.includes(kind), entry = state.machines[page.machineIndex];
  const highest = state.garage === 2 ? 13 : state.best > 1e6 ? 7 : 2, finite = { board: isServer ? 1 : 4, case: isServer ? 2 : 3, cooler: isServer ? 2 : 4 }[kind], first = isEndless || kind === "cpu" ? highest : Math.min(finite, state.garage === 2 ? finite : 2);
  const next = kind === "cpu" ? 2 : 1, tiers = !finite ? [first, first + next] : first < finite ? [first, first + 1] : [first], isFlat = brands.length === 4, hasFree = kind === "gpu" && entry.cards.includes(null);
  return `<div class="cards of${isFlat ? 2 : brands.length}" data-scroll="offers">${tiers.flatMap((tier, step) => brands.map((_, brand) => {
    const oldTier = first - next, part = getPart(kind, tier, brand, isServer), old = oldTier > 0 && !hasFree && !entry.missing ? { ...getPart(kind, oldTier, 0, isServer), ...(kind === "psu" ? { effects: [["Provides", watts(entry.provides)]] } : {}) } : null, isLocked = step > 0;
    const table = `<table>${part.effects.map(([name, value], index) => `<tr><td>${name}</td><td>${old && String(old.effects[index][1]) !== String(value) ? `${old.effects[index][1]} &rarr; ` : ""}${value}</td></tr>`).join("")}</table>`;
    const picture = `<div class="picture">${getPartPicture(kind, brand, part.color, isServer)}</div>`, buy = buyButton(part.price, isLocked ? state.best * 1.6 : 0, "buyPart", part.name);
    return isFlat ? `<div class="card flat ${isLocked ? "locked" : ""}">${picture}<div><h2>${part.name}</h2><small>${part.note}</small></div>${table}${buy}</div>` : `<div class="card ${isLocked ? "locked" : ""}">${picture}<h2>${part.name}</h2><small>${part.note}</small>${table}${buy}</div>`;
  })).join("")}</div>`;
}

function getDataOffers() {
  const offers = DATASETS.filter(dataset => !state.datasets.includes(dataset.id) && state.kinds.includes(dataset.kind)).sort((a, b) => a.supports - b.supports).slice(0, 8);
  return offers.length ? `<div class="cards of2" data-scroll="offers">${offers.map(dataset => `<div class="card"><h2>${dot(dataset.kind)} ${dataset.name}</h2><small>${dataset.kind === "general" ? "General texts" : `Texts for ${getKind(dataset.kind).name} models`}</small><table><tr><td>Alone enough for</td><td>${parameters(dataset.supports)}</td></tr></table>${buyButton(roundPower(dataset.supports ** 0.68 * 0.06), dataset.supports / 6, "buyData", dataset.id)}</div>`).join("")}</div>` : `<p>You own everything there is right now.</p>`;
}

// ---------- the machine at the right ----------
function getBuildPanel(kinds) {
  const entry = state.machines[page.machineIndex], name = getMachineName(entry), isServer = entry.form === "server", gpuName = isServer ? "Accelerators" : "GPUs", next = getNextPlace();
  const tabs = state.machines.map((other, index) => [other, index]).filter(([other]) => other.form === entry.form);
  const rows = (isServer ? SERVER_PARTS : PC_PARTS).map(([part], index) => { const kind = ["case", "board", "cpu", "cooler", "ram", "ssd", "psu"][index], installed = Object.values(entry.parts)[index], owned = kind === "psu" && installed ? `${installed.split(" ")[0]} ${watts(entry.provides)}` : installed; return `<button class="slot ${kind === page.category ? "on" : ""}" data-do="chooseCategory" data-argument="${kind}"><small>${part}</small><span class="${owned ? "" : "gold"}">${owned || "missing"}</span></button>`; }).join("");
  const cards = entry.cards.length ? entry.cards : [null];
  const slots = cards.map(card => isServer ? `<button class="slot ${card ? "" : "free"}" data-do="chooseCategory" data-argument="gpu" ${card ? `data-tip="${card}"` : ""}>${card ? `${dotColor(card)}<span>${card.replace("Voltara ", "").replace("Pyrrhon ", "").replace("Boreon ", "").replace("Kestrel ", "")}</span>` : "free"}</button>` : `<button class="slot ${card ? "" : "free"}" data-do="chooseCategory" data-argument="gpu"><small>GPU</small><span class="${entry.cards.some(Boolean) ? "" : "gold"}">${card || (entry.cards.length ? "free slot" : "missing")}</span></button>`).join("");
  const provided = entry.provides, [text, color] = entry.missing ? [`${entry.missing} of 8 parts missing`, "gold"] : entry.isOn ? [entry.job.type === "free" ? "Running, no job" : `Running: ${JOBS[entry.job.type][0]}`, "good"] : ["Complete, but switched off", "soft"];
  return `<section class="panel build"><div class="buildtabs">${tabs.map(([other, index]) => button(getMachineName(other), "chooseBuild", index, index === page.machineIndex ? "on" : "", false, getMachineName(other))).join("")}</div>${rows}
    ${isServer ? `<small>${gpuName}, ${entry.cards.filter(Boolean).length} of 8</small><div class="cardslots">${slots}</div>` : slots}
    <div class="buildstate"><div class="row"><span>Power</span><span>${provided ? `${Math.round(entry.watts).toLocaleString("en-US")} of ${watts(provided)}` : watts(0)}</span></div>${bar(() => provided ? entry.watts / provided : 0)}<span class="${color}">${text}</span>${next && page.category !== "garage" ? button(next.name, "openGarage") : ""}</div></section>`;
}
const dotColor = card => `<i class="dot" style="background:${(BRANDS.gpu.find(brand => card.startsWith(brand[0])) || BRANDS.gpu[0])[2]}"></i>`;

// ---------- commands ----------
actions.chooseCategory = category => { page.category = category; render(); };
actions.chooseForm = form => { page.form = form; if (!KIND_TIPS[page.category]) page.category = "gpu"; render(); };
actions.chooseBuild = index => { page.machineIndex = Number(index); render(); };
const pay = cost => { state.money -= cost; };
actions.buyGarage = () => { pay(GARAGES[++state.garage].price); render(); };
const addEmpty = form => state.machines.splice(form === "pc" ? state.machines.filter(entry => entry.form === "pc").length : state.machines.length, 0, machine(form, 0, 0, 0, 0, undefined, { isOn: false, missing: 8 }));
actions.buyPlace = () => { pay(PC_PLACES[state.machines.filter(entry => entry.form === "pc").length].price); addEmpty("pc"); render(); };
actions.buyBay = () => { pay(SERVER_PLACES[state.machines.filter(entry => entry.form === "server").length].price); addEmpty("server"); render(); };
actions.buyFuse = () => { state.fuseLevel++; state.fuse = roundPower(150 * 2.5 ** state.fuseLevel); render(); };
actions.buyCooling = () => { state.coolingLevel++; state.temperature = Math.max(20, state.temperature - 2); render(); };
actions.buyPart = () => { const entry = state.machines[page.machineIndex], slot = entry.cards.indexOf(null); if (page.category === "gpu" && slot >= 0) entry.cards[slot] = page.form === "server" ? "Voltara A13" : "Voltara V7"; render(); };
actions.buyData = id => { state.datasets.push(id); render(); };

const shop = more => ({ name: "Shop", ...more });
const SHOP_STATES = [
  { id: "garage-3", name: "Garage, workshop with servers", setup: () => use(change(createLate(), created => created.machines.splice(7, 1)), shop({ category: "garage", form: "server" })) },
  { id: "garage-1", name: "Garage, first one, PC 2 possible", setup: () => use(change(createEarly(), created => { created.best = 1.2e5; created.money = 410; created.goal = "buy the place for PC 2"; }), shop({ category: "garage" })) },
  { id: "garage-2", name: "Garage, bigger garage possible", setup: () => use(change(createTwo(), created => { created.best = 3.4e7; created.money = 26400; }), shop({ category: "garage" })) },
  { id: "server-gpu", name: "Server parts, 8 cards", setup: () => use(createLate(), shop({ category: "gpu", form: "server", machineIndex: 5 })) },
  { id: "server-full", name: "Server parts, all 8 cards installed", setup: () => use(createLate(), shop({ category: "ram", form: "server", machineIndex: 4 })) },
  { id: "server-case", name: "Server parts, chassis", setup: () => use(createLate(), shop({ category: "case", form: "server", machineIndex: 6 })) },
  { id: "pc-gpu", name: "PC parts, GPUs with 4 brands", setup: () => use(createTwo(), shop({ category: "gpu", machineIndex: 1 })) },
  { id: "pc-cpu", name: "PC parts, CPUs with 3 brands", setup: () => use(createTwo(), shop({ category: "cpu", machineIndex: 0 })) },
  { id: "pc-psu", name: "PC parts, endless power supplies", setup: () => use(createLate(), shop({ category: "psu", machineIndex: 0 })) },
  { id: "pc-empty", name: "PC 4 without parts", setup: () => use(createLate(), shop({ category: "case", machineIndex: 3 })) },
];
