// Run from the repository root with Node, playwright-core and Microsoft Edge installed.
// All network requests are intercepted. No game or overlay process is needed.
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { chromium } = require('playwright-core');

async function check(browser) {
  const page = await browser.newPage({ deviceScaleFactor: 1.5 });
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  page.setDefaultTimeout(5000);
  const html = readFileSync('src/NotEnoughExiles2.Overlay/Web/DashboardHtml.cs', 'utf8')
    .split('"""')[1].replaceAll('__APPNAME__', 'NotEnoughExiles2');
  const rules = ['Waypoint', 'Abyss Crack', 'Ritual', 'Breach'].map(name => ({
    name, enabled: true, categories: ['Object'], match: [name], shape: 'Star', color: '#61d8bc', opacity: 1, size: 6
  }));
  const farm = { sampled: true, collectedEx: 15, unpriced: 2, kills: { total: 6, normal: 3, magic: 2, rare: 1, unique: 0 } };
  const map = { name: 'Ravine', code: 'MapRavine', level: 65, durationMs: 60000, value: '40ex', farm, bagReady: true };
  const totals = { ...farm, kills: 6, maps: 1, sampledMaps: 1, perMap: 15, perHour: 900, bestName: map.name, bestEx: 15 };
  const responses = {
    '/api/grind': { overallMs: 60000, mapMs: 60000, visitedMaps: 1, active: map, maps: [map], totalLoot: '40ex',
      session: totals, historyStats: totals, history: [
        { ...map, name: '<img src=x>', groundEx: 40, startedUtc: '2026-01-01T10:00:00Z' },
        { ...map, farm: { ...farm, collectedEx: 35 }, groundEx: 50, startedUtc: '2026-01-01T09:00:00Z' }] },
    '/api/display-rules': { rules },
    '/api/waystone-ratings': {
      colors: { Dangerous: '#FF7777', Annoying: '#FFB555', Good: '#78DF97', Great: '#71DEFF' },
      mods: [{ id: 'MapPlayerRecoveryRate1', stats: ['map_player_life_and_es_recovery_speed_+%_final'], ratings: ['Dangerous'] },
        { id: 'TowerRitualChanceForNoCost', stats: ['map_ritual_offered_rewards_from_rerolls_have_permyriad_chance_to_cost_no_tribute'], ratings: ['Great'] }]
    },
    '/api/nav': { areaHash: 42, selected: [{ id: 'e:1', slot: 0 }], order: ['e:1'], colors: ['#33e566'],
      targets: [{ id: 'e:1', name: 'Ritual altar', isEntity: true }, { id: 't:door', name: 'Boss entrance' },
        { id: 't:waypoint', name: 'Waypoint' }] },
    '/api/icons': [
      { name: 'Star', viewBox: '0 0 20 20', paths: ['M10 0L13 7L20 10L13 13L10 20L7 13L0 10L7 7Z'] },
      { name: 'Diamond', viewBox: '0 0 20 20', paths: ['M10 0L20 10L10 20L0 10Z'] }
    ],
    '/api/expedition': { settings: { enabled: true, warnKeys: ['fire'], calculateHotkey: 'F4', goal: 'Current',
        remnantWeights: { loot: { multiplier: 2, increase: 0.5 } } },
      runeNames: ['Opulent', 'Power'], monoliths: [{ x: 5, y: 7, name: '<b>Reward</b>', ex: 45 }],
      dangerCatalog: [{ key: 'fire', label: 'Immune to Fire' }, { key: 'cold', label: 'Immune to Cold' }],
      upsideCatalog: [{ key: 'loot', label: 'Chest drops', defMult: 1, defInc: 0.1 }] },
    '/api/crux-plan': { open: true, unreachable: 1, stops: [
      { order: 1, group: 1, maps: ['Epitaph'], total: 1 },
      { order: 2, group: 2, maps: ['Marrow <img>', 'Forge'], total: 3 },
      { order: 3, group: 2, maps: [], total: 3 }] },
    '/api/landmarks': { entries: [{ area: '*', source: 'user', label: 'Waypoint', pattern: 'Terrain/Features/Waypoint/Entrance' }] },
    '/entities': [],
    '/api/tiles': { tiles: [] },
    '/api/atlas': {
      nodes: { total: 3, hasContent: 3 },
      allCities: [
        { tag: 'All Cities', count: 6, remaining: 3 },
        { tag: 'Faridun City (biome)', count: 2, remaining: 0 },
        { tag: 'Ezomyte City (biome)', count: 1, remaining: 1 },
        { tag: 'Vaal City (biome)', count: 3, remaining: 2 }
      ],
      allMaps: [{ tag: 'Vaal City', count: 1 }],
      allTags: ['Corrupted Nexus', 'Breach', 'Ritual'].map(tag => ({ tag, count: 1 })),
      highlightTags: ['Breach'], navTags: ['Ritual'], arrowTags: ['Corrupted Nexus']
    },
    '/state': { inGame: true, areaName: 'The Lost Towers', areaCode: 'Demo', areaLevel: 80,
      hpPct: 89, manaPct: 53, esPct: 74, entityCount: 312, poiCount: 9, counts: { Monster: 84 }, landmarkCount: 4, buffs: { available: true, active: [{ key: 'grace_aura' }, { key: 'flask_effect_life' }] }, currencyExchange: {
      open: true, haveQty: 7,
      offered: [{ get: 3, give: 2, stock: 15, cum: 15 }],
      wanted: [{ get: 2, give: 1, stock: 20, cum: 20 }],
      guide: { bestRateText: '1.5', depth: 15, wantedBestRate: 2, wantedBestRateText: '2', wantedDepth: 20,
        fill: { avgRateText: '1.5', text: 'Spend 6 → get 9 · 1 left' },
        history: [{ atUtc: '2026-01-01T12:34:56Z', bestRateText: '1.5', depth: 15, fillStatus: 'partial' }] }
    } },
    '/api/settings': { showTerrain: true, showPlayerBlip: true, hideJunk: true, showPath: true, guiOpenAtStart: true, fpsCap: 60,
      terrain: { interiorColor: '#507aa1', interiorOpacity: 0.35, edgeColor: '#aad0d5', edgeOpacity: 0.9 },
      ritualAdvisor: { enabled: true, reserveTribute: 700, minValuePerTributeEx: 0.02, minUniqueEx: 150, minValueEx: 20, valuableMinEx: 100 },
      itemHighlight: { rules: [{ name: 'Rings', enabled: true, scope: 'Both', badge: 'Ring', color: '#ffc58c' }] },
      stashValue: { highlightMinEx: 77, enabled: true },
      waystoneAnalyzer: { profiles: [{ name: 'High tier maps', kind: 'Waystone', minTier: 14, enabled: true }] },
      atlasGroups: [{ name: 'Towers', color: '#7ed9b3', maps: ['The Lost Towers'] }],
      guidance: { enabled: false, ritualCompletion: true, ritualApproach: true, bossDefeated: true, mapDone: true, ritualRange: true, ritualRangeMetres: 3, spiritGuide: true, valuableDrops: true, lootMinEx: 30, voice: true, voiceVolume: 80 },
      character: { enabled: false, lowLife: true, lowLifePercent: 35, buffBar: false, buffExpiry: false, watchlist: ['onslaught'] }, groundItems: { categories: ['Abyss', 'Currency', 'Uniques'], uniqueMinEx: 150, currencyMinEx: 10, otherMinEx: 20, highlightMinEx: 100, enabled: true }, autoRadar: { enabled: true, ritualGrind: true } }
  };
  let search = { revision: 0, open: false, query: '' };
  const maps = [
    { gridX: -1, gridY: 2, name: 'Sun <img> Temple', tags: ['Breach & Ritual'], city: 'Vaal City', hops: 1 },
    { gridX: 4, gridY: 6, name: 'Sun Temple', tags: ['Breach'], hops: 3 },
    { gridX: 9, gridY: 9, name: 'Sun Temple', tags: ['Breach'], hops: null }
  ];
  const posts = [], grindActions = [];
  const log = Array.from({ length: 100 }, (_, i) => ({ sequence: i + 1, text: 'line ' + i }));
  const cursors = [];
  await page.addInitScript(() => Object.defineProperty(navigator, 'clipboard', {
    value: { writeText: async text => { window.copied = text; } }
  }));
  let offline = false;
  await page.route('**/*', route => {
    const path = new URL(route.request().url()).pathname;
    if (offline && path === '/state') return route.abort();
    if (path === '/api/update' && route.request().method() === 'POST')
      Object.assign(responses['/api/version'], { installing: true, canInstall: false });
    if (path === '/api/nav' && route.request().method() === 'POST') {
      const nav = responses[path], command = route.request().postDataJSON();
      nav.selected = command.clear ? [] : [...nav.selected, { id: command.toggle, slot: nav.selected.length }];
      nav.order = nav.selected.map(t => t.id);
      nav.colors = ['#33e566', '#ff8c19'].slice(0, nav.order.length);
    }
    if (path === '/api/atlas' && new URL(route.request().url()).searchParams.has('search')) {
      const after = new URL(route.request().url()).searchParams.get('after');
      return route.fulfill({ json: +after === search.revision ? {} : search });
    }
    if (path === '/api/atlas-search') {
      const input = route.request().postDataJSON();
      search = { revision: search.revision + 1, open: true, ready: true, gridX: -1, gridY: 2, ...input, rows: input.query ? maps : [] };
    }
    if (path === '/api/grind' && route.request().method() === 'POST') {
      const action = route.request().postDataJSON().action;
      grindActions.push(action);
      if (action === 'clearHistory') responses[path].history = [];
    }
    if (path === '/api/expedition/settings') {
      const exp = responses['/api/expedition'];
      exp.settings = route.request().postDataJSON();
      return route.fulfill({ json: { ok: true, settings: exp.settings } });
    }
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
  await page.waitForSelector('#drAdd:enabled', { state: 'attached' });
  assert.equal(await page.locator('.tab.on').getAttribute('data-tab'), 'settings');
  const section = name => page.locator('.subnav').getByRole('button', { name, exact: true }).click();
  const fit = async id => {
    const overflow = await page.evaluate(() => {
      const view = document.querySelector('.view:not([hidden])');
      const nodes = [document.documentElement, document.body, view, ...view.querySelectorAll('div, button, label, span')];
      return nodes.filter(el => el.clientWidth && el.scrollWidth > el.clientWidth + 1 && getComputedStyle(el).overflowX !== 'auto')
        .map(el => [el.id || el.className || el.tagName, el.scrollWidth, el.clientWidth]);
    });
    assert.deepEqual(overflow, [], id + ' at ' + page.viewportSize().width);
  };
  const tabs = await page.locator('.tab').all();
  assert.equal(tabs.length, 21);
  assert.deepEqual(cursors, []);
  for (const [width, height] of [[1440, 900], [1100, 760], [1024, 900], [768, 900], [700, 500], [390, 900], [320, 560]]) {
    await page.setViewportSize({ width, height });
    for (const tab of tabs) {
      const id = await tab.getAttribute('data-tab');
      if (width <= 640) await page.selectOption('#mobileNav', id);
      else await tab.click();
      assert.equal(await page.locator('.view:visible').count(), 1);
      assert.equal(await page.locator('.tab.on').getAttribute('data-tab'), id);
      assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), id);
      assert(await page.locator('.view:visible').evaluate(v => v.scrollWidth <= v.clientWidth + 1), id);
      await fit(id);
      for (const button of await page.locator('.subnav button').all()) {
        await button.click();
        await fit(id + '/' + await button.innerText());
        assert(await page.locator('.view:visible .group:visible').count() > 0);
      }
      if (id === 'abyss') {
        assert.equal(await page.locator('.drrow:visible').count(), 1);
        await section('Overview');
        assert(await page.isChecked('#lootToggle'));
      }
      if (id === 'exchange') {
        const card = await page.locator('#ceLive').innerText();
        assert.match(card, /Spend 6 .*get 9 .*1 left/);
        assert.match(card, /Wanted reverse .*not executable/);
        assert.match(card, /12:34:56/);
        assert.doesNotMatch(card, /profit|favorable|▲/i);
      }
      if (id === 'expedition') {
        await section('Planner');
        assert(await page.isVisible('#expStart'));
      }
      if (id === 'guidance') {
        await section('Prompts');
        assert(await page.isVisible('[data-gd="enabled"]'));
      }
    }
  }
  // Feature list: a toggle drives the page's own switch, search finds single settings.
  await page.setViewportSize({ width: 1024, height: 700 });
  await page.click('[data-tab="expedition"]');
  await section('Planner');
  const goal = page.getByLabel('Rune goal');
  assert.equal(await goal.inputValue(), 'Current');
  assert(await goal.locator('[value="BestRunes"]').isDisabled());
  assert(await goal.locator('[value="FewestRunes"]').isDisabled());
  assert.match(await page.innerText('#expGoalHint'), /Grand Expedition/);
  assert.match(await page.innerText('#expValues'), /<b>Reward<\/b> .*45.0 ex/);
  assert.equal(await page.locator('#expValues b').count(), 0);
  responses['/api/expedition'].hasRuneSites = true;
  responses['/api/expedition'].hasSpread = true;
  await page.waitForSelector('[value="BestRunes"]:enabled', { state: 'attached' });
  const expSave = async action => {
    const saved = page.waitForResponse(r => r.url().endsWith('/api/expedition/settings'));
    await action();
    return (await saved).request().postDataJSON();
  };
  assert.equal((await expSave(() => goal.selectOption('BestRunes'))).goal, 'BestRunes');
  const start = page.waitForRequest(r => r.url().endsWith('/api/expedition/action'));
  await page.getByRole('button', { name: 'Start search', exact: true }).click();
  assert.equal((await start).postDataJSON().action, 'start');
  await section('Weights');
  const rune = page.locator('[data-rune="Opulent"]');
  assert.equal(await rune.inputValue(), '1');
  const changeRune = value => expSave(async () => { await rune.fill(value); await rune.blur(); });
  assert.deepEqual((await changeRune('0')).runeMultipliers, { Opulent: 0 });
  assert.deepEqual((await changeRune('7')).runeMultipliers, { Opulent: 5 });
  assert.deepEqual((await expSave(() => page.click('#expRuneReset'))).runeMultipliers, {});
  assert.equal(await rune.inputValue(), '1');
  await section('Planner');
  assert((await expSave(() => page.check('[data-exp="pricesOnly"]'))).pricesOnly);
  await page.waitForSelector('#expStart:disabled');
  assert(await goal.isDisabled());
  assert(await page.isVisible('#expValues'));
  await expSave(() => page.uncheck('[data-exp="pricesOnly"]'));
  responses['/api/expedition'].monoliths = [];
  await page.waitForSelector('[value="MostMoney"]:disabled', { state: 'attached' });
  assert.match(await page.innerText('#expGoalHint'), /priced monolith/);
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
  await page.fill('#navSearch', 'Faridun City');
  await page.keyboard.press('Enter');
  await page.waitForSelector('#cityHint');
  assert.equal(await page.locator('.hlrow').count(), 4);
  assert.equal(await page.locator('[data-tag="Faridun City (biome)"] .amono').innerText(), '0/2');
  await page.click('[data-group="all"]');
  await page.fill('#navSearch', 'no such setting');
  assert(await page.isVisible('.navnone'));
  await page.focus('#navSearch');
  await page.keyboard.press('Escape');
  assert.equal(await page.locator('.tab:visible').count(), 21);
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  assert.equal(await page.locator('.tab.on').getAttribute('data-tab'), 'campaign');
  await page.setViewportSize({ width: 390, height: 900 });
  await page.selectOption('#mobileNav', 'atlas');
  const find = page.getByLabel('Find a map');
  assert.match(await page.innerText('#atlasFindStatus'), /Open the Atlas/);
  const searchPost = () => page.waitForRequest(r => r.url().endsWith('/api/atlas-search') && r.method() === 'POST');
  const query = searchPost();
  await find.fill('sun bre');
  assert.deepEqual((await query).postDataJSON(), { query: 'sun bre' });
  await page.waitForSelector('#atlasMatches [aria-pressed=true][data-x="-1"]');
  assert.match(await page.innerText('#atlasMatches'), /Sun <img> Temple.*Breach & Ritual · Vaal City.*1 map.*3 maps.*Unreachable/s);
  assert.equal(await page.locator('#atlasMatches img').count(), 0);
  await fit('atlas search');
  const pin = searchPost();
  await page.click('#atlasMatches [data-x="4"]');
  assert.deepEqual((await pin).postDataJSON(), { query: 'sun bre', gridX: 4, gridY: 6 });
  await page.waitForSelector('#atlasMatches [aria-pressed=true][data-x="4"]');
  const escape = searchPost();
  await find.press('Escape');
  assert.deepEqual((await escape).postDataJSON(), { query: '' });
  assert.equal(await find.inputValue(), '');
  assert.equal(await page.locator('#atlasMatches button').count(), 0);
  await find.fill('sun');
  await page.waitForSelector('#atlasMatches button');
  const clearMap = searchPost();
  await page.click('#atlasFindClear');
  assert.deepEqual((await clearMap).postDataJSON(), { query: '' });
  assert.equal(await find.inputValue(), '');
  await find.fill('sun');
  await page.waitForSelector('#atlasMatches button');
  search = { revision: search.revision + 1, open: true, ready: true, query: '', rows: [] };
  await page.waitForFunction(() => !document.querySelector('#atlasFind').value);
  assert.equal(await page.locator('#atlasMatches button').count(), 0);
  assert(!posts.includes('/api/atlas-highlight'));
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
  await page.fill('#atlasHlFilter', '4 tablet slots');
  assert.equal(await page.locator('.hlrow').count(), 4);
  await page.getByLabel('Highlight All Cities', {exact:true}).click();
  await page.getByLabel('Route Faridun City (biome)', {exact:true}).click();
  await page.fill('#atlasHlFilter', 'vaal city');
  const citiesSave = page.waitForRequest(r => r.url().endsWith('/api/atlas-highlight'));
  await arrow('Vaal City (biome)').click();
  assert(!await arrow('Vaal City').isChecked());
  const cities = (await citiesSave).postDataJSON().rules;
  assert(cities.some(r => r.tag === 'All Cities' && r.track && !r.nav && !r.arrow));
  assert(cities.some(r => r.tag === 'Faridun City (biome)' && !r.track && r.nav));
  assert(cities.some(r => r.tag === 'Vaal City (biome)' && !r.track && r.arrow));
  assert(!cities.some(r => r.tag === 'Vaal City'));
  responses['/api/atlas'].nodes.resolved = false;
  await page.click('#atlasRefresh');
  await page.waitForFunction(() => document.querySelector('#atlasStatus').textContent.includes('Reading map names'));
  assert.equal(await page.locator('[data-tag="Vaal City (biome)"] .amono').innerText(), '\u2014');
  responses['/api/atlas'].nodes.resolved = true;
  await page.selectOption('#mobileNav', 'guidance');
  const guidanceSave = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST');
  await page.check('[data-gd="enabled"]');
  assert.deepEqual((await guidanceSave).postDataJSON().guidance, { enabled: true });
  for (const key of ['ritualCompletion', 'ritualApproach', 'bossDefeated', 'mapDone', 'ritualRange', 'spiritGuide', 'valuableDrops', 'voice']) {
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
  await section('Character');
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
  assert.equal(await page.locator('#cruxStops .row').count(), 0);
  const cruxSave = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST');
  await page.locator('[data-set="atlasCruxGrinder"]').evaluate(el => el.click());
  assert.equal((await cruxSave).postDataJSON().atlasCruxGrinder, true);
  await page.waitForSelector('#cruxStops .row');
  assert.equal(await page.innerText('#cruxStatus'), 'Best now: 1 Crux in 1 map · All 3 in 3 maps · 1 not reachable yet');
  assert.match(await page.innerText('#cruxStops'), /Marrow <img> → Forge[^]*Connected to 2[^]*Ready/);
  await fit('Crux grinder');
  await section('Rules');
  await page.click('.drcaret');
  await fit('Ritual rule');
  assert.equal(await page.locator('.drord:visible').count(), 0);
  const save = page.waitForRequest(r => r.url().endsWith('/api/display-rules') && r.method() === 'POST');
  await page.click('.dr-en');
  const posted = (await save).postDataJSON().rules;
  assert.deepEqual(posted.map(r => r.name), rules.map(r => r.name));
  assert.deepEqual(posted.map(r => r.enabled), [true, true, false, true]);
  assert.deepEqual(posted, rules.map(r => r.name === 'Ritual' ? { ...r, enabled: false } : r));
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
  await page.click('#stats');
  assert.equal(await page.textContent('#hpNum'), '89%');
  await page.waitForSelector('#grindHistory .gn');
  assert.match(await page.innerText('#grindSummary'), /15ex · 2 unpriced/);
  assert.match(await page.innerText('#grindMaps'), /Ground 40ex/);
  assert.match(await page.innerText('#grindMaps'), /6 kills · N 3 .* R 1/);
  assert.match(await page.innerText('#grindHistoryStats'), /900ex/);
  assert.equal(await page.locator('#grindHistory img').count(), 0);
  assert.equal(await page.locator('#grindHistory .gn').first().innerText(), '<img src=x>');
  await page.selectOption('#grindOrder', 'value');
  assert.equal(await page.locator('#grindHistory .gn').first().innerText(), 'Ravine');
  await page.click('#grindCard summary');
  assert.equal(await page.inputValue('#grindPosition'), 'BottomLeft');
  const saveGrind = async change => {
    const req = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST' && r.postDataJSON().grind);
    await change();
    return (await req).postDataJSON().grind;
  };
  assert.equal((await saveGrind(() => page.selectOption('#grindPosition', 'AboveExperience'))).position, 'AboveExperience');
  assert.equal((await saveGrind(() => page.selectOption('#grindUnit', 'Chaos'))).unit, 'Chaos');
  assert((await saveGrind(() => page.check('#grindFields [value="rare"]'))).fields.includes('rare'));
  await page.fill('#grindCurrencies', 'Divine Orb, Chaos Orb, Exalted Orb, extra');
  const config = await saveGrind(() => page.locator('#grindCurrencies').blur());
  assert.deepEqual(config.currencies, ['Divine Orb', 'Chaos Orb', 'Exalted Orb']);
  assert.equal(config.unit, 'Chaos');
  assert(await page.locator('#session').evaluate(el => el.scrollWidth <= el.clientWidth + 1));
  await page.click('#grindClear');
  await page.click('#grindCancel');
  assert.deepEqual(grindActions, []);
  await page.click('#grindClear');
  assert.deepEqual(grindActions, []);
  await page.click('#grindClear');
  await page.waitForSelector('#grindHistory', { state: 'hidden' });
  assert.deepEqual(grindActions, ['clearHistory']);
  await page.click('#grindReset');
  await page.waitForRequest(r => r.url().endsWith('/api/grind') && r.method() === 'GET');
  assert.deepEqual(grindActions, ['clearHistory', 'reset']);
  await page.keyboard.press('Escape');
  assert(!await page.isVisible('#session'));
  await page.keyboard.press('Control+f');
  await page.keyboard.type('route targets');
  await page.keyboard.press('Enter');
  await page.waitForSelector('#routeList [aria-pressed=true]');
  assert.equal(await page.locator('#routeList b').first().innerText(), '1');
  await page.fill('#routeSearch', 'boss');
  assert.equal(await page.locator('#routeList button').count(), 1);
  const postNav = () => page.waitForRequest(r => r.url().endsWith('/api/nav') && r.method() === 'POST');
  const target = postNav();
  await page.click('#routeList button');
  assert.deepEqual((await target).postDataJSON(), { toggle: 't:door', areaHash: 42 });
  const clear = postNav();
  await page.click('#routeClear');
  assert.deepEqual((await clear).postDataJSON(), { clear: true, areaHash: 42 });
  await page.waitForSelector('#routeClear:disabled');
  offline = true;
  await page.waitForFunction(() => document.querySelector('#connTxt').textContent === 'Offline');
  assert.equal(await page.locator('#routeList button').count(), 0);
  assert.equal(await page.textContent('#areaChip'), '');
  offline = false;
  await page.waitForSelector('#routeList button');
  await page.selectOption('#mobileNav', 'value');
  await section('Waystones & tablets');
  await page.click('#waRatings summary');
  await page.waitForSelector('#waResults select');
  await fit('Mod ratings');
  await page.fill('#waSearch', 'recovery speed');
  assert.equal(await page.locator('#waResults select').count(), 1);
  assert.match(await page.innerText('#waResults'), /Dangerous/);
  const ratingPost = () => page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST' && r.postDataJSON().waystoneAnalyzer);
  const changed = ratingPost();
  await page.selectOption('#waResults select', 'Neutral');
  assert.deepEqual((await changed).postDataJSON().waystoneAnalyzer.ratings.mods, { MapPlayerRecoveryRate1: 'Neutral' });
  await page.locator('[data-rating="Great"]').evaluate(el => { el.value = '#123456'; el.dispatchEvent(new Event('change')); });
  await page.click('#waExport');
  const shared = await page.inputValue('#waJson');
  assert.deepEqual(JSON.parse(shared).colors, { Great: '#123456' });
  for (const bad of ['{', 'null', '{"mods":[],"colors":{}}', '{"mods":{"bad":"Good"},"colors":{}}',
    '{"mods":{"MapPlayerRecoveryRate1":"bogus"},"colors":{}}', '{"mods":{},"colors":{"Good":"<img>"}}', shared + ' '.repeat(262145)]) {
    await page.locator('#waJson').evaluate((el, text) => el.value = text, bad);
    await page.click('#waImport');
    assert.match(await page.innerText('#waStatus'), /No changes made/);
    assert.equal(await page.inputValue('#waResults select'), 'Neutral');
  }
  await page.click('#waReset');
  assert.equal(await page.inputValue('#waResults select'), 'Default');
  assert.equal(await page.inputValue('[data-rating="Great"]'), '#71deff');
  await page.fill('#waJson', shared);
  const imported = ratingPost();
  await page.click('#waImport');
  const analyzer = (await imported).postDataJSON().waystoneAnalyzer;
  assert.deepEqual(analyzer.ratings, JSON.parse(shared));
  assert.equal(analyzer.profiles[0].name, 'High tier maps');
  await page.selectOption('#mobileNav', 'stash');
  const stashSave = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST' && r.postDataJSON().stashValue);
  await page.check('[data-sv="highlightAtDivine"]');
  assert.deepEqual((await stashSave).postDataJSON().stashValue, { highlightMinEx: 77, enabled: true, highlightAtDivine: true });
  await page.selectOption('#mobileNav', 'value');
  await section('Ground loot');
  const goldSave = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST' && r.postDataJSON().groundItems);
  await page.check('[data-gi="highlightAtDivine"]');
  const gold = (await goldSave).postDataJSON().groundItems;
  assert.equal(gold.highlightAtDivine, true);
  assert.equal(gold.highlightMinEx, 100);
  const price = page.waitForRequest(r => r.url().endsWith('/api/settings') && r.method() === 'POST');
  await page.click('[data-gicat="Ritual"]');
  assert.deepEqual((await price).postDataJSON().groundItems.categories, ['Uniques', 'Currency', 'Abyss', 'Ritual']);
  await page.selectOption('#mobileNav', 'filters');
  await page.click('#drPick');
  await page.waitForSelector('#pickPop .pickempty');
  await page.keyboard.press('Escape');
  assert(!await page.isVisible('#pickPop'));
  await page.locator('.drrow').first().locator('.drcaret').click();
  await page.locator('.iconpick:visible').first().click();
  const markerSave = page.waitForRequest(r => r.url().endsWith('/api/display-rules') && r.method() === 'POST');
  await page.click('[data-n="Diamond"]');
  assert.equal((await markerSave).postDataJSON().rules[0].shape, 'Diamond');
  assert(!await page.isVisible('#updateBanner'));
  const version = responses['/api/version'] = {
    current: '1.0.0', latest: 'v2.0.0', updateAvailable: true, canInstall: false, url: 'https://example.test/releases'
  };
  await page.waitForSelector('#updateBanner');
  assert.match(await page.textContent('#updateMsg'), /Update v2\.0\.0 available/);
  assert.equal(await page.getAttribute('#updateDownload', 'href'), version.url);
  assert(!await page.isVisible('#updateNow'));
  version.canInstall = true;
  const request = page.waitForRequest(r => r.url().endsWith('/api/update?version=v2.0.0') && r.method() === 'POST');
  await page.click('#updateNow');
  assert.equal((await request).headers()['content-type'], 'application/json');
  await page.getByText('Downloading...', { exact: true }).waitFor();
  assert(!await page.isVisible('#updateNow'));
  Object.assign(version, { installing: false, failed: true, canInstall: true });
  await page.waitForSelector('#updateNow:enabled');
  assert.match(await page.textContent('#updateMsg'), /Update failed/);
  await page.selectOption('#mobileNav', 'expedition');
  await section('Weights');
  const goalSave = page.waitForRequest(r => r.url().endsWith('/api/expedition/settings') && r.method() === 'POST');
  await page.click('#expGoals [data-expgoal="Currency"]');
  const goalPosted = (await goalSave).postDataJSON();
  assert.equal(goalPosted.chestCurrencyWeight, 8);
  assert.deepEqual(goalPosted.remnantWeights, responses['/api/expedition'].settings.remnantWeights);
  assert(await page.locator('#expGoals [data-expgoal="Currency"]').evaluate(b => b.classList.contains('on')));
  assert(!await page.isVisible('#expGoalCustom'));
  assert.deepEqual(errors, []);
}

chromium.launch({ channel: 'msedge' }).then(async browser => {
  try { await check(browser); }
  finally { await browser.close(); }
});
