// Собирает страницу мода (этап 17, 2026-12-23): web/index.html на английском и web/<код>/index.html на остальных языках.
// Запуск: node tools/build-web.mjs. Зависимостей нет. Тексты - в tools/web-strings.mjs, облик - в web/style.css.
//
// Страницы лежат в git, как у Kerb Navigator, и собираются заново при выкладке (.github/workflows/pages.yml):
// новый снимок в web/img/shots появится на странице, даже если сборщик на своей машине не запускали.
//
// Сборка падает, если у языков разный набор строк, ссылка внутри страниц ведёт в никуда или встретилось длинное тире.

import { existsSync, mkdirSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { LANGS, T } from './web-strings.mjs';

const repoDir = join(dirname(fileURLToPath(import.meta.url)), '..');
const root = join(repoDir, 'web');

const SITE = 'https://sergiuszpi.github.io/KerbIgni/';
const REPO = 'https://github.com/SergiuszPi/KerbIgni';
// Список выпусков, а не /releases/latest: пока выпуска нет, latest отвечает 404, а список открывается пустым.
const REL = REPO + '/releases';
const NAVIGATOR = 'https://sergiuszpi.github.io/KerbNavigator/';
const COFFEE = 'https://buymeacoffee.com/sergiuszpi';
// Кнопка «Оценить мод» (2026-12-30, просьба автора): своя форма на каждый язык страницы, как у Kerb Navigator. Их
// создаёт tools/site-review-forms.gs, отсюда адреса и номера поля версии. Форму мода не берём: она служебная, на
// английском, и посетитель видел в ней «web-ru».
const RATE_FORMS = {
  en: ['1FAIpQLSdYObzcmzhqI_5tD-M7OUgWvVTy9tTj6m472P25XGZ6YPZLgw', '1811397081'],
  ru: ['1FAIpQLSfT8lMhqeigdy4npvwgpUE7twr1FWpTU7VDLu90d9pDEITbPQ', '2100223175'],
  pl: ['1FAIpQLSdeSSnbdiYZ8t3Y7QKUgIlZCUK3kJifO1-Mrk3T2meDJ2LehQ', '1957813861'],
  de: ['1FAIpQLSczlZ3kmP9peSPmMxhrWZQz2tqjpxtF2UA6fwTWM6v8T21PgQ', '434710244'],
  fr: ['1FAIpQLSfHsZmPpYG4AfS4XSrLTset4SzuzFhTSwzkEQaDRmI00ftHlw', '232608122'],
  es: ['1FAIpQLSdnKOPw3wCdVxualbZinX5i8sIio5ULUySRcISWu2CFihZ6wg', '67834221'],
  it: ['1FAIpQLSeNsUj_OSACYqQqkUur6fc6WwXbNdev2l6L0VLW3PNpzw20Og', '402480697'],
  pt: ['1FAIpQLSdwrrpxG-p7fbnYj2esz1rV91ZvBejnULzle0ZC2KryQwkHmw', '1287030671'],
  ja: ['1FAIpQLSdeZgBiMQSpWXGauVWrebT20adODgBrVY3E5-pdahJY30451A', '1517253283'],
  zh: ['1FAIpQLSdO7axUPZ3nL46BHOwPlTHwWAjUJxv4YUcPPfMEOxNacwyilg', '210405565'],
};
const VERSION = readFileSync(join(repoDir, 'plugin', 'Directory.Build.props'), 'utf8').match(/<Version>([^<]+)<\/Version>/)[1];
const rateUrl = (code) => {
  const [form, versionEntry] = RATE_FORMS[code];
  return `https://docs.google.com/forms/d/e/${form}/viewform?usp=pp_url&entry.${versionEntry}=${VERSION}&hl=${code === 'zh' ? 'zh-CN' : code}`;
};

const MODS = [
  ['Kopernicus', 'https://github.com/Kopernicus/Kopernicus', 'nKop', true],
  ['ModuleManager', 'https://github.com/sarbian/ModuleManager', 'nMM', true],
  ['HarmonyKSP', 'https://github.com/KSPModdingLibs/HarmonyKSP', 'nHar', true],
  ['Deferred', 'https://github.com/LGhassen/Deferred', 'nDef', true],
  ['Scatterer', 'https://github.com/LGhassen/Scatterer', 'nSca', false],
  ['Breaking Ground', null, 'nBG', false],
];

// Порядок биомов - как на карте: от вулкана к ночной стороне. Второй столбец - на какой стороне биом, это цвет метки.
const BIOMES = [
  ['VolcanoCrater', 'day'], ['VolcanoSlopes', 'day'], ['LavaSeas', 'day'], ['ScorchedPlain', 'day'], ['GreatRift', 'belt'],
  ['MountainBelt', 'belt'], ['TwilightValleys', 'belt'], ['NightPlain', 'night'], ['FrozenLava', 'night'], ['OreCraters', 'night'],
];
const OBJECTS = [
  ['Boulder'], ['Slab'], ['Crystals'], ['Spire'], ['Fumarole'], ['Lava'], ['FreshBoulder', true], ['Ash', true],
];

// Снимки из игры: имя файла без расширения, порядок на странице. Каких файлов нет, тех на странице нет; без единого снимка
// нет и всего раздела. Подпись - T[язык].shots. Что должно быть на снимках - web/img/README.md.
const SHOTS = ['planet', 'volcano', 'lava-sea', 'eruption', 'wall', 'fumaroles', 'crystals', 'base', 'window', 'window-history',
  ...['atmo', 'surface', 'volcano', 'crystal', 'fountain', 'season'].map((s) => `window-planet-${s}`),
  ...['forecast', 'history', 'planet'].map((s) => `window-help-${s}`)];
const EXT = ['jpg', 'png', 'webp'];

const problems = [];
const shotsDir = join(root, 'img', 'shots');
const shotFiles = existsSync(shotsDir) ? readdirSync(shotsDir).filter((f) => !f.startsWith('.')) : [];
for (const f of shotFiles) {
  const known = [...SHOTS, 'hero'].some((s) => new RegExp(`^${s}(\\.[a-z]{2})?\\.(${EXT.join('|')})$`).test(f));
  if (!known) problems.push(`web/img/shots/${f}: такого имени сборщик не знает, снимок не попадёт на страницу`);
}

// Снимок со своим языком (window.ru.jpg) важнее общего (window.jpg).
function shot(name, code) {
  for (const base of [`${name}.${code}`, name]) {
    const file = EXT.map((e) => `${base}.${e}`).find((f) => shotFiles.includes(f));
    if (file) return `img/shots/${file}`;
  }
  return null;
}

// Размер картинки нужен в разметке, иначе страница прыгает при загрузке.
function size(path) {
  const b = readFileSync(join(root, path));
  if (b.readUInt32BE(0) === 0x89504e47) return [b.readUInt32BE(16), b.readUInt32BE(20)];
  if (b.toString('latin1', 8, 12) === 'WEBP') {
    const kind = b.toString('latin1', 12, 16);
    if (kind === 'VP8X') return [b.readUIntLE(24, 3) + 1, b.readUIntLE(27, 3) + 1];
    if (kind === 'VP8L') { const n = b.readUInt32LE(21); return [(n & 0x3fff) + 1, ((n >> 14) & 0x3fff) + 1]; }
    return [b.readUInt16LE(26) & 0x3fff, b.readUInt16LE(28) & 0x3fff];
  }
  for (let i = 2; i < b.length - 9;) {
    if (b[i] !== 0xff) { i++; continue; }
    const m = b[i + 1];
    if (m >= 0xc0 && m <= 0xcf && m !== 0xc4 && m !== 0xc8 && m !== 0xcc) return [b.readUInt16BE(i + 7), b.readUInt16BE(i + 5)];
    if (m === 0xff || (m >= 0xd0 && m <= 0xd9)) { i += m === 0xff ? 1 : 2; continue; }
    i += 2 + b.readUInt16BE(i + 2);
  }
  throw new Error(`${path}: не удалось узнать размер`);
}

// Названия из переводов мода: { 'en-us': { ключ: текст } }.
function gameNames() {
  const out = {};
  for (const file of ['Igni.cfg', 'IgniScan.cfg', 'IgniStory.cfg']) {
    let lang = null;
    for (const line of readFileSync(join(repoDir, 'mod', 'KerbIgni', 'Localization', file), 'utf8').split(/\r?\n/)) {
      const head = line.match(/^ {4}([a-z]{2}(?:-[a-z]{2})?)\s*$/);
      if (head) { lang = head[1]; continue; }
      const pair = line.match(/^\s*#LOC_KerbIgni_(\S+)\s*=\s*(.*?)\s*$/);
      if (lang && pair) (out[lang] ??= {})[pair[1]] = pair[2];
    }
  }
  return out;
}
const names = gameNames();
function game(L, key) {
  const v = names[L.game]?.[key];
  if (!v) problems.push(`${L.code}: в переводах мода нет ${key}`);
  return v ?? '';
}

function number(L, text) {
  const [whole, part] = String(text).split('.');
  const grouped = whole.replace(/\B(?=(\d{3})+$)/g, L.thousand);
  return part ? grouped + L.point + part : grouped;
}

// Жребий с постоянным зерном: иначе каждая сборка меняла бы рисунки на всех страницах.
function random(seed) {
  return () => {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

// Год Игни глазами сейсмографа: почти ровная линия и трое суток тряски. Рисунок условный, но доля сезона настоящая,
// 3 из 36,27 суток.
function seismogram() {
  const rnd = random(3627);
  const W = 1200, mid = 60, half = (W * 3) / 36.27 / 2;
  let d = '';
  for (let x = 0; x <= W;) {
    const off = Math.abs(x - W / 2) / half;
    const force = off < 1 ? 14 + 42 * Math.sqrt(1 - off * off) : 1.6 + 5 * Math.exp(-(off - 1) * 2.2);
    const y = mid + (rnd() * 2 - 1) * force;
    d += `${d ? 'L' : 'M'}${x.toFixed(1)} ${y.toFixed(1)}`;
    x += off < 1.3 ? 1.6 : 4;
  }
  return `<svg viewBox="0 0 ${W} 120" preserveAspectRatio="none" aria-hidden="true"><path d="${d}"/></svg>`;
}
const SEISMO = seismogram();

// Чёрная стена сбоку: 4 единицы рисунка - 1 км по горизонтали, всего 280 км. Склон вулкана, туча до 100 км, пояс с 240 км.
// Высота условная: в масштабе туча была бы тоньше волоса.
function wallProfile() {
  const rnd = random(100);
  const ground = 170;
  let puffs = '', embers = '';
  for (let row = 0; row < 5; row++) {
    for (let x = 40; x < 392; x += 9 + rnd() * 9) {
      const edge = Math.min(1, (400 - x) / 70);
      const top = (30 + 78 * Math.sqrt(edge)) * (1 - row * 0.2);
      const radius = (11 + rnd() * 13) * (0.55 + 0.45 * edge);
      const shade = ['#5a4d43', '#4a3f37', '#3b322b', '#2c2520', '#201a16'][row];
      puffs += `<circle cx="${Math.min(x, 400 - radius).toFixed(1)}" cy="${(ground - top + radius + rnd() * 10).toFixed(1)}" r="${radius.toFixed(1)}" fill="${shade}"/>`;
    }
  }
  for (let x = 70; x < 392; x += 14 + rnd() * 22) {
    embers += `<ellipse cx="${x.toFixed(1)}" cy="${ground}" rx="${(10 + rnd() * 16).toFixed(1)}" ry="${(5 + rnd() * 11).toFixed(1)}"/>`;
  }
  return `<svg viewBox="0 48 1120 132" aria-hidden="true">
      <defs><filter id="soft" x="-5%" y="-100%" width="110%" height="300%"><feGaussianBlur stdDeviation="4"/></filter><clipPath id="up"><path d="M0 0H1120V170H0z"/></clipPath></defs>
      <g clip-path="url(#up)">${puffs}<g fill="#ff5a1f" filter="url(#soft)">${embers}</g></g>
      <path d="M0 62L16 66 40 104 78 138 140 170H0z" fill="#7d6c58"/><path d="M0 64L15 68 26 88 34 92 44 112" fill="none" stroke="#ff5a1f" stroke-width="4" stroke-linejoin="round"/>
      <path d="M0 170H400v10H0z" fill="#ff5a1f"/><path d="M400 170H960v10H400z" fill="#6d5b1b"/><path d="M960 170h160v10H960z" fill="#9c9488"/>
    </svg>`;
}
const WALL = wallProfile();

const attr = (s) => s.replace(/"/g, '&quot;');

function page(L) {
  const t = T[L.code];
  const up = L.code === 'en' ? '' : '../';
  const n = (x) => number(L, x);
  const url = (code) => (code === 'en' ? up || './' : `${up}${code}/`);
  const abs = (code) => SITE + (code === 'en' ? '' : `${code}/`);
  const img = (path, alt, extra = '') => {
    const [w, h] = size(path);
    return `<img src="${up}${path}" width="${w}" height="${h}" alt="${attr(alt)}"${extra}>`;
  };
  const dot = L.code === 'ja' || L.code === 'zh' ? '。' : '.';
  const lazy = ' loading="lazy"';
  // У снимков окна, кроме прогноза, подпись - название вкладки из самого мода.
  const caption = (s) => {
    if (!s.startsWith('window-')) return t.shots[s];
    const tab = (p) => (p === 'help' ? t.shots.help : game(L, `Story_Tab${p[0].toUpperCase()}${p.slice(1)}`));
    return [t.shots.window, ...s.split('-').slice(1).map(tab)].join(' - ');
  };
  const hero = shot('hero', L.code);
  const shots = SHOTS.map((s) => [s, shot(s, L.code)]).filter(([, f]) => f);
  const legs = [['there', t.rThere, 8500], ['land', t.rLand, 1600], ['back', t.rBack, 5200]];
  const mod = ([name, link, key]) =>
    `          <li>${link ? `<a href="${link}">${name}</a>` : `<b>${name}</b>`} <span>${t[key]}</span></li>`;
  const languages = (indent) => LANGS.map((l) =>
    `${indent}<li><a href="${url(l.code)}" lang="${l.lang}" hreflang="${l.lang}"${l === L ? ' aria-current="page"' : ''}>${l.name}</a></li>`).join('\n');

  // 2026-12-30: Content-Security-Policy ниже - страница берёт только свои стили и картинки. Скриптов на ней нет: появится
  // скрипт или чужой ресурс - назвать его в политике, иначе браузер не пустит. style-src-attr - ради style="--dv:…".
  const html = `<!DOCTYPE html>
<html lang="${L.lang}">
<head>
<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'self'; style-src-attr 'unsafe-inline'; img-src 'self'; base-uri 'none'; form-action 'none'">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${t.title}</title>
<meta name="description" content="${attr(t.desc)}">
<meta name="theme-color" content="#000000">
<meta property="og:type" content="website">
<meta property="og:title" content="${attr(t.title)}">
<meta property="og:description" content="${attr(t.desc)}">
<meta property="og:url" content="${abs(L.code)}">
<meta property="og:image" content="${SITE}${hero ?? 'img/plume.jpg'}">
<meta name="twitter:card" content="summary_large_image">
<link rel="canonical" href="${abs(L.code)}">
${LANGS.map((l) => `<link rel="alternate" hreflang="${l.lang}" href="${abs(l.code)}">`).join('\n')}
<link rel="alternate" hreflang="x-default" href="${SITE}">
<link rel="icon" href="${up}img/icon.svg" type="image/svg+xml">
<link rel="stylesheet" href="${up}style.css">
</head>
<body id="top">
<a class="skip" href="#planet">${t.skip}</a>
<header class="top">
  <a class="brand" href="${url(L.code)}"><img src="${up}img/icon.svg" width="28" height="28" alt="">${t.name}</a>
  <nav>
    <a href="#planet">${t.navPlanet}</a>
    <a href="#season">${t.navSeason}</a>
    <a href="#study">${t.navStudy}</a>
    <a href="#route">${t.navRoute}</a>
    <a href="#install">${t.navInstall}</a>
  </nav>
  <div class="thanks">
    <a href="${rateUrl(L.code).replace(/&/g, '&amp;')}" title="${attr(t.rateBtn)}"><span aria-hidden="true">&#9733;</span> <b>${t.rateBtn}</b></a>
    <a href="${COFFEE}" title="${attr(t.navSupport)}"><span aria-hidden="true">&#9749;</span> <b>${t.navSupport}</b></a>
  </div>
  <details class="langs">
    <summary aria-label="${attr(t.langs)}: ${L.name}">${L.name}</summary>
    <ul>
${languages('      ')}
    </ul>
  </details>
</header>

<main>
  <section class="hero">
    <div class="sky">${img(hero ?? 'img/plume.jpg', hero ? t.shots.planet : '', ' fetchpriority="high"')}</div>
    <div class="wrap">
      <h1><span>${t.name}</span> ${t.tagline}</h1>
      <p class="lead">${t.lead}</p>
      <p class="buttons"><a class="btn" href="${REL}">${t.download}</a> <a class="more" href="${REPO}">${t.source}</a></p>
${hero ? '' : `      <p class="note">${t.render}</p>\n`}    </div>
  </section>

  <dl class="facts">
    <div><dt>${t.fYear}</dt><dd>${t.fYearV}</dd></div>
    <div><dt>${t.fRadius}</dt><dd>180 ${t.km}</dd></div>
    <div><dt>${t.fGravity}</dt><dd>${n('0.275')} g</dd></div>
    <div><dt>${t.fAir}</dt><dd>${t.fAirV}</dd></div>
    <div><dt>${t.fOre}</dt><dd>5-30 %</dd></div>
  </dl>

  <section class="planet" id="planet">
    <div class="wrap">
      <h2>${t.planetH}</h2>
      <p class="intro">${t.planetP}</p>
    </div>
    <figure class="map">
      ${img('img/map.jpg', t.mapAlt, lazy)}
      <div class="zones" aria-hidden="true"><i class="night"></i><i class="belt"></i><i class="day"></i><i class="belt"></i><i class="night"></i></div>
      <figcaption>${t.mapNote}</figcaption>
    </figure>
    <div class="wrap sides">
      <div class="day"><h3>${t.day}</h3><p>${t.dayP}</p></div>
      <div class="belt"><h3>${t.belt}</h3><p>${t.beltP}</p></div>
      <div class="night"><h3>${t.night}</h3><p>${t.nightP}</p></div>
    </div>
  </section>

  <section class="season" id="season">
    <div class="wrap">
      <h2>${t.seasonH}</h2>
      <p class="intro">${t.seasonP}</p>
    </div>
    <figure class="year">
      <p aria-hidden="true"><span>${t.yearQuiet}</span><b>${t.yearSeason}</b><span>${t.yearQuiet}</span></p>
      ${SEISMO}
      <figcaption>${t.yearNote}</figcaption>
    </figure>
    <div class="wrap split">
      <figure>
        ${img('img/plume-above.jpg', t.plumeAlt, lazy)}
      </figure>
      <dl class="points">
        <dt>${t.plumeH}</dt><dd>${t.plumeP}</dd>
        <dt>${t.bombsH}</dt><dd>${t.bombsP}</dd>
        <dt>${t.warnH}</dt><dd>${t.warnP}</dd>
        <dt>${t.safeH}</dt><dd>${t.safeP}</dd>
      </dl>
    </div>
  </section>

  <section class="wall" id="wall">
    <div class="wrap">
      <h2>${t.wallH}</h2>
      <p class="intro">${t.wallP}</p>
      <ol class="alarm">
        <li><h3>${t.w1h}</h3><p>${t.w1p}</p></li>
        <li><h3>${t.w2h}</h3><p>${t.w2p}</p></li>
        <li><h3>${t.w3h}</h3><p>${t.w3p}</p></li>
        <li><h3>${t.w4h}</h3><p>${t.w4p}</p></li>
      </ol>
      <figure class="front">
        ${img('img/wall-ground.jpg', t.wallPicAlt, lazy)}
        <img class="scared" src="${up}img/scared.svg" width="300" height="330" alt="" loading="lazy">
      </figure>
      <div class="reach" role="img" aria-label="${attr(t.wallAlt)}">
        <p class="safe">${t.dSafe}</p>
        ${WALL}
        <p class="to">${t.dWall}</p><p class="home">${t.dBelt}</p>
      </div>
    </div>
  </section>

  <section class="study" id="study">
    <div class="wrap">
      <h2>${t.studyH}</h2>
      <p class="intro">${t.studyP}</p>
      <div class="lists">
        <div>
          <h3>${t.biomesH}</h3>
          <ul class="biomes">
${BIOMES.map(([b, side]) => `            <li class="${side}">${game(L, `Biome_${b}`)}</li>`).join('\n')}
          </ul>
        </div>
        <div>
          <h3>${t.objectsH}</h3>
          <ul class="objects">
${OBJECTS.map(([o, season]) => `            <li>${game(L, `Scan_${o}Name`)}${season ? ` <em>${t.seasonOnly}</em>` : ''}</li>`).join('\n')}
          </ul>
          <p>${t.objectsP}</p>
        </div>
      </div>
      <p class="aside">${t.seasonSciP}</p>
      <div class="pair">
        <figure>${img('img/lava.jpg', t.lavaAlt, lazy)}<figcaption>${t.lavaNote}</figcaption></figure>
        <figure>${img('img/rocks.jpg', t.rocksAlt, lazy)}<figcaption>${t.rocksNote}</figcaption></figure>
      </div>
    </div>
  </section>
${shots.length ? `
  <section class="gallery" id="gallery">
    <div class="wrap">
      <h2>${t.galleryH}</h2>
      <div class="shots">
${shots.map(([s, f]) => `        <figure${s.startsWith('window') ? ' class="window"' : ''}><a href="${up}${f}">${img(f, caption(s), lazy)}</a><figcaption>${caption(s)}</figcaption></figure>`).join('\n')}
      </div>
    </div>
  </section>
` : ''}
  <section class="route" id="route">
    <div class="wrap">
      <h2>${t.routeH}</h2>
      <p class="intro">${t.routeP}</p>
      <ul class="legs">
${legs.map(([c, name, dv]) => `        <li class="${c}" style="--dv:${dv}"><b>${n(dv)} <small>${t.ms}</small></b> <span>${name}</span></li>`).join('\n')}
      </ul>
      <p class="total">${t.rTotal}: <b>${t.about} ${n(15300)} ${t.ms}</b></p>
      <div class="tips">
        <div><h3>${t.eveH}</h3><p>${t.eveP}</p></div>
        <div><h3>${t.oreH}</h3><p>${t.oreP}</p></div>
        <div><h3>${t.airH}</h3><p>${t.airP}</p></div>
      </div>
      <p class="kn"><span>${t.knP}</span> <a class="btn" href="${NAVIGATOR}${L.code === 'en' ? '' : `${L.code}/`}">${t.knBtn}</a></p>
    </div>
  </section>

  <section class="install" id="install">
    <div class="wrap two">
      <div>
        <h2>${t.needH}</h2>
        <p>${t.needP}</p>
        <h3>${t.must}</h3>
        <ul class="mods">
${MODS.filter((m) => m[3]).map(mod).join('\n')}
        </ul>
        <h3>${t.may}</h3>
        <ul class="mods">
${MODS.filter((m) => !m[3]).map(mod).join('\n')}
        </ul>
      </div>
      <div>
        <h2>${t.installH}</h2>
        <ol class="steps">
          <li>${t.i1}</li>
          <li>${t.i2}</li>
          <li>${t.i3}</li>
          <li>${t.i4}</li>
        </ol>
        <p class="remove">${t.removeP}</p>
        <p class="buttons"><a class="btn" href="${REL}">${t.download}</a></p>
      </div>
    </div>
  </section>

  <section class="support" id="support">
    <div class="wrap">
      <div>
        <h2>${t.supportH}</h2>
        <p>${t.supportP}</p>
      </div>
      <a class="btn coffee" href="${COFFEE}"><span aria-hidden="true">&#9749;</span> ${t.coffeeBtn}</a>
    </div>
  </section>
</main>

<a class="up" href="#top" aria-label="${attr(t.toTop)}" title="${attr(t.toTop)}">&#8593;</a>

<footer>
  <div class="wrap">
    <ul class="links">
      <li><a href="${REPO}">${t.source}</a></li>
      <li><a href="${REPO}/issues">${t.bugs}</a></li>
      <li><a href="${REPO}/blob/main/LICENSE">${t.license}</a></li>
      <li><a href="${NAVIGATOR}${L.code === 'en' ? '' : `${L.code}/`}">Kerb.Navigator</a></li>
    </ul>
    <ul class="links tongues">
${languages('      ')}
    </ul>
    <p>${t.legal}</p>
    <p>${t.privacy}</p>
  </div>
</footer>
</body>
</html>
`;
  return html.replaceAll('%REL%', REL).replace(/\{([\d.]+)\} ?/g, (all, x) => n(x) + (all.endsWith(' ') ? '\u00a0' : ''));
}

// Набор строк у всех языков должен совпадать с английским.
const keys = (o, prefix = '') => Object.entries(o).flatMap(([k, v]) => (typeof v === 'object' ? keys(v, `${prefix}${k}.`) : [prefix + k]));
const wanted = new Set(keys(T.en));
for (const L of LANGS) {
  const have = new Set(keys(T[L.code]));
  for (const k of wanted) if (!have.has(k)) problems.push(`${L.code}: нет строки ${k}`);
  for (const k of have) if (!wanted.has(k)) problems.push(`${L.code}: лишняя строка ${k}`);
}

const pages = new Map(LANGS.map((L) => [L.code === 'en' ? 'index.html' : `${L.code}/index.html`, page(L)]));
for (const [path, html] of pages) {
  mkdirSync(dirname(join(root, path)), { recursive: true });
  writeFileSync(join(root, path), html, 'utf8');
}

// Ссылки внутри страниц: файл должен лежать на диске, якорь - быть на той же странице.
for (const [path, html] of pages) {
  if (/\u2014|undefined|%REL%/.test(html)) problems.push(`${path}: длинное тире или пустая подстановка`);
  for (const [, link] of html.matchAll(/(?:href|src)="([^"]*)"/g)) {
    if (/^https?:/.test(link)) continue;
    if (link.startsWith('#')) {
      if (!html.includes(`id="${link.slice(1)}"`)) problems.push(`${path}: нет якоря ${link}`);
    } else {
      const file = join(root, dirname(path), link, /(^|\/)$|^\.\.?\/?$/.test(link) ? 'index.html' : '');
      if (!existsSync(file)) problems.push(`${path}: нет файла ${link}`);
    }
  }
}

console.log(`Страниц: ${pages.size}, снимков из игры: ${SHOTS.filter((s) => shot(s, 'en')).length} из ${SHOTS.length}`);
if (problems.length) {
  console.error(problems.join('\n'));
  process.exit(1);
}

// node tools/build-web.mjs --serve - посмотреть страницу у себя. С диска ссылки вида ru/ открывают папку, а не страницу.
if (process.argv.includes('--serve')) {
  const { createServer } = await import('node:http');
  const types = { html: 'text/html; charset=utf-8', css: 'text/css', svg: 'image/svg+xml', jpg: 'image/jpeg', png: 'image/png', webp: 'image/webp' };
  const port = 4180;
  createServer((req, res) => {
    let path = decodeURIComponent(new URL(req.url, 'http://x').pathname);
    if (path.endsWith('/')) path += 'index.html';
    const file = join(root, path);
    const type = types[path.split('.').pop()];
    if (!file.startsWith(root) || !type || !existsSync(file)) { res.writeHead(404).end('404'); return; }
    res.writeHead(200, { 'Content-Type': type, 'Cache-Control': 'no-store' }).end(readFileSync(file));
  }).listen(port, '127.0.0.1', () => console.log(`http://localhost:${port}/`));
}
