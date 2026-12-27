// Renders the grey symbols of the unit counters from the 3D shapes in symbols.html.
// Usage: node bake_symbols.js <folder of the npm package three> <output folder>
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');
const [three, out] = process.argv.slice(2);

(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader'] });
  const page = await browser.newPage();
  page.on('pageerror', error => console.error(error.message));
  await page.route('http://art.test/**', route => {
    const name = new URL(route.request().url()).pathname;
    route.fulfill({ path: name === '/' ? path.join(__dirname, 'symbols.html') : path.join(three, name.replace('/three/', '')) });
  });
  await page.goto('http://art.test/');
  await page.waitForFunction('window.ready', { timeout: 30000 });
  fs.mkdirSync(out, { recursive: true });
  for (const name of await page.evaluate('names')) {
    const data = await page.evaluate(symbol => shot(symbol), name);
    fs.writeFileSync(path.join(out, `${name}.png`), Buffer.from(data.split(',')[1], 'base64'));
  }

  await browser.close();
})();
