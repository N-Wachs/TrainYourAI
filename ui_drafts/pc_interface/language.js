// The real part: a byte pair encoding for the tokenizer page and a small word model that learns from the corpus.
const WORDS = CORPUS.split(/\s+/);
// One page of the tokenizer. The player chooses a pair of neighbours and searches for all other places where it occurs.
const SMALLEST_SHARE = 0.6, PAGE_SECONDS = 60, SNAP_SHARE = 0.8, COMBO_SECONDS = 2, COMBO_GIFT = 4;
class TokenPage {
  constructor(type) {
    this.type = type; this.left = PAGE_SECONDS;
    this.words = makePageText(type).split(" ").map(word => ({ tokens: [...word], length: [...word].length, isGone: false }));
    this.start = this.count; this.found = [];
    this.selected = null; this.pair = null; this.hits = 0; this.combo = 0; this.sinceHit = 99; this.search = 0; this.newest = []; this.wrong = null; this.message = "";
  }
  get count() { return this.words.reduce((n, w) => n + w.tokens.length, 0); }
  get share() { return this.count / this.start; }
  /** 0 at the start, 1 when the page is as small as it can sensibly get. */
  get progress() { return Math.min(1, (1 - this.share) / (1 - SMALLEST_SHARE)); }
  isPlace(w, i) { const t = this.words[w].tokens; return i >= 0 && t[i] === this.pair[0] && t[i + 1] === this.pair[1]; }
  /** All places of the pair that are still on the page. */
  places() {
    const places = [];
    this.words.forEach((word, w) => { if (!word.isGone) for (let i = 0; i + 1 < word.tokens.length; i++) if (this.isPlace(w, i)) { places.push([w, i]); i++; } });
    return places;
  }
  click(w, i) {
    this.wrong = null;
    if (this.pair) {
      const place = this.isPlace(w, i) ? i : this.isPlace(w, i - 1) ? i - 1 : -1;
      if (place < 0) { this.combo = 0; this.wrong = [w, i]; this.sinceWrong = 0; return; }
      this.combo = this.sinceHit < COMBO_SECONDS ? this.combo + 1 : 1; this.sinceHit = 0; this.newest = [];
      this.join(w, place);
      if (this.pair && this.combo % COMBO_GIFT === 0) this.findOne();
    } else if (this.selected && this.selected[0] === w && Math.abs(this.selected[1] - i) === 1) this.choose(w, Math.min(i, this.selected[1]));
    else this.selected = this.words[w].tokens.length < 2 || this.selected && this.selected[0] === w && this.selected[1] === i ? null : [w, i];
  }
  choose(w, i) {
    this.pair = this.words[w].tokens.slice(i, i + 2); this.selected = null; this.hits = 0; this.combo = 0; this.search = 0; this.newest = []; this.message = "";
    const text = this.pair.join(""); this.current = this.found.find(f => f.text === text);
    if (!this.current) this.found.push(this.current = { text, n: 0 });
    this.join(w, i);
  }
  merge(w, i) { this.words[w].tokens.splice(i, 2, this.pair.join("")); this.hits++; this.current.n++; this.newest.push([w, i]); this.sinceNew = 0; }
  /** After most of the places are found, the rest snaps together by itself. */
  join(w, i) {
    this.merge(w, i);
    const open = this.places().length;
    if (this.hits / (this.hits + open) < SNAP_SHARE) return;
    for (let place; (place = this.places()[0]);) this.merge(...place);
    this.message = this.hits === 1 ? `"${this.current.text}" was only there once.` : `"${this.current.text}" complete, ${this.hits} tokens saved.`; this.pair = null;
  }
  findOne() { const places = this.places(); if (places.length) this.join(...places[Math.floor(Math.random() * places.length)]); }
  stop() { this.pair = null; this.selected = null; this.message = ""; }
  /** The computer searches as well, speed is in places per second. */
  step(dt, speed) {
    this.left -= dt; this.sinceHit += dt; this.sinceNew += dt; this.sinceWrong += dt;
    if (this.sinceNew > 0.5) this.newest = [];
    if (this.sinceWrong > 0.5) this.wrong = null;
    if (this.sinceHit > COMBO_SECONDS) this.combo = 0;
    if (this.pair) for (this.search += dt * speed; this.search >= 1 && this.pair; this.search--) this.findOne();
  }
}

const following = new Map(), followingTwo = new Map();
WORDS.forEach((word, i) => {
  const add = (map, key) => { if (!map.has(key)) map.set(key, []); if (WORDS[i + 1]) map.get(key).push(WORDS[i + 1]); };
  add(following, word);
  if (i > 0) add(followingTwo, WORDS[i - 1] + " " + word);
});
const pick = list => list[Math.floor(Math.random() * list.length)];

const STAGES = [
  { name: "Noise", from: 1e3 }, { name: "Syllables", from: 5e4 }, { name: "Words", from: 1e6 },
  { name: "Sentences", from: 3e7 }, { name: "Conversation", from: 1e9 }, { name: "Genius", from: 3e10 },
];
// 1.0 is the start of stage 1, 2.5 the middle of stage 2 and 3
function getStage(parameters) {
  if (parameters <= 1e3) return 1;
  for (let i = STAGES.length - 1; i >= 0; i--)
    if (parameters >= STAGES[i].from) {
      const end = STAGES[i + 1] ? STAGES[i + 1].from : 1e12;
      return Math.min(6.99, i + 1 + Math.log(parameters / STAGES[i].from) / Math.log(end / STAGES[i].from));
    }
  return 1;
}
const noise = length => Array.from({ length }, () => pick([..."abcdefghijklmnopqrstuvwxyz#;:%&?+07429"])).join("");
const SYLLABLES = ["the", "ing", "er", "ro", "stro", "wan", "ea", "ts", "bre", "ad", "co", "ld", "mo", "on", "la", "mp", "ki", "ch", "en", "is"];

function speak(stage, length = 10) {
  // Blends into the next stage, so progress is visible within a stage as well.
  const level = () => Math.floor(stage) + (Math.random() < (stage % 1) * 0.6 ? 1 : 0);
  const words = [];
  let previous = "."; let beforePrevious = "";
  for (let i = 0; i < length; i++) {
    const now = Math.min(level(), 4);
    let word;
    if (now === 1) word = noise(2 + Math.floor(Math.random() * 5));
    else if (now === 2) word = pick(SYLLABLES) + (Math.random() < 0.4 ? pick(SYLLABLES) : "");
    else if (now === 3) word = Math.random() < 0.35 ? pick(following.get(previous) || WORDS) : pick(WORDS);
    else word = pick(followingTwo.get(beforePrevious + " " + previous) || following.get(previous) || WORDS);
    if (word === "." && (i === 0 || now < 4)) word = "the";
    words.push(word); beforePrevious = previous; previous = word;
    if (word === "." && i > 4) break;
    // A sentence may run on until it ends, but not forever.
    if (now === 4 && i === length - 1 && length < 18) length++;
  }
  const text = words.join(" ").replace(/ \./g, ".");
  return stage >= 4 ? text.replace(/(^|\. )([a-z])/g, (_, a, b) => a + b.toUpperCase()).replace(/\.?$/, ".") : text;
}
function answer(stage, question) {
  if (stage < 5) return speak(stage, 6 + Math.floor(Math.random() * 6));
  return question.answers[stage >= 6 ? 2 : Math.random() < stage - 5 ? 2 : Math.random() < 0.75 ? 1 : 0];
}
