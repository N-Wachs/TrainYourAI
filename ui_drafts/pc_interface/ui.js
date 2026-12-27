const $ = selector => document.querySelector(selector);
const SUFFIXES = ["K", "M", "B", "T", "Qa"];
const cut = (value, digits) => (Math.floor(value * 10 ** digits + 1e-6) / 10 ** digits).toFixed(digits);
function parameters(value) {
  if (value < 1e5) return Math.floor(value + 1e-6).toLocaleString("en-US");
  let i = -1; while (value >= 1000 && i < SUFFIXES.length - 1) { value /= 1000; i++; }
  return cut(value, i === 0 ? 1 : 2) + SUFFIXES[i];
}
function money(value) {
  if (Math.abs(value) < 1000) return "$" + value.toFixed(2);
  return "$" + (value < 1e6 ? Math.floor(value).toLocaleString("en-US") : cut(value / 1e6, 2) + "M");
}
const price = value => "$" + (value < 1e6 ? value.toLocaleString("en-US") : (value / 1e6).toFixed(value % 1e5 ? 2 : 1) + "M");

const ICONS = {
  overview: '<path d="M4 26l8-9 6 5L30 7"/><path d="M22 7h8v8"/>',
  market: '<path d="M4 13l3-8h20l3 8"/><path d="M4 13a4.3 4.3 0 0 0 8.7 0 4.3 4.3 0 0 0 8.6 0 4.3 4.3 0 0 0 8.7 0"/><path d="M7 18v11h20V18"/>',
  chat: '<path d="M7 5h20a4 4 0 0 1 4 4v11a4 4 0 0 1-4 4H16l-8 6v-6H7a4 4 0 0 1-4-4V9a4 4 0 0 1 4-4z"/>',
  shop: '<path d="M6 11h22l-2 18H8z"/><path d="M12 14V9a5 5 0 0 1 10 0v5"/>',
  tokenizer: '<rect x="3" y="10" width="12" height="14" rx="3"/><rect x="19" y="10" width="12" height="14" rx="3"/><path d="M15 17h4"/>',
};
const APPS = [["overview", "Training"], ["tokenizer", "Tokenizer"], ["market", "Market"], ["chat", "Chat"], ["shop", "Shop"]];
const TOKEN_COLORS = ["#f0b9a0", "#a9d3c5", "#e8d38c", "#b9c4ea", "#dcb3d4", "#bcd79a"];
const tokenColor = text => TOKEN_COLORS[[...text].reduce((a, c) => a * 31 + c.charCodeAt(0) >>> 0, 7) % TOKEN_COLORS.length];
const block = (text, extra = "") => `<span class="block ${extra}" style="background:${tokenColor(text)}">${text}</span>`;
const escapeHtml = text => text.replace(/[&<>"]/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);

const DIGIT_COUNT = 12;

const View = { app: "overview", type: "base", run: 0, isSetup: false, share: 0.3, excluded: [], source: "base", pace: "countdown", market: "base", chat: "base", category: "gpu", pc: 0, messages: [], typing: null, lastQuestion: null, says: "", saysTimer: 0 };
const rate = value => value < 100 ? value.toFixed(1) : String(Math.round(value));
const clock = seconds => seconds < 60 ? Math.ceil(seconds) + " s" : Math.floor(seconds / 60) + ":" + String(Math.floor(seconds % 60)).padStart(2, "0") + " min";
const percent = value => Math.round(value * 100) + " %";
const live = key => `<span data-live="${key}"></span>`;

// ---------- what the training page currently shows ----------
const shownRun = () => View.isSetup ? null : S.runs[Math.min(View.run, S.runs.length - 1)] || null;
/** The planned run: which PCs work on it, how big it can become. */
const setupPcs = () => Rules.freePcs().filter(i => !View.excluded.includes(i));
function setup() {
  const pcs = setupPcs(), type = View.type;
  return { type, pcs, limit: type === "base" ? Rules.limit(pcs) : Rules.baseSize() };
}
/** The slider works in equal steps of growth. Sizes are rounded to two digits, like 5,000 or 140,000. */
function chosenSize() {
  const { type, limit } = setup();
  if (type !== "base") return pcsFit(Rules.baseSize()) ? Rules.baseSize() : 0;
  if (limit < SMALLEST_RUN) return 0;
  if (View.share >= 0.999) return limit;
  return Math.min(limit, Number((SMALLEST_RUN * (limit / SMALLEST_RUN) ** View.share).toPrecision(2)));
}
const pcsFit = p => p <= Rules.vram(setupPcs()) + (setupPcs().length ? Rules.ram(setupPcs()) : 0);
const shownSize = () => shownRun() ? shownRun().p : chosenSize();
const hasNews = app => app === "market" ? TYPE_IDS.some(t => Rules.isNew(t) && Rules.novelty(t) > 0) : app === "tokenizer" ? S.runs.some(run => !run.page && run.pages.length < PAGES_PER_RUN) : false;

const Live = {
  money: () => money(S.money), net: () => (S.income - S.bill >= 0 ? "+" : "") + money(S.income - S.bill) + " /s",
  mainParameters: () => S.models.base ? parameters(S.models.base.p) : "none yet", stageName: () => S.models.base ? stageName(S.models.base) : "",
  power: () => Rules.watts().toLocaleString("en-US") + " W", heat: () => Rules.temperature() + " °C",
  since: () => shownRun() ? clock(shownRun().seconds) : "", bonus: () => shownRun() ? "x " + Rules.tokenBonus(shownRun()).toFixed(2) : "",
  runRate: () => shownRun() ? rate(Rules.tokensPerSecond(shownRun(), shownRun().pcs)) : "",
  testLeft: () => shownRun() && shownRun().testing ? Math.ceil(shownRun().testing.left) + " s" : "", testAge: () => { const r = shownRun(); return r && r.test ? "tested " + clock(r.seconds - r.test.at) + " ago" : "not tested yet"; },
  pageLeft: () => { const r = shownRun(); return r && r.page ? Math.ceil(r.page.left) + " s" : ""; },
  time: () => { const x = setup(); return x.pcs.length && chosenSize() ? "about " + clock(Rules.secondsFor(x.type, chosenSize(), x.pcs)) : x.pcs.length ? "does not fit" : "no free PC"; },
  memory: () => { const x = setup(), p = chosenSize(); if (!p) return "nothing"; const share = Rules.ramShare(p, x.pcs); return share < 0.001 ? "VRAM only" : `VRAM ${percent(1 - share)}, RAM ${percent(share)}`; },
  slower: () => { const x = setup(), p = chosenSize(), k = p ? Rules.slowness(p, x.pcs) : 1; return k > 1.005 ? k.toFixed(1) + " times slower" : "full speed"; },
  willSpeak: () => chosenSize() ? STAGES[Math.floor(getStage(chosenSize())) - 1].name : "nothing", willAnswer: () => chosenSize() ? rate(Rules.tokensPerSecond({ p: chosenSize() }, setup().pcs)) + " tok/s" : "0 tok/s",
  says: () => View.says, typing: () => View.typing ? View.typing.shown : "", bill: () => "-" + money(S.bill) + " /s",
};
TYPE_IDS.forEach(type => {
  Live["income_" + type] = () => money(Rules.income(type)) + " /s"; Live["value_" + type] = () => S.releases[type] ? percent(Rules.valueShare(S.releases[type].age)) : "";
  Live["letters_" + type] = () => S.models[type] ? Math.round(Rules.lettersPerSecond(S.models[type])) + " letters/s" : "";
  Live["rate_" + type] = () => S.models[type] ? rate(Rules.tokensPerSecond(S.models[type])) : "0";
});
const Bars = { page: () => shownRun() && shownRun().page ? shownRun().page.left / PAGE_SECONDS : 0, test: () => shownRun() && shownRun().testing ? 1 - shownRun().testing.left / shownRun().testing.total : 0 };
TYPE_IDS.forEach(type => { Bars["value_" + type] = () => S.releases[type] ? Rules.valueShare(S.releases[type].age) : 0; });
const stageName = model => STAGES[Math.floor(Rules.stage(model)) - 1].name;

const Templates = {
  overview() {
    const run = shownRun(), free = Rules.freePcs();
    const digits = Array.from({ length: DIGIT_COUNT }, (_, k) => '<span class="digit">0</span>' + (k < DIGIT_COUNT - 1 && (DIGIT_COUNT - 1 - k) % 3 === 0 ? "<i>,</i>" : "")).join("");
    const card = type => {
      const m = S.models[type], t = TYPES[type];
      if (!m) return `<div class="raised model empty"><h2>${t.name}</h2><p>${Rules.isUnlocked(type) ? "Not trained yet" : `From ${parameters(t.from)}`}</p></div>`;
      return `<div class="raised model"><h2>${t.name}</h2><strong>${parameters(m.p)}</strong><p>Index ${aiIndex(m).toFixed(1)}</p><p class="rate" data-tip="Tokens per second: how fast this model answers on your hardware."><b>${live("rate_" + type)}</b> tok/s</p>${Rules.isNew(type) && Rules.novelty(type) > 0 ? `<button data-release-page="${type}">Release</button>` : ""}</div>`;
    };
    return `<div class="overview"><div class="models">${TYPE_IDS.map(card).join("")}</div>
      <div class="raised lab"><div class="tabs">${S.runs.map((r, k) => `<button data-run="${k}" class="${r === run ? "on" : ""}">${TYPES[r.type].name} in training</button>`).join("")}<button data-setup class="${run ? "" : "on"}">New training</button></div>
      ${run ? Templates.running(run, digits) : Templates.setup(digits, free)}</div>
      <div class="tiles"><div class="raised tile"><small data-tip="Fast memory of the GPUs. Models that fit in it completely run at full speed.">VRAM of all PCs</small><strong>${parameters(Rules.vram(Rules.allPcs()))}</strong><button data-go="gpu">Get a GPU</button></div>
        <div class="raised tile"><small data-tip="Makes room for bigger models. The part in the RAM runs 5 times slower.">RAM of all PCs</small><strong>${parameters(Rules.ram(Rules.allPcs()))}</strong><button data-go="ram">Get RAM</button></div>
        <div class="raised tile"><small data-tip="The texts the AI learns from. A big model needs a lot of them.">Data allows</small><strong>${parameters(Rules.dataLimit())}</strong><button data-go="data">${DATASETS[S.data].name}</button></div>
        <div class="raised tile"><small>PCs</small><strong>${S.pcs.length - free.length - S.pcs.filter(pc => !Rules.runs(pc)).length} <em>busy, ${free.length} free</em></strong>${S.pcs.some(pc => !Rules.runs(pc)) ? `<button data-build="${S.pcs.findIndex(pc => !Rules.runs(pc))}">Finish PC ${S.pcs.findIndex(pc => !Rules.runs(pc)) + 1}</button>` : `<p>${Rules.heatFactor() < 1 ? `<span class="bad">Too hot, ${percent(Rules.heatFactor())} speed</span>` : "All complete"}</p>`}</div></div></div>`;
  },
  setup(digits, free) {
    const x = setup(), isBase = View.type === "base", vram = Rules.vram(x.pcs), room = x.pcs.length ? vram + Rules.ram(x.pcs) : 0;
    const border = x.limit > SMALLEST_RUN ? Math.min(1, Math.log(Math.max(vram, SMALLEST_RUN) / SMALLEST_RUN) / Math.log(x.limit / SMALLEST_RUN)) : 1;
    return `<div class="plan"><div class="choose ${isBase ? "" : "fixed"}"><div class="kinds">${TYPE_IDS.map(type => `<button data-type="${type}" class="${type === View.type ? "on" : ""}" ${Rules.isUnlocked(type) && !S.runs.some(r => r.type === type) ? "" : "disabled"}>${TYPES[type].name}</button>`).join("")}</div>
        <p>${isBase ? "How many parameters should the new model have? It learns from zero." : `Takes your base model with ${parameters(Rules.baseSize())} parameters and teaches it ${TYPES[View.type].learns}.${pcsFit(Rules.baseSize()) ? "" : ' <span class="bad">It does not fit in the chosen PCs.</span>'}`}</p>
        <div class="digits small">${digits}</div>
        ${isBase ? `<div class="sizer"><div class="zones"><span style="width:${border * 100}%">VRAM</span>${border < 0.999 ? "<span>+ RAM</span>" : ""}</div><input type="range" id="size" min="0" max="1000" aria-label="Parameters"></div><div class="scale"><span>1,000</span><span>${x.limit ? `at most ${parameters(x.limit)}, limited by ${room <= Rules.dataLimit() ? "memory" : "data"}` : "no free PC"}</span></div>` : ""}</div>
      <div class="field facts"><table><tr><td>Memory</td><td>${live("memory")}</td></tr><tr><td>Speed</td><td>${live("slower")}</td></tr><tr><td data-tip="In this time it learns most of what it can. You can train as long as you like.">Learns most in</td><td>${live("time")}</td></tr><tr><td>Can reach</td><td>${live("willSpeak")}</td></tr><tr><td data-tip="How fast the model answers on these PCs, also in the tests.">Answers with</td><td>${live("willAnswer")}</td></tr></table>
        <div class="pcpick">${S.pcs.map((pc, i) => `<button data-pick="${i}" class="${x.pcs.includes(i) ? "on" : ""}" ${free.includes(i) ? "" : "disabled"}>PC ${i + 1}</button>`).join("")}</div>
        <button class="main" data-start>Start training</button></div></div>`;
  },
  running(run, digits) {
    const base = S.models.base, t = run.test, last = run.lastTest, number = v => v === undefined ? "" : v.toFixed(v < 10 ? 1 : 0);
    const compared = base ? Rules.measure(base, run.tests) : null, done = run.testing ? Math.floor((1 - run.testing.left / run.testing.total) * run.tests.length) : 0;
    const change = t && last ? t.index - last.index : null;
    const note = !t ? "Test the model to see how good it is." : change === null ? "Test again later to see the progress." : change < 0.15 ? "Hardly any progress since the last test." : `${change.toFixed(1)} points better than in the last test.`;
    return `<div class="lablive"><div class="choose"><div class="digits tiny">${digits}</div><div class="loss"><div class="row"><b class="grow" data-tip="How often the AI is wrong while guessing the next token. When the curve gets flat, it hardly learns anymore.">Loss</b><span>training for ${live("since")}</span></div><canvas id="loss"></canvas></div>
        <div class="field live"><small>It says right now</small><div data-live="says"></div></div></div>
      <div class="field exam"><div class="row"><div class="grow"><small data-tip="Sums up what a model can do. The same scale for all models.">AI Index</small><strong>${t ? t.index.toFixed(1) : "?"}</strong></div><div class="compare2">${last ? `<span>last test <b>${last.index.toFixed(1)}</b></span>` : ""}${compared ? `<span>${run.type === "base" ? "current base" : "base model"} <b>${compared.index.toFixed(1)}</b></span>` : ""}</div></div>
        <table><tr><th>Test</th><th></th><th>Now</th><th>Last</th><th>Base</th></tr>${run.tests.map((test, k) => { const isRunning = run.testing && k === done, waits = run.testing && k >= done; const now = run.testing && k < done ? testScore(test, run.testing.model) : t && !waits ? t.scores[k] : undefined; const before = run.testing ? (t ? t.scores[k] : undefined) : last ? last.scores[k] : undefined;
          return `<tr class="${test.good === run.type ? "own" : ""}"><td data-tip="${test.about}">${test.name}</td><td><span class="bar"><span style="width:${now || 0}%"></span></span></td><td><b>${isRunning ? "..." : number(now)}</b></td><td>${number(before)}</td><td>${compared ? number(compared.scores[k]) : ""}</td></tr>`; }).join("")}</table>
        <p>${run.testing ? `The training pauses while the model answers. ${live("testLeft")} left` : note}</p>
        <div class="row"><button class="grow" data-test ${run.testing ? "disabled" : ""}>${run.testing ? "Testing" : `Run tests, ${Math.round(Rules.testSeconds(run))} s`}</button><button class="grow" data-app="tokenizer">Tokenizer ${live("bonus")}</button><button class="main grow" data-finish>Finish training</button></div></div></div>`;
  },
  tokenizer() {
    const run = shownRun() || S.runs[0];
    if (!run) return `<div class="still"><div class="stillpicture">${["to", "ken", "iz", "er"].map(t => block(t)).join("")}</div><h2>The tokenizer rests</h2><p>It only works while a model is training.</p><button class="main" data-app="overview">Go to training</button></div>`;
    const kinds = run.type === "base" ? TYPE_IDS : [run.type], page = run.page;
    if (page) View.source = page.type; else if (!kinds.includes(View.source)) View.source = run.type;
    const benefit = type => { const x = Rules.tokenProgress(run, type); return type === run.type ? `x ${(1 + 0.6 * x).toFixed(2)} training, x ${Rules.letters(run).toFixed(1)} answers` : "+" + Math.round(30 * x) + " % value"; };
    return `<div class="tokenizer"><div class="sources">${kinds.map(type => `<button data-source="${type}" class="${type === View.source ? "on" : ""}" ${page && page.type !== type ? "disabled" : ""}><b>${TYPES[type].texts}</b><small>${type === run.type ? "For this model" : `Talent for ${TYPES[type].short}`}</small><span class="bar"><span style="width:${Rules.tokenProgress(run, type) * 100}%"></span></span><span class="value">${benefit(type)}</span></button>`).join("")}
        <div class="pagecount">${Array.from({ length: PAGES_PER_RUN }, (_, i) => `<i class="${i < run.pages.length ? "done" : page && i === run.pages.length ? "on" : ""}"></i>`).join("")}<span>${page ? `Page ${run.pages.length + 1} of ${PAGES_PER_RUN}` : `${PAGES_PER_RUN - run.pages.length} pages left`}</span></div></div>
      ${page ? Templates.openPage(run, page) : Templates.nextPage(run)}</div>`;
  },
  openPage(run, page) {
    const is = (place, w, i) => place && place[0] === w && place[1] === i;
    const isNeighbour = (w, i) => page.selected && page.selected[0] === w && Math.abs(page.selected[1] - i) === 1;
    const open = page.pair ? page.places().length : 0;
    // Every word keeps the width it had in single letters, so nothing jumps away while searching.
    const words = page.words.map((word, w) => `<span class="word" data-word="${w}" style="min-width:${word.length * 30 - 2}px">${word.tokens.map((t, i) => t === "." && page.type !== "code" ? "<i>.</i>" : `<span class="tok ${t.length === 1 ? "single" : ""} ${page.newest.some(n => is(n, w, i)) ? "new" : ""} ${is(page.selected, w, i) ? "selected" : ""} ${isNeighbour(w, i) ? "neighbour" : ""} ${is(page.wrong, w, i) ? "wrong" : ""}" data-w="${w}" data-i="${i}" style="flex-grow:${t.length};${t.length > 1 ? `background:${tokenColor(t)}` : ""}">${escapeHtml(t)}</span>`).join("")}</span>`).join("");
    return `<div class="raised pressroom"><div class="shrink"><div class="amount"><span>${page.start}</span> → <strong>${page.count}</strong> tokens</div><div class="ghost"><span style="width:${page.share * 100}%"></span></div>
        ${View.pace === "countdown" ? `<div class="timer"><strong data-live="pageLeft"></strong><span class="bar"><span data-bar="page"></span></span></div>` : `<div class="timer quiet">The page scrolls away</div>`}</div>
      <div class="text ${View.pace} ${page.type === "code" ? "code" : ""}"><div class="paper">${words}</div></div>
      <div class="hunt">${page.pair
        ? `<div class="current">${block(escapeHtml(page.pair[0]))}<span>+</span>${block(escapeHtml(page.pair[1]))}</div><div class="grow"><p>Find the other places. <b>${page.hits} of ${page.hits + open}</b></p><span class="bar"><span style="width:${page.hits / (page.hits + open) / SNAP_SHARE * 100}%"></span></span></div><div class="combo ${page.combo > 1 ? "on" : ""}" data-tip="Four quick hits in a row find one more place for free.">${page.combo > 1 ? "Combo " + page.combo : ""}</div><button data-stop>Another pair</button>`
        : `<div class="grow"><p>${page.selected ? "Now click a neighbour to make a pair." : `${escapeHtml(page.message)} Click two neighbours that you see often in this text.`}</p></div>`}</div>
      ${Templates.foundTokens(page)}</div>`;
  },
  foundTokens: page => `<div class="found"><small>Tokens</small>${page.found.length ? [...page.found].sort((a, b) => b.n - a.n).slice(0, 14).map(f => `<span class="chip" style="background:${tokenColor(f.text)}">${escapeHtml(f.text)} <em>${f.n}</em></span>`).join("") : "<span>none</span>"}</div>`,
  /** Between two pages: what the last one brought and the choice of the next one. */
  nextPage(run) {
    const last = run.pages.at(-1), left = PAGES_PER_RUN - run.pages.length, type = View.source;
    const effect = type === run.type ? "Makes the training up to 1.6 times as fast, and the finished model answers faster." : `Makes later ${TYPES[type].name} models from this base worth up to 30 % more.`;
    return `<div class="raised pressroom between">${last ? `<div class="lastpage"><h2>Last page: ${TYPES[last.type].texts}</h2><div class="shrink"><div class="amount"><span>${last.start}</span> → <strong>${last.count}</strong> tokens</div><div class="ghost"><span style="width:${last.share * 100}%"></span></div></div>${Templates.foundTokens(last)}</div>` : ""}
      ${left ? `<div class="choice"><h2>${TYPES[type].texts}</h2><p>${effect}</p><p>${last ? "" : `Look for letters that often stand next to each other. A page stays for ${PAGE_SECONDS} seconds. `}Without tokens the model still works, it is only weaker.</p><button class="main" data-open="${type}">Open page ${run.pages.length + 1} of ${PAGES_PER_RUN}</button></div>`
        : `<div class="choice"><h2>All pages are used</h2><p>Your tokens stay in this model. The next training brings new texts.</p><button class="main" data-app="overview">Back to training</button></div>`}</div>`;
  },
  market() {
    const candidates = TYPE_IDS.filter(t => S.models[t]);
    if (candidates.length && !S.models[View.market]) View.market = "base";
    const type = View.market, model = S.models[type];
    let shop = `<div class="raised workshop none"><h2>Nothing to release yet</h2><p>Train a base model first and finish it when you like its answers.</p><button class="main" data-app="overview">Go to training</button></div>`;
    if (model) {
      const w = Rules.layers(type), o = Rules.offer(type), isNew = Rules.isNew(type), novelty = Rules.novelty(type), can = isNew && novelty > 0;
      const now = Rules.income(type);
      shop = `<div class="raised workshop"><div class="tabs">${candidates.map(t => `<button data-market="${t}" class="${t === type ? "on" : ""}">${TYPES[t].name} ${parameters(S.models[t].p)}</button>`).join("")}</div>
        <div class="quant"><div><h2 data-tip="Quantizing stores every number with fewer bits. The model gets smaller, but some layers suffer from it.">Quantize the layers</h2><p>Click a layer to make it smaller. Tall ones are sensitive and lose more quality.</p>
          <div class="layers">${w.bits.map((b, i) => `<button data-layer="${i}" class="b${b}" aria-label="Layer ${i + 1}, ${b} bit"><span class="sense" style="height:${18 + w.sensitivity[i] / 2.85 * 82}%"></span><b>${b}</b></button>`).join("")}</div>
          <div class="row"><small>All layers</small>${[16, 8, 4].map(b => `<button data-all="${b}">${b} bit</button>`).join("")}</div></div>
        <div class="field result"><div class="gauge"><span>Size</span><b>${percent(o.share)}</b><span class="bar devices"><span style="width:${o.share * 100}%"></span></span></div><div class="gauge"><span>Quality</span><b>${percent(o.quality)}</b><span class="bar"><span style="width:${o.quality * 100}%"></span></span></div>
          <div class="reach">${DEVICES.map(d => `<div class="${o.share <= d.upTo + 0.001 ? "on" : ""}"><b>${d.name}</b><small>${d.upTo < 1 ? "up to " + percent(d.upTo) + " size, " : ""}x ${d.buyers} buyers</small></div>`).join("")}</div>
          ${can ? `<div class="earn"><span>Starts with</span><strong class="good">${money(o.start)} /s</strong><small>${S.releases[type] ? `replaces ${live("income_" + type)}` : "first release"}</small></div>` : ""}
          <button class="main" data-sell ${can ? "" : "disabled"}>${can ? "Put on the market" : isNew ? "Weaker than the last release" : "Already on the market"}</button></div></div></div>`;
    }
    const sale = type => { const r = S.releases[type]; if (!r) return `<div class="field sale empty"><h2>${TYPES[type].name}</h2><p>Nothing on sale</p></div>`; const isTrend = S.trend && S.trend.type === type;
      return `<div class="raised sale"><h2>${TYPES[type].name} <small>${parameters(r.p)}, version ${r.version}</small></h2><strong class="good">${live("income_" + type)}</strong><span class="bar"><span data-bar="value_${type}"></span></span><p>${live("value_" + type)} of the start value${isTrend ? ', <b class="trend">trend x 2</b>' : ""}</p></div>`; };
    return `<div class="market">${shop}<div class="onsale"><div class="row"><h2 class="grow">On the market</h2><small>The value sinks with time. A better model brings it back up. Electricity ${live("bill")}</small></div><div class="sales">${TYPE_IDS.map(sale).join("")}</div></div></div>`;
  },
  chat() {
    if (!S.models[View.chat]) View.chat = "base";
    const model = S.models[View.chat];
    return `<div class="chat"><div class="field messages">${View.messages.map(m => `<div class="question">${escapeHtml(m.question)}</div><div class="answer">${m === View.typing ? live("typing") + '<span class="caret"></span>' : escapeHtml(m.answer) + `<small>${m.model}, ${m.size} parameters, ${m.rate} tok/s with ${m.letters} letters each</small>`}</div>`).join("") || '<p class="empty">Nobody has asked your AI anything yet.</p>'}</div>
      <div class="raised askbar"><div><div class="tabs">${TYPE_IDS.filter(t => S.models[t]).map(t => `<button data-chat="${t}" class="${t === View.chat ? "on" : ""}">${TYPES[t].name}</button>`).join("")}</div>${model ? `<small>${parameters(model.p)} parameters, ${live("rate_" + View.chat)} tok/s with ${model.letters.toFixed(1)} letters each = ${live("letters_" + View.chat)}</small>` : "<small>Always the newest model answers here.</small>"}</div><button class="main" data-ask ${!model || View.typing ? "disabled" : ""}>${!model ? "Train a model first" : View.typing ? "Answering" : "Ask AI"}</button></div></div>`;
  },
  shop() {
    const pc = S.pcs[View.pc], isPart = !!KINDS[View.category], missing = Rules.missing(pc), watts = Rules.pcWatts(pc), provides = pc.parts.psu ? pc.parts.psu.values.provides : 0;
    const filter = (id, name, mark = "") => `<button data-category="${id}" class="${id === View.category ? "on" : ""}">${name}${mark}</button>`;
    const slotRow = (kind, part, label) => `<button data-category="${kind}" class="${kind === View.category ? "on" : ""} ${part ? "" : "empty"}"><small>${label}</small><span>${part ? part.name : "missing"}</span></button>`;
    const nextPlace = PLACES[S.pcs.length], main = S.best;
    const free = Rules.gpuSlots(pc) - pc.gpus.length;
    return `<div class="shop"><div class="filters">${PC_KINDS.map(kind => filter(kind, KINDS[kind].many, missing.includes(kind) ? '<i class="dot"></i>' : "")).join("")}<hr>${filter("data", "Training data")}${filter("garage", "Fuse and cooling")}</div>
      <div class="offers"><div class="intro"><h2>${isPart ? KINDS[View.category].many : View.category === "data" ? "Training data" : "Fuse and cooling"}</h2><p>${isPart ? KINDS[View.category].tip : View.category === "data" ? "Bigger models need more texts. Downloaded at once, no package." : "For the whole garage. Every running PC needs power and makes heat."}</p></div>
        <div class="cards ${isPart && View.category !== "gpu" ? "two" : ""}">${getOffers(View.category, View.pc).map(cardHtml).join("")}</div></div>
      <div class="raised build"><div class="tabs">${S.pcs.map((x, i) => `<button data-pc="${i}" class="${i === View.pc ? "on" : ""}">PC ${i + 1}</button>`).join("")}</div>
        <div class="slots">${PC_KINDS.map(kind => kind === "gpu" ? pc.gpus.map((g, i) => slotRow("gpu", g, "GPU" + (pc.gpus.length > 1 ? " " + (i + 1) : ""))).join("") + (free > 0 || !pc.gpus.length ? slotRow("gpu", null, "GPU").replace("missing", pc.gpus.length ? free + " free slot" + (free > 1 ? "s" : "") : "missing") : "") : slotRow(kind, pc.parts[kind], KINDS[kind].name)).join("")}</div>
        <div class="buildstate"><div class="row"><span class="grow">Power</span><span>${watts} of ${provides} W</span></div><span class="bar"><span style="width:${provides ? Math.min(100, watts / provides * 100) : 0}%"></span></span>
          <p class="${missing.length ? "" : "good"}">${missing.length ? missing.length + " of 8 parts missing" : "Complete and running"}</p>
          ${nextPlace ? `<button data-place ${main < nextPlace.from || S.money < nextPlace.price || missing.length ? "disabled" : ""}>${main < nextPlace.from ? `PC ${S.pcs.length + 1} from ${parameters(nextPlace.from)} parameters` : `Set up a place for PC ${S.pcs.length + 1}, ${price(nextPlace.price)}`}</button>` : ""}</div></div></div>`;
  },
};

function getOffers(category, pcIndex) {
  const pc = S.pcs[pcIndex], offers = [];
  const isOrdered = key => S.orders.some(o => o.key === key);
  if (KINDS[category]) {
    const kind = category, tiers = KINDS[kind].tiers, key = pcIndex + kind, isGpu = kind === "gpu", grows = isGpu || kind === "ram";
    const free = isGpu && pc.gpus.length < Rules.gpuSlots(pc);
    const weakest = isGpu && pc.gpus.length ? pc.gpus.indexOf(pc.gpus.reduce((a, b) => b.tier < a.tier ? b : a)) : -1;
    const old = isGpu ? (free ? null : pc.gpus[weakest]) : pc.parts[kind];
    // A GPU tier appears when the main model has filled the one before.
    const highest = grows ? tiers.findLastIndex((t, i) => i === 0 || S.best >= (tiers[i - 1][2].vram || tiers[i - 1][2].holds) * 0.9) : tiers.length - 1;
    const first = grows ? Math.max(old ? old.tier + 1 : 0, highest - 1) : old ? old.tier + 1 : 0;
    for (let tier = first; tier < Math.min(tiers.length, first + (isGpu ? 3 : grows ? 3 : 2)); tier++) KINDS[kind].brands.forEach((_, brand) => {
      const part = getPart(kind, tier, brand), before = old ? KINDS[kind].effect(old.values) : [], added = (part.values.watts || 0) - (old ? old.values.watts || 0 : 0);
      const effect = KINDS[kind].effect(part.values).map(([name, value], i) => [name, before[i] && String(before[i][1]) !== String(value) ? before[i][1] + " → " + value : value]);
      if (part.values.watts) effect.push(["Power", part.values.watts + " W"]);
      let problem = null;
      if (added > 0 && pc.parts.psu && Rules.pcWatts(pc) + added > pc.parts.psu.values.provides) problem = ["Power supply too weak", "psu"];
      else if (added > 0 && Rules.watts() + added > FUSES[S.fuse].watts) problem = ["Fuse too small", "garage"];
      else if (kind === "board" && pc.parts.case && part.values.slots > pc.parts.case.values.fits) problem = ["Case too small", "case"];
      offers.push({ name: part.name, note: part.note, price: part.price, picture: partPicture(part), effect, problem, key, isOnWay: isOrdered(key),
        lock: tier > highest ? "First train a base model with " + parameters((tiers[tier - 1][2].vram || tiers[tier - 1][2].holds) * 0.9) : null,
        apply: () => { if (!isGpu) pc.parts[kind] = part; else if (free) pc.gpus.push(part); else pc.gpus[weakest] = part; } });
    });
    if (!offers.length) offers.push({ name: "You have the best one", isOwned: true });
  } else if (category === "data") {
    const holds = Math.max(0, ...S.pcs.map(x => x.parts.ssd ? x.parts.ssd.values.holds : 0));
    for (let i = S.data + 1; i < Math.min(DATASETS.length, S.data + 5); i++) offers.push({ name: DATASETS[i].name, price: DATASETS[i].price, isDownload: true, key: "data", isOnWay: isOrdered("data"), problem: i > holds ? ["SSD too small", "ssd"] : null, lock: i > S.data + 1 ? "Get " + DATASETS[i - 1].name + " first" : null, effect: [["Model up to", parameters(DATASETS[i - 1].limit) + " → " + parameters(DATASETS[i].limit)]], apply: () => { S.data = i; } });
    if (!offers.length) offers.push({ name: "You own every text there is", isOwned: true });
  } else {
    for (const [list, id, word, used] of [[FUSES, "fuse", "Allows", Rules.watts()], [COOLINGS, "cooling", "Cools", Math.round(Rules.heat())]]) {
      const a = list[S[id]], b = list[S[id] + 1], w = value => value.toLocaleString("en-US");
      offers.push(b ? { name: b.name, price: b.price, key: id, isOnWay: isOrdered(id), effect: [[word, w(a.watts) + " → " + w(b.watts) + " W"], ["In use", w(used) + " W"]], apply: () => { S[id]++; } } : { name: a.name + ": the best there is", isOwned: true });
    }
  }
  return offers;
}
let shownOffers = [];
function cardHtml(offer, index) {
  if (index === 0) shownOffers = [];
  shownOffers.push(offer);
  if (offer.isOwned) return `<div class="raised card"><h2>${offer.name}</h2></div>`;
  let button;
  if (offer.lock) button = `<button disabled>${offer.lock}</button>`;
  else if (offer.isOnWay) button = "<button disabled>One is on its way</button>";
  else if (offer.problem) button = `<button data-category="${offer.problem[1]}"><span class="bad">${offer.problem[0]}</span></button>`;
  else button = `<button class="main" data-buy="${index}" ${S.money < offer.price ? "disabled" : ""}>${price(offer.price)}</button>`;
  return `<div class="raised card ${offer.lock ? "locked" : ""}">${offer.picture ? `<div class="picture">${offer.picture}</div>` : ""}<div><h2>${offer.name}</h2>${offer.note ? `<small>${offer.note}</small>` : ""}</div><div class="effect">${offer.effect.map(([a, b]) => `<span>${a}</span><span>${b}</span>`).join("")}</div>${offer.lock || offer.problem ? `<b>${price(offer.price)}</b>` : ""}${button}</div>`;
}

function nextGoal() {
  if (!S.models.base) return S.runs.length ? "Next: <b>finish your first model</b> as soon as you like its answers. The tokenizer makes it better" : "Next: <b>train your first model</b>, 2,000 parameters are enough";
  const ready = TYPE_IDS.find(t => Rules.isNew(t) && Rules.novelty(t) > 0);
  if (ready) return `Next: <b>quantize and release ${TYPES[ready].name}</b>`;
  const building = S.pcs.findIndex(pc => !Rules.runs(pc));
  if (building >= 0) return `Next: <b>finish PC ${building + 1}</b>, missing: ${Rules.missing(S.pcs[building]).map(kind => KINDS[kind].name).join(", ")}`;
  const all = S.pcs.map((_, i) => i), limit = Math.min(Rules.vram(Rules.allPcs()), Rules.dataLimit());
  if (limit > Rules.baseSize() * 1.5 && !S.runs.some(r => r.type === "base")) return `Next: <b>train a bigger base model</b>, up to ${parameters(Math.min(Rules.vram(all), limit))} at full speed`;
  const find = category => getOffers(category, 0).find(o => !o.isOwned && !o.lock);
  let goal = find(Rules.vram(Rules.allPcs()) <= Rules.dataLimit() ? "gpu" : "data");
  for (let i = 0; i < 3 && goal && goal.problem; i++) goal = find(goal.problem[1]);
  if (!goal) return "Next: <b>train a base model that fills the VRAM</b>, then better GPUs appear in the shop";
  if (goal.isOnWay) return `Next: <b>${goal.name}</b> or a similar one is on its way`;
  return `Next: <b>${goal.name}</b>, ` + (S.money >= goal.price ? "you can afford it now" : price(goal.price - Math.floor(S.money)) + " missing");
}

const UI = {
  lastHtml: "",
  toast(title, text) {
    const element = document.createElement("div"); element.innerHTML = `<b>${title}</b><span>${text}</span>`;
    $("#toasts").append(element); setTimeout(() => element.remove(), 4500);
  },
  // Rebuilds only what really changed, otherwise clicks would get lost.
  render() {
    const html = Templates[View.app]();
    if (html !== this.lastHtml) {
      const scroll = $(".cards") ? $(".cards").scrollTop : 0;
      $("#app").innerHTML = html; this.lastHtml = html;
      if ($("#size")) $("#size").value = Math.round(View.share * 1000);
      if ($(".messages")) $(".messages").scrollTop = 1e6;
      if ($(".cards")) $(".cards").scrollTop = scroll;
    }
    $("#title").textContent = APPS.find(a => a[0] === View.app)[1];
    setHtml("#dock", APPS.map(([id, name]) => `<button data-app="${id}" class="${id === View.app ? "on" : ""}"><svg viewBox="0 0 34 34">${ICONS[id]}</svg>${name}${hasNews(id) ? '<span class="badge"></span>' : ""}</button>`).join(""));
    setHtml("#goal", nextGoal());
    setHtml("#orders", S.orders.map(o => `<span>${o.name}: <b>${Math.ceil(o.left)} s</b></span>`).join(""));
    const v = S.viral;
    setHtml("#viral", v ? `<div><h2>Viral moment<button data-skip>Not now</button></h2><section><small>Somebody asks your AI. Which answer should they get?</small><p class="ask">"${escapeHtml(v.prompt)}"</p>${v.options.map((o, i) => `<button data-answer="${i}" ${v.chosen !== null ? "disabled" : ""} class="${v.chosen !== null && o.quality === 2 ? "best" : ""}">${escapeHtml(o.text)}</button>`).join("")}${v.chosen !== null ? `<b class="good">+${money(v.reward)}</b>` : '<span class="bar"><span data-viral></span></span>'}</section></div>` : "");
  },
  frame() {
    document.querySelectorAll("[data-live]").forEach(e => { const text = Live[e.dataset.live](); if (e.textContent !== text) e.textContent = text; });
    document.querySelectorAll("[data-bar]").forEach(e => e.style.width = Math.max(0, Math.min(100, Bars[e.dataset.bar]() * 100)) + "%");
    const viralBar = $("[data-viral]"); if (viralBar) viralBar.style.width = S.viral.left / 20 * 100 + "%";
    for (const [id, share] of [["#power", Rules.watts() / FUSES[S.fuse].watts], ["#heat", Rules.watts() / COOLINGS[S.cooling].watts]]) { $(id + " .bar span").style.width = Math.min(100, share * 100) + "%"; $(id).classList.toggle("hot", share > 0.9); }
    const digits = document.querySelectorAll(".digit");
    if (digits.length) {
      const text = String(Math.min(999999999999, Math.floor(shownSize() + 1e-6))).padStart(DIGIT_COUNT, " ");
      digits.forEach((digit, i) => { if (digit.dataset.shown !== text[i]) { digit.dataset.shown = text[i]; digit.textContent = text[i].trim() || "0"; digit.classList.toggle("on", text[i] !== " "); } });
      document.querySelectorAll(".digits i").forEach((e, i) => e.classList.toggle("on", text[(i + 1) * 3 - 1] !== " "));
    }
    scrollPage();
    if ($("#loss")) drawLoss($("#loss"), shownRun());
    const start = $("[data-start]"); if (start) start.disabled = chosenSize() < SMALLEST_RUN || !setup().pcs.length;
  },
};
function setHtml(selector, html) { const element = $(selector); if (element.dataset.html !== html) { element.innerHTML = html; element.dataset.html = html; } }


function drawLoss(canvas, run) {
  if (!run) return;
  const w = canvas.width = canvas.clientWidth, h = canvas.height = canvas.clientHeight, c = canvas.getContext("2d"), style = getComputedStyle($("#screen")), span = Math.max(1, run.work * 1.12), steps = 200;
  const loss = x => 0.12 + 0.8 * (1 - Rules.learned(x)) + (0.012 + 0.035 * Math.exp(-2 * x)) * Math.sin(x * 190 + run.seed) + (0.008 + 0.02 * Math.exp(-2 * x)) * Math.sin(x * 77 + run.seed * 2);
  c.strokeStyle = style.getPropertyValue("--line"); c.lineWidth = 1;
  for (let i = 0; i < 4; i++) { const y = 0.5 + Math.round((h - 1) * i / 3); c.beginPath(); c.moveTo(0, y); c.lineTo(w, y); c.stroke(); }
  c.beginPath(); c.strokeStyle = style.getPropertyValue("--accent"); c.lineWidth = 4; c.lineJoin = "round";
  for (let i = 0; i <= steps * run.work / span; i++) c.lineTo(6 + (w - 12) * i / steps, h * (1 - loss(i / steps * span)));
  const x = 6 + (w - 12) * run.work / span, y = h * (1 - loss(run.work)); c.lineTo(x, y); c.stroke();
  c.beginPath(); c.fillStyle = style.getPropertyValue("--gold"); c.arc(Math.min(w - 8, x), y, 7, 0, 7); c.fill();
}
const talk = (type, stage) => stage >= 5 && type !== "base" ? answer(stage, pick(SPECIAL_QUESTIONS[type])) : stage >= 5 ? answer(stage, pick(QUESTIONS)) : speak(stage, 9);

function showResult(run, old, model) {
  const type = run.type, rival = old || (type === "base" ? null : S.models.base), now = Rules.measure(model, run.tests), before = rival ? Rules.measure(rival, run.tests) : null;
  View.pending = model;
  const samples = m => [0, 1].map(() => `<p>${escapeHtml(talk(type, Rules.stage(m)))}</p>`).join("");
  $("#overlay").innerHTML = `<div class="launch"><div class="headline"><small>${TYPES[type].name}, ${parameters(model.p)} parameters</small>AI Index ${now.index.toFixed(1)}</div>
    <div class="compare"><div class="field"><h2>What it says</h2>${samples(model)}</div><div class="field exam"><table><tr><th>Test</th><th></th><th>New</th><th>${old ? "Previous" : rival ? "Base" : ""}</th></tr>${run.tests.map((t, k) => `<tr class="${t.good === type ? "own" : ""}"><td>${t.name}</td><td><span class="bar"><span style="width:${now.scores[k]}%"></span></span></td><td><b>${now.scores[k].toFixed(0)}</b></td><td>${before ? before.scores[k].toFixed(0) : ""}</td></tr>`).join("")}<tr class="total"><td>AI Index</td><td></td><td><b>${now.index.toFixed(1)}</b></td><td>${before ? before.index.toFixed(1) : ""}</td></tr></table></div></div>
    <div class="end">${old ? '<button data-throw>Throw it away</button>' : "<span></span>"}<div class="row"><button data-close>Keep it</button><button class="main" data-release-page="${type}">Keep, quantize and release</button></div></div></div>`;
  $("#overlay .main").focus();
}
function askAi() {
  const list = View.chat === "base" ? QUESTIONS : SPECIAL_QUESTIONS[View.chat], model = S.models[View.chat], speed = Rules.tokensPerSecond(model);
  let question; do question = pick(list); while (question === View.lastQuestion);
  View.lastQuestion = question;
  View.typing = { question: question.question, answer: answer(Rules.stage(model), question), shown: "", written: 0, speed: Rules.lettersPerSecond(model), rate: rate(speed), letters: model.letters.toFixed(1), size: parameters(model.p), model: TYPES[View.chat].name };
  View.messages.push(View.typing); View.messages = View.messages.slice(-20);
}
function typeAnswer(dt) {
  const t = View.typing; if (!t) return;
  t.written += t.speed * dt; t.shown = t.answer.slice(0, Math.floor(t.written));
  if (t.shown.length >= t.answer.length) { View.typing = null; UI.render(); }
}

document.addEventListener("click", event => {
  const e = event.target.closest("button"); if (!e || e.disabled) return;
  const d = e.dataset;
  if (d.app) { View.app = d.app; if (d.app === "tokenizer" && S.runs.length) { View.isSetup = false; View.source = shownRun().type; } }
  else if (d.type) View.type = d.type;
  else if (d.run) { View.run = +d.run; View.isSetup = false; View.source = S.runs[+d.run].type; View.saysTimer = 0; }
  else if ("setup" in d) { View.isSetup = true; if (S.runs.some(r => r.type === View.type)) View.type = TYPE_IDS.find(t => Rules.isUnlocked(t) && !S.runs.some(r => r.type === t)) || View.type; }
  else if (d.pick) { const pc = +d.pick; View.excluded = View.excluded.includes(pc) ? View.excluded.filter(i => i !== pc) : [...View.excluded, pc]; }
  else if ("start" in d) { const x = setup(); Rules.startRun(x.type, chosenSize(), x.pcs); View.run = S.runs.length - 1; View.isSetup = false; View.source = x.type; View.saysTimer = 0; }
  else if ("finish" in d) Rules.endRun(shownRun());
  else if ("test" in d) Rules.startTest(shownRun());
  else if ("throw" in d) { View.pending = null; $("#overlay").innerHTML = ""; }
  else if (d.source) View.source = d.source;
  else if (d.open) Rules.openPage(shownRun(), d.open);
  else if ("stop" in d) shownRun().page.stop();
  else if (d.releasePage) { if (View.pending) { Rules.keep(View.pending); View.pending = null; } View.app = "market"; View.market = d.releasePage; $("#overlay").innerHTML = ""; }
  else if (d.market) View.market = d.market;
  else if (d.layer) { const bits = Rules.layers(View.market).bits, i = +d.layer; bits[i] = bits[i] === 16 ? 8 : bits[i] === 8 ? 4 : 16; }
  else if (d.all) Rules.layers(View.market).bits.fill(+d.all);
  else if ("sell" in d) { Rules.release(View.market); UI.toast("Released", TYPES[View.market].name + " is on the market."); }
  else if (d.go) { View.app = "shop"; View.category = d.go; View.pc = 0; }
  else if (d.build) { View.app = "shop"; View.pc = +d.build; View.category = Rules.missing(S.pcs[View.pc])[0]; }
  else if ("close" in d) { if (View.pending) { Rules.keep(View.pending); View.pending = null; } $("#overlay").innerHTML = ""; }
  else if (d.chat) { View.chat = d.chat; }
  else if ("ask" in d) askAi();
  else if (d.category) { View.category = d.category; View.app = "shop"; }
  else if (d.pc) View.pc = +d.pc;
  else if ("place" in d) { S.money -= PLACES[S.pcs.length].price; S.pcs.push(emptyPc()); View.pc = S.pcs.length - 1; View.category = "case"; }
  else if (d.buy) { const offer = shownOffers[+d.buy]; if (S.money >= offer.price) Rules.buy(offer); }
  else if ("skip" in d) S.viral = null;
  else if (d.answer) { const v = S.viral; v.chosen = +d.answer; v.reward = S.income * [4, 12, 25][v.options[v.chosen].quality]; S.money += v.reward; setTimeout(() => { if (S.viral === v) S.viral = null; }, 1800); }
  else if (d.preset) { startState(+d.preset); Object.assign(View, { app: "overview", type: "base", run: 0, isSetup: false, pending: null, share: +d.preset === 1 ? 0.3 : 0.9, excluded: [], market: "base", chat: "base", pc: 0, category: "gpu", messages: [], typing: null, says: "", saysTimer: 0 }); $("#overlay").innerHTML = ""; $("#toasts").innerHTML = ""; }
  else if (d.tool === "viral") S.models.base ? Rules.startViral() : UI.toast("Viral moment", "Needs a first model.");
  else if (d.tool === "trend") Rules.startTrend();
  else if (d.tool === "finish") S.runs.forEach(run => { run.work += 0.25; if (run.testing) run.testing.left = 0.1; });
  else if (d.tool === "money") S.money += Math.max(500, S.income * 600);
  UI.render(); UI.frame();
});
/** In the scrolling variant the text comes up from below and leaves at the top. Words that are gone cannot be found anymore. */
function scrollPage() {
  const paper = $(".paper"), page = paper && shownRun() && shownRun().page; if (!page) return;
  if (View.pace === "countdown") { paper.style.transform = ""; page.words.forEach(word => { word.isGone = false; }); return; }
  const height = paper.parentElement.clientHeight, begin = height * 0.35, y = begin - (begin + paper.offsetHeight) * (1 - page.left / PAGE_SECONDS);
  paper.style.transform = `translateY(${y}px)`;
  for (const e of paper.children) page.words[+e.dataset.word].isGone = e.offsetTop + e.offsetHeight / 2 + y < 0;
}
// Tokens react when the button goes down, that feels faster than a complete click.
document.addEventListener("pointerdown", event => {
  const e = event.target.closest(".paper .tok"), run = shownRun(); if (!e || !run || !run.page) return;
  run.page.click(+e.dataset.w, +e.dataset.i); UI.render(); UI.frame();
});
$("#pace").onchange = event => { View.pace = event.target.value; UI.render(); UI.frame(); };
$("#style").onchange = event => { $("#screen").className = event.target.value; };
document.addEventListener("pointerover", event => {
  const e = event.target.closest("[data-tip]"), tip = $("#tip");
  if (!e) { tip.style.display = "none"; return; }
  const scale = $("#screen").getBoundingClientRect().width / 1600, box = e.getBoundingClientRect(), screen = $("#screen").getBoundingClientRect();
  tip.textContent = e.dataset.tip; tip.style.display = "block"; tip.style.left = Math.min(1200, (box.left - screen.left) / scale) + "px"; tip.style.top = (box.bottom - screen.top) / scale + 8 + "px";
});
function fit() { const box = $("#stage"), scale = Math.min(box.clientWidth / 1700, box.clientHeight / 956); $("#bezel").style.zoom = scale; }
addEventListener("resize", fit); fit();
$("#presets").innerHTML = STAGES.map((s, i) => `<button data-preset="${i + 1}" title="${s.name}">${i + 1}</button>`).join("");

startState(1);
document.addEventListener("input", event => { if (event.target.id === "size") { View.share = event.target.value / 1000; UI.frame(); } });
let lastTime = performance.now(), sinceRender = 0;
function loop(now) {
  const real = Math.min(0.25, (now - lastTime) / 1000); lastTime = now;
  const speed = +$("#speed").value;
  for (let i = 0; i < speed; i++) Rules.step(real);
  if ((View.saysTimer -= real) <= 0 && shownRun()) { const run = shownRun(); View.says = talk(run.type, Rules.stage(Rules.model(run))); View.saysTimer = 3; }
  if ((sinceRender += real) > 0.2) { sinceRender = 0; UI.render(); }
  typeAnswer(real); UI.frame(); requestAnimationFrame(loop);
}
UI.render(); requestAnimationFrame(loop);
