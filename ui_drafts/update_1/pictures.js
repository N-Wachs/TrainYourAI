// The same drawn icons and pictures as in game/scripts/interface/Pictures.cs, new are only Machines and the server modules.
const ICONS = {
  Training: "<path d='M4 26l8-9 6 5L30 7'/><path d='M22 7h8v8'/>",
  Machines: "<rect x='4' y='5' width='26' height='10' rx='2.5'/><rect x='4' y='19' width='26' height='10' rx='2.5'/><path d='M9 10h.01M9 24h.01M19 10h6M19 24h6'/>",
  Tokenizer: "<rect x='3' y='10' width='12' height='14' rx='3'/><rect x='19' y='10' width='12' height='14' rx='3'/><path d='M15 17h4'/>",
  Models: "<path d='M17 3l12 6.5v14L17 30 5 23.500V9.500z'/><path d='M5 9.500l12 6.500 12-6.500M17 16v14'/>",
  Market: "<path d='M4 13l3-8h20l3 8'/><path d='M4 13a4.300 4.300 0 0 0 8.700 0 4.300 4.300 0 0 0 8.600 0 4.300 4.300 0 0 0 8.700 0'/><path d='M7 18v11h20V18'/>",
  Chat: "<path d='M7 5h20a4 4 0 0 1 4 4v11a4 4 0 0 1-4 4H16l-8 6v-6H7a4 4 0 0 1-4-4V9a4 4 0 0 1 4-4z'/>",
  Shop: "<path d='M6 11h22l-2 18H8z'/><path d='M12 14V9a5 5 0 0 1 10 0v5'/>",
};
const getIcon = name => `<svg viewBox="0 0 34 34">${ICONS[name]}</svg>`;

function getPartPicture(kind, brand, color) {
  const dark = "#15181d", metal = "#aeb4bd", gold = "#d5a93b", edge = "#4a505a";
  const fan = (x, y, r) => `<circle cx="${x}" cy="${y}" r="${r}" fill="${dark}" stroke="${edge}"/>` + [0, 60, 120, 180, 240, 300].map(angle => `<path d="M${x} ${y}q${r * .14}-${r * .64} ${r * .5}-${r * .82}l${r * .25} ${r * .25}q-${r * .36} ${r * .14}-${r * .75} ${r * .57}" fill="#474d57" transform="rotate(${angle} ${x} ${y})"/>`).join("") + `<circle cx="${x}" cy="${y}" r="${r * .25}" fill="${color}"/>`;
  const repeat = (count, draw) => Array.from({ length: count }, (_, index) => draw(index)).join("");
  const [width, content] = {
    gpu: () => [204, `<path d="M8 4h6v96H8z" fill="${metal}"/><rect x="14" y="10" width="180" height="76" rx="7" fill="${color}"/><rect x="20" y="16" width="168" height="64" rx="4" fill="${dark}" opacity=".5"/>${fan(56, 48, 28)}${fan(140, 48, 28)}<path d="M34 86h70v10H34z" fill="${gold}"/>`],
    case: () => [110, `<rect x="16" y="4" width="78" height="100" rx="6" fill="${color}"/><rect x="24" y="14" width="46" height="80" rx="3" fill="${dark}" opacity=".75"/>${fan(47, 36, 16)}${fan(47, 74, 16)}<circle cx="82" cy="18" r="4" fill="${dark}"/><path d="M78 32h8M78 40h8" stroke="${dark}" stroke-width="3"/>`],
    board: () => [120, `<rect x="10" y="4" width="${100}" height="100" rx="4" fill="${color}"/><rect x="34" y="14" width="30" height="30" fill="${metal}"/>` + repeat(4, index => `<path d="M22 ${(60) + index * (10)}h${66}" stroke="${dark}" stroke-width="${5}"/>`) + `<path d="M76 12v34M84 12v34" stroke="${dark}" stroke-width="5"/>`],
    cpu: () => [108, `<rect x="9" y="9" width="90" height="90" rx="4" fill="#3f7a52"/><path d="M14 14h12v5H19v7h-5z" fill="${gold}"/><rect x="22" y="22" width="64" height="64" rx="6" fill="${metal}"/><rect x="34" y="36" width="40" height="7" fill="${color}"/><path d="M34 54h40M34 63h26" stroke="#737a85" stroke-width="4"/>`],
    cooler: () => [108, brand ? `<rect x="6" y="8" width="96" height="42" rx="5" fill="${dark}" stroke="${edge}"/>${fan(32, 29, 18)}${fan(76, 29, 18)}<path d="M36 50q0 20 10 26M72 50q0 20-10 26" stroke="#474d57" stroke-width="6" fill="none"/><circle cx="54" cy="84" r="18" fill="${dark}" stroke="${color}" stroke-width="5"/>` : `<path d="M12 10h84v66H12z" fill="${metal}"/>${repeat(10, index => `<path d="M12 ${14 + index * 6}h84" stroke="#7b828d"/>`)}${fan(54, 43, 28)}<path d="M36 76v18h36V76" fill="#b87b52"/>`],
    ram: () => [170, repeat(2, index => `<g transform="translate(0 ${index * 46})"><path d="M8 12h154v32H8z" fill="${dark}"/><path d="M8 8h154v20H8z" fill="${color}"/><path d="M14 44h66v6H14zM88 44h68v6H88z" fill="${gold}"/></g>`)],
    ssd: () => [170, `<rect x="8" y="32" width="154" height="44" rx="4" fill="#2f6b57"/><rect x="26" y="38" width="42" height="32" rx="2" fill="${dark}"/><rect x="76" y="38" width="42" height="32" rx="2" fill="${dark}"/><rect x="26" y="50" width="92" height="8" fill="${color}"/><path d="M152 36h10v36h-10z" fill="${gold}"/>`],
    psu: () => [150, `<rect x="8" y="10" width="112" height="86" rx="5" fill="${dark}" stroke="${edge}" stroke-width="2"/>${fan(64, 53, 34)}<path d="M120 34h14v8h-14M120 50h18v8h-18M120 66h14v8h-14" fill="${color}"/>`],
  }[kind]();
  return `<svg viewBox="0 0 ${width} 108">${content}</svg>`;
}

// ---------- server ----------
/** The front of a module, drawn for every size. Without a module the bay is an open hole. */
function getModuleFront(module, x, y, w, h, isOn = false) {
  const u = h / 44, metal = "#aeb4bd", hole = "#0b0d10", repeat = (count, draw) => Array.from({ length: count }, (_, index) => draw(index)).join(""), box = (bx, by, bw, bh, fill, more = "") => `<rect x="${bx}" y="${by}" width="${bw}" height="${bh}" fill="${fill}" ${more}/>`;
  if (!module) return `<g transform="translate(${x} ${y})">${box(0.75, 0.75, w - 1.5, h - 1.5, hole, `rx="3" stroke="#343a44" stroke-width="1.5"`)}${box(5, h - 5 * u - 1, w - 10, 2, "#262b33")}${box(5, 4 * u, w - 10, 2, "#1b1f25")}${box(w / 2 - 22, h / 2 - 3 * u, 44, 6 * u, "#1d2128", `rx="1.5"`)}</g>`;
  const color = SERVER_BRANDS[module.brand][1], body = module.brand ? "#2c2325" : "#323a3d", left = 24, right = w - 32, room = right - left, top = 6 * u, tall = h - 12 * u;
  const fan = (cx, r) => `<circle cx="${cx}" cy="${h / 2}" r="${r}" fill="${hole}" stroke="#59606b"/>` + repeat(6, index => `<path d="M${cx} ${h / 2}q${r * .14}-${r * .64} ${r * .5}-${r * .82}l${r * .25} ${r * .25}q-${r * .36} ${r * .14}-${r * .75} ${r * .57}" fill="#4d545f" transform="rotate(${index * 60} ${cx} ${h / 2})"/>`) + `<circle cx="${cx}" cy="${h / 2}" r="${r * .27}" fill="${color}"/>`;
  const inside = {
    // Four graphics cards standing next to each other.
    gpu: () => repeat(4, index => { const cw = room / 4 - 5, cx = left + index * room / 4; return box(cx, top, cw, tall, color, `rx="${3 * u}"`) + box(cx + 3, top + 3 * u, cw - 6, tall - 6 * u, hole, `rx="${2 * u}" opacity=".72"`) + repeat(6, fin => box(cx + 8 + fin * (cw - 16) / 5.6, top + 6 * u, 2, tall - 12 * u, metal, `opacity=".6"`)); }),
    // Memory sticks from their narrow side.
    ram: () => repeat(18, index => { const cx = left + index * room / 18; return box(cx, top, room / 18 - 4, tall, "#14171b") + box(cx, top, room / 18 - 4, tall * .42, color) + box(cx, top + tall * .82, room / 18 - 4, tall * .18, "#d5a93b"); }),
    // Drives in their frames, each one with a handle and a light.
    ssd: () => repeat(6, index => { const cw = room / 6 - 5, cx = left + index * room / 6; return box(cx, top, cw, tall, "#14171b", `stroke="#59606b"`) + box(cx + 4, top + tall * .55, cw - 8, tall * .28, color) + box(cx + 4, top + tall * .2, cw * .45, tall * .16, metal) + `<circle cx="${cx + cw - 7}" cy="${top + tall * .28}" r="${1.8 * u}" fill="${isOn ? "#6fd596" : "#4a505a"}"/>`; }),
    // Two coolers with a processor below each of them.
    cpu: () => repeat(2, index => { const cw = room / 2 - 8, cx = left + 2 + index * (room / 2 + 2); return box(cx, top, cw, tall, "#14171b") + repeat(5, fin => box(cx + 3, top + tall * (.1 + fin * .18), cw - 6, tall * .08, metal, `opacity=".65"`)) + fan(cx + cw / 2, tall * .56); }),
    // Two power supplies with a fan and a socket.
    psu: () => repeat(2, index => { const cw = room / 2 - 8, cx = left + 2 + index * (room / 2 + 2); return box(cx, top, cw, tall, "#14171b", `stroke="#59606b"`) + fan(cx + tall * .62, tall * .42) + box(cx + cw - 42, top + tall * .22, 28, tall * .56, "#2b3038", `rx="2" stroke="${metal}"`) + repeat(3, pin => box(cx + cw - 36 + pin * 7, top + tall * .4, 2.5, tall * .2, metal)) + box(cx + tall * 1.35, top + tall * .42, Math.max(0, cw - tall * 1.35 - 54), tall * .16, color); }),
    // Two rows of sockets for the network.
    network: () => repeat(24, index => { const cw = room / 12, cx = left + (index % 12) * cw, cy = top + (index < 12 ? 0 : tall * .54); return box(cx, cy, cw - 5, tall * .46, hole, `stroke="${index % 5 === 4 ? "#59606b" : color}"`) + box(cx + (cw - 5) * .3, cy + tall * .08, (cw - 5) * .4, tall * .1, index % 5 === 4 ? "#4a505a" : isOn ? "#6fd596" : metal); }),
  }[module.kind]();
  return `<g transform="translate(${x} ${y})">${box(0.5, 0.5, w - 1, h - 1, body, `rx="3" stroke="#5a616c"`)}${box(0.5, 0.5, 5, h - 1, color, `rx="2"`)}<path d="M13 ${8 * u}v${28 * u}M${w - 12} ${8 * u}v${28 * u}" stroke="${metal}" stroke-width="3" stroke-linecap="round"/>${inside}<circle cx="${w - 23}" cy="${h / 2}" r="${Math.max(2, 2.6 * u)}" fill="${isOn ? "#6fd596" : "#4a505a"}"/></g>`;
}

/** A whole rack from the front: 5 free bays above, power unit and network unit below. */
function getRackPicture(entry, width, height, style = "minirack") {
  const frame = width / 34, gap = height / 70, split = height / 26, h = (height - 2 * frame - 5 * gap - split) / 7, w = width - 2 * frame - 8;
  return `<svg class="${style}" viewBox="0 0 ${width} ${height}"><rect width="${width}" height="${height}" rx="6" fill="#16191e"/><path d="M${frame / 2 + 1} 6v${height - 12}M${width - frame / 2 - 1} 6v${height - 12}" stroke="#3a414c" stroke-width="${frame * .6}"/>${[...entry.bays, entry.power, entry.network].map((module, index) => getModuleFront(module, frame + 4, frame + index * (h + gap) + (index > 4 ? split - gap : 0), w, h, entry.isOn)).join("")}</svg>`;
}
