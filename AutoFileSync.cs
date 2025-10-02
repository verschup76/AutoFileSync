using NINA.Plugin;
using NINA.Plugin.Interfaces;
using NINA.Profile.Interfaces;
using NINA.Core.Utility;                // Logger
using System.ComponentModel.Composition;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System;
using System.Reflection;
using System.Windows.Media.Imaging;     // BitmapImage for pack URI test

namespace AutoFileSync {
    [Export(typeof(IPluginManifest))]
    public class AutoFileSync : PluginBase {
        private FileSyncService syncService;
        private AutoFileSyncOptions options;
        private AutoFileSyncOptionsViewModel optionsViewModel;
        private readonly string settingsPath;

        [ImportingConstructor]
        public AutoFileSync(IProfileService profileService) {
            var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var pluginFolder = Path.Combine(appDataPath, "NINA", "AutoFileSync");
            Directory.CreateDirectory(pluginFolder);
            settingsPath = Path.Combine(pluginFolder, "settings.json");

            options = new AutoFileSyncOptions();
            LoadSettings();
            optionsViewModel = new AutoFileSyncOptionsViewModel(options, SaveSettings);
        }

        public AutoFileSyncOptionsViewModel OptionsVM => optionsViewModel;

        private void LoadSettings() {
            try {
                if (File.Exists(settingsPath)) {
                    var json = File.ReadAllText(settingsPath);
                    var saved = JsonSerializer.Deserialize<AutoFileSyncOptions>(json);
                    if (saved != null) {
                        options.LocalSourcePath = saved.LocalSourcePath;
                        options.LocalDestinationPath = saved.LocalDestinationPath;
                        options.MoveInsteadOfCopy = saved.MoveInsteadOfCopy;
                        options.GoogleDriveFolderPath = saved.GoogleDriveFolderPath;
                        options.OneDriveFolderPath = saved.OneDriveFolderPath;
                        options.GoogleClientId = saved.GoogleClientId;
                        options.GoogleClientSecret = saved.GoogleClientSecret;
                        options.OneDriveClientId = saved.OneDriveClientId;
                        options.EnableLocalCopy = saved.EnableLocalCopy;
                        options.EnableGoogleDrive = saved.EnableGoogleDrive;
                        options.EnableOneDrive = saved.EnableOneDrive;
                    }
                }
            } catch {
                // If loading fails, use defaults
            }
        }

        private void SaveSettings() {
            try {
                var json = JsonSerializer.Serialize(options, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(settingsPath, json);
            } catch {
                // Silently fail if save doesn't work
            }
        }

        public override Task Initialize() {
            // --- One-time diagnostics to help with the puzzle-piece icon ---
            IconDiagnostics.Run();
            ManifestDiagnostics.Run();  // Logs Icon/IconURL from the manifest next to your DLL

            syncService = new FileSyncService(options);
            syncService.Start();
            return Task.CompletedTask;
        }

        public override Task Teardown() {
            syncService?.Stop();
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Development-only helper to verify the plugin icon can be found/loaded.
    /// Logs two checks:
    ///  1) File path:  <plugin folder>\plugin-icon.png
    ///  2) Pack URI:   pack://application:,,,/<AssemblyName>;component/plugin-icon.png
    /// Remove later if you want; harmless to keep.
    /// </summary>
    internal static class IconDiagnostics {
        public static void Run() {
            // FILE PATH check (Option A: loose file next to DLL)
            try {
                var pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
                var iconPath = Path.Combine(pluginDir, "plugin-icon.png");
                Logger.Info($"AutoFileSync: Icon file exists={File.Exists(iconPath)} path={iconPath}");
            } catch (Exception ex) {
                Logger.Error($"AutoFileSync: Icon file check failed: {ex}");
            }

            // PACK URI check (Option B: embedded resource)
            try {
                var asmName = Assembly.GetExecutingAssembly().GetName().Name!;
                var uri = new Uri($"pack://application:,,,/{asmName};component/plugin-icon.png", UriKind.Absolute);
                var bmp = new BitmapImage(uri);
                Logger.Info($"AutoFileSync: Pack icon loaded {bmp.PixelWidth}x{bmp.PixelHeight}");
            } catch (Exception ex) {
                Logger.Error($"AutoFileSync: Pack icon load failed: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Reads the manifest JSON that sits next to the plugin DLL and logs Icon/IconURL
    /// so you can confirm NINA is reading the updated values at runtime.
    /// </summary>
    internal static class ManifestDiagnostics {
        public static void Run() {
            try {
                var dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;

                // Most plugins ship "manifest.json"; if yours is named differently, adjust here.
                var manifestPath = Path.Combine(dir, "manifest.json");

                if (!File.Exists(manifestPath)) {
                    // Fallback: try to find a json that looks like a manifest
                    var candidates = Directory.GetFiles(dir, "*.json");
                    foreach (var c in candidates) {
                        try {
                            using var doc = JsonDocument.Parse(File.ReadAllText(c));
                            if (doc.RootElement.TryGetProperty("Identifier", out _)) {
                                manifestPath = c;
                                break;
                            }
                        } catch { /* ignore malformed */ }
                    }
                }

                if (!File.Exists(manifestPath)) {
                    Logger.Error("AutoFileSync: manifest not found next to plugin DLL.");
                    return;
                }

                using var jsonDoc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                var root = jsonDoc.RootElement;

                string icon = root.TryGetProperty("Icon", out var iconProp) ? iconProp.GetString() ?? "" : "(missing)";
                string iconUrl = root.TryGetProperty("IconURL", out var iconUrlProp) ? iconUrlProp.GetString() ?? "" : "(missing)";

                Logger.Info($"AutoFileSync: Manifest at '{Path.GetFileName(manifestPath)}' Icon='{icon}' IconURL='{iconUrl}'");
            } catch (Exception ex) {
                Logger.Error($"AutoFileSync: manifest check failed: {ex}");
            }
        }
    }
}
