# Translating ScreenTask

ScreenTask supports multiple languages across the Windows desktop app and the embedded web viewer.

## Supported languages

| Code | Language | Direction |
| :--- | :--- | :--- |
| `en` | English (default) | LTR |
| `ar` | العربية | RTL |
| `de` | Deutsch | LTR |
| `es` | Español | LTR |
| `fr` | Français | LTR |
| `zh-Hans` | 简体中文 | LTR |
| `zh-Hant` | 繁體中文 | LTR |

## Where translations live

1. **Windows desktop UI:** `ScreenTask/Localization/Strings.<culture>.resx`
   - `Strings.resx` is the canonical English source.
   - `ScreenTask/Localization/StringKeys.cs` lists every desktop key constant.
   - `ScreenTask/Localization/LocalizationService.cs` registers supported languages and culture fallback rules.
2. **Web viewer UI:** `ScreenTask/WebServer/viewer-i18n.js`
   - Contains the `LOCALES` dictionary used by `index.html` and `viewer.js`.
   - `ScreenTask/WebServer/index.html` lists each language in `#langSelect`.

## How to add a new language

Use a valid BCP-47 culture tag such as `pt-BR`, `ja`, or `tr`.

1. Copy `ScreenTask/Localization/Strings.resx` to `ScreenTask/Localization/Strings.<tag>.resx`.
2. Translate every `<value>` entry in the new `.resx` file.
3. Keep all format placeholders (`{0}`, `{1}`, and so on) intact.
4. Register the new locale in `LocalizationService.SupportedLanguages` in `ScreenTask/Localization/LocalizationService.cs`.
5. Add the `<tag>` to `<SatelliteResourceLanguages>` in `ScreenTask/ScreenTask.csproj`.
6. Add the `<tag>` block (with `name`, `dir`, and all `strings` keys) to `LOCALES` in `ScreenTask/WebServer/viewer-i18n.js`.
7. Add an `<option value="<tag>">` entry to `#langSelect` in `ScreenTask/WebServer/index.html`.
8. Update the expected locale list in `ScreenTask.Tests/Core/LocalizationTests.cs`, `scripts/check-viewer-i18n.mjs`, and `.github/workflows/ci.yml`.

## Translation rules

- Keep brand names (`ScreenTask`, `GitHub`, `Windows`, `WASAPI`) and technical tokens (`FPS`, `PIN`, `QR`, `TCP`) consistent.
- Keep format placeholders unchanged (`{0}` in `.resx`, `{{name}}` in `viewer-i18n.js`).
- Do not insert Unicode bidi control characters such as U+2066 (LRI) or U+2069 (PDI) into `.resx` values. WinForms renders them as visible boxes. Write Latin names and numbers directly in the translated string.
- Keep menu mnemonics valid. In WinForms menu items, write a literal ampersand as `&&`.
- Keep feedback templates and diagnostic reports in English so maintainers can read issue reports.
- For right-to-left (RTL) languages, set `IsRtl = true` in `LocalizationService` and `dir: 'rtl'` in `viewer-i18n.js`. Video previews, QR codes, URLs, IP addresses, and logs stay left-to-right.

## Verify your translation

Run these checks before you open a pull request:

```bash
node -c ScreenTask/WebServer/viewer-i18n.js
node -c ScreenTask/WebServer/viewer.js
node scripts/check-viewer-i18n.mjs
dotnet format ScreenTask.sln --verify-no-changes
dotnet build ScreenTask.sln -c Release -warnaserror
dotnet test ScreenTask.sln -c Release
```

The automated tests check:

- Every desktop `.resx` file has exact key and `{0}` placeholder parity with `Strings.resx` and `StringKeys.cs`.
- Every locale in `viewer-i18n.js` has exact key and `{{placeholder}}` parity with English.
- Every `data-i18n*` attribute in `index.html` and every `t('...')` call in `viewer.js` exists.
- The standalone single-file `ScreenTask.exe --verify-i18n` bundles and loads all languages with zero external folders.
