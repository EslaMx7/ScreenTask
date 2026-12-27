using System;
using System.IO;
using System.Xml.Serialization;
using ScreenTask.Localization;

namespace ScreenTask
{
    [Serializable]
    public class AppSettings
    {
        public string IP { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 7070;
        public int TargetFps { get; set; } = 30;
        public int ImageQuality { get; set; } = 80;
        public bool IsPrivateSession { get; set; } = false;
        public string PinCode { get; set; } = "";
        public bool IsShowMouseEnabled { get; set; } = true;
        public bool IsAudioEnabled { get; set; } = false;
        public string CaptureMode { get; set; } = "Screen"; // "Screen" or "Window"
        public int SelectedScreenIndex { get; set; } = 0;
        public long SelectedWindowHandle { get; set; } = 0;
        public bool IsAutoStartServerEnabled { get; set; } = false;
        public bool IsStartMinimizedEnabled { get; set; } = false;
        public bool IsCloseToTrayEnabled { get; set; } = true;
        public string SelectedAudioDeviceId { get; set; } = "";
        public bool DarkMode { get; set; } = false;
        public string Language { get; set; } = LocalizationService.AutoLanguageCode;

        [XmlIgnore]
        public bool IsMinimizeToTrayEnabled
        {
            get => IsCloseToTrayEnabled;
            set => IsCloseToTrayEnabled = value;
        }

        // Legacy compatibility properties
        public int ScreenshotsSpeed
        {
            get => TargetFps > 0 ? 1000 / TargetFps : 33;
            set => TargetFps = value > 0 ? Math.Clamp(1000 / value, 1, 60) : 30;
        }

        public string Username
        {
            get => "admin";
            set { }
        }

        public string Password
        {
            get => PinCode;
            set => PinCode = value;
        }

        // Legacy v2.0/v2.1 property migrated to IP = "0.0.0.0" ("All adapters") on load and omitted on new saves.
        [XmlElement("AllowPublicAccess")]
        public bool? LegacyAllowPublicAccess { get; set; }

        public bool ShouldSerializeLegacyAllowPublicAccess() => false;

        public void MigrateLegacySettings()
        {
            if (LegacyAllowPublicAccess == true)
            {
                IP = Core.Network.NetworkHelper.AllAdaptersIp;
            }

            LegacyAllowPublicAccess = null;

            if (string.IsNullOrWhiteSpace(Language))
            {
                Language = LocalizationService.AutoLanguageCode;
            }
        }

        internal static string LoadStartupLanguage(string? customSettingsFilePath = null)
        {
            try
            {
                string? filePath = FindStartupSettingsFilePath(customSettingsFilePath);
                if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                {
                    return LocalizationService.AutoLanguageCode;
                }

                var serializer = new XmlSerializer(typeof(AppSettings));
                using var file = File.OpenRead(filePath);
                if (serializer.Deserialize(file) is AppSettings settings && !string.IsNullOrWhiteSpace(settings.Language))
                {
                    return settings.Language.Trim();
                }
            }
            catch (Exception)
            {
                // Fall back to system auto-detection if startup settings cannot be read
            }

            return LocalizationService.AutoLanguageCode;
        }

        private static string? FindStartupSettingsFilePath(string? customSettingsFilePath)
        {
            if (!string.IsNullOrEmpty(customSettingsFilePath))
            {
                return customSettingsFilePath;
            }

            string appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScreenTask");
            string appDataPath = Path.Combine(appDataDir, "settings.xml");
            if (File.Exists(appDataPath))
            {
                return appDataPath;
            }

            string portablePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Constants.AppSettingsFileName);
            string portableMarker = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portable.txt");
            if (File.Exists(portableMarker) || File.Exists(portablePath))
            {
                return portablePath;
            }

            string cwdPath = Path.GetFullPath(Constants.AppSettingsFileName);
            if (File.Exists(cwdPath))
            {
                return cwdPath;
            }

            return null;
        }
    }
}
