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
const hoist = (w, c) => path(`M0 0L${w} 10 0 20z`, c);
const line = (d, width, c) => `<path d="${d}" stroke="${c}" stroke-width="${width}" fill="none"/>`;
const L = '#69b3e0', O = '#e8892b';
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
  // Countries that come into being during the game, with the flag of their first years.
  india: rows('#f0932f', W, G) + `<circle cx="15" cy="10" r="2.5" fill="none" stroke="${N}" stroke-width=".8"/>` + disc(15, 10, .7, N),
  pakistan: box(0, 0, 30, 20, '#12502f') + box(0, 0, 7.5, 20, W) + moon(18.5, 10, 5, W, '#12502f') + star(21.5, 7.6, 1.7, W),
  burma: box(0, 0, 30, 20, R) + box(0, 0, 14, 10, N) + star(7, 5, 3.6, W),
  ceylon: box(0, 0, 30, 20, Y) + box(1, 1, 4, 18, G) + box(5, 1, 4, 18, O) + box(10, 1, 19, 18, '#8e2436') + path('M14 15l2-7 3-1 4 1 1 7h-2l-1-4h-3l-1 4z', Y),
  malaya: rows(R, W, R, W, R, W, R, W, R, W, R, W) + box(0, 0, 15, 11.7, N) + moon(6, 5.8, 3.8, Y, N) + star(10.6, 5.8, 2.3, Y),
  ghana: rows(R, Y, G) + star(15, 10, 3.4, K), nigeria: cols(G, W, G), 'sierra-leone': rows('#2e9b4c', W, '#3f7fc4'),
  gambia: box(0, 0, 30, 20, W) + box(0, 0, 30, 6.4, R) + box(0, 7.4, 30, 5.2, B) + box(0, 13.6, 30, 6.4, G),
  kenya: rows(K, R, G) + box(0, 6.2, 30, .9, W) + box(0, 12.9, 30, .9, W) + `<ellipse cx="15" cy="10" rx="3" ry="6" fill="${R}" stroke="${K}" stroke-width=".8"/>` + disc(15, 10, 1.2, W),
  uganda: rows(K, Y, R, K, Y, R) + disc(15, 10, 3.6, W) + disc(15, 10, 1.4, K),
  tanzania: box(0, 0, 30, 20, L) + path('M0 0H30L0 20z', G) + line('M0 20L30 0', 6.6, Y) + line('M0 20L30 0', 4.4, K), sudan: rows('#3c70b8', Y, G),
  zambia: box(0, 0, 30, 20, G) + box(20, 8, 3.3, 12, R) + box(23.3, 8, 3.3, 12, K) + box(26.6, 8, 3.4, 12, O) + path('M20.5 3l4 1 1-1 1 1 3.5-1-3.5 3h-2z', O),
  malawi: rows(K, R, G) + path('M10 6.4a5 5 0 0 1 10 0z', R),
  zimbabwe: rows(G, Y, R, K, R, Y, G) + hoist(12, K) + hoist(11, W) + star(4, 10, 2.8, R), botswana: box(0, 0, 30, 20, '#7ab8dc') + box(0, 7, 30, 6, W) + box(0, 8, 30, 4, K),
  lesotho: box(0, 0, 30, 20, B) + box(0, 0, 3, 20, G) + box(3, 0, 3, 20, R) + path('M18 4l1.6 4 5 6H11.4l5-6z', W),
  eswatini: box(0, 0, 30, 20, '#4a6cb4') + box(0, 3, 30, 14, Y) + box(0, 4.5, 30, 11, '#9c2433') + `<ellipse cx="15" cy="10" rx="7" ry="3.2" fill="${W}"/>` + path('M15 6.8a7 3.2 0 0 0 0 6.4z', K),
  israel: box(0, 0, 30, 20, W) + box(0, 2, 30, 3, B) + box(0, 15, 30, 3, B) + line('M15 6.4L18.1 11.8H11.9zM15 13.6L11.9 8.2H18.1z', .8, B),
  palestine: rows(K, W, G) + hoist(10, R), jordan: rows(K, W, G) + hoist(13, R) + star(4.5, 10, 1.8, W),
  cyprus: box(0, 0, 30, 20, W) + path('M8 9l6-2 7-3-4 4-2 2-5 1z', O) + line('M10 13q5 4 10 0', 1.2, G), malta: cols(W, R) + box(3, 3, 1.3, 4, '#8f9189') + box(1.6, 4.3, 4, 1.3, '#8f9189'),
  kuwait: rows(G, W, R) + path('M0 0L8 6.7V13.3L0 20z', K), bahrain: box(0, 0, 30, 20, R) + path('M0 0H8l3 2-3 2 3 2-3 2 3 2-3 2 3 2-3 2 3 2-3 2H0z', W),
  qatar: box(0, 0, 30, 20, '#7a1f3d') + path('M0 0H8l3 1.7-3 1.6 3 1.7-3 1.7 3 1.6-3 1.7 3 1.7-3 1.6 3 1.7-3 1.7 3 1.6-3 1.7H0z', W),
  'united-arab-emirates': rows(G, W, K) + box(0, 0, 7.5, 20, R), 'south-yemen': rows(R, W, K) + hoist(11, L) + star(4, 10, 2.2, R),
  mauritius: rows(R, N, Y, G), fiji: box(0, 0, 30, 20, L) + `<svg width="15" height="10" viewBox="0 0 30 20">${box(0, 0, 30, 20, N)}${jack}</svg>` + box(19.5, 5, 6, 2, R) + path('M19.5 7h6v4q0 3-3 4-3-1-3-4z', W),
  jamaica: box(0, 0, 30, 20, G) + path('M0 0L15 10 0 20zM30 0L15 10 30 20z', K) + line('M0 0L30 20M30 0L0 20', 3.4, Y),
  'trinidad-and-tobago': box(0, 0, 30, 20, R) + line('M4 -1L26 21', 7, W) + line('M4 -1L26 21', 5, K),
  guyana: box(0, 0, 30, 20, G) + hoist(30, W) + hoist(28, Y) + hoist(16, K) + hoist(14, R),
  syria: rows(G, W, K) + star(7.5, 10, 2.4, R) + star(15, 10, 2.4, R) + star(22.5, 10, 2.4, R),
  lebanon: box(0, 0, 30, 20, R) + box(0, 5, 30, 10, W) + path('M15 5.6l4.5 6.4h-3.9v2h-1.2v-2h-3.9z', G), morocco: box(0, 0, 30, 20, R) + star(15, 10.3, 4.2, G),
  algeria: cols(G, W) + moon(14.5, 10, 4.6, R, W) + star(17, 10, 2.3, R, -18), tunisia: box(0, 0, 30, 20, R) + disc(15, 10, 5.4, W) + moon(14.7, 10, 3.9, R, W) + star(16.6, 10, 2, R, -18),
  senegal: cols(G, Y, R) + star(15, 10.3, 3, G), mali: cols(G, Y, R), mauritania: box(0, 0, 30, 20, G) + path('M8 8a7 7 0 0 0 14 0 7.6 5.4 0 0 1-14 0z', Y) + star(15, 6.6, 2.4, Y),
  guinea: cols(R, Y, G), 'ivory-coast': cols(O, W, G), 'upper-volta': rows(K, W, R), dahomey: rows(Y, R) + box(0, 0, 12, 20, G),
  niger: rows(O, W, G) + disc(15, 10, 2.4, O), togo: rows(G, Y, G, Y, G) + box(0, 0, 12, 12, R) + star(6, 6.3, 4, W),
  cameroon: cols(G, R, Y) + star(15, 10.3, 2.9, Y), chad: cols(N, Y, R),
  'central-african-republic': rows(N, W, G, Y) + box(12.8, 0, 4.4, 20, R) + star(4, 2.7, 2, Y),
  'congo-brazzaville': box(0, 0, 30, 20, Y) + path('M0 0H20L0 20z', G) + path('M30 0V20H10z', R), gabon: rows(G, Y, B),
  madagascar: rows(R, G) + box(0, 0, 10, 20, W), djibouti: rows(L, G) + hoist(17, W) + star(5.6, 10.2, 2.6, R),
  vietnam: box(0, 0, 30, 20, R) + star(15, 10.4, 5.4, Y), laos: box(0, 0, 30, 20, R) + box(0, 5, 30, 10, N) + disc(15, 10, 4, W),
  cambodia: box(0, 0, 30, 20, N) + box(0, 5, 30, 10, R) + path('M9 13.5v-3h1.5v-2H12v2h2V7l1-1.5L16 7v3.5h2v-2h1.5v2H21v3z', W), indonesia: rows(R, W),
  suriname: rows(G, R, G) + box(0, 4, 30, 2.6, W) + box(0, 6.6, 30, 6.8, R) + box(0, 13.4, 30, 2.6, W) + star(15, 10.3, 3.2, Y),
  'congo-leopoldville': box(0, 0, 30, 20, '#2f6fc0') + star(17.5, 10.4, 5, Y) + [1.7, 5, 8.3, 11.7, 15, 18.3].map(y => star(3, y, 1.3, Y)).join(''),
  rwanda: cols(R, Y, G) + line('M13.2 14V6h2.2a2 2 0 0 1 0 4h-2.2l3.8 4', 1.5, K),
  burundi: box(0, 0, 30, 20, G) + path('M0 0H30L15 10zM0 20H30L15 10z', R) + line('M0 0L30 20M30 0L0 20', 3, W) + disc(15, 10, 4.2, W) + star(15, 8, 1.2, R) + star(13.3, 11.2, 1.2, R) + star(16.7, 11.2, 1.2, R),
  angola: rows(R, K) + line('M13 6a4.5 4.5 0 1 1-1.5 6.5', 1.3, Y) + star(14.5, 9.5, 1.8, Y), mozambique: rows(G, K, Y) + box(0, 6.2, 30, .9, W) + box(0, 12.9, 30, .9, W) + hoist(12, R) + star(4, 10.2, 2.8, Y),
  'guinea-bissau': rows(Y, G) + box(0, 0, 10, 20, R) + star(5, 10.3, 3, K), libya: box(0, 0, 30, 20, K) + box(0, 0, 30, 5, R) + box(0, 15, 30, 5, G) + moon(14, 10, 3.3, W, K) + star(17.5, 10, 1.6, W, -18),
  somalia: box(0, 0, 30, 20, L) + star(15, 10.5, 4.8, W),
  korea: box(0, 0, 30, 20, W) + `<g transform="rotate(34 15 10)">${disc(15, 10, 5, B)}${path('M10 10a5 5 0 0 1 10 0a2.5 2.5 0 0 1-5 0a2.5 2.5 0 0 0-5 0z', R)}</g>` + line('M4 5.5l3-3.4M23 2.1l3 3.4M4 14.5l3 3.4M23 17.9l3-3.4', 2.4, K),
  philippines: rows(B, R) + hoist(16, W) + disc(5.5, 10, 2.2, Y) + star(1.7, 3, 1, Y) + star(1.7, 17, 1, Y) + star(13, 10, 1, Y),
  'equatorial-guinea': rows(G, W, R) + hoist(8, L) + box(13.5, 8, 3, 2.6, '#8f9189') + box(14.6, 10.6, .8, 2, '#6d5a3a'),
  'papua-new-guinea': box(0, 0, 30, 20, K) + path('M0 0H30V20z', R) + path('M17 7q4-4 9-3-3 1-4 4-2 0-5-1z', Y) + star(7.5, 17, 1.3, W) + star(7.5, 9, 1.3, W) + star(4, 12.5, 1.3, W) + star(11, 11.5, 1.3, W),
  namibia: box(0, 0, 30, 20, G) + path('M0 0H30L0 20z', N) + line('M0 20L30 0', 7, W) + line('M0 20L30 0', 5, R) + disc(6, 5, 2.3, Y),
};
