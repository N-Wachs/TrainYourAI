// The same drawn icons and pictures as in game/scripts/interface/Pictures.cs, new are only Machines and the server parts.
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

function getPartPicture(kind, brand, color, isServer) {
  const dark = "#15181d", metal = "#aeb4bd", gold = "#d5a93b", edge = "#4a505a";
  const fan = (x, y, r) => `<circle cx="${x}" cy="${y}" r="${r}" fill="${dark}" stroke="${edge}"/>` + [0, 60, 120, 180, 240, 300].map(angle => `<path d="M${x} ${y}q${r * .14}-${r * .64} ${r * .5}-${r * .82}l${r * .25} ${r * .25}q-${r * .36} ${r * .14}-${r * .75} ${r * .57}" fill="#474d57" transform="rotate(${angle} ${x} ${y})"/>`).join("") + `<circle cx="${x}" cy="${y}" r="${r * .25}" fill="${color}"/>`;
  const repeat = (count, draw) => Array.from({ length: count }, (_, index) => draw(index)).join("");
  const [width, content] = {
    gpu: () => isServer
      ? [230, `<rect x="8" y="20" width="210" height="60" rx="5" fill="${color}"/><rect x="16" y="27" width="150" height="46" rx="3" fill="${dark}" opacity=".55"/>${repeat(11, index => `<path d="M${26 + index * 13} 33v34" stroke="${metal}" stroke-width="3" opacity=".55"/>`)}<rect x="176" y="34" width="32" height="32" rx="3" fill="${dark}" opacity=".55"/><path d="M40 80h80v9H40z" fill="${gold}"/>`]
      : [204, `<path d="M8 4h6v96H8z" fill="${metal}"/><rect x="14" y="10" width="180" height="76" rx="7" fill="${color}"/><rect x="20" y="16" width="168" height="64" rx="4" fill="${dark}" opacity=".5"/>${fan(56, 48, 28)}${fan(140, 48, 28)}<path d="M34 86h70v10H34z" fill="${gold}"/>`],
    case: () => isServer
      ? [220, `<rect x="8" y="26" width="204" height="58" rx="4" fill="${color}"/><rect x="20" y="34" width="120" height="42" rx="2" fill="${dark}" opacity=".7"/>${repeat(6, index => `<path d="M${30 + index * 20} 38v34" stroke="${edge}" stroke-width="3"/>`)}<circle cx="196" cy="40" r="4" fill="#6fd596"/><path d="M152 55h30M152 65h30" stroke="${dark}" stroke-width="4"/>`]
      : [110, `<rect x="16" y="4" width="78" height="100" rx="6" fill="${color}"/><rect x="24" y="14" width="46" height="80" rx="3" fill="${dark}" opacity=".75"/>${fan(47, 36, 16)}${fan(47, 74, 16)}<circle cx="82" cy="18" r="4" fill="${dark}"/><path d="M78 32h8M78 40h8" stroke="${dark}" stroke-width="3"/>`],
    board: () => [isServer ? 170 : 120, `<rect x="10" y="4" width="${isServer ? 150 : 100}" height="100" rx="4" fill="${color}"/><rect x="34" y="14" width="30" height="30" fill="${metal}"/>` + repeat(isServer ? 8 : 4, index => `<path d="M22 ${(isServer ? 54 : 60) + index * (isServer ? 6 : 10)}h${isServer ? 116 : 66}" stroke="${dark}" stroke-width="${isServer ? 3 : 5}"/>`) + `<path d="M76 12v34M84 12v34" stroke="${dark}" stroke-width="5"/>`],
    cpu: () => [108, `<rect x="9" y="9" width="90" height="90" rx="4" fill="#3f7a52"/><path d="M14 14h12v5H19v7h-5z" fill="${gold}"/><rect x="22" y="22" width="64" height="64" rx="6" fill="${metal}"/><rect x="34" y="36" width="40" height="7" fill="${color}"/><path d="M34 54h40M34 63h26" stroke="#737a85" stroke-width="4"/>`],
    cooler: () => isServer
      ? [230, `<rect x="6" y="24" width="218" height="60" rx="5" fill="${dark}" stroke="${edge}"/>${repeat(4, index => fan(35 + index * 53, 54, 23))}`]
      : [108, brand ? `<rect x="6" y="8" width="96" height="42" rx="5" fill="${dark}" stroke="${edge}"/>${fan(32, 29, 18)}${fan(76, 29, 18)}<path d="M36 50q0 20 10 26M72 50q0 20-10 26" stroke="#474d57" stroke-width="6" fill="none"/><circle cx="54" cy="84" r="18" fill="${dark}" stroke="${color}" stroke-width="5"/>` : `<path d="M12 10h84v66H12z" fill="${metal}"/>${repeat(10, index => `<path d="M12 ${14 + index * 6}h84" stroke="#7b828d"/>`)}${fan(54, 43, 28)}<path d="M36 76v18h36V76" fill="#b87b52"/>`],
    ram: () => [170, repeat(2, index => `<g transform="translate(0 ${index * 46})"><path d="M8 12h154v32H8z" fill="${dark}"/><path d="M8 8h154v20H8z" fill="${color}"/><path d="M14 44h66v6H14zM88 44h68v6H88z" fill="${gold}"/></g>`)],
    ssd: () => [170, `<rect x="8" y="32" width="154" height="44" rx="4" fill="#2f6b57"/><rect x="26" y="38" width="42" height="32" rx="2" fill="${dark}"/><rect x="76" y="38" width="42" height="32" rx="2" fill="${dark}"/><rect x="26" y="50" width="92" height="8" fill="${color}"/><path d="M152 36h10v36h-10z" fill="${gold}"/>`],
    psu: () => [150, `<rect x="8" y="10" width="112" height="86" rx="5" fill="${dark}" stroke="${edge}" stroke-width="2"/>${fan(64, 53, 34)}<path d="M120 34h14v8h-14M120 50h18v8h-18M120 66h14v8h-14" fill="${color}"/>`],
  }[kind]();
  return `<svg viewBox="0 0 ${width} 108">${content}</svg>`;
}
