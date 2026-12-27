// Draft 5: the line at the bottom of the display while the player looks at a machine.
/** "PC 2 - VRAM 6 GB, RAM 4 GB - RSI: General 4" */
function getMachineLine(entry) {
  const name = `<b>${getMachineName(entry)}</b>`, status = getStatus(entry), dash = "<i>-</i>";
  if (status === "empty") return `${name} ${dash} ${entry.missing === 8 ? "no case yet, order one in the shop" : `${entry.missing} of 8 parts missing`}`;
  const job = entry.job.type === "free" ? "" : `${JOBS[entry.job.type][0]}: ${entry.job.type === "training" ? state.run.name : getModel(entry.job.modelId).name}`;
  const text = status === "off" ? `<span style="color:#f07167">Switched off</span>${job ? `, ${job} waits` : ""}` : status === "free" ? `<span style="color:#5fd08a">Free</span>` : entry.job.type === "search" && isSearchPaused(entry.job) ? `${job}, <span style="color:#f2b84b">paused, the tokenizer is full</span>` : job;
  return `${name} ${dash} VRAM ${memory(entry.vram)}, RAM ${memory(entry.ram)} ${dash} ${text}`;
}

/** Only for the draft, the real rack comes from package G. */
const RACK = `<svg class="rack" viewBox="0 0 640 720"><rect x="20" y="10" width="600" height="700" rx="8" fill="#191b1f"/><path d="M50 30v660M590 30v660" stroke="#30343a" stroke-width="22"/>${[0, 1, 2, 3].map(index => `<g transform="translate(66 ${40 + index * 164})"><rect width="508" height="146" rx="4" fill="${index === 2 ? "#2b2f36" : "#22252b"}" stroke="#3b4048" stroke-width="2"/>${Array.from({ length: 8 }, (_, card) => `<rect x="${18 + card * 46}" y="16" width="38" height="112" rx="3" fill="#15171b" stroke="#30343a"/><path d="M${28 + card * 46} 30v84M${37 + card * 46} 30v84M${46 + card * 46} 30v84" stroke="#2c3036" stroke-width="3"/>`).join("")}<circle cx="416" cy="30" r="5" fill="#5fd08a"/><circle cx="436" cy="30" r="5" fill="${index === 2 ? "#5fd08a" : "#3b4048"}"/><rect x="408" y="98" width="82" height="24" rx="3" fill="#101215"/></g>`).join("")}</svg>`;

pages.Hud = () => {
  const entry = state.machines[page.index], name = getMachineName(entry), isEmpty = entry.missing === 8, isServer = entry.form === "server";
  const hints = isEmpty ? page.hasCase ? [["E", `Build ${name} here`]] : [] : [["E", `Open ${name}`], ["F", entry.isOn ? "Switch off" : "Switch on"]];
  return `<div class="hud" style="background-image:url(images/${isServer ? "room" : isEmpty ? "empty_place" : "pc"}.jpg)">${isServer ? RACK : ""}<div class="goal">Next: ${state.goal}</div><div class="dotmiddle"></div>
    <div class="bottom"><div class="glass line">${getMachineLine(entry)}</div>${hints.length ? `<div class="glass hints">${hints.map(([key, text]) => `<span><kbd>${key}</kbd>${text}</span>`).join("")}</div>` : ""}</div></div>`;
};

const look = (index, more) => ({ name: "Hud", index, ...more });
const withJob = job => change(createTwo(), created => { created.goal = "rate the answers of your model"; created.machines[1].job = job; if (job.type === "training") { created.run.machineIndex = 1; created.machines[0].job = { type: "free" }; } });
const HUD_STATES = [
  { id: "rsi", name: "RSI", setup: () => use(withJob(rsi(4)), look(1)) },
  { id: "free", name: "Free", setup: () => use(createTwo(), look(1)) },
  { id: "training", name: "Training", setup: () => use(withJob({ type: "training" }), look(1)) },
  { id: "search", name: "Token search", setup: () => use(withJob(search(4, 1, 12, "house", 20)), look(1)) },
  { id: "search-full", name: "Token search paused", setup: () => use(change(withJob(search(4, 2, 12, "house", 20)), created => created.limit = 12), look(1)) },
  { id: "off", name: "Switched off with a job", setup: () => use(change(withJob(rsi(4)), created => created.machines[1].isOn = false), look(1)) },
  { id: "no-case", name: "No case yet", setup: () => use(change(createTwo(), created => { created.goal = "order a case for PC 2"; created.machines[1] = machine("pc", 0, 0, 0, 0, undefined, { isOn: false, missing: 8 }); }), look(1)) },
  { id: "parts", name: "Parts missing", setup: () => use(change(createTwo(), created => { created.goal = "install the missing parts of PC 2"; created.machines[1] = machine("pc", 0, 0, 0, 0, undefined, { isOn: false, missing: 3 }); }), look(1)) },
  { id: "server", name: "Server", setup: () => use(createLate(), look(6)) },
  { id: "long", name: "Long names", setup: () => use(change(makeLongNames(createLate()), created => { created.limit = 612; created.tokenizers[0].tokens = created.tokenizers[2].tokens; created.limit = 88; created.machines[6].job.modelId = 11; }), look(6)) },
];
