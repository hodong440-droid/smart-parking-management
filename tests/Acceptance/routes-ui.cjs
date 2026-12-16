// Test server with default demo seed. All GPS and routing responses are synthetic.
const { chromium } = require('playwright');
const assert = require('node:assert/strict');
const base = 'http://localhost:5177';
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
(async () => {
  const browser = await chromium.launch({ channel: 'msedge', headless: true });
  try {
    const p = await browser.newPage();
    p.setDefaultTimeout(6000);
    const errors = [];
    p.on('pageerror', (e) => errors.push(e.message));
    await p.addInitScript(() => {
      Object.defineProperty(navigator, 'geolocation', {
        value: {
          getCurrentPosition(ok, fail) {
            if (window.deny) fail({ code: 1 });
            else ok({ coords: { latitude: 18.6681, longitude: 105.6805, accuracy: 12 } });
          },
        },
      });
    });
    let scenario = 'ok',
      calls = [];
    await p.route('**/*', async (r) => {
      const url = r.request().url();
      if (!url.startsWith(base + '/')) return r.abort();
      if (!url.endsWith('/Booking/Estimate')) return r.continue();
      const { lotId, demo } = r.request().postDataJSON();
      const mode = scenario;
      if (!demo) calls.push(lotId);
      if (!demo && mode === 'offline') return r.abort();
      if (!demo && mode === 'slow') await sleep(450);
      if (!demo && mode === 'bad') return r.fulfill({ json: { minutes: 20 } });
      const json = { meters: 1200, seconds: 720, minutes: 17, open: true, demo };
      if (!demo && mode === 'edge')
        Object.assign(
          json,
          lotId === 1
            ? { meters: 5000, seconds: 900, minutes: 20 }
            : lotId === 2
              ? { meters: 5001, minutes: 0 }
              : { seconds: 901, minutes: 0 },
        );
      if (!demo && mode === 'close') json.open = false;
      await r.fulfill({ json }).catch(() => {});
    });
    const buttons = p.locator('#results .btn-primary');
    for (const [width, height] of [
      [360, 800],
      [390, 844],
      [1440, 900],
      [720, 450],
    ]) {
      await p.setViewportSize({ width, height });
      await p.goto(base);
      await p.waitForFunction(() => document.querySelectorAll('#results .btn-primary').length === 3);
      const bottom = await buttons
        .first()
        .evaluate((el) => Math.ceil(el.getBoundingClientRect().bottom));
      console.log(width, 'button bottom', bottom, 'scroll px', Math.max(0, bottom - height));
      assert.ok(await p.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1));
      if (width === 360 || width === 390) assert.ok(bottom <= height);
      await p.focus('#search');
      await p.keyboard.press('Tab');
      assert.equal(await p.evaluate(() => document.activeElement.id), 'order');
      await buttons.first().focus();
      await p.keyboard.press('Enter');
      await p.waitForSelector('#action-panel[open]');
      await p.keyboard.press('Escape');
      await p.waitForSelector('#action-panel', { state: 'hidden' });
      await p.waitForFunction(() => document.activeElement.matches('#results .btn-primary'));
    }
    await p.setViewportSize({ width: 1440, height: 900 });
    await p.goto(base);
    await p.waitForSelector('.map-notice:visible');
    await p.waitForFunction(() => document.querySelectorAll('#results .btn-primary').length === 3);
    const contrast = await p.evaluate(() => {
      const lum = (color) => {
        const [r, g, b] = color
          .match(/[0-9]+/g)
          .map(Number)
          .map((v) => v / 255)
          .map((v) => (v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4));
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
      };
      return ['#gps', '#results .btn-primary', '.sp-status', '#source'].map((selector) => {
        let el = document.querySelector(selector);
        const fg = lum(getComputedStyle(el).color);
        while (getComputedStyle(el).backgroundColor === 'rgba(0, 0, 0, 0)') el = el.parentElement;
        const bg = lum(getComputedStyle(el).backgroundColor);
        return Number(((Math.max(fg, bg) + 0.05) / (Math.min(fg, bg) + 0.05)).toFixed(2));
      });
    });
    console.log('contrast', contrast);
    assert.ok(contrast.every((v) => v >= 4.5));
    assert.equal(await p.locator('#source[role=status][aria-atomic=true]').count(), 1);
    await p.evaluate(() => (window.deny = true));
    await p.click('#gps');
    assert.match(await p.innerText('#source'), /chặn/);
    await p.fill('#search', 'zzzzz');
    assert.equal(await p.innerText('#resultCount'), '0');
    await p.fill('#search', '');
    assert.equal(await buttons.count(), 0);
    console.log('PASS GPS denied, missing tiles, keyboard and search');
    await p.evaluate(() => (window.deny = false));
    for (const name of ['edge', 'close', 'offline', 'bad']) {
      scenario = name;
      calls = [];
      await p.click('#gps');
      await p.waitForFunction(() => !document.querySelector('#results').innerText.includes('Đang tính'));
      assert.equal(calls.length, 3);
      assert.match(
        await p.innerText('#source'),
        name === 'edge' ? /Có thể giữ tại 1 bãi/ : /Chưa có bãi/,
      );
      assert.equal(await buttons.count(), name === 'edge' ? 1 : 0, name);
      if (name === 'edge') assert.match(await p.innerText('#lot-1'), /Giữ 20 phút/);
      if (name === 'close') assert.match(await p.innerText('#results'), /Sắp dừng/);
      if (name === 'offline') assert.match(await p.innerText('#results'), /kết nối/);
      console.log('PASS', name);
    }
    scenario = 'slow';
    calls = [];
    await p.click('#gps');
    await p.waitForTimeout(100);
    await p.click('#demo');
    await sleep(600);
    assert.equal(calls.length, 1);
    assert.equal(await buttons.count(), 3);
    assert.match(await p.innerText('#source'), /Mô phỏng/);
    await p.goto(base + '/Home/Map');
    await p.waitForSelector('#mapUnavailable:visible');
    await p.fill('#mapSearchInput', 'Vinh');
    await p.press('#mapSearchInput', 'Enter');
    await p.getByText(/Chưa tra được địa điểm/).waitFor();
    const local = p.locator('#searchResultsList button').first();
    await local.click();
    await p.getByText(/Chưa có lộ trình/).waitFor();
    assert.equal(await p.locator('button:has-text("Giữ một suất")').count(), 0);
    await p.getByRole('button', { name: 'Đóng hướng dẫn' }).click();
    assert.equal(await p.isVisible('#directionsCard'), false);
    console.log('PASS map local results, external search and route unavailable');
    assert.deepEqual(errors, []);
    console.log('PASS stale route ignored');
  } finally {
    await browser.close();
  }
})().catch((e) => {
  console.error(e.stack.slice(0, 430));
  process.exitCode = 1;
});
