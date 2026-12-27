using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ScreenTask.Localization;
using Xunit;

namespace ScreenTask.Tests.Core
{
    public class LocalizationTests
    {
        private static readonly Regex FormatPlaceholderRegex = new(@"\{(\d+)(?:[:][^}]*)?\}", RegexOptions.Compiled);
        private static readonly Regex BidiControlRegex = new(@"[\u061C\u200E\u200F\u202A-\u202E\u2066-\u2069]", RegexOptions.Compiled);

        [Fact]
        public void SupportedLanguages_IncludesAllSevenTargetLocales()
        {
            var codes = LocalizationService.SupportedLanguages.Select(l => l.Code).ToList();

            Assert.Equal(new[] { "en", "ar", "de", "es", "fr", "zh-Hans", "zh-Hant" }, codes);
            Assert.All(LocalizationService.SupportedLanguages, l => Assert.False(string.IsNullOrWhiteSpace(l.NativeName)));
        }

        [Theory]
        [InlineData("auto", "en-US", "en")]
        [InlineData("auto", "ar-EG", "ar")]
        [InlineData("auto", "ar-SA", "ar")]
        [InlineData("auto", "de-DE", "de")]
        [InlineData("auto", "de-AT", "de")]
        [InlineData("auto", "es-ES", "es")]
        [InlineData("auto", "es-MX", "es")]
        [InlineData("auto", "fr-FR", "fr")]
        [InlineData("auto", "fr-CA", "fr")]
        [InlineData("auto", "zh-CN", "zh-Hans")]
        [InlineData("auto", "zh-SG", "zh-Hans")]
        [InlineData("auto", "zh-Hans", "zh-Hans")]
        [InlineData("auto", "zh-TW", "zh-Hant")]
        [InlineData("auto", "zh-HK", "zh-Hant")]
        [InlineData("auto", "zh-MO", "zh-Hant")]
        [InlineData("auto", "zh-Hant", "zh-Hant")]
        [InlineData("auto", "ja-JP", "en")]
        [InlineData("zh-Hans", "en-US", "zh-Hans")]
        [InlineData("zh-Hant", "en-US", "zh-Hant")]
        [InlineData("ar", "en-US", "ar")]
        [InlineData("de", "en-US", "de")]
        [InlineData("es", "en-US", "es")]
        [InlineData("fr", "en-US", "fr")]
        [InlineData("en", "ar-EG", "en")]
        [InlineData("xx-UNKNOWN", "en-US", "en")]
        [InlineData("", "de-DE", "de")]
        public void ResolveSupportedCultureName_MapsRegionalAndFallbackCultures(
            string requested,
            string systemCultureName,
            string expected)
        {
            var systemCulture = CultureInfo.GetCultureInfo(systemCultureName);
            string resolved = LocalizationService.ResolveSupportedCultureName(requested, systemCulture);

            Assert.Equal(expected, resolved);
        }

        [Fact]
        public void ResolveSupportedCultureName_AutoUsesInitialSystemCultureNotOverriddenThreadCulture()
        {
            var prevThread = System.Threading.Thread.CurrentThread.CurrentUICulture;
            var prevDefault = CultureInfo.DefaultThreadCurrentUICulture;
            try
            {
                string baselineAuto = LocalizationService.ResolveSupportedCultureName(LocalizationService.AutoLanguageCode);
                string explicitOther = baselineAuto == "fr" ? "de" : "fr";

                LocalizationService.ApplyCulture(explicitOther);
                Assert.Equal(explicitOther, LocalizationService.CurrentLanguageCode);

                // Switching back to "auto" must resolve against the initial OS UI culture, not the active override
                string afterSwitchBack = LocalizationService.ResolveSupportedCultureName(LocalizationService.AutoLanguageCode);
                Assert.Equal(baselineAuto, afterSwitchBack);
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentUICulture = prevThread;
                CultureInfo.DefaultThreadCurrentUICulture = prevDefault;
            }
        }

        [Theory]
        [InlineData("ar", true)]
        [InlineData("en", false)]
        [InlineData("de", false)]
        [InlineData("es", false)]
        [InlineData("fr", false)]
        [InlineData("zh-Hans", false)]
        [InlineData("zh-Hant", false)]
        public void IsRightToLeft_MatchesExpectedDirection(string code, bool expectedRtl)
        {
            Assert.Equal(expectedRtl, LocalizationService.IsRightToLeft(CultureInfo.GetCultureInfo(code)));
        }

        [Fact]
        public void ResourceManager_LoadsLocalizedStringsForEverySupportedLocale()
        {
            string englishBroadcast = LocalizationService.Get(StringKeys.TabBroadcast, CultureInfo.GetCultureInfo("en"));
            Assert.Equal("Broadcast", englishBroadcast);

            foreach (var lang in LocalizationService.SupportedLanguages.Where(l => l.Code != "en"))
            {
                string localized = LocalizationService.Get(StringKeys.TabBroadcast, CultureInfo.GetCultureInfo(lang.Code));
                Assert.False(string.IsNullOrWhiteSpace(localized), $"Empty TabBroadcast for {lang.Code}");
                Assert.NotEqual(englishBroadcast, localized);
            }
        }

        [Fact]
        public void VerifyBundledLocales_SucceedsForAllSupportedCultures()
        {
            var errors = LocalizationService.VerifyBundledLocales();
            Assert.Empty(errors);
        }

        [Fact]
        public void BuildSelectorOptions_IncludesAutoFollowedByAllSevenNativeNames()
        {
            var options = LocalizationService.BuildSelectorOptions(CultureInfo.GetCultureInfo("en"));
            Assert.Equal(8, options.Count);
            Assert.Equal(LocalizationService.AutoLanguageCode, options[0].Code);
            Assert.Equal("Auto (System)", options[0].NativeName);
            Assert.Equal(
                new[] { "en", "ar", "de", "es", "fr", "zh-Hans", "zh-Hant" },
                options.Skip(1).Select(o => o.Code).ToArray());
        }

        [Fact]
        public void ResxCatalogs_HaveExactKeyAndPlaceholderParityWithStringKeys()
        {
            string localizationDir = FindLocalizationDirectory();
            string basePath = Path.Combine(localizationDir, "Strings.resx");
            Assert.True(File.Exists(basePath), $"Canonical English resx not found at {basePath}");

            var baseEntries = LoadResxEntries(basePath);
            Assert.NotEmpty(baseEntries);

            var codeKeys = typeof(StringKeys)
                .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string))
                .Select(f => (string)f.GetRawConstantValue()!)
                .ToHashSet(StringComparer.Ordinal);

            var missingInResx = codeKeys.Except(baseEntries.Keys).OrderBy(k => k).ToList();
            var unusedInCode = baseEntries.Keys.Except(codeKeys).OrderBy(k => k).ToList();
            Assert.Empty(missingInResx);
            Assert.Empty(unusedInCode);

            foreach (var entry in baseEntries)
            {
                Assert.False(string.IsNullOrWhiteSpace(entry.Value), $"Empty English value for key '{entry.Key}'");
                AssertNoBidiControlCharacters("en", entry.Key, entry.Value);
            }

            foreach (var lang in LocalizationService.SupportedLanguages.Where(l => l.Code != "en"))
            {
                string localePath = Path.Combine(localizationDir, $"Strings.{lang.Code}.resx");
                Assert.True(File.Exists(localePath), $"Missing resx file: {localePath}");

                var localeEntries = LoadResxEntries(localePath);
                var missingKeys = baseEntries.Keys.Except(localeEntries.Keys).OrderBy(k => k).ToList();
                var extraKeys = localeEntries.Keys.Except(baseEntries.Keys).OrderBy(k => k).ToList();

                Assert.True(missingKeys.Count == 0, $"Locale '{lang.Code}' is missing keys: {string.Join(", ", missingKeys)}");
                Assert.True(extraKeys.Count == 0, $"Locale '{lang.Code}' has extra keys: {string.Join(", ", extraKeys)}");

                foreach (var kv in baseEntries)
                {
                    string translated = localeEntries[kv.Key];
                    Assert.False(string.IsNullOrWhiteSpace(translated), $"Locale '{lang.Code}' has empty value for '{kv.Key}'");
                    AssertNoBidiControlCharacters(lang.Code, kv.Key, translated);

                    var expectedPlaceholders = ExtractPlaceholderIndices(kv.Value);
                    var actualPlaceholders = ExtractPlaceholderIndices(translated);
                    Assert.True(
                        expectedPlaceholders.SequenceEqual(actualPlaceholders),
                        $"Placeholder mismatch in '{lang.Code}' for key '{kv.Key}': expected [{string.Join(",", expectedPlaceholders)}], got [{string.Join(",", actualPlaceholders)}]");
                }
            }
        }

        private static void AssertNoBidiControlCharacters(string localeCode, string key, string value)
        {
            var match = BidiControlRegex.Match(value);
            if (match.Success)
            {
                Assert.Fail($"Locale '{localeCode}' key '{key}' contains Unicode bidi control character U+{(int)match.Value[0]:X4}, which WinForms renders as a visible box.");
            }
        }

        private static string FindLocalizationDirectory()
        {
            string? dir = AppContext.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                string candidate = Path.Combine(dir, "ScreenTask", "Localization");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }

                dir = Directory.GetParent(dir)?.FullName;
            }

            throw new DirectoryNotFoundException("Could not locate ScreenTask/Localization directory.");
        }

        private static Dictionary<string, string> LoadResxEntries(string path)
        {
            var doc = XDocument.Load(path);
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var data in doc.Descendants("data"))
            {
                string? name = data.Attribute("name")?.Value;
                string? value = data.Element("value")?.Value;
                if (!string.IsNullOrEmpty(name))
                {
                    Assert.False(map.ContainsKey(name), $"Duplicate key '{name}' in {Path.GetFileName(path)}");
                    map[name] = value ?? string.Empty;
                }
            }
            return map;
        }

        private static List<string> ExtractPlaceholderIndices(string text)
        {
            return FormatPlaceholderRegex.Matches(text)
                .Select(m => m.Groups[1].Value)
                .Distinct()
                .OrderBy(v => v, StringComparer.Ordinal)
                .ToList();
        }
    }
}
