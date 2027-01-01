// Example players. "You" are always the first one.
const PLAYERS = {
  you: { name: "Robin", color: "var(--blue)" },
  mika: { name: "Mika", color: "var(--green)" },
  toni: { name: "Toni", color: "var(--yellow)" },
  sam: { name: "Sam", color: "var(--purple)" },
};

const createIcon = content => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${content}</svg>`;
const ICONS = {
  monitor: createIcon(`<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4"/>`),
  screwdriver: createIcon(`<path d="M14.5 9.5 20 4M11 10l3 3-6.5 6.5a2.1 2.1 0 0 1-3-3z"/>`),
  pause: createIcon(`<path d="M8 5v14M16 5v14" stroke-width="4"/>`),
  lock: createIcon(`<rect x="5" y="11" width="14" height="9" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/>`),
  refresh: createIcon(`<path d="M20 11a8 8 0 1 0-.7 4.5M20 4v7h-7"/>`),
};

const createArrow = color => `<svg viewBox="0 0 25 32" aria-hidden="true" style="color:${color}"><path d="M2 2v23l6-5.500 4 9.500 4.500-2-4-9h8.500z" fill="currentColor" stroke="#fff" stroke-width="2.200" stroke-linejoin="round"/></svg>`;
