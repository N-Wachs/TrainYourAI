// The white dot in the middle is already part of the photos.
// The camera of the photo is 1.65 m high and looks straight ahead, so its horizon is in the middle of the picture.
const HORIZON = 450;
const EYE_HEIGHT = 1.65;
const BEAN_HEIGHT = 1.5;

const SHAPES = {
  darkPc: "369,440 478,437 494,443 495,541 383,554 373,547",
  whitePc: "523,448 606,444 609,519 528,530",
  monitor: "1034,451 1147,458 1147,521 1034,514",
  nearPc: "607,167 650,124 950,133 974,135 982,150 944,493 646,476",
};

/** The colours from the inside to the outside. */
function createOutline(shape, colors, width) {
  const points = SHAPES[shape];
  const rings = colors.map((color, index) => `<polygon points="${points}" style="stroke:${color}" stroke-width="${(index + 1) * width * 2}"/>`).reverse().join("");
  return `<mask id="outside-${shape}"><rect width="1600" height="900" fill="#fff"/><polygon points="${points}" fill="#000"/></mask>
    <g mask="url(#outside-${shape})" fill="none" stroke-linejoin="round">${rings}</g>`;
}

/** @param look -1 to the left, 0 to the camera, 1 to the right, null away from the camera */
function createBean({ player, x, feet, look, carries }) {
  const { color } = PLAYERS[player];
  const height = (feet - HORIZON) / EYE_HEIGHT * BEAN_HEIGHT;
  const width = height * 0.42;
  const top = feet - height;
  const eyes = look === null ? "" : [-1, 1].map(side => {
    const eyeX = x + (look * 0.24 + side * 0.15) * width;
    const eyeY = top + height * 0.21;
    return `<ellipse cx="${eyeX}" cy="${eyeY}" rx="${width * 0.095}" ry="${width * 0.145}" fill="#fff"/>
      <ellipse cx="${eyeX + look * width * 0.03}" cy="${eyeY + width * 0.02}" rx="${width * 0.05}" ry="${width * 0.085}" fill="#14171d"/>`;
  }).join("");
  const boxSize = height * 0.29;
  const box = carries ? `<g transform="translate(${x + look * width * 0.34 - boxSize / 2} ${top + height * 0.45})">
    <rect width="${boxSize}" height="${boxSize * 0.6}" rx="2" fill="#a67c4e"/><rect width="${boxSize}" height="${boxSize * 0.13}" fill="#bb9160"/>
    <rect x="${boxSize * 0.44}" width="${boxSize * 0.12}" height="${boxSize * 0.6}" fill="#d9c08f" opacity="0.7"/></g>` : "";
  return `<ellipse cx="${x}" cy="${feet}" rx="${width * 0.7}" ry="${width * 0.17}" fill="#000" opacity="0.38"/>
    <rect x="${x - width / 2}" y="${top}" width="${width}" height="${height}" rx="${width / 2}" style="fill:${color}"/>
    <rect x="${x - width / 2}" y="${top}" width="${width}" height="${height}" rx="${width / 2}" fill="url(#roundness)"/>
    ${eyes}${box}`;
}

function createTag({ player, x, feet, icon }) {
  const top = feet - (feet - HORIZON) / EYE_HEIGHT * BEAN_HEIGHT;
  return `<div class="tag" style="left:${x}px;top:${top - 10}px">${icon ? ICONS[icon] : ""}<b>${PLAYERS[player].name}</b></div>`;
}

function createGarage({ picture = "room", outlines = [], beans = [], hints = [], toasts = [], isOnline = true, outlineWidth = 3 }) {
  document.getElementById("screen").style.backgroundImage = `url(${BACKGROUNDS[`images/${picture}.jpg`]})`;
  const sorted = [...beans].sort((a, b) => a.feet - b.feet);
  return `<svg class="scene" viewBox="0 0 1600 900" aria-hidden="true">
      <defs><linearGradient id="roundness"><stop offset="0" stop-color="#000" stop-opacity="0.42"/><stop offset="0.38" stop-color="#fff" stop-opacity="0.14"/><stop offset="0.62" stop-color="#000" stop-opacity="0.04"/><stop offset="1" stop-color="#000" stop-opacity="0.5"/></linearGradient></defs>
      ${outlines.map(([shape, ...colors]) => createOutline(shape, colors, outlineWidth)).join("")}${sorted.map(createBean).join("")}</svg>
    ${sorted.map(createTag).join("")}
    <div class="goal">Next: train a bigger model, up to 24M at full speed</div>
    ${hints.length ? `<div class="hints"><div class="glass">${hints.map(([key, text]) => `<span><kbd>${key}</kbd>${text}</span>`).join("")}</div></div>` : ""}
    <div class="toasts">${toasts.map(([color, title, text]) => `<div class="toast" style="--color:${color}">${title}${text ? `<small>${text}</small>` : ""}</div>`).join("")}</div>
    ${isOnline ? `<div class="own" style="--color:${PLAYERS.you.color}"><i></i>${PLAYERS.you.name}</div>` : ""}`;
}
