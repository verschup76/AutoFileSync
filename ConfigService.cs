using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace AutoFileSync {
    public sealed class PluginConfig {
        public string GoogleCredentialsPath { get; set; } =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                         "NINA", "Plugins", "credentials.json");

        public string OneDriveClientId { get; set; } = ""; // GUID
        public string DestinationPath { get; set; } = "";  // e.g. %OneDrive%\NINA\AutoFileSync
        public bool ShowFirstRunChecklist { get; set; } = true; // show until all green

        // Optional feature flags if you expose them:
        public bool UseGoogleApi { get; set; } = false;
        public bool UseOneDriveApi { get; set; } = false;
    }

    public static class ConfigService {
        public static readonly string ConfigDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                         "NINA", "Plugins", "AutoFileSync");
        public static readonly string ConfigPath = Path.Combine(ConfigDir, "config.json");

        public static PluginConfig Load() {
            try {
                Directory.CreateDirectory(ConfigDir);
                if (!File.Exists(ConfigPath)) return new PluginConfig();
                var json = File.ReadAllText(ConfigPath);
                return JsonSerializer.Deserialize<PluginConfig>(json) ?? new PluginConfig();
            } catch (Exception ex) {
                Debug.WriteLine($"Config load error: {ex}");
                return new PluginConfig();
            }
        }

        public static void Save(PluginConfig cfg) {
            try {
                Directory.CreateDirectory(ConfigDir);
                var json = JsonSerializer.Serialize(cfg, new JsonSerializerOptions {
                    WriteIndented = true
                });
                File.WriteAllText(ConfigPath, json);
            } catch (Exception ex) {
                Debug.WriteLine($"Config save error: {ex}");
            }
        }
    }
}
