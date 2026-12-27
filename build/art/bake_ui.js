// Draws counters, flags, panels, buttons and the logo as PNG files.
// Usage: node bake_ui.js <scenario.json> <symbols folder> <Art folder of the client>
const { chromium } = require('playwright');
const fs = require('fs');
const flags = require('./flags.js');
const [scenario, symbols, out] = process.argv.slice(2);

// The same fine noise everywhere, so that metal does not look like plastic.
const grain = `url('data:image/svg+xml,${encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="160" height="160"><filter id="n"><feTurbulence type="fractalNoise" baseFrequency=".9" numOctaves="2" stitchTiles="stitch" seed="4"/><feColorMatrix values="0 0 0 0 .5  0 0 0 0 .5  0 0 0 0 .5  0 0 0 .5 0"/></filter><rect width="160" height="160" filter="url(#n)" opacity=".33"/></svg>').replace(/\(/g, '%28').replace(/\)/g, '%29')}')`;
const cut = n => `clip-path:polygon(${n}px 0,calc(100% - ${n}px) 0,100% ${n}px,100% calc(100% - ${n}px),calc(100% - ${n}px) 100%,${n}px 100%,0 calc(100% - ${n}px),0 ${n}px);`;
const fields = {
  land: 'radial-gradient(ellipse at 50% 25%,#5b8052,#2c4a2c 65%,#1b301d)',
  sea: 'radial-gradient(ellipse at 50% 25%,#4684ae,#1d4a70 65%,#102e4a)',
  air: 'radial-gradient(ellipse at 50% 25%,#a8564a,#6b2820 65%,#3c1512)',
};
const frames = {
  own: 'linear-gradient(135deg,#f2efe4,#8f9189 35%,#d6d4c8 60%,#6d6f69)',
  foe: 'linear-gradient(135deg,#ff9b7c,#a3301f 40%,#e2674b 65%,#7d1f14)',
  selected: 'linear-gradient(135deg,#fff3b8,#d79a1c 40%,#ffe07a 65%,#a8730d)',
};
const counter = (field, frame, w, h, name) => `<div style="padding:10px;width:${w + 20}px;height:${h + 20}px;filter:${frame === 'selected' ? 'drop-shadow(0 0 5px #ffc83c) ' : ''}drop-shadow(0 3px 3px #000a)">
  <div style="${cut(name ? 8 : 5)}background:${frames[frame]};padding:${name ? 2.3 : 1.8}px;width:${w}px;height:${h}px"><div style="${cut(name ? 7 : 4)}width:100%;height:100%;position:relative;border:1px solid #0008;background:${grain},${fields[field]}">
  ${name ? '<div style="position:absolute;left:0;right:0;bottom:0;height:17px;background:linear-gradient(#0003,#000b)"></div>' : ''}</div></div></div>`;
const metal = `linear-gradient(#ffffff12,#fff0 12%,#0000 80%,#0005),${grain}`;
const button = (a, b, light) => `<div style="${cut(5)}width:48px;height:36px;background:${grain},linear-gradient(${a},${b});border:1px solid #0b0d0e;box-shadow:inset 0 1px ${light},inset 0 0 0 1px #ffffff14"></div>`;

function logo(world) {
  let wings = '';
  for (const side of [1, -1]) {
    let feathers = '';
    for (let i = 0; i < 5; i++) {
      feathers += `<path d="M${40 - i * 2} ${6 + i * 8}L${250 - i * 17} ${2 + i * 9}L${236 - i * 17} ${10 + i * 9.4}L${38 - i * 2} ${15 + i * 8}Z" fill="url(#w${i % 2})" stroke="#1b1712" stroke-width="1.2"/>`;
    }
    wings += `<g transform="translate(260 6) scale(${side} 1)">${feathers}</g>`;
  }
  // The globe shows the provinces of the game, seen from above Europe.
  const la = 35 * Math.PI / 180, lo = 15 * Math.PI / 180;
  let land = '';
  for (const polygon of world.provinces.flatMap(p => p.polygons)) {
    const r = polygon[0], step = Math.max(1, Math.floor(r.length / 160)) * 2, points = [];
    let seen = false;
    for (let i = 0; i < r.length; i += step) {
      const l = r[i] / 1e4 * Math.PI / 180 - lo, f = r[i + 1] / 1e4 * Math.PI / 180;
      let x = Math.cos(f) * Math.sin(l), y = Math.cos(la) * Math.sin(f) - Math.sin(la) * Math.cos(f) * Math.cos(l);
      if (Math.sin(la) * Math.sin(f) + Math.cos(la) * Math.cos(f) * Math.cos(l) < 0) { const k = Math.hypot(x, y); x /= k; y /= k; } else { seen = true; }
      points.push(`${(255 + x * 36).toFixed(1)} ${(43 - y * 36).toFixed(1)}`);
    }
    if (seen && points.length > 2) land += `M${points.join('L')}Z`;
  }
  const word = (x, text) => `<text x="${x}" y="51" font-family="Oswald" font-weight="600" font-size="27" letter-spacing="1" text-anchor="middle" fill="url(#tx)" stroke="#000" stroke-width=".6">${text}</text>`;
  const fade = (id, ...stops) => `<linearGradient id="${id}" x2="0" y2="1">${stops.map(([at, c]) => `<stop offset="${at}" stop-color="${c}"/>`).join('')}</linearGradient>`;
  return `<svg width="560" height="92" viewBox="-20 0 560 92" style="filter:drop-shadow(0 4px 5px #000b)"><defs>${fade('w0', [0, '#f0ebdc'], [1, '#7f7a6c'])}${fade('w1', [0, '#d5cfbe'], [1, '#655f52'])}
    ${fade('tx', [0, '#fffdf2'], [.5, '#cfc7ae'], [.52, '#938a70'], [1, '#e8dfc4'])}${fade('pl', [0, '#3b4245'], [1, '#14181a'])}
    <radialGradient id="gl" cx=".35" cy=".28"><stop stop-color="#7d98a8"/><stop offset=".6" stop-color="#2a4453"/><stop offset="1" stop-color="#0b161d"/></radialGradient></defs>
    ${wings}<path d="M84 18H426L412 60H98Z" fill="url(#pl)" stroke="#a8976a" stroke-width="2"/><path d="M104 64H406L398 70H112Z" fill="#b3261c" stroke="#3a0b07"/>
    ${word(160, 'WORLD')}${word(352, 'DOMINION')}<circle cx="255" cy="43" r="38" fill="url(#gl)" stroke="#cfc6a9" stroke-width="3"/><path d="${land}" fill="#cfc9b4" opacity=".92"/></svg>`;
}

const icon = body => `<svg width="24" height="24" viewBox="0 0 24 24">${body}</svg>`;
const icons = {
  factory: '<path d="M2 21V11l6 3v-3l6 3V4h4v17z" fill="#c9c4b2" stroke="#55503f"/><path d="M5 17h2M10 17h2" stroke="#e6a93a" stroke-width="2"/>',
  recruit: '<circle cx="12" cy="7" r="4" fill="#d6cfb8"/><path d="M4 21c0-7 16-7 16 0z" fill="#8f9a72"/><path d="M7 6c0-6 10-6 10 0z" fill="#6d7a55"/>',
  money: '<circle cx="12" cy="12" r="9" fill="#d9ab3d" stroke="#7a5711" stroke-width="1.5"/><circle cx="12" cy="12" r="5.5" fill="none" stroke="#8a6316"/>',
  steel: '<path d="M3 5h18v4h-6v6h6v4H3v-4h6V9H3z" fill="#c3c9cc" stroke="#5c6467"/>',
  coal: '<path d="M3 15l3-8 6-3 7 4 2 8-6 4-8-1z" fill="#3a3f42" stroke="#99aaaa"/><path d="M6 7l5 4 8-3M11 11l-2 8" stroke="#7b8386" fill="none"/>',
  oil: '<rect x="5" y="3" width="14" height="18" rx="2" fill="#5f6a6e" stroke="#b8c0c0"/><path d="M5 9h14M5 15h14" stroke="#b8c0c0"/><path d="M12 8c3 4 3 7 0 7s-3-3 0-7" fill="#111"/>',
};

(async () => {
  const world = JSON.parse(fs.readFileSync(scenario, 'utf8'));
  const browser = await chromium.launch();
  const font = fs.readFileSync(`${out}/fonts/Oswald.ttf`).toString('base64');
  const pages = {};
  async function draw(file, html, scale = 1) {
    pages[scale] ??= await browser.newPage({ deviceScaleFactor: scale, viewport: { width: 900, height: 500 } });
    const page = pages[scale];
    await page.setContent(`<style>@font-face{font-family:Oswald;src:url(data:font/ttf;base64,${font});font-weight:200 700}*{box-sizing:border-box}body{margin:0;background:transparent}#x{display:inline-block;line-height:0}</style><div id="x">${html}</div>`);
    await page.evaluate(() => document.fonts.ready);
    await page.locator('#x').screenshot({ path: `${out}/${file}.png`, omitBackground: true });
  }

  for (const field of Object.keys(fields)) {
    for (const frame of Object.keys(frames)) {
      await draw(`units/${field}_${frame}`, counter(field, frame, 84, 57, true), 2);
      await draw(`units/${field}_${frame}_small`, counter(field, frame, 40, 28, false), 2);
    }
  }

  const mark = inner => `<div style="width:26px;height:14px;background:linear-gradient(#30363a,#14181a);border:1.5px solid #c9c7bb;display:grid;place-items:center">${inner}</div>`;
  await draw('units/mark_division', mark('<svg width="18" height="9" viewBox="0 0 18 9"><path d="M2 1l6 7M8 1L2 8M10 1l6 7M16 1l-6 7" stroke="#f2eee0" stroke-width="1.7"/></svg>'), 2);
  await draw('units/mark_squadron', mark('<svg width="11" height="11" viewBox="0 0 22 24"><path d="M11 7v14M5 10h12M2 14c1 9 17 9 18 0" stroke="#f2eee0" stroke-width="2.6" fill="none"/><circle cx="11" cy="4" r="2.6" stroke="#f2eee0" stroke-width="2" fill="none"/></svg>'), 2);
  await draw('units/mark_wing', mark('<svg width="20" height="9" viewBox="0 0 20 9"><path d="M10 7L1 2M10 7l9-5M10 7L4 6.5M10 7l6-.5" stroke="#f2eee0" stroke-width="1.7"/><circle cx="10" cy="5.5" r="2" fill="#f2eee0"/></svg>'), 2);
  await draw('units/count', '<div style="width:20px;height:20px;border-radius:50%;background:radial-gradient(circle at 35% 30%,#fffbe8,#aaa695);border:1px solid #111"></div>', 2);
  const badge = (a, b) => `<div style="padding:5px"><div style="width:42px;height:42px;border-radius:50%;border:3px solid #efe7cd;background:radial-gradient(circle at 35% 28%,${a},${b} 75%);box-shadow:0 0 0 2px #000,0 3px 5px #000b"></div></div>`;
  await draw('units/battle_good', badge('#8fd66d', '#2b6a1f'), 2);
  await draw('units/battle_bad', badge('#f08063', '#8d1d10'), 2);
  await draw('units/battle_other', badge('#c5c8c4', '#5b605d'), 2);
  for (const symbol of [['Infantry', 'infanterie'], ['Mountain', 'gebirge'], ['Cavalry', 'kavallerie'], ['Armor', 'panzer'], ['Ship', 'schlachtschiff'],
    ['Carrier', 'traeger'], ['Motorized', 'lastwagen'], ['Missile', 'rakete'], ['Drone', 'drohne'], ['Laser', 'laser'], ['Walker', 'laeufer'], ['Fighter', 'jaeger'], ['AttackAircraft', 'schlachtflugzeug'], ['Bomber', 'bomber']]) {
    const data = fs.readFileSync(`${symbols}/${symbol[1]}.png`).toString('base64');
    await draw(`units/symbol_${symbol[0]}`, `<img width="120" height="73" src="data:image/png;base64,${data}" style="filter:brightness(1.22) drop-shadow(0 2px 1px #000b)">`, 2);
    await draw(`units/symbol_${symbol[0]}_small`, `<img width="60" height="37" src="data:image/png;base64,${data}" style="filter:brightness(1.55) drop-shadow(0 1px 1px #000)">`, 2);
  }

  for (const [id, body] of Object.entries(flags)) {
    await draw(`flags/${id}`, `<svg width="30" height="20" viewBox="0 0 30 20">${body}</svg>`, 3);
  }

  // Pieces that the interface stretches: only their middle grows.
  await draw('ui/panel', `<div style="width:192px;height:192px;border:1px solid #0a0c0d;padding:0;background:#7c7253"><div style="margin:2px;width:186px;height:186px;border:1px solid #000;background:${metal},linear-gradient(#262c2f,#1b2023)"></div></div>`);
  await draw('ui/title', `<div style="width:320px;height:42px;background:linear-gradient(90deg,#5a4a22,#2c2a20 70%,#1c2022);border-bottom:1px solid #a8925a"></div>`);
  await draw('ui/bar', `<div style="width:192px;height:62px;background:${metal},linear-gradient(#2b3134,#1a1f22);border-bottom:2px solid #8b7a4c"></div>`);
  await draw('ui/button', button('#4a5154', '#272d30', '#ffffff38'));
  await draw('ui/button_hover', button('#5f686b', '#353d41', '#ffffff55'));
  await draw('ui/button_pressed', button('#e3b246', '#8a5f12', '#fff3c0aa'));
  await draw('ui/button_disabled', button('#2c3235', '#1e2326', '#ffffff14'));
  await draw('ui/field', '<div style="width:48px;height:36px;background:linear-gradient(#0e1214,#1a2023);border:1px solid #454b4b;border-bottom-color:#5d6262"></div>');
  await draw('ui/news', `<div style="width:192px;height:64px;border:1px solid #0a0c0d;border-left:0;background:${metal},linear-gradient(#2b3134,#1a1f22)"></div>`);
  await draw('ui/logo', logo(world), 1.5);
  for (const [name, body] of Object.entries(icons)) {
    await draw(`ui/icon_${name}`, icon(body), 2);
  }

  await browser.close();
})();
