using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Resources;
using System.Threading;
using System.Windows.Forms;

namespace ScreenTask.Localization
{
    public sealed record LanguageOption(string Code, string NativeName, bool IsRtl)
    {
        public override string ToString() => NativeName;
    }

    public static class LocalizationService
    {
        public const string AutoLanguageCode = "auto";
        public const string DefaultLanguageCode = "en";

        // Capture the OS user UI culture before ApplyCulture mutates thread defaults,
        // so switching back to "auto" accurately compares against the system language.
        private static readonly CultureInfo InitialSystemUICulture = CultureInfo.CurrentUICulture;

        private static readonly ResourceManager ResourceManager = new(
            "ScreenTask.Localization.Strings",
            typeof(LocalizationService).Assembly);

        public static IReadOnlyList<LanguageOption> SupportedLanguages { get; } = new[]
        {
            new LanguageOption("en", "English", false),
            new LanguageOption("ar", "العربية", true),
            new LanguageOption("de", "Deutsch", false),
            new LanguageOption("es", "Español", false),
            new LanguageOption("fr", "Français", false),
            new LanguageOption("zh-Hans", "简体中文", false),
            new LanguageOption("zh-Hant", "繁體中文", false)
        };

        public static string CurrentLanguageCode => ResolveSupportedCultureName(CultureInfo.CurrentUICulture.Name, CultureInfo.CurrentUICulture);

        public static string Get(string key, CultureInfo? culture = null)
        {
            var effectiveCulture = culture ?? CultureInfo.CurrentUICulture;
            return ResourceManager.GetString(key, effectiveCulture)
                ?? ResourceManager.GetString(key, CultureInfo.InvariantCulture)
                ?? key;
        }

        public static string Format(string key, params object[] args)
        {
            return Format(CultureInfo.CurrentUICulture, key, args);
        }

        public static string Format(CultureInfo culture, string key, params object[] args)
        {
            string template = Get(key, culture);
            try
            {
                return string.Format(culture, template, args);
            }
            catch (FormatException)
            {
                return template;
            }
        }

        public static string ResolveSupportedCultureName(string? requestedCulture, CultureInfo? systemCulture = null)
        {
            string? candidate = string.IsNullOrWhiteSpace(requestedCulture)
                ? AutoLanguageCode
                : requestedCulture.Trim();

            if (candidate.Equals(AutoLanguageCode, StringComparison.OrdinalIgnoreCase))
            {
                return MatchCulture(systemCulture ?? InitialSystemUICulture);
            }

            try
            {
                var explicitCulture = CultureInfo.GetCultureInfo(candidate);
                return MatchCulture(explicitCulture);
            }
            catch (CultureNotFoundException)
            {
                return DefaultLanguageCode;
            }
        }

        public static CultureInfo ApplyCulture(string? requestedCulture, CultureInfo? systemCulture = null)
        {
            string resolvedCode = ResolveSupportedCultureName(requestedCulture, systemCulture);
            var culture = CultureInfo.GetCultureInfo(resolvedCode);
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            Thread.CurrentThread.CurrentUICulture = culture;
            return culture;
        }

        public static bool IsRightToLeft(CultureInfo? culture = null)
        {
            var effective = culture ?? CultureInfo.CurrentUICulture;
            string code = ResolveSupportedCultureName(effective.Name, effective);
            return SupportedLanguages.FirstOrDefault(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase))?.IsRtl ?? false;
        }

        public static void ApplyFormDirection(Form form, params Control[] ltrControls)
        {
            ArgumentNullException.ThrowIfNull(form);

            bool isRtl = IsRightToLeft();
            form.RightToLeft = isRtl ? RightToLeft.Yes : RightToLeft.No;
            form.RightToLeftLayout = isRtl;

            var ltrSet = new HashSet<Control>(ltrControls.Where(c => c != null));
            ApplyNestedDirection(form, isRtl, ltrSet);

            foreach (var control in ltrSet)
            {
                control.RightToLeft = RightToLeft.No;
            }
        }

        private static void ApplyNestedDirection(Control parent, bool isRtl, HashSet<Control> ltrSet)
        {
            foreach (Control child in parent.Controls)
            {
                if (ltrSet.Contains(child))
                {
                    child.RightToLeft = RightToLeft.No;
                    continue;
                }

                if (child is TabControl tabControl)
                {
                    tabControl.RightToLeftLayout = isRtl;
                }
                else if (child is ListView listView)
                {
                    listView.RightToLeftLayout = isRtl;
                }

                if (child.HasChildren)
                {
                    ApplyNestedDirection(child, isRtl, ltrSet);
                }
            }
        }

        public static IReadOnlyList<LanguageOption> BuildSelectorOptions(CultureInfo? culture = null)
        {
            var options = new List<LanguageOption>(SupportedLanguages.Count + 1)
            {
                new LanguageOption(AutoLanguageCode, Get(StringKeys.LanguageAutoSystem, culture), false)
            };
            options.AddRange(SupportedLanguages);
            return options;
        }

        public static IReadOnlyList<string> VerifyBundledLocales()
        {
            var errors = new List<string>();
            string englishSample = Get(StringKeys.TabBroadcast, CultureInfo.GetCultureInfo(DefaultLanguageCode));
            string englishStart = Get(StringKeys.BtnStartBroadcast, CultureInfo.GetCultureInfo(DefaultLanguageCode));
            if (string.IsNullOrWhiteSpace(englishSample) || englishSample == StringKeys.TabBroadcast)
            {
                errors.Add("Neutral English resource failed to load.");
                return errors;
            }

            foreach (var lang in SupportedLanguages)
            {
                if (lang.Code == DefaultLanguageCode)
                {
                    continue;
                }

                var culture = CultureInfo.GetCultureInfo(lang.Code);
                string sample = Get(StringKeys.TabBroadcast, culture);
                string start = Get(StringKeys.BtnStartBroadcast, culture);
                if (string.IsNullOrWhiteSpace(sample) || sample == StringKeys.TabBroadcast || sample == englishSample)
                {
                    errors.Add($"Bundled satellite resource for '{lang.Code}' did not resolve TabBroadcast (got '{sample}').");
                }
                if (string.IsNullOrWhiteSpace(start) || start == StringKeys.BtnStartBroadcast || start == englishStart)
                {
                    errors.Add($"Bundled satellite resource for '{lang.Code}' did not resolve BtnStartBroadcast (got '{start}').");
                }
            }

            return errors;
        }

        private static string MatchCulture(CultureInfo? culture)
        {
            if (culture == null || string.IsNullOrEmpty(culture.Name))
            {
                return DefaultLanguageCode;
            }

            var current = culture;
            while (!string.IsNullOrEmpty(current.Name))
            {
                var exact = SupportedLanguages.FirstOrDefault(l =>
                    l.Code.Equals(current.Name, StringComparison.OrdinalIgnoreCase));
                if (exact != null)
                {
                    return exact.Code;
                }

                current = current.Parent;
            }

            if (culture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase))
            {
                string name = culture.Name;
                if (name.Contains("Hant", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith("-TW", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith("-HK", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith("-MO", StringComparison.OrdinalIgnoreCase))
                {
                    return "zh-Hant";
                }

                return "zh-Hans";
            }

            var twoLetter = SupportedLanguages.FirstOrDefault(l =>
                l.Code.Equals(culture.TwoLetterISOLanguageName, StringComparison.OrdinalIgnoreCase));
            return twoLetter?.Code ?? DefaultLanguageCode;
        }
    }
}
