// Rules and numbers from PLAN.md, simplified for the draft.
const DATASETS = [["Keyboard Mashing", 0], ["Shopping Lists", 210], ["Children's Books", 840], ["Angry Forum Posts", 3300], ["Cooking Blogs", 13200], ["Whole Library", 52000], ["Half the Internet", 206000], ["The Other Half", 815000], ["Everything Ever Written", 3.2e6]]
  .map(([name, price], i) => ({ name, price, limit: 2e4 * 8 ** i }));
const FUSES = [["Old fuse", 150, 0], ["New fuse", 1000, 260], ["Second circuit", 2500, 9000], ["Industrial connection", 6000, 90000], ["Own transformer", 15000, 600000]].map(([name, watts, price]) => ({ name, watts, price }));
const COOLINGS = [["Open hatch", 150, 0], ["Desk fan", 1000, 220], ["Air conditioner", 2500, 8000], ["Ventilation pipe", 6000, 80000], ["Liquid cooling", 15000, 550000]].map(([name, watts, price]) => ({ name, watts, price }));
const PLACES = [null, { from: 5e6, price: 3000 }, { from: 5e7, price: 20000 }, { from: 1.5e9, price: 75000 }, { from: 1e10, price: 170000 }, { from: 5e10, price: 350000 }];
const TYPES = {
  base: { name: "Base model", short: "Base", texts: "Everyday texts", from: 0, work: 1, value: 1 },
  languages: { name: "Multilingual", short: "Multilingual", texts: "Foreign languages", from: 3e7, work: 0.5, value: 1.2, learns: "other languages" },
  homework: { name: "Homework", short: "Homework", texts: "School books", from: 1e8, work: 0.5, value: 1.2, learns: "everything for school" },
  assistant: { name: "Assistant", short: "Assistant", texts: "Emails and calendars", from: 4e8, work: 0.5, value: 1.4, learns: "helping in everyday life" },
  code: { name: "Coding", short: "Coding", texts: "Program code", from: 1e9, work: 0.5, value: 1.5, learns: "programming" },
  researcher: { name: "Researcher", short: "Researcher", texts: "Studies", from: 1e10, work: 0.5, value: 1.7, learns: "research" },
};
const TYPE_IDS = Object.keys(TYPES);
const LAYERS = 12, SMALLEST_RUN = 1000, HALF_LIFE = 180, FLOOR = 0.4, RAM_SLOWER = 5, PAGES_PER_RUN = 3;
// Fewer bits make the model smaller, so it runs on more devices.
const DEVICES = [{ name: "Servers only", upTo: 1, buyers: 1 }, { name: "Laptops too", upTo: 0.5, buyers: 1.4 }, { name: "Even phones", upTo: 0.35, buyers: 1.9 }];

/** learned: general knowledge, a specialized model takes it over from its base model. skill: how well it learned its own field. talent: from the tokenizer of the base model.
    letters: how much text one token of this model holds, decided in the tokenizer during its training. */
const newModel = (type, p, learned = 0.9, version = 1, talents = {}, letters = 2, talent = 0, skill = learned) => ({ type, p, learned, version, talents, letters, talent, skill });
/** How complete the training of a model is, for its value. */
const trained = m => Math.sqrt(m.learned * m.skill);
const emptyPc = () => ({ parts: {}, gpus: [] });
/** A finished PC for the start states. */
function finishedPc(gpuTiers, level) {
  const pc = emptyPc(), put = (kind, tier) => { pc.parts[kind] = getPart(kind, Math.min(tier, KINDS[kind].tiers.length - 1), (level + tier) % 2); };
  ["cpu", "cooler", "ssd"].forEach(kind => put(kind, level));
  pc.parts.ram = getPart("ram", Math.min(...gpuTiers), level % 2);
  put("case", gpuTiers.length > 2 ? Math.max(1, level - 1) : Math.max(0, level - 1));
  put("board", gpuTiers.length - 1);
  pc.gpus = gpuTiers.map((tier, i) => getPart("gpu", tier, (tier + i) % 3));
  put("psu", KINDS.psu.tiers.findIndex(t => t[2].provides >= Rules.pcWatts(pc)));
  return pc;
}
let S;
function startState(preset) {
  const base = { money: 60, income: 0, bill: 0, data: 0, fuse: 0, cooling: 0, orders: [], trend: null, trendIn: 200, viral: null, viralIn: 60, time: 0,
    models: {}, runs: [], releases: {}, workshop: {}, best: 0 };
  const first = finishedPc([0], 0);
  first.gpus = [getPart("gpu", 0, 0)];
  const onSale = (type, p, age, start) => ({ type, p, learned: 0.9, quality: 0.8, share: 0.34, buyers: 1.9, start, age, version: 1 });
  const set = {
    1: { pcs: [first] },
    2: { money: 210, data: 1, pcs: [finishedPc([2], 0)], models: { base: newModel("base", 1.4e5) }, releases: { base: onSale("base", 3.7e4, 200, 3.9) } },
    3: { money: 5900, data: 3, fuse: 1, cooling: 1, pcs: [finishedPc([5], 1)], models: { base: newModel("base", 7.4e6) }, releases: { base: onSale("base", 1.9e6, 260, 28) } },
    4: { money: 81000, data: 5, fuse: 2, cooling: 2, pcs: [finishedPc([7, 7], 2), finishedPc([6], 1), emptyPc()], models: { base: newModel("base", 1.3e8), languages: newModel("languages", 3.1e7) }, releases: { base: onSale("base", 3.1e7, 300, 110), languages: onSale("languages", 3.1e7, 90, 160) } },
    5: { money: 380000, data: 6, fuse: 3, cooling: 3, pcs: [finishedPc([9, 9], 3), finishedPc([8, 8], 2), finishedPc([8], 2)], models: { base: newModel("base", 3.6e9), languages: newModel("languages", 1.3e9) }, releases: { base: onSale("base", 3.6e9, 40, 1190), languages: onSale("languages", 1.3e9, 200, 1100) } },
    6: { money: 2.4e6, data: 8, fuse: 4, cooling: 4, pcs: [finishedPc([11, 11, 11], 4), finishedPc([10, 10], 3), finishedPc([10], 3), finishedPc([11, 11], 4), finishedPc([11, 10], 3), finishedPc([10, 10], 3)], models: { base: newModel("base", 9.8e10), languages: newModel("languages", 3.4e10), homework: newModel("homework", 3.4e10), assistant: newModel("assistant", 3.4e10), code: newModel("code", 9.8e10) }, releases: { base: onSale("base", 9.8e10, 120, 6100), languages: onSale("languages", 3.4e10, 300, 4100), homework: onSale("homework", 3.4e10, 220, 4100), assistant: onSale("assistant", 3.4e10, 150, 4800), code: onSale("code", 3.4e10, 400, 5200) } },
  }[preset];
  S = { ...base, ...set, preset };
  if (preset > 1) { S.models.base.version = 2; S.best = S.models.base.p; }
  if (preset === 6) S.models.code.version = 2;
  if (preset === 4) { S.pcs[2].parts.case = getPart("case", 1, 1); S.pcs[2].parts.board = getPart("board", 0, 1); }
}

const sum = list => list.reduce((a, b) => a + b, 0);
const Rules = {
  missing: pc => PC_KINDS.filter(kind => kind === "gpu" ? !pc.gpus.length : !pc.parts[kind]),
  runs: pc => Rules.missing(pc).length === 0,
  running: () => S.pcs.filter(Rules.runs),
  isFree: i => Rules.runs(S.pcs[i]) && !S.runs.some(run => run.pcs.includes(i)),
  freePcs: () => S.pcs.map((_, i) => i).filter(Rules.isFree),
  gpuSlots: pc => Math.min(pc.parts.board ? pc.parts.board.values.slots : 1, pc.parts.case ? pc.parts.case.values.fits : 1),
  pcWatts: pc => sum(pc.gpus.map(g => g.values.watts)) + (pc.parts.cpu ? pc.parts.cpu.values.watts : 0),
  watts: () => sum(Rules.running().map(Rules.pcWatts)),
  heat: () => sum(Rules.running().map(pc => Rules.pcWatts(pc) * (1 - (pc.parts.cooler.values.cools + pc.parts.case.values.cools) / 100))),
  heatFactor: () => Math.max(0.5, Math.min(1, COOLINGS[S.cooling].watts / Rules.heat())),
  temperature: () => Math.round(19 + 13 * Math.min(1.6, Rules.heat() / COOLINGS[S.cooling].watts)),
  vram: pcs => sum(pcs.flatMap(i => S.pcs[i].gpus.map(g => g.values.vram))),
  ram: pcs => sum(pcs.map(i => S.pcs[i].parts.ram.values.holds)),
  allPcs: () => S.pcs.map((_, i) => i).filter(i => Rules.runs(S.pcs[i])),
  /** Which part of a model does not fit in the VRAM and has to be in the RAM, from 0 to 1. */
  ramShare: (p, pcs) => Math.max(0, 1 - Rules.vram(pcs) / p),
  /** 1 if everything is in the VRAM, up to 5 if everything is in the RAM. */
  slowness: (p, pcs) => 1 + (RAM_SLOWER - 1) * Rules.ramShare(p, pcs),
  dataLimit: () => DATASETS[S.data].limit,
  limit: pcs => pcs.length ? Math.min(Rules.vram(pcs) + Rules.ram(pcs), Rules.dataLimit()) : 0,
  baseSize: () => S.models.base ? S.models.base.p : 0,

  // ---------- training ----------
  hardwareSpeed: pcs => sum(pcs.map(i => sum(S.pcs[i].gpus.map(g => g.values.speed)))) * Rules.heatFactor(),
  /** Fewer tokens for the same text: up to 1.6 times as fast. */
  tokenBonus: run => 1 + 0.6 * Rules.tokenProgress(run, run.type),
  /** Time in which a model learns most of what it can learn. There is no end, it only gets slower and slower. */
  secondsFor: (type, p, pcs) => p * TYPES[type].work * Rules.slowness(p, pcs) / Rules.hardwareSpeed(pcs),
  learned: work => 1 - Math.exp(-2.5 * work),
  isUnlocked: type => S.best >= TYPES[type].from,
  model: run => ({ type: run.type, p: run.p, learned: run.type === "base" ? Rules.learned(run.work) : run.known, skill: Rules.learned(run.work), letters: Rules.letters(run), talent: run.type === "base" ? 0 : S.models.base.talents[run.type] || 0 }),

  // ---------- tokenizer ----------
  /** All pages of a run so far, the open one included. */
  pages: run => run.page ? [...run.pages, run.page] : run.pages,
  /** How well a kind of text is tokenized, from 0 to 1. The first page of a kind counts most. */
  tokenProgress: (run, type) => 1 - Rules.pages(run).filter(page => page.type === type).reduce((open, page) => open * (1 - 0.65 * page.progress), 1),
  /** A specialized model keeps the tokens of its base model and adds its own. */
  letters: run => { const own = 1.6 * Rules.tokenProgress(run, run.type); return run.type === "base" ? 1 + own : run.knownLetters + own / 2; },
  /** Matches per second that the computer finds by itself: more with a fast model and a better CPU. */
  searchSpeed: run => Math.min(3, 0.012 * Rules.tokensPerSecond(run, run.pcs) * Math.max(...run.pcs.map(i => S.pcs[i].parts.cpu.values.search))),
  openPage(run, type) { if (!run.page && run.pages.length < PAGES_PER_RUN) run.page = new TokenPage(type); },
  closePage(run) { run.page.stop(); run.pages.push(run.page); run.page = null; },

  // ---------- tests ----------
  /** The PCs answer the tests with the unfinished model, so the training pauses meanwhile. */
  testSeconds: run => Math.max(3, Math.min(45, 350 / Rules.lettersPerSecond(Rules.model(run), run.pcs))),
  startTest(run) { run.testing = { left: Rules.testSeconds(run), total: Rules.testSeconds(run), model: Rules.model(run) }; },
  finishTest(run) { run.lastTest = run.test || null; run.test = Rules.measure(run.testing.model, run.tests); run.test.at = run.seconds; run.testing = null; },
  measure: (model, tests) => ({ index: aiIndex(model), scores: tests.map(t => testScore(t, model)) }),

  startRun(type, p, pcs) {
    S.runs.push({ type, p, pcs, known: type === "base" ? 0 : S.models.base.learned, work: 0, seconds: 0, knownLetters: type === "base" ? 1 : S.models.base.letters, pages: [], page: null, tests: chooseTests(type, p), test: null, lastTest: null, testing: null, seed: Math.random() * 1000 });
  },
  /** The training is over for good. The player decides whether the new model replaces the old one. */
  endRun(run) {
    S.runs = S.runs.filter(r => r !== run);
    const old = S.models[run.type], m = Rules.model(run), talents = {};
    if (run.type === "base") TYPE_IDS.slice(1).forEach(id => { talents[id] = Rules.tokenProgress(run, id); });
    showResult(run, old, newModel(run.type, run.p, m.learned, (old ? old.version : 0) + 1, talents, m.letters, m.talent, m.skill));
  },
  keep(model) { S.models[model.type] = model; if (model.type === "base" && model.learned >= 0.5) S.best = Math.max(S.best, model.p); },
  stage: model => 1 + (getStage(model.p) - 1) * model.learned * (model.type === "base" ? 1 : 0.7 + 0.3 * model.skill),
  tokensPerSecond: (model, pcs = Rules.allPcs()) => pcs.length ? Math.min(999, 8 * Rules.vram(pcs) / (model.p * Rules.slowness(model.p, pcs)) * (1 + Math.max(...pcs.map(i => S.pcs[i].parts.cpu.values.answers)) / 100)) : 0,
  /** The same tokens per second, but better tokens hold more text. */
  lettersPerSecond: (model, pcs) => Rules.tokensPerSecond(model, pcs) * model.letters,

  // ---------- releases ----------
  base: p => 0.35 * Math.sqrt(p / 1000),
  isNew: type => { const m = S.models[type], r = S.releases[type]; return !!m && (!r || r.version !== m.version); },
  /** A bigger model brings the full value. A freshly trained one of the same size still 70 %, so training always pays. */
  novelty: type => { const m = S.models[type], r = S.releases[type]; if (!r) return 1; const growth = m.p * trained(m) / (r.p * r.learned); return growth < 0.9 ? 0 : Math.max(0.7, Math.min(1, 0.7 + 0.3 * Math.log(growth) / Math.log(1.8))); },
  /** Every layer has its own sensitivity. It stays the same as long as the model stays the same. */
  layers(type) {
    const m = S.models[type]; let w = S.workshop[type];
    if (!w || w.version !== m.version) w = S.workshop[type] = { version: m.version, sensitivity: Array.from({ length: LAYERS }, () => 0.25 + 2.6 * Math.random() ** 1.7), bits: Array(LAYERS).fill(16) };
    return w;
  },
  offer(type) {
    const m = S.models[type], w = Rules.layers(type), share = sum(w.bits) / (16 * LAYERS);
    const quality = Math.max(0.2, 1 - sum(w.bits.map((b, i) => w.sensitivity[i] * (b === 16 ? 0 : b === 8 ? 0.5 : 2.2))) / 100) * trained(m);
    const device = DEVICES.findLast(d => share <= d.upTo + 0.001);
    const talent = 1 + 0.3 * m.talent;
    return { share, quality, device, start: 1.3 * Rules.base(m.p) * TYPES[type].value * quality ** 1.5 * device.buyers * talent * Rules.novelty(type) };
  },
  release(type) {
    const m = S.models[type], o = Rules.offer(type);
    S.releases[type] = { type, p: m.p, learned: trained(m), version: m.version, quality: o.quality, share: o.share, buyers: o.device.buyers, start: o.start, age: 0 };
  },
  valueShare: age => FLOOR + (1 - FLOOR) * 0.5 ** (age / HALF_LIFE),
  income: type => { const r = S.releases[type]; return r ? r.start * Rules.valueShare(r.age) * (S.trend && S.trend.type === type ? 2 : 1) : 0; },

  buy(order) { S.money -= order.price; const total = order.isDownload ? 8 : 30; S.orders.push({ ...order, left: total }); },
  step(dt) {
    S.time += dt;
    [...S.runs].forEach(run => {
      if (run.page) { run.page.step(dt, Rules.searchSpeed(run)); if (run.page.left <= 0) Rules.closePage(run); }
      run.seconds += dt;
      if (run.testing) { if ((run.testing.left -= dt) <= 0) Rules.finishTest(run); } else run.work += dt * Rules.tokenBonus(run) / Rules.secondsFor(run.type, run.p, run.pcs);
    });
    Object.values(S.releases).forEach(r => { r.age += dt; });
    S.income = sum(TYPE_IDS.map(Rules.income));
    S.bill = Math.min(S.income * 0.35, sum(Rules.running().flatMap(pc => pc.gpus.map(g => 0.05 * Rules.base(g.values.vram) * g.values.watts / GPU_WATTS[g.tier]))));
    S.money += (S.income - S.bill) * dt;
    S.orders.forEach(o => o.left -= dt);
    S.orders.filter(o => o.left <= 0).forEach(o => { o.apply(); UI.toast(o.isDownload ? "Download finished" : "Package arrived", o.name); });
    S.orders = S.orders.filter(o => o.left > 0);
    if (S.trend && (S.trend.left -= dt) <= 0) { S.trend = null; S.trendIn = 400; }
    if (!S.trend && Object.keys(S.releases).length > 1 && (S.trendIn -= dt) <= 0) Rules.startTrend();
    if (S.viral && S.viral.chosen === null && (S.viral.left -= dt) <= 0) S.viral = null;
    if (!S.viral && S.releases.base && (S.viralIn -= dt) <= 0) Rules.startViral();
  },
  startTrend() { S.trend = { type: pick(Object.keys(S.releases)), left: 120 }; S.trendIn = 400; UI.toast("Trend", TYPES[S.trend.type].name + " sells for double, 2 minutes."); },
  startViral() {
    const stage = Rules.stage(S.models.base), question = stage >= 5 ? pick(QUESTIONS) : null;
    const options = question ? question.answers.map((text, quality) => ({ text, quality }))
      : [-1.6, -0.8, 0].map((offset, quality) => ({ text: speak(Math.max(1, Math.min(4.9, Math.max(stage, 2.6) + offset)), 6), quality }));
    S.viral = { prompt: question ? question.question : pick(QUESTIONS).question, options: options.sort(() => Math.random() - 0.5), left: 20, chosen: null }; S.viralIn = 110;
  },
};
