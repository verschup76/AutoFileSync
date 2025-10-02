#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Azure.Identity;
using Microsoft.Graph;
using Microsoft.Graph.Models;

namespace AutoFileSync {
    /// <summary>
    /// OneDrive uploader for Microsoft.Graph v5.x
    /// - Single sign-in via InteractiveBrowserCredential (loopback redirect)
    /// - Resolves DriveId/root item id once, reuses the same Graph client
    /// - Ensures folder tree and uploads while preserving relative structure
    /// </summary>
    public sealed class OneDriveUploader {
        private readonly IAutoFileSyncLogger _log;
        private readonly AutoFileSyncOptions _options;

        private InteractiveBrowserCredential? _credential;
        private GraphServiceClient? _graph;
        private string? _driveId;
        private string? _rootItemId;

        // Graph/Identity defaults
        private const string TenantId = "common";
        private static readonly Uri LoopbackRedirect = new("http://localhost");

        public bool IsInitialized =>
            _graph != null && !string.IsNullOrWhiteSpace(_driveId) && !string.IsNullOrWhiteSpace(_rootItemId);

        public OneDriveUploader(IAutoFileSyncLogger log, AutoFileSyncOptions options) {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        /// <summary>Call once per run (do not call per file).</summary>
        public async Task InitializeAsync(CancellationToken cancellationToken = default) {
            if (IsInitialized) return;

            if (string.IsNullOrWhiteSpace(_options.OneDriveClientId))
                throw new InvalidOperationException("OneDrive Client ID is not configured in plugin settings.");

            try {
                _credential = new InteractiveBrowserCredential(new InteractiveBrowserCredentialOptions {
                    TenantId = TenantId,
                    ClientId = _options.OneDriveClientId,
                    RedirectUri = LoopbackRedirect,
                    TokenCachePersistenceOptions = new TokenCachePersistenceOptions { Name = "AutoFileSync-OneDrive-Cache" }
                });

                var scopes = new[] { "Files.ReadWrite", "User.Read", "offline_access" };
                _graph = new GraphServiceClient(_credential, scopes);

                var me = await _graph.Me.GetAsync(cancellationToken: cancellationToken);
                _log.Info($"OneDrive user: {me?.UserPrincipalName ?? me?.Mail ?? me?.DisplayName ?? "(unknown)"}");

                var drive = await _graph.Me.Drive.GetAsync(cancellationToken: cancellationToken);
                _driveId = drive?.Id ?? throw new InvalidOperationException("Could not resolve DriveId.");
                _log.Info($"OneDrive drive type: {drive?.DriveType ?? "(unknown)"} owner={drive?.Owner?.User?.DisplayName ?? "(unknown)"}");

                var rootItem = await _graph.Drives[_driveId].Root.GetAsync(cancellationToken: cancellationToken);
                _rootItemId = rootItem?.Id ?? throw new InvalidOperationException("Could not resolve root item id.");
                _log.Info($"OneDrive root item: name={rootItem?.Name} id={_rootItemId}");

                _log.Info("OneDrive client initialized (single sign-in).");
            } catch (Exception ex) {
                _graph = null;
                _driveId = null;
                _rootItemId = null;
                _log.Error("OneDrive init failed.", ex);
                throw;
            }
        }

        /// <summary>
        /// Ensure base path (from options) + the given relative path exists in OneDrive.
        /// Example: base "NINA/Images" + relative "Target1/Lights" -> creates both chains.
        /// </summary>
        public async Task EnsureFolderPathAsync(string relativePath, CancellationToken ct = default) {
            if (!IsInitialized) return;

            string combined = BuildCombinedCloudPath(_options.OneDriveFolderPath, relativePath);
            if (combined == "/") return;

            await EnsureFolderTreeAsync(combined, ct);
        }

        /// <summary>
        /// Upload a file into OneDrive while preserving structure relative to sourceRoot.
        /// Example: sourceRoot="C:\NINA\Images", localPath="C:\NINA\Images\A\B\file.fit"
        /// and options.OneDriveFolderPath="NINA/Images" -> uploads to /NINA/Images/A/B/file.fit
        /// </summary>
        public async Task UploadPreservingStructure(string localPath, string sourceRoot, CancellationToken ct = default) {
            if (!IsInitialized) {
                _log.Error("OneDrive client not initialized; skipping upload.");
                return;
            }
            if (!File.Exists(localPath)) {
                _log.Error($"Local file missing: {localPath}");
                return;
            }

            // Compute relative folder path under source root
            string rel = GetRelativePathSafe(sourceRoot, localPath).Replace('\\', '/');
            string relFolder = Path.GetDirectoryName(rel)?.Replace('\\', '/').Trim('/') ?? string.Empty;

            // Build combined cloud folder path: /<base>/<relFolder>
            string combinedFolder = BuildCombinedCloudPath(_options.OneDriveFolderPath, relFolder);
            await EnsureFolderTreeAsync(combinedFolder, ct);

            // Final remote file path
            string remotePath = $"{combinedFolder.TrimEnd('/')}/{Path.GetFileName(localPath)}";

            try {
                using var stream = File.OpenRead(localPath);
                var uploaded = await _graph!.Drives[_driveId!]
                    .Root
                    .ItemWithPath(remotePath)
                    .Content
                    .PutAsync(stream, cancellationToken: ct);

                _log.Info($"OneDrive uploaded: {uploaded?.Name} -> {remotePath}");
                if (!string.IsNullOrEmpty(uploaded?.WebUrl))
                    _log.Info($"OneDrive web link: {uploaded.WebUrl}");
            } catch (Exception ex) {
                _log.Error($"OneDrive upload failed for {remotePath}", ex);
            }
        }

        /// <summary>
        /// Ensure each segment of /A/B/C exists under root (create if missing).
        /// </summary>
        private async Task EnsureFolderTreeAsync(string folderPath, CancellationToken ct) {
            if (!IsInitialized) return;

            var segments = folderPath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0) return;

            string currentPath = "";
            foreach (var seg in segments) {
                var clean = seg.Trim();
                if (string.IsNullOrEmpty(clean)) continue;

                currentPath += "/" + clean;

                try {
                    // Does this node exist already?
                    _ = await _graph!.Drives[_driveId!].Root
                        .ItemWithPath(currentPath)
                        .GetAsync(cancellationToken: ct);
                } catch {
                    // Create under parent (either true root by id, or a subfolder by path)
                    var parentPath = currentPath[..currentPath.LastIndexOf("/")];

                    if (string.IsNullOrEmpty(parentPath) || parentPath == "/") {
                        var created = await _graph!.Drives[_driveId!].Items[_rootItemId!].Children
                            .PostAsync(new DriveItem { Name = clean, Folder = new Folder() }, cancellationToken: ct);
                        _log.Info($"OneDrive ensure folder: {(created?.Name ?? clean)} at {currentPath}");
                    } else {
                        var created = await _graph!.Drives[_driveId!].Root
                            .ItemWithPath(parentPath)
                            .Children
                            .PostAsync(new DriveItem { Name = clean, Folder = new Folder() }, cancellationToken: ct);
                        _log.Info($"OneDrive ensure folder: {(created?.Name ?? clean)} at {currentPath}");
                    }
                }
            }
        }

        // ---------- helpers ----------

        private static string BuildCombinedCloudPath(string? basePath, string? relative) {
            string baseNorm = (basePath ?? "").Replace('\\', '/').Trim('/');
            string relNorm = (relative ?? "").Replace('\\', '/').Trim('/');

            if (string.IsNullOrEmpty(baseNorm) && string.IsNullOrEmpty(relNorm))
                return "/";

            if (string.IsNullOrEmpty(baseNorm))
                return "/" + relNorm;

            if (string.IsNullOrEmpty(relNorm))
                return "/" + baseNorm;

            return "/" + baseNorm + "/" + relNorm;
        }

        private static string GetRelativePathSafe(string root, string fullPath) {
            try {
                var rel = Path.GetRelativePath(root.TrimEnd(Path.DirectorySeparatorChar), fullPath);
                return rel.TrimStart(Path.DirectorySeparatorChar);
            } catch {
                return Path.GetFileName(fullPath);
            }
        }
    }
}
