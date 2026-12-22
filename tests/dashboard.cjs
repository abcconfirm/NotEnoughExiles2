// Run from the repository root with Node, playwright-core and Microsoft Edge installed.
// All network requests are intercepted. No game or overlay process is needed.
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { chromium } = require('playwright-core');

async function check(browser) {
  const page = await browser.newPage();
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  page.setDefaultTimeout(5000);
  const html = readFileSync('src/POE2Radar.Overlay/Web/DashboardHtml.cs', 'utf8')
    .split('"""')[1].replaceAll('__APPNAME__', 'POE2Radar');
  const rules = ['Waypoint', 'Abyss Crack', 'Ritual', 'Breach'].map(name => ({
    name, enabled: true, categories: ['Object'], match: [name], shape: 'Star', color: '#61d8bc', opacity: 1, size: 6
  }));
  const responses = {
    '/api/display-rules': { rules },
    '/api/icons': [],
    '/api/atlas': {
      nodes: { total: 3, hasContent: 3 },
      allTags: ['Corrupted Nexus', 'Breach', 'Ritual'].map(tag => ({ tag, count: 1 })),
      highlightTags: ['Breach'], navTags: ['Ritual'], arrowTags: ['Corrupted Nexus']
    },
    '/state': { buffs: { available: true, active: [{ key: 'grace_aura' }, { key: 'flask_effect_life' }] }, currencyExchange: {
      open: true, haveQty: 7,
      offered: [{ get: 3, give: 2, stock: 15, cum: 15 }],
      wanted: [{ get: 2, give: 1, stock: 20, cum: 20 }],
      guide: { bestRateText: '1.5', depth: 15, wantedBestRate: 2, wantedBestRateText: '2', wantedDepth: 20,
        fill: { avgRateText: '1.5', text: 'Spend 6 → get 9 · 1 left' },
        history: [{ atUtc: '2026-01-01T12:34:56Z', bestRateText: '1.5', depth: 15, fillStatus: 'partial' }] }
    } },
    '/api/settings': { guidance: { enabled: false, ritualCompletion: true, ritualApproach: true, bossDefeated: true, mapDone: true, ritualRange: true, ritualRangeMetres: 3, valuableDrops: true, lootMinEx: 30, voice: true, voiceVolume: 80 },
      character: { enabled: false, lowLife: true, lowLifePercent: 35, buffBar: false, buffExpiry: false, watchlist: ['onslaught'] }, groundItems: { categories: ['Abyss'] }, autoRadar: {} }
  };
  const posts = [];
  const log = Array.from({ length: 100 }, (_, i) => ({ sequence: i + 1, text: 'line ' + i }));
  const cursors = [];
  await page.addInitScript(() => Object.defineProperty(navigator, 'clipboard', {
    value: { writeText: async text => { window.copied = text; } }
  }));
  await page.route('**/*', route => {
    const path = new URL(route.request().url()).pathname;
    if (path === '/api/console') {
      const after = Number(new URL(route.request().url()).searchParams.get('after'));
      cursors.push(after);
      return route.fulfill({ json: log.filter(line => line.sequence > after) });
    }
    if (route.request().method() === 'POST') posts.push(path);
    if (path === '/') return route.fulfill({ contentType: 'text/html', body: html });
    return route.fulfill({ json: responses[path] || {} });
  });
  await page.goto('http://dashboard.test');
  await page.waitForSelector('.drrow');
  const tabs = await page.locator('.tab').all();
  assert.equal(tabs.length, 21);
  assert.deepEqual(cursors, []);
  for (const [width, height] of [[1440, 900], [1024, 900], [768, 900], [700, 500], [390, 900]]) {
    await page.setViewportSize({ width, height });
    for (const tab of tabs) {
      const id = await tab.getAttribute('data-tab');
      if (width <= 640) await page.selectOption('#mobileNav', id);
      else await tab.click();
      assert.equal(await page.locator('.view:visible').count(), 1);
      assert.equal(await page.locator('.tab.on').getAttribute('data-tab'), id);
      assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), id);
      assert(await page.locator('.view:visible').evaluate(v => v.scrollWidth <= v.clientWidth + 1), id);
      if (id === 'abyss') {
        assert.equal(await page.locator('.drrow:visible').count(), 1);
        assert(await page.isChecked('#lootToggle'));
      }
      if (id === 'exchange') {
        const card = await page.locator('#ceLive').innerText();
        assert.match(card, /Spend 6 .*get 9 .*1 left/);
        assert.match(card, /Wanted reverse .*not executable/);
        assert.match(card, /12:34:56/);
        assert.doesNotMatch(card, /profit|favorable|▲/i);
      }
      if (id === 'expedition') assert(await page.isVisible('#expStart'));
      if (id === 'guidance') assert(await page.isVisible('[data-gd="enabled"]'));
    }
  }
  // Feature list: a toggle drives the page's own switch, search finds single settings.
  await page.setViewportSize({ width: 1024, height: 700 });
  assert.equal(await page.locator('[data-master]:enabled').count(), 8);
  const box = page.getByLabel('Currency Exchange on or off');
  const sources = await page.locator('[data-master]').evaluateAll(els => els.map(el => document.querySelectorAll(el.dataset.master).length));
  assert(sources.every(n => n === 1));
  const masterSave = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST');
  await box.check();
  assert.equal((await masterSave).postDataJSON().currencyExchange.enabled, true);
  assert(await page.locator('[data-ce="enabled"]').isChecked());
  await page.click('[data-tab="monolith"]');
  await page.check('[data-mono="enabled"]');
  assert(await page.getByLabel('Monoliths on or off').isChecked());
  await page.keyboard.press('Control+f');
  await page.keyboard.type('voice volume');
  assert.deepEqual(await page.locator('.tab:visible').allInnerTexts(), ['Guidance']);
  assert.equal(await page.locator('#navList h2:visible').count(), 1);
  await page.keyboard.press('Enter');
  assert.match(await page.locator('.row.hit').innerText(), /Voice volume/);
  await page.fill('#navSearch', 'no such setting');
  assert(await page.isVisible('.navnone'));
  await page.focus('#navSearch');
  await page.keyboard.press('Escape');
  assert.equal(await page.locator('.tab:visible').count(), 21);
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  assert.equal(await page.locator('.tab.on').getAttribute('data-tab'), 'campaign');
  await page.setViewportSize({ width: 390, height: 900 });
  await page.selectOption('#mobileNav', 'atlas');
  const mode = page.locator('#atlasArrowMode');
  const arrow = tag => page.getByLabel('Arrow ' + tag, { exact: true });
  assert.equal(await mode.inputValue(), 'custom');
  assert(await arrow('Corrupted Nexus').isChecked());
  const modeSave = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST');
  await mode.selectOption('highlights');
  assert.deepEqual((await modeSave).postDataJSON(), { atlasArrowMode: 'highlights' });
  assert(await arrow('Breach').isChecked());
  assert(await arrow('Breach').isDisabled());
  assert(!await arrow('Ritual').isChecked());
  assert(!await arrow('Corrupted Nexus').isChecked());
  const rulesSave = page.waitForRequest(r => r.url().endsWith('/api/atlas-highlight'));
  await page.getByText('Corrupted Nexus', { exact: true }).click();
  assert(await arrow('Corrupted Nexus').isChecked());
  const targets = (await rulesSave).postDataJSON().rules;
  assert.deepEqual(targets.filter(t => t.arrow).map(t => t.tag), ['Corrupted Nexus']);
  assert.deepEqual(targets.filter(t => t.nav).map(t => t.tag), ['Ritual']);
  await mode.selectOption('off');
  assert.equal(await page.locator('.hlarw:checked').count(), 0);
  await mode.selectOption('custom');
  assert(await arrow('Corrupted Nexus').isChecked());
  assert(!await arrow('Breach').isChecked());
  await page.click('#atlasArrowClear');
  assert.equal(await page.locator('.hlarw:checked').count(), 0);
  await arrow('Breach').click();
  assert(await arrow('Breach').isChecked());
  assert.equal(await page.locator('.hltrk:checked').count(), 2);
  assert.equal(await page.locator('.hlnav:checked').count(), 1);
  await page.selectOption('#mobileNav', 'guidance');
  const guidanceSave = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST');
  await page.check('[data-gd="enabled"]');
  assert.deepEqual((await guidanceSave).postDataJSON().guidance, { enabled: true });
  for (const key of ['ritualCompletion', 'ritualApproach', 'bossDefeated', 'mapDone', 'ritualRange', 'valuableDrops', 'voice']) {
    const toggle = page.locator('[data-gd="' + key + '"]');
    assert(await toggle.isChecked());
    const saveCue = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST');
    await toggle.uncheck();
    assert.deepEqual((await saveCue).postDataJSON().guidance, { [key]: false });
  }
  assert.equal(await page.inputValue('[data-gd="lootMinEx"]'), '30');
  const saveMin = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST');
  await page.fill('[data-gd="lootMinEx"]', '50');
  await page.press('[data-gd="lootMinEx"]', 'Tab');
  assert.deepEqual((await saveMin).postDataJSON().guidance, { lootMinEx: 50 });
  assert.equal(await page.inputValue('[data-gd="ritualRangeMetres"]'), '3');
  const saveRange = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST');
  await page.fill('[data-gd="ritualRangeMetres"]', '3.5');
  await page.press('[data-gd="ritualRangeMetres"]', 'Tab');
  assert.deepEqual((await saveRange).postDataJSON().guidance, { ritualRangeMetres: 3.5 });
  const saveCharacter = async act => {
    const request = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST');
    await act();
    return (await request).postDataJSON().character;
  };
  for (const [key, on] of [['enabled', false], ['lowLife', true], ['buffBar', false], ['buffExpiry', false]]) {
    const toggle = page.locator('[data-ch="' + key + '"]');
    assert.equal(await toggle.isChecked(), on);
    assert.deepEqual(await saveCharacter(() => toggle.click()), { [key]: !on });
  }
  assert.equal(await page.inputValue('[data-ch="lowLifePercent"]'), '35');
  assert.deepEqual(await saveCharacter(async () => {
    await page.fill('[data-ch="lowLifePercent"]', '50');
    await page.press('[data-ch="lowLifePercent"]', 'Tab');
  }), { lowLifePercent: 50 });
  assert.deepEqual(await saveCharacter(() => page.getByLabel('Watch flask_effect_life', { exact: true }).click()),
    { watchlist: ['onslaught', 'flask_effect_life'] });
  assert.deepEqual(await page.locator('#chActive .chip').allInnerTexts(), ['grace_aura']);
  assert.deepEqual(await saveCharacter(() => page.getByLabel('Stop watching onslaught', { exact: true }).click()),
    { watchlist: ['flask_effect_life'] });
  responses['/state'] = { ...responses['/state'], buffs: { available: false, active: [] } };
  await page.waitForFunction(() => document.querySelector('#chStatus').textContent.startsWith('Not readable'));
  await page.selectOption('#mobileNav', 'ritual');
  assert.equal(await page.locator('#ritualBalance, #ritualRerollCost, #ritualRerolls, #ritualFinalPage, #ritualRewards, #ritualPlan, #ritualManual').count(), 0);
  assert.equal(await page.locator('[data-ra="enabled"]').count(), 1);
  assert(!posts.includes('/api/ritual/advice'));
  await page.click('.drcaret');
  const save = page.waitForRequest(r => r.url().endsWith('/api/display-rules') && r.method() === 'POST');
  await page.click('.dr-en');
  const posted = (await save).postDataJSON().rules;
  assert.deepEqual(posted.map(r => r.name), rules.map(r => r.name));
  assert.deepEqual(posted.map(r => r.enabled), [true, true, false, true]);
  await page.selectOption('#mobileNav', 'filters');
  await page.fill('#ruleSearch', 'breach');
  assert.equal(await page.locator('.drnm').innerText(), 'Breach');
  await page.selectOption('#mobileNav', 'console');
  const output = page.locator('#logLines');
  await page.waitForSelector('#logLines > :nth-child(100)');
  assert(await output.evaluate(el => el.scrollTop > 0 && el.scrollTop + el.clientHeight >= el.scrollHeight - 2));
  await output.evaluate(el => { el.scrollTop = 0; });
  log.push({ sequence: 101, error: true, text: '<img src=x>' });
  await page.waitForSelector('#logLines .error', { state: 'attached' });
  assert(cursors.includes(100));
  assert.equal(await output.locator('img').count(), 0);
  assert.equal(await output.evaluate(el => el.scrollTop), 0);
  await page.click('#logCopy');
  assert.match(await page.evaluate(() => window.copied), /line 99\n\[error\] <img src=x>\n$/);
  await page.click('#logClear');
  log.push({ sequence: 102, text: 'after clear' });
  await page.waitForFunction(() => document.querySelector('#logLines').textContent === 'after clear\n');
  await page.selectOption('#mobileNav', 'filters');
  const count = cursors.length;
  await page.waitForRequest(r => r.url().endsWith('/state'));
  assert.equal(cursors.length, count);
  assert.deepEqual(errors, []);
}

chromium.launch({ channel: 'msedge' }).then(async browser => {
  try { await check(browser); }
  finally { await browser.close(); }
});
