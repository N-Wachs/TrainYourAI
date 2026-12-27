// Draft 3: make tokens by hand, see all of them, see what the models find.
const ROW_HEIGHT = 40, WHOLE_WORD_LIMIT = 100, PAPER_WORDS = 130;
const SORTS = { used: "Most used", long: "Longest", new: "Newest", useless: "Never used" };

pages.Tokenizer = () => {
  if (!getTokenizer(page.tokenizerId)) page.tokenizerId = state.tokenizers[0].id;
  page.sort ??= "used";
  page.search ??= "";
  page.start ??= 0;
  const tokenizer = getTokenizer(page.tokenizerId);
  if (page.mode === "word" && state.limit < WHOLE_WORD_LIMIT) page.mode = "pair";
  page.mode ??= "pair";
  return `<div class="tokenizer">${getLeftSide(tokenizer)}${getHunting(tokenizer)}${getKnownTokens(tokenizer)}</div>`;
};
afterRender.push(() => {
  if (page.name !== "Tokenizer") return;
  showTokenRows();
  // Only whole rows of the last finds.
  document.querySelectorAll(".lastfinds .token").forEach(chip => { const box = chip.parentElement; if (chip.offsetTop + chip.offsetHeight > box.offsetTop + box.clientHeight) chip.style.visibility = "hidden"; });
});

// ---------- left: tokenizers and running searches ----------
function getLeftSide(tokenizer) {
  const searches = state.machines.filter(entry => entry.job.type === "search" && entry.job.tokenizerId === tokenizer.id), finds = state.finds.filter(find => find.tokenizerId === tokenizer.id);
  const freeIndex = state.machines.findIndex(entry => getStatus(entry) === "free");
  return `<div class="leftside"><div class="tokenizers" data-scroll="tokenizers">${state.tokenizers.map(entry => `<button class="${entry === tokenizer ? "on" : ""}" data-do="selectTokenizer" data-argument="${entry.id}" data-tip="${escapeText(entry.datasets.join(", "))}"><span class="row"><b>${entry.name}</b><small>${many(entry.tokens.length, "token")}</small></span><small>${getDatasetNames(entry)}</small><small class="good">${getUses(entry).letters.toFixed(2)}x faster</small></button>`).join("")}</div>
    <div class="leftbuttons">${button("New", "newTokenizer", "", "", false, "Start with an empty one, for example for other texts.")}${button("Copy", "copyTokenizer", "", "", false, "Copy the chosen one with all its tokens.")}<button data-do="deleteTokenizer" data-argument="" data-sure="Sure?" ${state.tokenizers.length < 2 ? "disabled" : ""} data-tip="Models that were made with it keep their own copy.">Delete</button></div>
    <section class="panel searches"><h2>${tipText("Token search", "Finished models search for tokens on free machines.")}</h2>${searches.length ? `<div class="list" data-scroll="searches">${searches.map(entry => { const finder = getModel(entry.job.modelId), isPaused = isSearchPaused(entry.job); return `<div class="search"><div class="row"><b>${finder.name}</b><small>${entry.isOn ? isPaused ? "paused" : getMachineName(entry) : "switched off"}</small></div>${bar(() => isPaused || !entry.isOn ? 0 : entry.job.seconds / getAttemptSeconds(finder, entry), "teal")}</div>`; }).join("")}</div>
      <small>Last finds</small><div class="lastfinds">${finds.map(find => tokenChip(find.token)).join("") || `<p>Nothing yet.</p>`}</div>` : `<p>${state.models.length ? "No model searches for this tokenizer." : "Later a finished model can search for tokens while you do something else."}</p><span class="grow"></span>`}
      ${state.models.length ? button(freeIndex >= 0 ? "Start a search" : "Open Machines", "startSearch", freeIndex) : ""}</section></div>`;
}

// ---------- middle: the text ----------
/** The text cut into tokens. Only made new when the text or the tokens change. */
function getPaper(tokenizer) {
  const key = `${tokenizer.id} ${tokenizer.tokens.length} ${tokenizer.tokens[tokenizer.tokens.length - 1]} ${page.start}`;
  if (page.paperKey !== key) {
    const tokens = new Set(tokenizer.tokens), longest = Math.max(1, ...tokenizer.tokens.map(token => token.length));
    page.paperKey = key;
    page.paper = WORDS.slice(page.start, page.start + PAPER_WORDS).map(word => split(word, tokens, longest));
  }
  return page.paper;
}
const getPlace = (word, part) => `${word},${part}`;

function getHunting(tokenizer) {
  const uses = getUses(tokenizer), isFull = isTokenizerFull(tokenizer), canMarkWords = state.limit >= WHOLE_WORD_LIMIT;
  const head = `<div class="row"><span class="count">${tokenizer.tokens.length.toLocaleString("en-US")}</span><span class="grow">${tipText(`of ${state.limit.toLocaleString("en-US")} tokens`, "More VRAM and RAM in all your machines make room for more tokens.", "soft")}<br>${bar(() => tokenizer.tokens.length / state.limit, isFull ? "gold" : "")}</span><span class="faster" style="margin-left:24px">${uses.letters.toFixed(2)}x faster<small>${uses.letters.toFixed(2)} letters per token</small></span></div>`;
  if (page.isChoosing) return `<section class="panel hunting">${head}<div class="sourcechoice"><div class="row"><p class="grow">A model answers fastest when its tokenizer knows the same texts it learns from.</p>${button("Done", "toggleSources", "", "main small")}</div><div data-scroll="sources">${state.datasets.map(getDataset).map(dataset => `<button class="source ${tokenizer.datasets.includes(dataset.id) ? "on" : ""}" data-do="toggleSource" data-argument="${escapeText(dataset.id)}">${dot(dataset.kind)}${dataset.name}</button>`).join("")}</div></div></section>`;
  return `<section class="panel hunting">${head}
    <div class="row"><div class="modes">${button("Pair", "chooseMode", "pair", page.mode === "pair" ? "on" : "")}<span ${canMarkWords ? "" : `data-tip="From a limit of ${WHOLE_WORD_LIMIT} tokens on you can mark a whole word with one click."`}>${button("Whole word", "chooseMode", "word", page.mode === "word" ? "on" : "", !canMarkWords)}</span></div>
      <small class="grow" style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap">${getDatasetNames(tokenizer)}</small>${button("Other texts", "toggleSources", "", "small")}${button("New text", "newText", "", "small")}</div>
    <div class="paper">${getPaper(tokenizer).map((parts, word) => `<span class="word ${page.mode === "word" && !page.target ? "whole" : ""} ${isFound(word) ? "selected" : ""}">${parts.map((part, index) => `<span class="tok ${part.length > 1 ? "long" : ""} ${getPartState(word, index)}" ${part.length > 1 ? `style="background:${getTokenColor(part)}"` : ""} data-do="clickPart" data-argument="${getPlace(word, index)}">${part}</span>`).join("")}</span>`).join("")}</div>
    <div class="field hunt">${getHuntText(tokenizer, isFull)}</div></section>`;
}
const isFound = word => page.target?.type === "word" && page.target.found.includes(String(word));
function getPartState(word, index) {
  const place = getPlace(word, index);
  if (page.wrong === place) return "wrong";
  if (page.target?.type === "pair") return page.target.found.some(first => first === place || getNextPlaceInWord(first) === place) ? "selected" : "";
  if (page.selected) return page.selected === place ? "selected" : Math.abs(index - page.selected.split(",")[1]) === 1 && word === Number(page.selected.split(",")[0]) ? "neighbour" : "";
  return "";
}
const getNextPlaceInWord = place => { const [word, part] = place.split(",").map(Number); return getPlace(word, part + 1); };

function getHuntText(tokenizer, isFull) {
  if (page.target) {
    const { parts, places, found } = page.target, needed = Math.ceil(places.length * 0.8);
    return `${page.target.type === "word" ? tokenChip(page.target.token) : parts.map(tokenChip).join("<span>+</span>")}<div class="progress"><span>Find the other places. ${found.length} of ${needed}</span>${bar(() => found.length / needed)}</div>${button("Another one", "cancelHunt")}`;
  }
  if (page.note) return `<span>${page.note}</span>`;
  if (isFull) return `<span class="gold">This tokenizer is full. Delete a token on the right, or get more VRAM and RAM.</span>`;
  if (page.selected) return "<span>Now click a neighbour to make a pair.</span>";
  if (page.done) return `${tokenChip(page.done.token)}<span>found ${page.done.count} times, it is a token now. Look for the next one.</span>`;
  return `<span>${page.mode === "word" ? "Click a word that you see often and that is not one piece yet." : "Click two neighbours that you see often in this text. Tokens can grow longer, too."}</span>`;
}

actions.clickPart = place => {
  const tokenizer = getTokenizer(page.tokenizerId), paper = page.paper, [word, index] = place.split(",").map(Number);
  delete page.note; delete page.wrong;
  if (page.target) hit(tokenizer, place, word);
  else if (isTokenizerFull(tokenizer)) delete page.selected;
  else if (page.mode === "word") {
    const whole = paper[word].join(""), places = paper.flatMap((parts, other) => parts.join("") === whole ? [String(other)] : []);
    if (paper[word].length === 1) page.note = whole.length === 1 ? "A single letter is always known." : `"${whole}" is already one token.`;
    else if (places.length < 2) page.note = `"${whole}" is only here once. Mark a word that you see more often.`;
    else page.target = { type: "word", token: whole, parts: paper[word], places, found: [String(word)] };
  } else if (page.selected) {
    const [selectedWord, selectedIndex] = page.selected.split(",").map(Number);
    if (selectedWord === word && Math.abs(selectedIndex - index) === 1) {
      const from = Math.min(index, selectedIndex), pair = [paper[word][from], paper[word][from + 1]];
      const places = paper.flatMap((parts, other) => parts.flatMap((part, position) => part === pair[0] && parts[position + 1] === pair[1] ? [getPlace(other, position)] : []));
      if (places.length < 2) page.note = `"${pair.join("")}" is only here once. Take a pair that you see more often.`;
      else page.target = { type: "pair", token: pair.join(""), parts: pair, places, found: [getPlace(word, from)] };
      delete page.selected;
    } else page.selected = page.selected === place ? undefined : place;
  } else page.selected = place;
  render();
};
function hit(tokenizer, place, word) {
  const target = page.target, found = target.type === "word" ? target.places.find(other => Number(other) === word) : target.places.find(other => other === place || getNextPlaceInWord(other) === place);
  if (!found) { page.wrong = place; return; }
  if (!target.found.includes(found)) target.found.push(found);
  if (target.found.length < Math.ceil(target.places.length * 0.8)) return;
  tokenizer.tokens.push(target.token);
  page.done = { token: target.token, count: target.places.length };
  delete page.target;
}
actions.cancelHunt = () => { delete page.target; delete page.selected; render(); };
actions.chooseMode = mode => { page.mode = mode; delete page.done; delete page.note; actions.cancelHunt(); };
actions.newText = () => { page.start = (page.start + PAPER_WORDS) % (WORDS.length - PAPER_WORDS); delete page.done; delete page.note; actions.cancelHunt(); };
actions.toggleSources = () => { page.isChoosing = !page.isChoosing; render(); };
actions.toggleSource = id => { const list = getTokenizer(page.tokenizerId).datasets, index = list.indexOf(id); if (index < 0) list.push(id); else if (list.length > 1) list.splice(index, 1); render(); };

// ---------- right: all tokens ----------
function getShownTokens(tokenizer) {
  const { counts } = getUses(tokenizer), uses = token => counts.get(token) || 0, query = page.search.trim().toLowerCase();
  const list = tokenizer.tokens.map((token, number) => ({ token, number, uses: uses(token) })).filter(entry => entry.token.includes(query) && (page.sort !== "useless" || !entry.uses));
  return list.sort({ used: (a, b) => b.uses - a.uses, long: (a, b) => b.token.length - a.token.length || b.uses - a.uses, new: (a, b) => b.number - a.number, useless: (a, b) => b.number - a.number }[page.sort]);
}

function getKnownTokens(tokenizer) {
  const { useless } = getUses(tokenizer), isSmall = tokenizer.tokens.length < 12, left = state.limit - tokenizer.tokens.length;
  if (isSmall && page.sort !== "used") page.sort = "used";
  return `<section class="panel known"><h2>Tokens</h2>${isSmall ? "" : `<input id="search" data-input="searchTokens" value="${escapeText(page.search)}" placeholder="Search a token" autocomplete="off" spellcheck="false">
    <div class="sorts">${Object.entries(SORTS).map(([id, name]) => `<button class="${id === page.sort ? "on" : ""}" data-do="sortTokens" data-argument="${id}">${name}${id === "useless" ? ` ${useless.toLocaleString("en-US")}` : ""}</button>`).join("")}</div>`}
    <div class="tokenrows" data-scroll="tokens" id="tokenrows"><div></div></div><p class="foot" id="tokenfoot"></p></section>`;
}
/** Only the visible rows exist, all have the same height. */
function showTokenRows() {
  const box = document.getElementById("tokenrows");
  if (!box) return;
  const tokenizer = getTokenizer(page.tokenizerId), list = getShownTokens(tokenizer), all = tokenizer.tokens.length;
  const draw = () => {
    const first = Math.max(0, Math.floor(box.scrollTop / ROW_HEIGHT) - 2), count = Math.ceil(box.clientHeight / ROW_HEIGHT) + 4;
    box.firstChild.innerHTML = list.slice(first, first + count).map((entry, index) => `<div class="tokenrow" style="top:${(first + index) * ROW_HEIGHT}px" ${entry.token === page.marked ? "" : `data-do="markToken" data-argument="${entry.token}" data-tip="Click to delete this token."`}>${tokenChip(entry.token)}${entry.token === page.marked ? button("Delete", "deleteToken", entry.token) : `<span>${entry.uses ? `used ${many(entry.uses, "time")}` : "never used"}</span>`}</div>`).join("");
  };
  box.firstChild.style.height = list.length * ROW_HEIGHT + "px";
  box.onscroll = draw;
  draw();
  const left = state.limit - all;
  document.getElementById("tokenfoot").textContent = page.search || page.sort === "useless" ? list.length ? `${list.length.toLocaleString("en-US")} of ${all.toLocaleString("en-US")} tokens` : page.search ? "No token with these letters." : "Every token is used." : left > 0 ? `Room for ${left.toLocaleString("en-US")} more` : "Full";
}
actions.searchTokens = text => { page.search = text; const box = document.getElementById("tokenrows"); box.scrollTop = 0; showTokenRows(); };
actions.sortTokens = sort => { page.sort = sort; delete page.marked; document.getElementById("tokenrows").scrollTop = 0; render(); };
actions.markToken = token => { page.marked = token; showTokenRows(); };
actions.deleteToken = token => { const list = getTokenizer(page.tokenizerId).tokens; list.splice(list.indexOf(token), 1); delete page.marked; delete page.done; render(); };

const openTokenizer = id => { page = { name: "Tokenizer", tokenizerId: id }; render(); };
actions.selectTokenizer = id => openTokenizer(Number(id));
actions.newTokenizer = () => addTokenizer({ datasets: [state.datasets[0]], tokens: [] });
actions.copyTokenizer = () => { const copied = getTokenizer(page.tokenizerId); addTokenizer({ datasets: [...copied.datasets], tokens: [...copied.tokens] }); };
function addTokenizer(entry) { const id = Math.max(...state.tokenizers.map(other => other.id)) + 1; state.tokenizers.push({ id, name: `Tokenizer ${id}`, ...entry }); openTokenizer(id); }
actions.deleteTokenizer = () => {
  state.machines.forEach(entry => { if (entry.job.tokenizerId === page.tokenizerId) entry.job = { type: "free" }; });
  state.tokenizers = state.tokenizers.filter(entry => entry.id !== page.tokenizerId);
  openTokenizer(state.tokenizers[0].id);
};
actions.startSearch = index => { page = Number(index) >= 0 ? { name: "Machines", index: Number(index), job: "search", tokenizerId: page.tokenizerId } : { name: "Machines" }; render(); };

const words = more => ({ name: "Tokenizer", ...more });
const createSearching = () => change(createLate(), created => Object.assign(created.machines[2], { isOn: true, watts: 640, job: search(8, 1, 96, "remember", 141) }));
const TOKENIZER_STATES = [
  { id: "late", name: "612 of 1,000 tokens, 2 searches", setup: () => use(createSearching(), words({ mode: "word" })) },
  { id: "hunt", name: "Marking a whole word", setup: () => { use(createSearching(), words({ mode: "word", tokenizerId: 3, start: 0 })); render(); const index = page.paper.findIndex(parts => parts.join("") === "sleeps"); actions.clickPart(getPlace(index, 0)); } },
  { id: "full", name: "Full, searches paused", setup: () => use(change(createSearching(), created => { const probe = { tokens: createTokens(1400) }, { counts } = getUses(probe); created.tokenizers[0].tokens = probe.tokens.filter(token => counts.has(token)); let tokens = created.tokenizers[0].tokens; for (let i = 0; i < 9; i++) { const used = getUses({ tokens }).counts; tokens = tokens.filter(token => used.has(token)); } created.tokenizers[0].tokens = tokens; created.limit = tokens.length; }), words({})) },
  { id: "useless", name: "Full, never used tokens left", setup: () => use(change(createSearching(), created => created.tokenizers[0].tokens = createTokens(1000)), words({ sort: "useless" })) },
  { id: "most", name: "5,000 tokens, searched", setup: () => use(change(createSearching(), created => { created.limit = 5000; created.tokenizers[0].tokens = createTokens(5000); }), words({ sort: "long", search: "th" })) },
  { id: "two", name: "61 of 74 tokens, a pair is marked", setup: () => { use(createTwo(), words({})); render(); let found; page.paper.some((parts, word) => parts.some((part, index) => { const places = page.paper.flatMap(other => other.filter((_, at) => other[at] === part && other[at + 1] === parts[index + 1])).length; if (parts[index + 1] && places >= 4) found = [word, index]; return found; })); if (found) { actions.clickPart(getPlace(...found)); actions.clickPart(getPlace(found[0], found[1] + 1)); } } },
  { id: "early", name: "Early game, 6 tokens", setup: () => use(change(createEarly(), created => created.goal = "train your first model"), words({})) },
  { id: "texts", name: "Choosing other texts", setup: () => use(createSearching(), words({ isChoosing: true })) },
  { id: "long", name: "Long names", setup: () => use(makeLongNames(createSearching()), words({ sort: "long" })) },
];
