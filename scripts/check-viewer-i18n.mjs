#!/usr/bin/env node
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const repoRoot = path.resolve(__dirname, '..');
const webDir = path.join(repoRoot, 'ScreenTask', 'WebServer');

const i18nSource = fs.readFileSync(path.join(webDir, 'viewer-i18n.js'), 'utf8');
const sandbox = { window: {} };
sandbox.globalThis = sandbox;
vm.runInNewContext(i18nSource, sandbox, { filename: 'viewer-i18n.js' });
const i18n = sandbox.window.ScreenTaskI18n;
assert.ok(i18n, 'viewer-i18n.js must register window.ScreenTaskI18n');

const expectedLocales = ['en', 'ar', 'de', 'es', 'fr', 'zh-Hans', 'zh-Hant'];
assert.deepEqual(Array.from(i18n.SUPPORTED_CODES), expectedLocales, 'Supported locale list must match the 7 target languages');

const enStrings = i18n.LOCALES.en.strings;
const enKeys = Object.keys(enStrings).sort();
assert.ok(enKeys.length > 0, 'English viewer catalog must not be empty');

const placeholderRegex = /\{\{(\w+)\}\}/g;
const bidiControlRegex = /[\u061C\u200E\u200F\u202A-\u202E\u2066-\u2069]/;
function extractPlaceholders(text) {
  const matches = [...text.matchAll(placeholderRegex)].map((m) => m[1]);
  return [...new Set(matches)].sort();
}

for (const code of expectedLocales) {
  const locale = i18n.LOCALES[code];
  assert.ok(locale, `Missing locale entry: ${code}`);
  assert.ok(typeof locale.name === 'string' && locale.name.trim().length > 0, `Empty native name for ${code}`);
  assert.ok(!bidiControlRegex.test(locale.name), `Native name for ${code} contains a Unicode bidi control character`);
  assert.equal(locale.dir, code === 'ar' ? 'rtl' : 'ltr', `Unexpected text direction for ${code}`);

  const keys = Object.keys(locale.strings).sort();
  const missing = enKeys.filter((k) => !Object.prototype.hasOwnProperty.call(locale.strings, k));
  const extra = keys.filter((k) => !Object.prototype.hasOwnProperty.call(enStrings, k));

  assert.deepEqual(missing, [], `Locale '${code}' is missing keys: ${missing.join(', ')}`);
  assert.deepEqual(extra, [], `Locale '${code}' has extra keys: ${extra.join(', ')}`);

  for (const key of enKeys) {
    const val = locale.strings[key];
    assert.ok(typeof val === 'string' && val.trim().length > 0, `Empty string for ${code}.${key}`);
    assert.ok(!bidiControlRegex.test(val), `Locale '${code}.${key}' contains a Unicode bidi control character`);
    const enPh = extractPlaceholders(enStrings[key]);
    const locPh = extractPlaceholders(val);
    assert.deepEqual(
      locPh,
      enPh,
      `Placeholder mismatch in ${code}.${key}: expected [${enPh.join(', ')}], got [${locPh.join(', ')}]`
    );
  }
}

// Verify index.html references valid keys, lists all 7 locales, and loads viewer-i18n.js before viewer.js
const indexHtml = fs.readFileSync(path.join(webDir, 'index.html'), 'utf8');
const i18nScriptIdx = indexHtml.indexOf('<script src="/viewer-i18n.js"></script>');
const viewerScriptIdx = indexHtml.indexOf('<script src="/viewer.js"></script>');
assert.ok(i18nScriptIdx !== -1, 'index.html must load /viewer-i18n.js');
assert.ok(viewerScriptIdx !== -1, 'index.html must load /viewer.js');
assert.ok(i18nScriptIdx < viewerScriptIdx, '/viewer-i18n.js must load before /viewer.js');

const htmlKeyRegex = /data-i18n(?:-[a-z]+)?="([^"]+)"/g;
for (const match of indexHtml.matchAll(htmlKeyRegex)) {
  const key = match[1];
  assert.ok(
    Object.prototype.hasOwnProperty.call(enStrings, key),
    `index.html references unknown i18n key: '${key}'`
  );
}

const selectBlockMatch = indexHtml.match(/<select[^>]*id="langSelect"[^>]*>([\s\S]*?)<\/select>/);
assert.ok(selectBlockMatch, 'index.html must include <select id="langSelect">');
const optionValues = [...selectBlockMatch[1].matchAll(/<option\s+value="([^"]+)"/g)].map((m) => m[1]);
assert.deepEqual(optionValues, expectedLocales, '#langSelect options must match supported locales');

// Verify every literal t('...') call in viewer.js points to a real key
const viewerJs = fs.readFileSync(path.join(webDir, 'viewer.js'), 'utf8');
const jsKeyRegex = /\bt\(\s*['"]([A-Za-z0-9_]+)['"]/g;
const jsReferencedKeys = new Set();
for (const match of viewerJs.matchAll(jsKeyRegex)) {
  const key = match[1];
  jsReferencedKeys.add(key);
  assert.ok(
    Object.prototype.hasOwnProperty.call(enStrings, key),
    `viewer.js references unknown i18n key: '${key}'`
  );
}
assert.ok(jsReferencedKeys.size >= 15, `Expected viewer.js to use i18n keys, found only ${jsReferencedKeys.size}`);

// Functional checks on resolver & interpolation
assert.equal(i18n.resolveLanguage(['zh-CN']), 'zh-Hans');
assert.equal(i18n.resolveLanguage(['zh-SG']), 'zh-Hans');
assert.equal(i18n.resolveLanguage(['zh-TW']), 'zh-Hant');
assert.equal(i18n.resolveLanguage(['zh-HK']), 'zh-Hant');
assert.equal(i18n.resolveLanguage(['ar-EG']), 'ar');
assert.equal(i18n.resolveLanguage(['de-AT']), 'de');
assert.equal(i18n.resolveLanguage(['es-MX']), 'es');
assert.equal(i18n.resolveLanguage(['fr-CA']), 'fr');
assert.equal(i18n.resolveLanguage(['ja-JP']), 'en');

assert.deepEqual({ ...i18n.resolvePreferredLanguage('fr', ['ar-EG'], 'de') }, { code: 'fr', source: 'saved' });
assert.deepEqual({ ...i18n.resolvePreferredLanguage(null, ['ar-EG'], 'de') }, { code: 'ar', source: 'browser' });
assert.deepEqual({ ...i18n.resolvePreferredLanguage(null, ['ja-JP'], 'de') }, { code: 'de', source: 'host' });
assert.deepEqual({ ...i18n.resolvePreferredLanguage(null, ['ja-JP'], 'ja') }, { code: 'en', source: 'default' });

i18n.setLanguage('zh-Hans');
assert.equal(i18n.getDirection(), 'ltr');
assert.equal(i18n.t('toastZoomPercent', { percent: 200 }), '🔍 缩放 200%');

i18n.setLanguage('ar');
assert.equal(i18n.getDirection(), 'rtl');
assert.ok(i18n.t('pinErrorInvalid').includes('PIN'));

console.log(`[check-viewer-i18n] OK: ${expectedLocales.length} locales, ${enKeys.length} keys verified.`);
