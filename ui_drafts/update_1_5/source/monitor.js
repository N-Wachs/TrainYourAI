// The pictures are older drafts of the pages. Only cursors and the symbols in the dock are new.
const DOCK_TOP = 80;
const DOCK_STEP = 88;
const PAGES = ["Training", "Machines", "Tokenizer", "Models", "Market", "Chat", "Shop"];
let cursorTimer = 0;

/** @param cursors [player, x, y, sees the same] @param present page: players on it, without yourself */
function createMonitor({ picture, cursors, present }) {
  const screen = document.getElementById("screen");
  screen.style.backgroundImage = `url(${BACKGROUNDS[`pictures/${picture}.png`]})`;
  screen.classList.add("monitor");
  const symbols = Object.entries(present).map(([page, players]) => `<div class="present" title="${players.map(id => PLAYERS[id].name).join(", ")}"
    style="left:84px;top:${DOCK_TOP + PAGES.indexOf(page) * DOCK_STEP + 9}px">${players.map(id => createArrow(PLAYERS[id].color)).join("")}</div>`).join("");
  const others = cursors.map(([id, x, y, isSame]) => `<div class="cursor other${isSame ? "" : " faded"}" data-x="${x}" data-y="${y}"
    style="--color:${PLAYERS[id].color};transform:translate(${x}px,${y}px)">${createArrow(PLAYERS[id].color)}<b>${PLAYERS[id].name}</b></div>`).join("");
  return `${symbols}${others}<div class="cursor" id="own-cursor" style="--color:${PLAYERS.you.color};transform:translate(800px,560px)">${createArrow(PLAYERS.you.color)}</div>`;
}

/** The other cursors move a little, so it can be judged whether they disturb. */
function moveCursors() {
  cancelAnimationFrame(cursorTimer);
  const cursors = [...document.querySelectorAll(".cursor.other")];
  if (!cursors.length || matchMedia("(prefers-reduced-motion: reduce)").matches) {
    return;
  }

  const step = time => {
    cursors.forEach((cursor, index) => {
      const phase = time / 1000 + index * 2.1;
      const x = Number(cursor.dataset.x) + Math.sin(phase * 0.9) * 46;
      const y = Number(cursor.dataset.y) + Math.sin(phase * 1.3) * 20;
      cursor.style.transform = `translate(${x}px,${y}px)`;
    });
    cursorTimer = requestAnimationFrame(step);
  };
  cursorTimer = requestAnimationFrame(step);
}

document.getElementById("screen").addEventListener("pointermove", event => {
  const own = document.getElementById("own-cursor");
  if (own) {
    const area = event.currentTarget.getBoundingClientRect();
    const scale = area.width / 1600;
    own.style.transform = `translate(${(event.clientX - area.left) / scale - 2}px,${(event.clientY - area.top) / scale - 2}px)`;
  }
});
