// Simplified national flags on a field of 30 x 20. Countries without an entry are shown with their map colour.
const box = (x, y, w, h, c) => `<rect x="${x}" y="${y}" width="${w}" height="${h}" fill="${c}"/>`;
const rows = (...c) => c.map((x, i) => box(0, i * 20 / c.length, 30, 20 / c.length + .1, x)).join('');
const cols = (...c) => c.map((x, i) => box(i * 30 / c.length, 0, 30 / c.length + .1, 20, x)).join('');
const disc = (x, y, r, c) => `<circle cx="${x}" cy="${y}" r="${r}" fill="${c}"/>`;
const path = (d, c) => `<path d="${d}" fill="${c}"/>`;
const star = (x, y, r, c, turn = 0) => path(Array.from({ length: 10 }, (_, i) => {
  const a = (i * 36 - 90 + turn) * Math.PI / 180, q = i % 2 ? r * .4 : r;
  return `${i ? 'L' : 'M'}${(x + q * Math.cos(a)).toFixed(2)} ${(y + q * Math.sin(a)).toFixed(2)}`;
}).join('') + 'Z', c);
const nordic = (field, edge, cross) => box(0, 0, 30, 20, field) + box(8, 0, 5, 20, edge) + box(0, 7.5, 30, 5, edge)
  + (cross ? box(9.2, 0, 2.6, 20, cross) + box(0, 8.7, 30, 2.6, cross) : '');
const moon = (x, y, r, c, field) => disc(x, y, r, c) + disc(x + r * .32, y, r * .8, field);
const W = '#f2f2ee', R = '#c62333', B = '#23478f', G = '#1f7a3e', Y = '#f0c93a', K = '#141414', S = '#7fb2dc', N = '#1b2c66';
const jack = `<path d="M0 0L30 20M30 0L0 20" stroke="${W}" stroke-width="4"/><path d="M0 0L30 20M30 0L0 20" stroke="${R}" stroke-width="1.5"/>`
  + `<path d="M15 0V20M0 10H30" stroke="${W}" stroke-width="6.6"/><path d="M15 0V20M0 10H30" stroke="${R}" stroke-width="4"/>`;
const corner = field => box(0, 0, 30, 20, field) + `<svg width="15" height="10" viewBox="0 0 30 20">${box(0, 0, 30, 20, N)}${jack}</svg>`;
module.exports = {
  germany: rows(K, W, R), 'united-kingdom': box(0, 0, 30, 20, N) + jack, france: cols(B, W, R),
  'soviet-union': box(0, 0, 30, 20, '#bf1a1f') + `<path d="M7 3.5a4 4 0 1 1-3.6 6.3M4 5l6 6" stroke="#f5c82e" stroke-width="1.3" fill="none"/>` + star(7, 2, 1.4, Y),
  poland: rows(W, R), italy: cols(G, W, R) + box(13, 6.5, 4, 5, R) + box(14.4, 6.5, 1.2, 5, W) + box(13, 8.4, 4, 1.2, W),
  spain: rows(R, Y, '#6d3a78'), portugal: box(0, 0, 30, 20, R) + box(0, 0, 12, 20, G) + disc(12, 10, 4, Y) + box(10.4, 7.8, 3.2, 4, W),
  belgium: cols(K, Y, R), netherlands: rows(R, W, B), luxembourg: rows(R, W, '#58a6d6'),
  switzerland: box(0, 0, 30, 20, R) + box(13, 4, 4, 12, W) + box(9, 8, 12, 4, W), austria: rows(R, W, R),
  czechoslovakia: rows(W, R) + path('M0 0L15 10 0 20z', B), hungary: rows(R, W, G), romania: cols(B, Y, R), yugoslavia: rows(B, W, R),
  bulgaria: rows(W, G, R), greece: rows(B, W, B, W, B, W, B, W, B) + box(0, 0, 11.1, 11.1, B) + box(4.4, 0, 2.3, 11.1, W) + box(0, 4.4, 11.1, 2.3, W),
  albania: box(0, 0, 30, 20, R) + path('M15 4l2 2 5-1-2 3 1 4-4 0-2 4-2-4-4 0 1-4-2-3 5 1z', K),
  turkey: box(0, 0, 30, 20, R) + moon(11, 10, 5, W, R) + star(18, 10, 2.4, W, -18),
  denmark: nordic(R, W), norway: nordic(R, W, N), sweden: nordic('#2a6aa8', Y), finland: nordic(W, '#23478f'), iceland: nordic(B, W, R),
  estonia: rows('#3f86c6', K, W), latvia: box(0, 0, 30, 20, '#8e2436') + box(0, 8, 30, 4, W), lithuania: rows(Y, G, R), ireland: cols(G, W, '#e88a35'),
  danzig: box(0, 0, 30, 20, R) + box(6, 10, 4, 1.4, W) + box(7.3, 8.7, 1.4, 4, W) + box(6, 15, 4, 1.4, W) + box(7.3, 13.7, 1.4, 4, W) + path('M5.5 4l1.5 2 1-2 1 2 1.5-2v3.4h-5z', Y),
  saar: rows('#2f63ad', W, K),
  andorra: cols(B, Y, R), liechtenstein: rows(B, R) + path('M5 4l2 2 1.5-2.4L10 6l2-2v4H5z', Y), 'san-marino': rows(W, S),
  'united-states': rows(R, W, R, W, R, W, R, W, R, W, R, W, R) + box(0, 0, 13, 10.8, N) + [2, 5, 8, 11].flatMap(x => [2, 5.4, 8.8].map(y => disc(x, y, .7, W))).join(''),
  canada: corner(R) + path('M20 7h6v5q0 3-3 4-3-1-3-4z', W), mexico: cols(G, W, R) + disc(15, 10, 2, '#8a6a3a'), guatemala: cols(S, W, S),
  honduras: rows('#3f73b8', W, '#3f73b8') + star(15, 10, 1.6, B), 'el-salvador': rows('#3a62ac', W, '#3a62ac') + disc(15, 10, 1.8, Y), nicaragua: rows('#4f8bc9', W, '#4f8bc9'),
  'costa-rica': box(0, 0, 30, 20, N) + box(0, 3.3, 30, 13.4, W) + box(0, 6.7, 30, 6.6, R),
  panama: box(0, 0, 30, 20, W) + box(15, 0, 15, 10, R) + box(0, 10, 15, 10, B) + star(7.5, 5, 2.6, B) + star(22.5, 15, 2.6, R),
  cuba: rows(B, W, B, W, B) + path('M0 0L16 10 0 20z', R) + star(5.5, 10, 3, W), haiti: rows(B, R) + box(12.5, 7.5, 5, 5, W),
  'dominican-republic': box(0, 0, 30, 20, W) + box(0, 0, 13, 8, B) + box(17, 0, 13, 8, R) + box(0, 12, 13, 8, R) + box(17, 12, 13, 8, B),
  colombia: box(0, 0, 30, 10, Y) + box(0, 10, 30, 5, B) + box(0, 15, 30, 5, R), venezuela: rows(Y, B, R) + [9, 12, 15, 18, 21].map((x, i) => star(x, 10 - [0, 1.2, 1.7, 1.2, 0][i], 1.1, W)).join(''),
  ecuador: box(0, 0, 30, 10, Y) + box(0, 10, 30, 5, B) + box(0, 15, 30, 5, R) + disc(15, 9, 2.6, '#8a6a3a'), peru: cols(R, W, R), bolivia: rows(R, Y, G),
  brazil: box(0, 0, 30, 20, G) + path('M15 2L27 10 15 18 3 10z', Y) + disc(15, 10, 4.2, N), paraguay: rows(R, W, B) + disc(15, 10, 1.8, G),
  uruguay: rows(W, S, W, S, W, S, W, S, W) + box(0, 0, 11, 11.1, W) + disc(5.5, 5.5, 3, Y), argentina: rows(S, W, S) + disc(15, 10, 2, Y),
  chile: box(0, 0, 30, 10, W) + box(0, 10, 30, 10, R) + box(0, 0, 10, 10, B) + star(5, 5, 3, W), ethiopia: rows(G, Y, R),
  liberia: rows(R, W, R, W, R, W, R, W, R, W, R) + box(0, 0, 9, 9.1, N) + star(4.5, 4.5, 3, W),
  egypt: box(0, 0, 30, 20, G) + moon(13, 10, 6, W, G) + star(15, 7.2, 1.2, W) + star(15, 12.8, 1.2, W) + star(17.4, 10, 1.2, W),
  'south-africa': rows('#e07a2c', W, N) + box(11.5, 7.8, 2.2, 4.4, R) + box(14, 7.8, 2.2, 4.4, B) + box(16.4, 7.8, 2.2, 4.4, '#e07a2c'),
  'saudi-arabia': box(0, 0, 30, 20, G) + box(7, 12.5, 16, 1.1, W) + box(8, 11.6, 1, 3, W), oman: box(0, 0, 30, 20, R),
  iraq: rows(K, W, G) + path('M0 0L10 3.5V16.5L0 20z', R) + star(4, 7.5, 1.6, W) + star(4, 12.5, 1.6, W), iran: rows(G, W, R) + disc(15, 10, 2, Y),
  afghanistan: cols(K, R, G) + disc(15, 10, 2.4, W), siam: box(0, 0, 30, 20, R) + box(0, 3.3, 30, 13.4, W) + box(0, 6.7, 30, 6.6, N),
  nepal: box(0, 0, 30, 20, '#cfd3d6') + path('M5 1L22 10H11L22 19H5z', R) + `<path d="M5 1L22 10H11L22 19H5z" fill="none" stroke="${N}" stroke-width="1.2"/>`,
  china: box(0, 0, 30, 20, R) + box(0, 0, 15, 10, N) + star(7.5, 5, 3.6, W) + star(7.5, 5, 3.6, W, 36) + disc(7.5, 5, 1.8, W),
  manchukuo: box(0, 0, 30, 20, Y) + box(0, 0, 11, 2.5, R) + box(0, 2.5, 11, 2.5, B) + box(0, 5, 11, 2.5, W) + box(0, 7.5, 11, 2.5, K),
  japan: box(0, 0, 30, 20, W) + disc(15, 10, 5.6, R),
  australia: corner(N) + star(7.5, 15, 2.4, W) + star(22, 4, 1.4, W) + star(22, 16.5, 1.4, W) + star(18.5, 9, 1.4, W) + star(26, 8, 1.4, W) + star(23.6, 11, .8, W),
  'new-zealand': corner(N) + star(22, 4, 1.6, R) + star(22, 16.5, 1.7, R) + star(18.8, 9, 1.6, R) + star(25.4, 8, 1.5, R),
};
