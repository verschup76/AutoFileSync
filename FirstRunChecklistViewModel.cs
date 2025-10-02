#nullable enable
using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Input;

namespace AutoFileSync {
    public sealed class FirstRunChecklistViewModel {
        public event EventHandler? RequestClose;

        public ObservableCollection<ItemVM> Items { get; } = new();
        public bool DontShowAgain { get; set; }

        public ICommand OpenSettingsCmd { get; }
        public ICommand CloseCmd { get; }

        private readonly PluginConfig _cfg;
        private readonly Action? _openSettings;

        public FirstRunChecklistViewModel(PluginConfig cfg, Action? openSettings = null) {
            _cfg = cfg;
            _openSettings = openSettings;

            OpenSettingsCmd = new RelayCommand(_ => _openSettings?.Invoke());
            CloseCmd = new RelayCommand(_ => {
                if (DontShowAgain) _cfg.ShowFirstRunChecklist = false;
                ConfigService.Save(_cfg);
                RequestClose?.Invoke(this, EventArgs.Empty);
            });

            BuildItems();
        }

        private void BuildItems() {
            Items.Clear();
            Items.Add(BuildGoogleItem());
            Items.Add(BuildOneDriveItem());
            Items.Add(BuildDestinationItem());
        }

        private ItemVM BuildGoogleItem() {
            var path = _cfg.GoogleCredentialsPath;
            // Explicitly use out string? to match the method signature
            string? tip;
            bool ok = IsValidGoogleCredentials(path, out tip);

            return new ItemVM {
                Title = "Google Drive: credentials.json (Desktop OAuth)",
                Description = $"Expected at: {path}",
                StatusGlyph = ok ? "✔" : "⚠",
                StatusTooltip = ok ? "Valid credentials.json found." : tip ?? "Missing or invalid credentials.json.",
                PrimaryActionLabel = ok ? "Open Folder" : "Pick credentials.json",
                PrimaryAction = new RelayCommand(_ => {
                    if (ok) {
                        OpenInExplorer(Path.GetDirectoryName(path)!);
                    } else {
                        var picked = PickFile("JSON files (*.json)|*.json");
                        if (!string.IsNullOrWhiteSpace(picked)) {
                            try {
                                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                                File.Copy(picked, path, overwrite: true);
                                // Re-check without using discards (to avoid any tooling confusion)
                                string? tip2;
                                var ok2 = IsValidGoogleCredentials(path, out tip2);
                                if (ok2) Rebuild();
                            } catch (Exception ex) { Debug.WriteLine(ex); }
                        }
                    }
                }),
                SecondaryActionLabel = "Open Google Console",
                HasSecondaryAction = true,
                SecondaryAction = new RelayCommand(_ =>
                    LaunchUrl("https://console.cloud.google.com/apis/credentials"))
            };
        }

        private ItemVM BuildOneDriveItem() {
            bool ok = Guid.TryParse(_cfg.OneDriveClientId, out _);

            return new ItemVM {
                Title = "OneDrive: Microsoft Graph Client ID",
                Description = string.IsNullOrWhiteSpace(_cfg.OneDriveClientId)
                    ? "No Client ID set. Register an app in Azure and paste the Application (client) ID."
                    : $"Client ID: {_cfg.OneDriveClientId}",
                StatusGlyph = ok ? "✔" : "⚠",
                StatusTooltip = ok ? "Looks good." : "Paste a valid GUID Application (client) ID.",
                PrimaryActionLabel = ok ? "Edit in Settings" : "Get a Client ID",
                PrimaryAction = new RelayCommand(_ => {
                    if (ok) _openSettings?.Invoke();
                    else LaunchUrl("https://portal.azure.com/#view/Microsoft_AAD_RegisteredApps/ApplicationsListBlade");
                }),
                SecondaryActionLabel = "Docs: Redirect URI",
                HasSecondaryAction = true,
                SecondaryAction = new RelayCommand(_ =>
                    LaunchUrl("https://learn.microsoft.com/azure/active-directory/develop/reply-url#desktop-apps"))
            };
        }

        private ItemVM BuildDestinationItem() {
            var expanded = string.IsNullOrWhiteSpace(_cfg.DestinationPath)
                ? ""
                : Environment.ExpandEnvironmentVariables(_cfg.DestinationPath);
            bool ok = !string.IsNullOrWhiteSpace(expanded) && Directory.Exists(expanded);

            return new ItemVM {
                Title = "Destination folder",
                Description = string.IsNullOrWhiteSpace(_cfg.DestinationPath)
                    ? "Choose where AutoFileSync should put files (local, NAS, OneDrive/Google Drive folder)."
                    : $"Current: {_cfg.DestinationPath}",
                StatusGlyph = ok ? "✔" : "⚠",
                StatusTooltip = ok ? "Destination exists." : "Pick a valid, writable folder.",
                PrimaryActionLabel = ok ? "Open Destination" : "Choose Folder",
                PrimaryAction = new RelayCommand(_ => {
                    if (ok) OpenInExplorer(expanded);
                    else {
                        var picked = PickFolder();
                        if (!string.IsNullOrWhiteSpace(picked)) {
                            _cfg.DestinationPath = picked!;
                            ConfigService.Save(_cfg);
                            Rebuild();
                        }
                    }
                }),
                HasSecondaryAction = false
            };
        }

        private static bool IsValidGoogleCredentials(string path, out string? tooltip) {
            tooltip = null;
            try {
                if (!File.Exists(path)) {
                    tooltip = "File not found.";
                    return false;
                }

                using var stream = File.OpenRead(path);
                var node = JsonNode.Parse(stream) as JsonObject;
                var installed = node?["installed"] as JsonObject;
                if (installed == null) {
                    tooltip = "JSON must contain an \"installed\" block (Desktop app).";
                    return false;
                }

                var clientId = installed["client_id"]?.ToString();
                var tokenUri = installed["token_uri"]?.ToString();
                var redirects = installed["redirect_uris"]?.AsArray();

                if (string.IsNullOrWhiteSpace(clientId) ||
                    string.IsNullOrWhiteSpace(tokenUri) ||
                    redirects is null || redirects.Count == 0) {
                    tooltip = "Missing client_id/token_uri/redirect_uris.";
                    return false;
                }

                return true;
            } catch (Exception ex) {
                tooltip = $"Parse error: {ex.Message}";
                return false;
            }
        }

        private static void LaunchUrl(string url) {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { /* ignore */ }
        }

        private static void OpenInExplorer(string path) {
            try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true }); } catch { /* ignore */ }
        }

        // Fully-qualify dialogs to avoid ambiguity with using directives elsewhere
        private static string? PickFile(string filter) {
            var dlg = new Microsoft.Win32.OpenFileDialog {
                Filter = filter,
                CheckFileExists = true
            };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        private static string? PickFolder() {
            using var dlg = new System.Windows.Forms.FolderBrowserDialog();
            var result = dlg.ShowDialog();
            return result == System.Windows.Forms.DialogResult.OK ? dlg.SelectedPath : null;
        }

        private void Rebuild() {
            Items.Clear();
            Items.Add(BuildGoogleItem());
            Items.Add(BuildOneDriveItem());
            Items.Add(BuildDestinationItem());
        }
    }

    public sealed class ItemVM {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string StatusGlyph { get; set; } = "⚠"; // "✔" when OK
        public string StatusTooltip { get; set; } = "";
        public string PrimaryActionLabel { get; set; } = "Fix";
        public ICommand PrimaryAction { get; set; } = new RelayCommand(_ => { });
        public string SecondaryActionLabel { get; set; } = "";
        public bool HasSecondaryAction { get; set; } = false;
        public ICommand? SecondaryAction { get; set; }
    }

    public sealed class RelayCommand : ICommand {
        private readonly Action<object?> _exec;
        private readonly Func<object?, bool>? _can;

        public RelayCommand(Action<object?> exec, Func<object?, bool>? can = null) {
            _exec = exec; _can = can;
        }

        public bool CanExecute(object? parameter) => _can?.Invoke(parameter) ?? true;
        public void Execute(object? parameter) => _exec(parameter);
        public event EventHandler? CanExecuteChanged;
        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
