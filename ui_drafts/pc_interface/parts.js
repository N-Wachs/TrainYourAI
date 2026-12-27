// Catalogue of all parts. Brands are invented. Every brand sells every tier, with its own character.
const GPU_SERIES = [["Voltara", "V", "Balanced", { price: 1, speed: 1, watts: 1 }, "#5f86d9"], ["Pyrrhon", "Ember ", "10 % faster, needs more power", { price: 1, speed: 1.1, watts: 1.25 }, "#d9603f"], ["Boreon", "Frost ", "Saves power, costs a bit more", { price: 1.08, speed: 1, watts: 0.8 }, "#58b3a5"]];
const GPU_PRICES = [60, 145, 345, 830, 2000, 4800, 11500, 27500, 66000, 158000, 380000, 913000];
const GPU_WATTS = [60, 75, 95, 120, 150, 180, 220, 260, 300, 350, 400, 450];
const KINDS = {
  case: { name: "Case", many: "Cases", tip: "Holds everything. A bigger one has room for more GPUs.", brands: [["Boxwood", "Plain and dark", { price: 1 }, "#6b7280"], ["Monolit", "White with a window", { price: 1.1 }, "#cfd4dc"]],
    tiers: [["Mini", 40, { fits: 2, cools: 0 }], ["Tower", 900, { fits: 4, cools: 5 }], ["Big Tower", 14000, { fits: 4, cools: 12 }]], effect: v => [["Room for", v.fits + " GPUs"], ["Less heat", v.cools + " %"]] },
  board: { name: "Motherboard", many: "Motherboards", tip: "Connects all parts. The number of slots decides how many GPUs fit.", brands: [["Motherlode", "Green, solid", { price: 1 }, "#4e9a63"], ["Baseline", "Black, with lights", { price: 1.1 }, "#8a6fd1"]],
    tiers: [["Uno", 60, { slots: 1 }], ["Duo", 1600, { slots: 2 }], ["Trio", 24000, { slots: 3 }], ["Quattro", 180000, { slots: 4 }]], effect: v => [["GPU slots", v.slots]] },
  cpu: { name: "CPU", many: "CPUs", tip: "Searches for matches in the tokenizer and prepares the answers of the AI.", brands: [["Corvex", "Cheaper, needs more power", { price: 0.9, watts: 1.3 }, "#d9a441"], ["Quillon", "Saves power", { price: 1.1, watts: 0.8 }, "#5f86d9"]],
    tiers: [["C2", 45, 15], ["C4", 180, 20], ["C8", 1900, 40], ["C16", 15000, 65], ["C32", 120000, 95], ["C64", 700000, 130]].map(([n, p, watts], i) => [n, p, { watts, search: 1 + i, answers: i * 10 }]), effect: v => [["Finds matches", "x " + v.search], ["Answers", "+" + v.answers + " %"]] },
  cooler: { name: "CPU cooler", many: "CPU coolers", tip: "Less heat from this PC. A cooler garage trains faster.", brands: [["Brrr", "Big metal tower", { price: 1 }, "#9aa3af"], ["Zephyrine", "Water cooling with light", { price: 1.1 }, "#58b3d9"]],
    tiers: [["Breeze", 15, { cools: 0 }], ["Wind", 160, { cools: 8 }], ["Storm", 3500, { cools: 16 }], ["Blizzard", 40000, { cools: 24 }]], effect: v => [["Less heat", v.cools + " %"]] },
  ram: { name: "RAM", many: "RAM", tip: "Takes the part of a model that does not fit in the VRAM. This part runs 5 times slower.", brands: [["Memento", "Plain", { price: 1 }, "#4e9a63"], ["Hippocamp", "With lights", { price: 1.1 }, "#d96fa8"]],
    tiers: GPU_PRICES.map((price, i) => ["R" + (i + 1), Number((price * 0.4).toPrecision(3)), { holds: 1e4 * 3.75 ** i }]), effect: v => [["Holds", parameters(v.holds)]] },
  gpu: { name: "GPU", many: "GPUs", tip: "Does the training. Its memory, the VRAM, limits the size of the model.", brands: GPU_SERIES.map(([a, , c, d, e]) => [a, c, d, e]),
    tiers: GPU_PRICES.map((price, i) => [String(i + 1), price, { vram: 1e4 * 3.75 ** i, speed: 1e4 * 3.75 ** i / (i === 0 ? 240 : i === 1 ? 300 : 375), watts: GPU_WATTS[i] }]), effect: v => [["VRAM", parameters(v.vram)], ["Speed /s", "+" + parameters(v.speed)]] },
  ssd: { name: "SSD", many: "SSDs", tip: "The texts the AI learns from have to fit on it.", brands: [["Attik", "Reliable", { price: 1 }, "#9aa3af"], ["Hoardr", "With heat sink", { price: 1.1 }, "#d9a441"]],
    tiers: [["500 GB", 50, 2], ["4 TB", 1400, 4], ["32 TB", 22000, 6], ["256 TB", 260000, 8]].map(([n, p, holds]) => [n, p, { holds }]), effect: v => [["Holds up to", DATASETS[v.holds].name]] },
  psu: { name: "Power supply", many: "Power supplies", tip: "How many watts all parts of this PC may use together.", brands: [["Ohmage", "Simple", { price: 1 }, "#6b7280"], ["Steadfast", "With sleeved cables", { price: 1.1 }, "#d9603f"]],
    tiers: [["150", 45, 150], ["400", 700, 400], ["900", 9000, 900], ["2500", 70000, 2500]].map(([n, p, provides]) => [n + " W", p, { provides }]), effect: v => [["Provides", v.provides.toLocaleString("en-US") + " W"]] },
};
const PC_KINDS = Object.keys(KINDS);

/** One concrete product: { kind, tier, brand } with name, price and values. */
function getPart(kind, tier, brand) {
  const entry = KINDS[kind], [brandName, note, factor, color] = entry.brands[brand], [tierName, price, values] = entry.tiers[tier];
  const result = { ...values };
  if (values.watts) result.watts = Math.round(values.watts * (factor.watts || 1));
  if (values.speed) result.speed = values.speed * (factor.speed || 1);
  const rounded = Number((price * factor.price).toPrecision(3));
  return { kind, tier, brand, brandName, note, color, values: result, price: rounded, name: brandName + " " + (kind === "gpu" ? GPU_SERIES[brand][1] : "") + tierName };
}

function partPicture(part) {
  const c = part.color, dark = "#15181d", metal = "#aeb4bd", gold = "#d5a93b";
  const fan = (x, y, r) => `<circle cx="${x}" cy="${y}" r="${r}" fill="${dark}" stroke="#4a505a"/>` + [0, 60, 120, 180, 240, 300].map(a => `<path d="M${x} ${y}q${r * .14}-${r * .64} ${r * .5}-${r * .82}l${r * .25} ${r * .25}q-${r * .36} ${r * .14}-${r * .75} ${r * .57}" fill="#474d57" transform="rotate(${a} ${x} ${y})"/>`).join("") + `<circle cx="${x}" cy="${y}" r="${r * .25}" fill="${c}"/>`;
  const draw = {
    gpu: () => { const fans = part.tier < 3 ? 1 : part.tier < 8 ? 2 : 3, w = 80 + fans * 62; let f = ""; for (let i = 0; i < fans; i++) f += fan(52 + i * 66, 48, 28); return [w, `<path d="M8 4h6v96H8z" fill="${metal}"/><rect x="14" y="10" width="${w - 24}" height="76" rx="7" fill="${c}"/><rect x="20" y="16" width="${w - 36}" height="64" rx="4" fill="${dark}" opacity=".5"/>${f}<path d="M34 86h70v10H34z" fill="${gold}"/>`]; },
    case: () => [110, `<rect x="16" y="4" width="78" height="100" rx="6" fill="${c}"/><rect x="24" y="14" width="46" height="80" rx="3" fill="${dark}" opacity=".75"/>${fan(47, 36, 16)}${fan(47, 74, 16)}<circle cx="82" cy="18" r="4" fill="${dark}"/><path d="M78 32h8M78 40h8" stroke="${dark}" stroke-width="3"/>`],
    board: () => [120, `<rect x="10" y="4" width="100" height="100" rx="4" fill="${c}"/><rect x="34" y="18" width="30" height="30" fill="${metal}"/><path d="M76 14v42M84 14v42" stroke="${dark}" stroke-width="5"/>` + Array.from({ length: part.values.slots }, (_, i) => `<path d="M22 ${64 + i * 10}h66" stroke="${dark}" stroke-width="5"/>`).join("") + `<path d="M10 14h12v26H10z" fill="${metal}"/>`],
    cpu: () => [108, `<rect x="9" y="9" width="90" height="90" rx="4" fill="#3f7a52"/><path d="M14 14h12v5H19v7h-5z" fill="${gold}"/><rect x="22" y="22" width="64" height="64" rx="6" fill="${metal}"/><rect x="34" y="36" width="40" height="7" fill="${c}"/><path d="M34 54h40M34 63h26" stroke="#737a85" stroke-width="4"/>`],
    cooler: () => [108, part.brand ? `<rect x="6" y="8" width="96" height="42" rx="5" fill="${dark}"/>${fan(32, 29, 18)}${fan(76, 29, 18)}<path d="M36 50q0 20 10 26M72 50q0 20-10 26" stroke="#474d57" stroke-width="6" fill="none"/><circle cx="54" cy="84" r="18" fill="${dark}" stroke="${c}" stroke-width="5"/>` : `<path d="M12 10h84v66H12z" fill="${metal}"/>` + Array.from({ length: 10 }, (_, i) => `<path d="M12 ${14 + i * 6}h84" stroke="#7b828d"/>`).join("") + fan(54, 43, 28) + `<path d="M36 76v18h36V76" fill="#b87b52"/>`],
    ram: () => [170, [0, 1].map(i => `<g transform="translate(0 ${i * 46})"><path d="M8 12h154v32H8z" fill="${dark}"/><path d="M8 8h154v20H8z" fill="${c}"/><path d="M14 44h66v6H14zM88 44h68v6H88z" fill="${gold}"/></g>`).join("")],
    ssd: () => [170, `<rect x="8" y="32" width="154" height="44" rx="4" fill="#2f6b57"/><rect x="26" y="38" width="42" height="32" rx="2" fill="${dark}"/><rect x="76" y="38" width="42" height="32" rx="2" fill="${dark}"/><rect x="26" y="50" width="92" height="8" fill="${c}"/><path d="M152 36h10v36h-10z" fill="${gold}"/>`],
    psu: () => [150, `<rect x="8" y="10" width="112" height="86" rx="5" fill="${dark}" stroke="#4a505a" stroke-width="2"/>${fan(64, 53, 34)}<path d="M120 34h14v8h-14M120 50h18v8h-18M120 66h14v8h-14" fill="${c}"/>`],
  }[part.kind]();
  return `<svg viewBox="0 0 ${draw[0]} 108">${draw[1]}</svg>`;
}
