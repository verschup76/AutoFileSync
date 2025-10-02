using NINA.Core.Utility;

namespace AutoFileSync {
    /// <summary>Preferred, strongly-typed choice for local backup behavior.</summary>
    public enum BackupMode { Copy, Move }

    public class AutoFileSyncOptions : BaseINPC {
        // --- Paths & cloud settings ---
        private string localSourcePath = @"C:\NINA\Images";
        private string localDestinationPath = @"D:\Backup\NINA";
        private string googleDriveFolderPath = "NINA/Images";
        private string oneDriveFolderPath = "NINA/Images";
        private string googleClientId = "";
        private string googleClientSecret = "";
        private string oneDriveClientId = "";
        private bool enableLocalCopy = true;
        private bool enableGoogleDrive = false;
        private bool enableOneDrive = false;

        // --- New canonical property (enum) ---
        private BackupMode backupMode = BackupMode.Copy;

        public string LocalSourcePath { get => localSourcePath; set { if (localSourcePath != value) { localSourcePath = value; RaisePropertyChanged(); } } }
        public string LocalDestinationPath { get => localDestinationPath; set { if (localDestinationPath != value) { localDestinationPath = value; RaisePropertyChanged(); } } }
        public string GoogleDriveFolderPath { get => googleDriveFolderPath; set { if (googleDriveFolderPath != value) { googleDriveFolderPath = value; RaisePropertyChanged(); } } }
        public string OneDriveFolderPath { get => oneDriveFolderPath; set { if (oneDriveFolderPath != value) { oneDriveFolderPath = value; RaisePropertyChanged(); } } }
        public string GoogleClientId { get => googleClientId; set { if (googleClientId != value) { googleClientId = value; RaisePropertyChanged(); } } }
        public string GoogleClientSecret { get => googleClientSecret; set { if (googleClientSecret != value) { googleClientSecret = value; RaisePropertyChanged(); } } }
        public string OneDriveClientId { get => oneDriveClientId; set { if (oneDriveClientId != value) { oneDriveClientId = value; RaisePropertyChanged(); } } }
        public bool EnableLocalCopy { get => enableLocalCopy; set { if (enableLocalCopy != value) { enableLocalCopy = value; RaisePropertyChanged(); } } }
        public bool EnableGoogleDrive { get => enableGoogleDrive; set { if (enableGoogleDrive != value) { enableGoogleDrive = value; RaisePropertyChanged(); } } }
        public bool EnableOneDrive { get => enableOneDrive; set { if (enableOneDrive != value) { enableOneDrive = value; RaisePropertyChanged(); } } }

        /// <summary>New canonical option used by UI & FileSyncService.</summary>
        public BackupMode BackupMode {
            get => backupMode;
            set {
                if (backupMode != value) {
                    backupMode = value;
                    RaisePropertyChanged();
                    RaisePropertyChanged(nameof(MoveInsteadOfCopy)); // keep legacy in sync
                }
            }
        }

        // --- Legacy boolean kept for backward compatibility ---
        private bool moveInsteadOfCopy = false;

        /// <summary>Legacy wrapper: true => Move, false => Copy.</summary>
        public bool MoveInsteadOfCopy {
            get => BackupMode == BackupMode.Move;
            set {
                var newMode = value ? BackupMode.Move : BackupMode.Copy;
                if (BackupMode != newMode || moveInsteadOfCopy != value) {
                    moveInsteadOfCopy = value; // keep old serialized field if present
                    BackupMode = newMode;
                }
            }
        }
    }
}
