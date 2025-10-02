#nullable enable
using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Google.Apis.Upload;
using NINA.Core.Utility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace AutoFileSync {
    public class GoogleDriveUploader {
        private DriveService? _service;
        private readonly AutoFileSyncOptions _options;
        private bool _ready;

        // Cache path->folderId to cut round-trips
        private readonly Dictionary<string, string> _folderIdCache = new(StringComparer.OrdinalIgnoreCase);

        public GoogleDriveUploader(AutoFileSyncOptions options) {
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        private static string EscapeQueryLiteral(string name)
            => name.Replace("\\", "\\\\").Replace("'", "\\'");

        private async Task EnsureInitializedAsync(CancellationToken ct = default) {
            if (_ready) return;

            if (string.IsNullOrWhiteSpace(_options.GoogleClientId) ||
                string.IsNullOrWhiteSpace(_options.GoogleClientSecret)) {
                Logger.Error("AutoFileSync: Google Drive enabled but Client ID/Secret missing in settings.");
                return;
            }

            try {
                var secrets = new ClientSecrets {
                    ClientId = _options.GoogleClientId,
                    ClientSecret = _options.GoogleClientSecret
                };

                // Use full Drive scope so we can list/find existing folders
                var credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
                    secrets,
                    new[] { DriveService.Scope.Drive },
                    "user",
                    ct
                );

                _service = new DriveService(new BaseClientService.Initializer {
                    HttpClientInitializer = credential,
                    ApplicationName = "NINA AutoFileSync"
                });

                _ready = true;
                Logger.Info("AutoFileSync: Google Drive client initialized.");
            } catch (Exception ex) {
                Logger.Error($"AutoFileSync: Google Drive init failed: {ex.Message}");
                _service = null;
                _ready = false;
            }
        }

        /// <summary>
        /// Ensure nested folder path exists under root, including base path from settings.
        /// Pass a relative path like "Target1/Lights".
        /// </summary>
        public async Task<string?> EnsureFolderPathAsync(string relativePath, CancellationToken ct = default) {
            await EnsureInitializedAsync(ct);
            if (!_ready || _service == null) return null;

            string basePath = (_options.GoogleDriveFolderPath ?? "").Replace('\\', '/').Trim('/');
            string rel = (relativePath ?? "").Replace('\\', '/').Trim('/');

            // Build combined path segments
            var segments = new List<string>();
            if (!string.IsNullOrEmpty(basePath)) segments.AddRange(basePath.Split('/'));
            if (!string.IsNullOrEmpty(rel)) segments.AddRange(rel.Split('/'));

            if (segments.Count == 0) return "root"; // top level

            string currentKey = "";       // e.g. "NINA/AutoFileSync/Target1"
            string parentId = "root";

            foreach (var raw in segments) {
                var seg = raw.Trim();
                if (string.IsNullOrEmpty(seg)) continue;

                currentKey = string.IsNullOrEmpty(currentKey) ? seg : currentKey + "/" + seg;

                if (_folderIdCache.TryGetValue(currentKey, out var cachedId)) {
                    parentId = cachedId;
                    continue;
                }

                // Try find existing
                var listReq = _service.Files.List();
                string escaped = EscapeQueryLiteral(seg);
                listReq.Q = $"mimeType='application/vnd.google-apps.folder' and name='{escaped}' and '{parentId}' in parents and trashed=false";
                listReq.Fields = "files(id,name,parents)";
                var list = await listReq.ExecuteAsync(ct);

                if (list.Files != null && list.Files.Count > 0) {
                    parentId = list.Files[0].Id;
                    _folderIdCache[currentKey] = parentId;
                    continue;
                }

                // Create
                var meta = new Google.Apis.Drive.v3.Data.File {
                    Name = seg,
                    MimeType = "application/vnd.google-apps.folder",
                    Parents = new[] { parentId }
                };
                var create = _service.Files.Create(meta);
                create.Fields = "id,name,parents";
                var created = await create.ExecuteAsync(ct);

                parentId = created.Id;
                _folderIdCache[currentKey] = parentId;

                Logger.Info($"AutoFileSync: Google Drive ensure folder '{currentKey}' -> {parentId}");
            }

            return parentId;
        }

        /// <summary>
        /// Upload file preserving structure relative to sourceRoot.
        /// </summary>
        public async Task UploadPreservingStructure(string localPath, string sourceRoot, CancellationToken ct = default) {
            await EnsureInitializedAsync(ct);
            if (!_ready || _service == null) return;

            if (!System.IO.File.Exists(localPath)) {
                Logger.Error($"AutoFileSync: Google Drive local file missing: {localPath}");
                return;
            }

            string rel = GetRelativeSafe(sourceRoot, localPath).Replace('\\', '/');
            string relFolder = Path.GetDirectoryName(rel)?.Replace('\\', '/').Trim('/') ?? string.Empty;

            string? parentId = await EnsureFolderPathAsync(relFolder, ct);
            if (string.IsNullOrEmpty(parentId)) parentId = "root";

            try {
                var name = Path.GetFileName(localPath);
                var meta = new Google.Apis.Drive.v3.Data.File {
                    Name = name,
                    Parents = new[] { parentId }
                };

                using var stream = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                var req = _service.Files.Create(meta, stream, GetMimeType(name));
                req.Fields = "id, webViewLink";
                var result = await req.UploadAsync(ct);

                if (result.Status == UploadStatus.Completed) {
                    Logger.Info($"AutoFileSync: Uploaded to Google Drive: {rel}");
                } else {
                    Logger.Error($"AutoFileSync: Google Drive upload failed for {rel}: {result.Status}");
                }
            } catch (Exception ex) {
                Logger.Error($"AutoFileSync: Google Drive upload error: {ex.Message}");
            }
        }

        private static string GetMimeType(string fileName) {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            return ext switch {
                ".fits" or ".fit" => "image/fits",
                ".xisf" => "application/octet-stream",
                ".tif" or ".tiff" => "image/tiff",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                _ => "application/octet-stream"
            };
        }

        private static string GetRelativeSafe(string root, string path) {
            try {
                var rel = Path.GetRelativePath(root.TrimEnd(Path.DirectorySeparatorChar), path);
                return rel.TrimStart(Path.DirectorySeparatorChar);
            } catch {
                return Path.GetFileName(path);
            }
        }
    }
}
