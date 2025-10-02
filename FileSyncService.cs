#nullable enable
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NINA.Core.Utility;

namespace AutoFileSync {
    public class FileSyncService {
        private FileSystemWatcher? watcher;
        private readonly AutoFileSyncOptions options;
        private GoogleDriveUploader? googleUploader;
        private OneDriveUploader? onedriveUploader;

        public FileSyncService(AutoFileSyncOptions options) {
            this.options = options ?? throw new ArgumentNullException(nameof(options));

            if (options.EnableGoogleDrive)
                googleUploader = new GoogleDriveUploader(options);

            if (options.EnableOneDrive)
                onedriveUploader = new OneDriveUploader(new NinaLoggerAdapter(), options);
        }

        public void Start() {
            if (string.IsNullOrWhiteSpace(options.LocalSourcePath) || !Directory.Exists(options.LocalSourcePath)) {
                Logger.Error($"AutoFileSync: Source folder not configured or doesn't exist: {options.LocalSourcePath}");
                return;
            }

            // Initialize OneDrive once (no per-file prompts)
            if (options.EnableOneDrive && onedriveUploader != null) {
                Task.Run(async () => {
                    try {
                        await onedriveUploader.InitializeAsync();
                    } catch (Exception ex) {
                        Logger.Error($"AutoFileSync: OneDrive init failed: {ex.Message}");
                    }
                });
            }

            watcher = new FileSystemWatcher {
                Path = options.LocalSourcePath,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
                Filter = "*",                       // everything
                IncludeSubdirectories = true,
                EnableRaisingEvents = true
            };

            watcher.Created += OnCreated;
            watcher.Renamed += OnRenamed;
            Logger.Info($"AutoFileSync: Started monitoring (recursive) {options.LocalSourcePath}");
        }

        public void Stop() {
            if (watcher != null) {
                watcher.EnableRaisingEvents = false;
                watcher.Created -= OnCreated;
                watcher.Renamed -= OnRenamed;
                watcher.Dispose();
                watcher = null;
                Logger.Info("AutoFileSync: Stopped monitoring");
            }
        }

        private void OnRenamed(object? sender, RenamedEventArgs e) {
            var dir = Path.GetDirectoryName(e.FullPath) ?? options.LocalSourcePath;
            var name = Path.GetFileName(e.FullPath);
            OnCreated(sender, new FileSystemEventArgs(WatcherChangeTypes.Created, dir, name));
        }

        private async void OnCreated(object? sender, FileSystemEventArgs e) {
            var fullPath = e.FullPath;
            var name = e.Name ?? Path.GetFileName(fullPath);

            // Give writers a moment; a bit longer for directories
            await Task.Delay(IsDirectory(fullPath) ? 750 : 300);

            try {
                if (!File.Exists(fullPath) && !Directory.Exists(fullPath)) return;

                var rel = GetRelativePathSafe(options.LocalSourcePath, fullPath);
                Logger.Info($"AutoFileSync: New item detected: {rel}");

                // --- Local copy (copy-only, never delete) ---
                if (options.EnableLocalCopy && !string.IsNullOrWhiteSpace(options.LocalDestinationPath)) {
                    if (IsDirectory(fullPath)) {
                        var destDir = Path.Combine(options.LocalDestinationPath, rel);
                        Directory.CreateDirectory(destDir);
                        Logger.Info($"AutoFileSync: Created folder: {destDir}");
                    } else {
                        var destPath = Path.Combine(options.LocalDestinationPath, rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                        await CopyFileWithRetryAsync(fullPath, destPath);
                        Logger.Info($"AutoFileSync: Copied file: {rel}");
                    }
                }

                // --- Google Drive (preserve structure) ---
                if (options.EnableGoogleDrive && googleUploader != null) {
                    if (IsDirectory(fullPath)) {
                        await googleUploader.EnsureFolderPathAsync(rel); // create empty folder in cloud
                    } else {
                        await googleUploader.UploadPreservingStructure(fullPath, options.LocalSourcePath);
                    }
                }

                // --- OneDrive (preserve structure) ---
                if (options.EnableOneDrive && onedriveUploader != null) {
                    if (IsDirectory(fullPath)) {
                        await onedriveUploader.EnsureFolderPathAsync(rel);
                    } else {
                        await onedriveUploader.UploadPreservingStructure(fullPath, options.LocalSourcePath);
                    }
                }
            } catch (Exception ex) {
                Logger.Error($"AutoFileSync: Error processing item {name}: {ex.Message}");
            }
        }

        private static async Task CopyFileWithRetryAsync(string source, string dest, int retries = 5, int delayMs = 250, CancellationToken ct = default) {
            for (int i = 0; i < retries; i++) {
                ct.ThrowIfCancellationRequested();
                try {
                    File.Copy(source, dest, overwrite: true);
                    return;
                } catch (IOException) when (i < retries - 1) {
                    await Task.Delay(delayMs, ct);
                }
            }
            File.Copy(source, dest, overwrite: true);
        }

        private static bool IsDirectory(string path) {
            try {
                var attr = File.GetAttributes(path);
                return (attr & FileAttributes.Directory) == FileAttributes.Directory;
            } catch {
                return false;
            }
        }

        private static string GetRelativePathSafe(string root, string fullPath) {
            try {
                var rel = Path.GetRelativePath(root.TrimEnd(Path.DirectorySeparatorChar), fullPath);
                return rel.TrimStart(Path.DirectorySeparatorChar);
            } catch {
                return Path.GetFileName(fullPath);
            }
        }

        /// <summary>Adapter to NINA's Logger so uploaders can log via interface.</summary>
        private sealed class NinaLoggerAdapter : IAutoFileSyncLogger {
            public void Info(string message) => Logger.Info(message);
            public void Error(string message, Exception? ex = null)
                => Logger.Error(ex != null ? $"{message} {ex}" : message);
        }
    }
}
