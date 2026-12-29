// Interactive UI Draft for CPU Token Optimizer & Company Contracts
// Always renders in 1600 x 900 coordinates like the real Godot PC interface.

const KINDS = {
  general:  { name: "General",     color: "#7ea2ff" },
  story:    { name: "Storyteller", color: "#d58cff" },
  coding:   { name: "Coding",      color: "#6fd596" },
  research: { name: "Researcher",  color: "#f5c451" },
  medicine: { name: "Medicine",    color: "#ff8d7c" },
};

const DOCK = [
  { id: "Training",  icon: '<path d="M5 27V15M12 27V7M19 27v-8M26 27V11"/>' },
  { id: "Machines",  icon: '<rect x="5" y="5" width="22" height="10" rx="2"/><rect x="5" y="18" width="22" height="9" rx="2"/><circle cx="10" cy="10" r="1"/><circle cx="10" cy="22.5" r="1"/>' },
  { id: "Tokenizer", icon: '<rect x="4" y="6" width="11" height="8" rx="2"/><rect x="17" y="6" width="11" height="8" rx="2"/><rect x="4" y="18" width="16" height="8" rx="2"/><rect x="22" y="18" width="6" height="8" rx="2"/>' },
  { id: "Models",    icon: '<path d="M16 4 27 10v12l-11 6-11-6V10z"/><path d="M5 10l11 6 11-6M16 16v12"/>' },
  { id: "Market",    icon: '<path d="M5 24 12 16l5 4 10-12"/><path d="M21 8h6v6"/>' },
  { id: "Chat",      icon: '<path d="M6 7h20a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H13l-6 4v-4H6a2 2 0 0 1-2-2V9a2 2 0 0 1 2-2z"/>' },
  { id: "Shop",      icon: '<path d="M5 8h22l-2 13H7z"/><circle cx="11" cy="26" r="1.5"/><circle cx="22" cy="26" r="1.5"/>' },
];

const JOB_META = {
  free:     { label: "Free",         color: "var(--good)" },
  training: { label: "Training",     color: "var(--accent)" },
  rsi:      { label: "RSI",          color: "var(--gold)" },
  search:   { label: "Token search", color: "var(--teal)" },
  optimize: { label: "Optimize",     color: "var(--violet)" },
  contract: { label: "Contract",     color: "var(--orange)" },
};

const fmtMoney = n => n >= 1e6 ? "$" + (n / 1e6).toFixed(2) + "M" : n >= 1e3 ? "$" + Math.round(n).toLocaleString("en-US") : "$" + n.toFixed(0);
const fmtMem = gb => gb >= 1000 ? (gb / 1000).toFixed(1).replace(/\.0$/, "") + " TB" : gb >= 1 ? gb.toFixed(1).replace(/\.0$/, "") + " GB" : Math.round(gb * 1000) + " MB";
const fmtTime = sec => {
  const s = Math.max(0, Math.ceil(sec));
  const m = Math.floor(s / 60), r = s % 60;
  return m > 0 ? `${m}m ${String(r).padStart(2, "0")}s` : `${r}s`;
};

function makeLateState() {
  return {
    garageLevel: 3, // Server room (4 PCs + 2 Servers)
    money: 18_420_000,
    income: 12_850,
    bestParams: "480B",
    watts: 9420,
    maxWatts: 15000,
    heatPct: 58,
    tokenLimit: 1200,
    tokenizers: [
      { id: 1, name: "Tokenizer 1", datasets: "Books + 4", tokens: 1200, speed: 3.18, rare: 42 },
      { id: 2, name: "Code & Docs", datasets: "Open Source + 2", tokens: 1140, speed: 3.44, rare: 19 },
      { id: 3, name: "Medical Mix", datasets: "Clinical Notes + 1", tokens: 980, speed: 2.86, rare: 64 },
    ],
    // Published models still on SSD (quantizedSizeGb = published quantized size)
    publishedModels: [
      { id: 10, name: "Coding 4",     kind: "coding",   paramsGb: 18,  quantGb: 6.3,  quality: 0.91 },
      { id: 11, name: "Assistant 6",  kind: "general",  paramsGb: 42,  quantGb: 15.8, quality: 0.89 },
      { id: 12, name: "Researcher 3", kind: "research", paramsGb: 110, quantGb: 39.5, quality: 0.93 },
      { id: 13, name: "Storyteller 5",kind: "story",    paramsGb: 4.5, quantGb: 1.6,  quality: 0.86 },
      { id: 14, name: "Medicine 2",   kind: "medicine", paramsGb: 260, quantGb: 96.0, quality: 0.90 },
    ],
    contracts: [
      {
        id: 101, company: "Kestrel DevTools", task: "IDE autocomplete batch",
        modelId: 10, minTps: 45, duration: 420, payout: 980_000, expiresIn: 510,
      },
      {
        id: 102, company: "Nordic Support AG", task: "Ticket triage API",
        modelId: 11, minTps: 30, duration: 540, payout: 1_850_000, expiresIn: 380,
      },
      {
        id: 103, company: "Helios BioLabs", task: "Paper summary cluster",
        modelId: 12, minTps: 65, duration: 480, payout: 3_100_000, expiresIn: 620,
      },
      {
        id: 104, company: "Fable Games", task: "NPC dialogue pass",
        modelId: 13, minTps: 50, duration: 300, payout: 420_000, expiresIn: 440,
      },
    ],
    machines: [
      {
        id: 0, form: "pc", name: "PC 1", vram: 28, ram: 28, watts: 410, psu: 850,
        cpuName: "Tessarix T5", cpuMult: 4.2, speedMult: 1.35,
        job: {
          type: "contract", contractId: 201, company: "Vektor Logistics", task: "Route assistant API",
          modelId: 11, minTps: 30, duration: 480, elapsed: 215, payout: 1_620_000, confirmCancel: false,
        },
      },
      {
        id: 1, form: "pc", name: "PC 2", vram: 28, ram: 28, watts: 390, psu: 850,
        cpuName: "Quillon Q6", cpuMult: 5.0, speedMult: 1.4,
        job: {
          type: "optimize", tokenizerId: 1, cycleSec: 58, elapsed: 34, swapped: 17, gain: 0.14,
          swaps: [
            ["xq", "function"], ["k#", "return"], ["z9", "because"], ["v_", "should"], ["q;", "through"], ["j4", "between"],
          ],
        },
      },
      {
        id: 2, form: "pc", name: "PC 3", vram: 20, ram: 20, watts: 340, psu: 750,
        cpuName: "Corvex C4", cpuMult: 3.1, speedMult: 1.1,
        job: { type: "free" },
      },
      {
        id: 3, form: "pc", name: "PC 4", vram: 7.4, ram: 7.4, watts: 260, psu: 650,
        cpuName: "Corvex C3", cpuMult: 2.2, speedMult: 0.95,
        job: { type: "free" },
      },
      {
        id: 4, form: "server", name: "Server 1", vram: 520, ram: 180, watts: 4100, psu: 6000,
        cpuName: "Stratorack Proc IV", cpuMult: 6.0, speedMult: 1.8,
        job: { type: "training", modelName: "Medicine 3", params: "480B", ratings: 11, index: 84 },
      },
      {
        id: 5, form: "server", name: "Server 2", vram: 410, ram: 120, watts: 3920, psu: 6000,
        cpuName: "Colossum Proc III", cpuMult: 5.5, speedMult: 1.6,
        job: { type: "rsi", modelName: "Researcher 4", focus: "Diagnosis: reads answers", progress: 0.62 },
      },
    ],
  };
}

let state = makeLateState();
let view = {
  page: "Machines",     // Machines | Market | Tokenizer
  machineIndex: 2,      // selected machine on Machines page
  newJobTab: "optimize",// rsi | search | optimize | contract
  selectedContractId: 101,
  marketSub: "contracts", // releases | contracts
  marketLocked: false,    // preview Garage 1 locked state
  tokenizerId: 1,
};

function getModel(id) { return state.publishedModels.find(m => m.id === id); }
function getTokenizer(id) { return state.tokenizers.find(t => t.id === id) || state.tokenizers[0]; }

function getFit(sizeGb, pc) {
  if (sizeGb <= pc.vram) return { fits: true, needsRam: false, status: "fits", text: "Fits in VRAM" };
  if (sizeGb <= pc.vram + pc.ram) return { fits: true, needsRam: true, status: "ram", text: "Fits, uses RAM (slower)" };
  return { fits: false, needsRam: false, status: "no", text: "Does not fit" };
}

function getTps(sizeGb, pc) {
  const fit = getFit(sizeGb, pc);
  if (!fit.fits) return 0;
  const ramShare = Math.max(0, 1 - pc.vram / Math.max(0.01, sizeGb));
  const slowness = 1 + 4 * ramShare;
  return Math.round(25 * (pc.vram / (sizeGb * slowness)) * pc.speedMult);
}

function getOptCycleSec(pc) {
  // Very slow passive optimization: ~45s on top CPU, ~110s on mid/low CPU
  return Math.round(240 / pc.cpuMult);
}

// ---------- RENDER ROOT ----------
function render() {
  const screen = document.getElementById("screen");
  const activeContracts = state.machines.filter(m => m.job.type === "contract").length;
  const openOffers = state.contracts.length;

  screen.innerHTML = `
    <div id="status">
      <div style="left:30px"><small>Money</small><b>${fmtMoney(state.money)}</b><i class="good">+${fmtMoney(state.income)} /s</i></div>
      <div style="left:470px"><small>Biggest model</small><b>${state.bestParams}</b><i>parameters</i></div>
      <div class="meter" style="left:870px"><small>Power</small><b class="num">${state.watts.toLocaleString("en-US")} W</b><span class="bar"><span style="width:${(state.watts / state.maxWatts) * 100}%"></span></span></div>
      <div class="meter" style="left:1180px"><small>Heat</small><b class="num">${state.heatPct} %</b><span class="bar"><span style="width:${state.heatPct}%"></span></span></div>
    </div>
    <nav id="dock">
      ${DOCK.map(item => `
        <button class="${view.page === item.id ? "on" : ""}" data-act="openPage" data-arg="${item.id}">
          <svg viewBox="0 0 32 32">${item.icon}</svg>${item.id}
          ${item.id === "Market" && !view.marketLocked && openOffers > 0 ? `<span class="pill">${openOffers}</span>` : ""}
        </button>`).join("")}
    </nav>
    <main id="page">${renderPage()}</main>
    <div id="strip">Active contracts: <b>${activeContracts}</b> &middot; CPU optimizers: <b>${state.machines.filter(m => m.job.type === "optimize").length}</b> &middot; Next goal: <b>Medicine 3 (600B)</b></div>
  `;
  renderTools();
}

function renderPage() {
  if (view.page === "Machines") return renderMachinesPage();
  if (view.page === "Market") return renderMarketPage();
  if (view.page === "Tokenizer") return renderTokenizerPage();
  return `<div class="panel center" style="height:100%"><h2>${view.page}</h2><p>Unchanged page in this draft. Switch to Machines, Market or Tokenizer to inspect the new features.</p></div>`;
}

// ---------- MACHINES PAGE ----------
function renderMachinesPage() {
  const pcs = state.machines.filter(m => m.form === "pc");
  const servers = state.machines.filter(m => m.form === "server");
  const chosen = state.machines[view.machineIndex];
  return `
    <div class="machines">
      <div class="machinecolumns">
        <div class="machinelist">${pcs.map(renderMachineCard).join("")}</div>
        <div class="machinelist racks">${servers.map(renderMachineCard).join("")}</div>
      </div>
      <section class="panel jobpanel">${renderJobPanel(chosen)}</section>
    </div>`;
}

function renderMachineCard(m) {
  const meta = JOB_META[m.job.type];
  const isOn = m.id === view.machineIndex;
  let body = "";
  if (m.job.type === "free") {
    body = `<span class="what">No job</span><span class="now">Click to assign a job</span>`;
  } else if (m.job.type === "training") {
    body = `<span class="what">${m.job.modelName}, ${m.job.params}</span><span class="now">${m.job.ratings} ratings, AI Index ${m.job.index}</span><span class="bar"><span style="width:${m.job.index}%"></span></span>`;
  } else if (m.job.type === "rsi") {
    body = `<span class="what">${m.job.modelName}</span><span class="now">${m.job.focus}</span><span class="bar gold"><span style="width:${m.job.progress * 100}%"></span></span>`;
  } else if (m.job.type === "optimize") {
    const tok = getTokenizer(m.job.tokenizerId);
    const last = m.job.swaps[0];
    body = `<span class="what">All tokenizers (${tok.name})</span><span class="now">${m.job.swapped} swapped, last ${last ? `"${last[1]}"` : "-"}</span><span class="bar violet"><span style="width:${(m.job.elapsed / m.job.cycleSec) * 100}%"></span></span>`;
  } else if (m.job.type === "contract") {
    const mdl = getModel(m.job.modelId);
    const left = m.job.duration - m.job.elapsed;
    body = `<span class="what">${m.job.company} &middot; ${mdl.name}</span><span class="now">${fmtTime(left)} left &middot; ${fmtMoney(m.job.payout)}</span><span class="bar orange"><span style="width:${(m.job.elapsed / m.job.duration) * 100}%"></span></span>`;
  }
  const rackArt = m.form === "server" ? `
    <div class="rack-art">
      <div class="bay ${m.job.type === "rsi" ? "gold" : ""}"><span>GPU Module IV</span><span class="led"></span></div>
      <div class="bay ${m.job.type === "rsi" ? "gold" : ""}"><span>GPU Module IV</span><span class="led"></span></div>
      <div class="bay ${m.job.type === "rsi" ? "gold" : ""}"><span>GPU Module IV</span><span class="led"></span></div>
      <div class="bay"><span>Memory Module</span><span class="led"></span></div>
      <div class="bay"><span>Processor Module</span><span class="led"></span></div>
    </div>` : "";
  return `
    <button class="machine ${isOn ? "on" : ""}" data-act="chooseMachine" data-arg="${m.id}">
      <span class="headrow"><b>${m.name}</b><span class="badge" style="color:${meta.color}">${meta.label}</span></span>
      <span class="memory">VRAM <b>${fmtMem(m.vram)}</b> RAM <b>${fmtMem(m.ram)}</b> <em>${m.watts} W</em></span>
      ${rackArt}
      ${body}
    </button>`;
}

function renderJobPanel(m) {
  const meta = JOB_META[m.job.type];
  const head = `
    <div class="panel-head">
      <h1>${m.name}</h1>
      <span class="badge" style="color:${meta.color}">${meta.label}</span>
      <span class="watts num">${m.watts} W of ${m.psu} W</span>
    </div>`;

  if (m.job.type === "free") return head + renderNewJob(m);
  if (m.job.type === "optimize") return head + renderRunningOptimize(m);
  if (m.job.type === "contract") return head + renderRunningContract(m);
  if (m.job.type === "training") {
    return head + `<div class="center"><h2>Training ${m.job.modelName}</h2><p>Server 1 is training your flagship model. This view is unchanged.</p></div>`;
  }
  return head + `<div class="center"><h2>RSI with ${m.job.modelName}</h2><p>Server 2 is rating answers for your training. This view is unchanged.</p></div>`;
}

function renderNewJob(m) {
  const tab = view.newJobTab;
  const descs = {
    rsi: "A finished model rates answers for your active training. (Existing feature)",
    search: "A finished model uses VRAM to find new tokens quickly. (Existing feature)",
    optimize: "Uses this PC's CPU passively to remove rare, inefficient tokens and replace them with better ones across all tokenizers. No model needed.",
    contract: "Host a published model for a company for 5-10 minutes. Requires enough VRAM and the requested tokens/second speed.",
  };
  const tabs = [
    { id: "rsi",      label: "RSI",          color: "var(--gold)" },
    { id: "search",   label: "Token search", color: "var(--teal)" },
    { id: "optimize", label: "Optimize",     color: "var(--violet)" },
    { id: "contract", label: "Contract",     color: "var(--orange)" },
  ];
  const switcher = `
    <div class="job-switch">
      ${tabs.map(t => `<button class="${tab === t.id ? "on" : ""}" style="--tab-color:${t.color}" data-act="chooseJobTab" data-arg="${t.id}" ${t.id === "contract" && view.marketLocked ? "disabled" : ""}>${t.label}</button>`).join("")}
    </div>
    <p class="job-desc">${descs[tab]}</p>`;

  if (tab === "optimize") {
    const cycle = getOptCycleSec(m);
    const totalRare = state.tokenizers.reduce((s, t) => s + t.rare, 0);
    return switcher + `
      <div class="field box">
        <div class="row" style="justify-content:space-between">
          <h2>CPU-based BPE optimization</h2>
          <span class="violet" style="font-weight:600">${m.cpuName}</span>
        </div>
        <p>Works slowly in the background without needing a GPU or a finished model. Cycles through all ${state.tokenizers.length} tokenizers, drops the least-used tokens and tests stronger replacements.</p>
      </div>
      <div class="facts3">
        <div><small>One pass takes</small><b>${cycle} s</b></div>
        <div><small>CPU factor</small><b>${m.cpuMult.toFixed(1)}x</b></div>
        <div><small>Weak tokens found</small><b class="violet">${totalRare}</b></div>
      </div>
      <div class="field tok-mini">
        <div class="row"><h2>Target tokenizers</h2><small>Automatic rotation</small></div>
        ${state.tokenizers.map(t => `
          <div class="row" style="font-size:15px">
            <span><b>${t.name}</b> <small>(${t.datasets})</small></span>
            <span class="soft num">${t.rare} weak &middot; <span class="good">${t.speed.toFixed(2)} l/tok</span></span>
          </div>`).join("")}
      </div>
      <span class="grow"></span>
      <button class="main start" data-act="startOptimize">Start CPU optimizer</button>
    `;
  }

  if (tab === "contract") {
    if (view.marketLocked) {
      return switcher + `<div class="center"><h2>Contracts unlock in Garage 2</h2><p>Move into the bigger garage to receive hosting contracts from companies.</p></div>`;
    }
    const chosen = state.contracts.find(c => c.id === view.selectedContractId) || state.contracts[0];
    if (!chosen) {
      return switcher + `<div class="center"><h2>No open contracts</h2><p>New company requests arrive every few minutes.</p></div>`;
    }
    const chosenModel = getModel(chosen.modelId);
    const chosenFit = getFit(chosenModel.quantGb, m);
    const chosenTps = getTps(chosenModel.quantGb, m);
    const meetsSpeed = chosenFit.fits && chosenTps >= chosen.minTps;
    const problem = !chosenFit.fits ? "Model does not fit on this PC" : !meetsSpeed ? `Too slow (${chosenTps} / ${chosen.minTps} tok/s)` : null;

    return switcher + `
      <div class="row" style="justify-content:space-between;flex:none">
        <h2>Available contracts (${state.contracts.length})</h2>
        <small>Published models only</small>
      </div>
      <div class="contract-list" data-scroll>
        ${state.contracts.map(c => {
          const mdl = getModel(c.modelId);
          const fit = getFit(mdl.quantGb, m);
          const tps = getTps(mdl.quantGb, m);
          const ok = fit.fits && tps >= c.minTps;
          const speedColor = !fit.fits ? "bad" : ok ? "good" : "bad";
          return `
            <button class="contract-item ${c.id === chosen.id ? "on" : ""}" data-act="pickContract" data-arg="${c.id}">
              <div class="top">
                <span class="company">${c.company} <small style="font-weight:400">&middot; ${c.task}</small></span>
                <span class="pay">${fmtMoney(c.payout)}</span>
              </div>
              <div class="meta">
                <span>${dot(mdl.kind)} <strong>${mdl.name}</strong> (${fmtMem(mdl.quantGb)})</span>
                <span>Duration: <strong>${Math.round(c.duration / 60)} min</strong></span>
                <span>Needs: <strong>${c.minTps} tok/s</strong></span>
              </div>
              <div class="check">
                <span class="${fit.status === "fits" ? "good" : fit.status === "ram" ? "gold" : "bad"}">${fit.text}</span>
                <span class="${speedColor} num">${fit.fits ? `${m.name}: ${tps} tok/s ${ok ? "(OK)" : "(too slow)"}` : "Insufficient VRAM/RAM"}</span>
              </div>
            </button>`;
        }).join("")}
      </div>
      <button class="main start" data-act="startContract" ${problem ? "disabled" : ""}>${problem || `Accept & host for ${Math.round(chosen.duration / 60)} min`}</button>
    `;
  }

  return switcher + `<div class="center"><h2>${tab === "rsi" ? "RSI setup" : "Model token search"}</h2><p>Unchanged from the current game. Pick <b>Optimize</b> or <b>Contract</b> above to preview the new PC jobs.</p></div>`;
}

function renderRunningOptimize(m) {
  const j = m.job;
  const tok = getTokenizer(j.tokenizerId);
  const left = Math.max(0, Math.ceil(j.cycleSec - j.elapsed));
  return `
    <div class="row" style="align-items:baseline;flex:none">
      <h2>CPU Tokenizer Optimizer</h2>
      <span class="soft">${m.cpuName} &middot; no model needed</span>
    </div>
    <div class="field box">
      <div class="row" style="justify-content:space-between">
        <h2>Optimizing ${tok.name}</h2>
        <span class="soft num">${left} s left in pass</span>
      </div>
      <span class="bar violet"><span style="width:${(j.elapsed / j.cycleSec) * 100}%"></span></span>
      <small>Scanning least-used tokens and testing higher-compression replacements.</small>
    </div>
    <div class="facts3">
      <div><small>One pass takes</small><b>${j.cycleSec} s</b></div>
      <div><small>Tokens swapped</small><b class="violet">${j.swapped}</b></div>
      <div><small>Efficiency gain</small><b class="good">+${j.gain.toFixed(2)} l/tok</b></div>
    </div>
    <h2>Recent swaps</h2>
    <div class="swaps">
      ${j.swaps.map(([oldT, newT]) => `<span class="swap-chip"><span class="old">${oldT}</span><span class="arr">&rarr;</span><span class="new">${newT}</span></span>`).join("")}
    </div>
    <div class="field tok-mini">
      <div class="row"><b>${tok.name}</b><span class="good num">${tok.speed.toFixed(2)} letters / token</span></div>
      <span class="bar"><span style="width:${(tok.tokens / state.tokenLimit) * 100}%"></span></span>
      <small>${tok.tokens.toLocaleString("en-US")} of ${state.tokenLimit.toLocaleString("en-US")} tokens &middot; ${tok.rare} rare tokens left &middot; rotates across all tokenizers</small>
    </div>
    <span class="grow"></span>
    <div class="row">
      <button class="start grow" data-act="openTokenizer" data-arg="${tok.id}">Open tokenizer</button>
      <button class="start grow" data-act="stopJob">Stop optimizer</button>
    </div>
  `;
}

function renderRunningContract(m) {
  const j = m.job;
  const mdl = getModel(j.modelId);
  const fit = getFit(mdl.quantGb, m);
  const tps = getTps(mdl.quantGb, m);
  const ok = tps >= j.minTps;
  const left = Math.max(0, j.duration - j.elapsed);
  const perSec = j.payout / j.duration;
  return `
    <div class="row" style="align-items:baseline;flex:none">
      <h2>${j.company}</h2>
      <span class="soft">${j.task}</span>
    </div>
    <div class="fit-line ${fit.status === "fits" ? "good" : "gold"}">
      Hosting ${mdl.name} (${fmtMem(mdl.quantGb)} quantized) &middot; ${fit.text}
    </div>
    <div class="field box">
      <div class="row" style="justify-content:space-between">
        <h2>Contract in progress</h2>
        <span class="orange num" style="font-weight:600">${fmtTime(left)} left</span>
      </div>
      <span class="bar orange"><span style="width:${(j.elapsed / j.duration) * 100}%"></span></span>
      <small>${Math.round((j.elapsed / j.duration) * 100)} % complete &middot; ${m.name} is reserved until finished.</small>
    </div>
    <div class="facts3">
      <div><small>Speed / Required</small><b class="${ok ? "good" : "bad"}">${tps} / ${j.minTps} tok/s</b></div>
      <div><small>Contract payout</small><b class="good">${fmtMoney(j.payout)}</b></div>
      <div><small>Rate equivalent</small><b>+${fmtMoney(perSec)} /s</b></div>
    </div>
    <div class="field box">
      <div class="row" style="justify-content:space-between">
        <h2>Service level</h2>
        <span class="${ok ? "good" : "bad"}" style="font-weight:600">${ok ? "Meeting speed target" : "Below target (paused)"}</span>
      </div>
      <p>Payout is transferred when the timer completes. Keep garage heat under control so ${m.name} stays above ${j.minTps} tok/s.</p>
    </div>
    <span class="grow"></span>
    <div class="row">
      <button class="start grow" data-act="openContracts">All contracts</button>
      <button class="start grow ${j.confirmCancel ? "danger" : ""}" data-act="cancelContract">${j.confirmCancel ? "Confirm cancel (no payout)" : "Cancel contract"}</button>
    </div>
  `;
}

// ---------- MARKET PAGE (WITH CONTRACTS SUB-TAB) ----------
function renderMarketPage() {
  const activeMachines = state.machines.filter(m => m.job.type === "contract");
  const freePcs = state.machines.filter(m => m.job.type === "free");

  const topBar = `
    <div class="panel market-bar">
      <div class="seg-switch">
        <button class="${view.marketSub === "releases" ? "on" : ""}" data-act="marketSub" data-arg="releases">Releases &amp; Quantizing</button>
        <button class="${view.marketSub === "contracts" ? "on" : ""}" data-act="marketSub" data-arg="contracts">Company Contracts ${view.marketLocked ? "(Locked)" : `(${state.contracts.length})`}</button>
      </div>
      <span class="soft">Active contracts: <b class="orange">${activeMachines.length}</b> &middot; Free machines: <b class="good">${freePcs.length}</b></span>
    </div>`;

  if (view.marketSub === "releases") {
    return `<div class="market-shell">${topBar}<div class="panel center"><h2>Quantize &amp; Market Releases</h2><p>Existing Market page content stays unchanged here. Switch to <b>Company Contracts</b> above to view hosting requests.</p></div></div>`;
  }

  if (view.marketLocked) {
    return `<div class="market-shell">${topBar}<div class="panel center"><h2>Company Contracts unlock in Garage 2</h2><p>Once you move into the bigger garage (30M parameters) and can add a 3rd PC, companies will ask you to host your published models for high payouts.</p></div></div>`;
  }

  return `
    <div class="market-shell">
      ${topBar}
      <div class="contracts-grid">
        <section class="panel contracts-col">
          <div class="row" style="justify-content:space-between">
            <h1>Open requests</h1>
            <small>Requires a published model still on SSD &amp; a machine meeting the tok/s target</small>
          </div>
          <div class="offer-cards" data-scroll>
            ${state.contracts.map(c => {
              const mdl = getModel(c.modelId);
              const bestFree = freePcs.find(pc => getFit(mdl.quantGb, pc).fits && getTps(mdl.quantGb, pc) >= c.minTps);
              const anyFit = state.machines.find(pc => getFit(mdl.quantGb, pc).fits && getTps(mdl.quantGb, pc) >= c.minTps);
              const btnLabel = bestFree ? `Host on ${bestFree.name} (${getTps(mdl.quantGb, bestFree)} tok/s)` : anyFit ? "All fast machines busy" : "No PC fast enough";
              return `
                <div class="offer-card">
                  <div class="hdr">
                    <div>
                      <h3>${c.company}</h3>
                      <small>${c.task}</small>
                    </div>
                    <span class="payout">${fmtMoney(c.payout)}</span>
                  </div>
                  <div class="specs">
                    <div><small>Requested model</small><b>${dot(mdl.kind)} ${mdl.name}</b></div>
                    <div><small>Quantized size</small><b>${fmtMem(mdl.quantGb)}</b></div>
                    <div><small>Duration</small><b>${Math.round(c.duration / 60)} min</b></div>
                    <div><small>Speed needed</small><b>${c.minTps} tok/s</b></div>
                  </div>
                  <div class="assign-row">
                    <button class="${bestFree ? "main" : ""}" data-act="quickHost" data-arg="${c.id}" ${bestFree ? "" : "disabled"}>${btnLabel}</button>
                  </div>
                </div>`;
            }).join("")}
          </div>
        </section>

        <section class="panel contracts-col">
          <div class="row" style="justify-content:space-between">
            <h1>Active hosting</h1>
            <small>${activeMachines.length} running</small>
          </div>
          <div class="active-host-list" data-scroll>
            ${activeMachines.length ? activeMachines.map(m => {
              const j = m.job, mdl = getModel(j.modelId), tps = getTps(mdl.quantGb, m);
              return `
                <div class="active-host">
                  <div class="row">
                    <b>${j.company}</b>
                    <span class="badge" style="color:var(--orange)">${m.name}</span>
                  </div>
                  <div class="row" style="font-size:15px">
                    <span class="soft">${mdl.name} (${fmtMem(mdl.quantGb)})</span>
                    <span class="good num">${tps} / ${j.minTps} tok/s</span>
                  </div>
                  <span class="bar orange"><span style="width:${(j.elapsed / j.duration) * 100}%"></span></span>
                  <div class="row" style="font-size:15px">
                    <span class="soft num">${fmtTime(j.duration - j.elapsed)} left</span>
                    <span class="good num" style="font-weight:600">${fmtMoney(j.payout)}</span>
                  </div>
                </div>`;
            }).join("") : `<div class="center"><p>No active contracts. Accept an offer on the left or assign one from the Machines page.</p></div>`}
          </div>
        </section>
      </div>
    </div>`;
}

// ---------- TOKENIZER PAGE (showing CPU Optimizer alongside Token Search) ----------
function renderTokenizerPage() {
  const tok = getTokenizer(view.tokenizerId);
  const optMachines = state.machines.filter(m => m.job.type === "optimize");
  const sampleTokens = [
    { t: "function", share: "4.2 %", rare: false },
    { t: "return",   share: "3.1 %", rare: false },
    { t: "because",  share: "2.4 %", rare: false },
    { t: "through",  share: "1.9 %", rare: false },
    { t: "between",  share: "1.6 %", rare: false },
    { t: "z9",       share: "0.01 %", rare: true },
    { t: "xq",       share: "0.00 %", rare: true },
    { t: "k#",       share: "0.00 %", rare: true },
  ];
  return `
    <div class="tokenizer">
      <div class="leftside">
        <div class="tok-cards">
          ${state.tokenizers.map(t => `
            <button class="tok-card ${t.id === tok.id ? "on" : ""}" data-act="pickTokenizer" data-arg="${t.id}">
              <span class="row"><b>${t.name}</b><small class="num">${t.tokens} tokens</small></span>
              <small>${t.datasets}</small>
              <small class="good" style="font-weight:600">${t.speed.toFixed(2)}x faster</small>
            </button>`).join("")}
        </div>
        <div class="panel bg-jobs">
          <div class="row" style="justify-content:space-between">
            <h2>Background jobs</h2>
            <small>${optMachines.length} active</small>
          </div>
          ${optMachines.length ? optMachines.map(m => `
            <div class="bg-job-row">
              <div class="row">
                <span><b class="violet">CPU Optimize</b> &middot; ${m.name}</span>
                <small class="num">${Math.max(0, Math.ceil(m.job.cycleSec - m.job.elapsed))} s</small>
              </div>
              <span class="bar violet"><span style="width:${(m.job.elapsed / m.job.cycleSec) * 100}%"></span></span>
              <small>${m.job.swapped} weak tokens replaced</small>
            </div>`).join("") : `<p>No machine is searching or optimizing right now.</p>`}
          <span class="grow"></span>
          <button data-act="openPage" data-arg="Machines">Manage on Machines</button>
        </div>
      </div>

      <section class="panel tok-main">
        <div class="row" style="justify-content:space-between;align-items:baseline">
          <div><b style="font-size:38px" class="num">${tok.tokens.toLocaleString("en-US")}</b> <span class="soft">of ${state.tokenLimit.toLocaleString("en-US")} tokens</span></div>
          <div style="text-align:right"><b class="good" style="font-size:24px">${tok.speed.toFixed(2)}x faster</b><small style="display:block">${tok.speed.toFixed(2)} letters per token</small></div>
        </div>
        <div class="tok-paper">
          <span class="token" style="background:#90e0c6">function</span>
          <span class="token" style="background:#a5c4ff">analyze</span>
          <span class="token" style="background:#f5d08a">because</span>
          <span class="token" style="background:#d9b3ff">return</span>
          <span class="token" style="background:#90e0c6">between</span>
          <span class="token" style="background:#a5c4ff">model</span>
          <span class="token" style="background:#f5d08a">through</span>
          <span class="token" style="background:#d9b3ff">should</span>
          <p style="width:100%;margin-top:12px;font-family:'Segoe UI',sans-serif;font-size:16px">Manual token hunting stays unchanged. The CPU optimizer runs quietly in the background and swaps out rarely used tokens highlighted on the right.</p>
        </div>
      </section>

      <section class="panel tok-known">
        <div class="row" style="justify-content:space-between">
          <h2>Tokens</h2>
          <small class="violet">${tok.rare} rare (auto-swapped)</small>
        </div>
        <div class="tok-row-list" data-scroll>
          ${sampleTokens.map(item => `
            <div class="tok-row ${item.rare ? "rare" : ""}">
              <span class="mono" style="font-weight:600">${item.t}</span>
              <span class="${item.rare ? "violet" : "soft"} num">${item.rare ? `rare (${item.share})` : item.share}</span>
            </div>`).join("")}
        </div>
      </section>
    </div>`;
}

function dot(kind) {
  const k = KINDS[kind] || KINDS.general;
  return `<span class="dot" style="background:${k.color}"></span>`;
}

// ---------- ACTIONS ----------
document.addEventListener("click", e => {
  const btn = e.target.closest("[data-act]");
  if (!btn) return;
  const { act, arg } = btn.dataset;
  if (act === "openPage") { view.page = arg; render(); }
  else if (act === "chooseMachine") { view.machineIndex = Number(arg); render(); }
  else if (act === "chooseJobTab") { view.newJobTab = arg; render(); }
  else if (act === "pickContract") { view.selectedContractId = Number(arg); render(); }
  else if (act === "marketSub") { view.marketSub = arg; render(); }
  else if (act === "pickTokenizer") { view.tokenizerId = Number(arg); render(); }
  else if (act === "openTokenizer") { view.page = "Tokenizer"; view.tokenizerId = Number(arg); render(); }
  else if (act === "openContracts") { view.page = "Market"; view.marketSub = "contracts"; render(); }
  else if (act === "startOptimize") {
    const m = state.machines[view.machineIndex];
    m.job = { type: "optimize", tokenizerId: state.tokenizers[0].id, cycleSec: getOptCycleSec(m), elapsed: 0, swapped: 0, gain: 0, swaps: [] };
    render();
  }
  else if (act === "startContract") {
    const m = state.machines[view.machineIndex];
    const idx = state.contracts.findIndex(c => c.id === view.selectedContractId);
    if (idx >= 0) {
      const c = state.contracts.splice(idx, 1)[0];
      m.job = { type: "contract", contractId: c.id, company: c.company, task: c.task, modelId: c.modelId, minTps: c.minTps, duration: c.duration, elapsed: 0, payout: c.payout, confirmCancel: false };
      render();
    }
  }
  else if (act === "quickHost") {
    const idx = state.contracts.findIndex(c => c.id === Number(arg));
    if (idx >= 0) {
      const c = state.contracts[idx], mdl = getModel(c.modelId);
      const pc = state.machines.find(m => m.job.type === "free" && getFit(mdl.quantGb, m).fits && getTps(mdl.quantGb, m) >= c.minTps);
      if (pc) {
        state.contracts.splice(idx, 1);
        pc.job = { type: "contract", contractId: c.id, company: c.company, task: c.task, modelId: c.modelId, minTps: c.minTps, duration: c.duration, elapsed: 0, payout: c.payout, confirmCancel: false };
        render();
      }
    }
  }
  else if (act === "stopJob") {
    state.machines[view.machineIndex].job = { type: "free" };
    render();
  }
  else if (act === "cancelContract") {
    const j = state.machines[view.machineIndex].job;
    if (!j.confirmCancel) { j.confirmCancel = true; render(); }
    else { state.machines[view.machineIndex].job = { type: "free" }; render(); }
  }
});

// ---------- DRAFT PRESET BAR ----------
const PRESETS = [
  { id: "opt-new",  label: "PC: New CPU Optimizer",  go: () => { view = { ...view, page: "Machines", machineIndex: 2, newJobTab: "optimize", marketLocked: false }; } },
  { id: "opt-run",  label: "PC: Running Optimizer",  go: () => { view = { ...view, page: "Machines", machineIndex: 1, marketLocked: false }; } },
  { id: "con-new",  label: "PC: Pick Contract",      go: () => { view = { ...view, page: "Machines", machineIndex: 2, newJobTab: "contract", marketLocked: false }; } },
  { id: "con-run",  label: "PC: Active Contract",    go: () => { view = { ...view, page: "Machines", machineIndex: 0, marketLocked: false }; } },
  { id: "mkt-con",  label: "Market: Contracts",      go: () => { view = { ...view, page: "Market", marketSub: "contracts", marketLocked: false }; } },
  { id: "mkt-lock", label: "Market: Locked (G1)",    go: () => { view = { ...view, page: "Market", marketSub: "contracts", marketLocked: true }; } },
  { id: "tok-opt",  label: "Tokenizer + Optimizer",  go: () => { view = { ...view, page: "Tokenizer", tokenizerId: 1, marketLocked: false }; } },
  { id: "reset",    label: "Reset demo",             go: () => { state = makeLateState(); view.machineIndex = 2; } },
];

let activePreset = "opt-new";
function renderTools() {
  const el = document.getElementById("states");
  el.innerHTML = PRESETS.map(p => `<button class="${p.id === activePreset ? "on" : ""}" data-preset="${p.id}">${p.label}</button>`).join("");
}
document.getElementById("tools").addEventListener("click", e => {
  const btn = e.target.closest("[data-preset]");
  if (!btn) return;
  activePreset = btn.dataset.preset;
  PRESETS.find(p => p.id === activePreset).go();
  render();
});

// ---------- LIVE TICK (so progress bars & timers animate naturally) ----------
const FAKE_SWAPS = [["q7", "system"], ["v;", "context"], ["x2", "process"], ["w_", "output"], ["j#", "answer"]];
let swapCursor = 0;
setInterval(() => {
  let dirty = false;
  for (const m of state.machines) {
    if (m.job.type === "optimize") {
      m.job.elapsed += 0.5;
      if (m.job.elapsed >= m.job.cycleSec) {
        m.job.elapsed = 0;
        m.job.swapped += 1;
        m.job.gain += 0.01;
        m.job.swaps.unshift(FAKE_SWAPS[swapCursor++ % FAKE_SWAPS.length]);
        m.job.swaps = m.job.swaps.slice(0, 6);
        const tok = getTokenizer(m.job.tokenizerId);
        tok.speed = +(tok.speed + 0.01).toFixed(2);
        tok.rare = Math.max(0, tok.rare - 1);
        m.job.tokenizerId = state.tokenizers[(state.tokenizers.indexOf(tok) + 1) % state.tokenizers.length].id;
      }
      dirty = true;
    } else if (m.job.type === "contract") {
      m.job.elapsed += 0.5;
      if (m.job.elapsed >= m.job.duration) {
        state.money += m.job.payout;
        m.job = { type: "free" };
      }
      dirty = true;
    }
  }
  if (dirty) render();
}, 500);

// ---------- FIT 1600x900 INTO WINDOW ----------
function fitScreen() {
  const stage = document.getElementById("stage");
  const scale = Math.min(stage.clientWidth / 1600, stage.clientHeight / 900);
  const screen = document.getElementById("screen");
  screen.style.transform = `translate(${(stage.clientWidth - 1600 * scale) / 2}px, ${(stage.clientHeight - 900 * scale) / 2}px) scale(${scale})`;
}
window.addEventListener("resize", fitScreen);
fitScreen();
render();
