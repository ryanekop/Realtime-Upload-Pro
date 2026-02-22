using System;
using System.IO;
using System.Text.Json;

namespace Realtime_Upload_Pro.Services
{
    public static class SettingsService
    {
        private static readonly string SettingsFilePath;

        static SettingsService()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var appFolder = Path.Combine(appData, "RealtimeUploadPro");
            Directory.CreateDirectory(appFolder);
            SettingsFilePath = Path.Combine(appFolder, "settings.json");
        }

        public static void SaveLanguage(string culture)
        {
            try
            {
                var settings = LoadSettings();
                settings.Language = culture;
                var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsFilePath, json);
            }
            catch { }
        }

        public static string GetLanguage()
        {
            try
            {
                var settings = LoadSettings();
                return settings.Language ?? "id-ID";
            }
            catch
            {
                return "id-ID"; // Default to Indonesian
            }
        }

        private static AppSettings LoadSettings()
        {
            if (!File.Exists(SettingsFilePath))
                return new AppSettings();

            try
            {
                var json = File.ReadAllText(SettingsFilePath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }

        private class AppSettings
        {
            public string? Language { get; set; }
        }
    }
}
